using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Fengshen.Editor
{
    public static partial class FengshenSceneBuilder
    {
        private static readonly Color TextMain = GameConstants.Hex("#eef1f8");
        private static readonly Color TextGold = GameConstants.Hex("#f3ddaa");
        private static readonly Color TextDim = GameConstants.Hex("#c9bfb4");

        private struct UiSprites
        {
            public Sprite PanelRed, PanelBlue, TileRed, TileBlue, BtnRed, BtnWine, Banner, Divider, BadgeRing, CardSilk, CardOverlay;
            public Sprite GaugeFrame, GaugeFill, Taiji, GlowWhite, Burst, WeakTag, EdgeGlow, PlaqueRed, PlaqueDark, Bagua, GlowRed;
            public Sprite Circle, Dust, White;
        }

        [MenuItem("Tools/Fengshen/仅重建界面")]
        public static void RebuildUI()
        {
            var ctrl = Object.FindAnyObjectByType<FengshenGameController>();
            if (ctrl == null)
            {
                Debug.LogError("[FengshenSceneBuilder] 场景中没有 GameManager，请先执行「重建场景物件」。");
                return;
            }
            EnsureFolders();
            // 顶部的斗气槽和按钮可能被手动挪位，重建后仍放回原处
            var kept = new System.Collections.Generic.List<Vector2?>();
            foreach (var c in TopWidgets(ctrl)) kept.Add(c != null ? ((RectTransform)c.transform).anchoredPosition : (Vector2?)null);
            DestroyIfExists("UI_Canvas");
            BuildEntityCanvas(Camera.main, EnsureProjectChineseFont(), ctrl);
            var rebuilt = TopWidgets(ctrl);
            for (int i = 0; i < rebuilt.Length; i++)
                if (kept[i].HasValue) ((RectTransform)rebuilt[i].transform).anchoredPosition = kept[i].Value;
            EditorUtility.SetDirty(ctrl);
            EditorSceneManager.MarkSceneDirty(ctrl.gameObject.scene);
        }

        private static Component[] TopWidgets(FengshenGameController ctrl) =>
            new Component[] { ctrl.playerGauge, ctrl.menuButton, ctrl.endTurnButton };

        private static UiSprites BuildUiSprites()
        {
            Sprite Save(string name, Texture2D tex, float borderX = 0f, float borderY = 0f, TextureWrapMode wrap = TextureWrapMode.Clamp) =>
                SaveAndImportSprite(name, tex, new Vector4(borderX, borderY, borderX, borderY), FilterMode.Bilinear, 100f, wrap);

            return new UiSprites
            {
                PanelRed = Save("UI_PanelRed.png", FengshenUiArt.Panel("#270a10", "#6a1a20"), 56f, 56f),
                PanelBlue = Save("UI_PanelBlue.png", FengshenUiArt.Panel("#0b1636", "#1f3f86"), 56f, 56f),
                GaugeFrame = LoadUiArt("FuryGauge_Frame"),
                GaugeFill = LoadUiArt("FuryGauge_Fill"),
                Taiji = LoadUiArt("FuryGauge_Taiji"),
                GlowWhite = Save("FX_SoftDot.png", FengshenUiArt.SoftDot("#ffffff", 1f)),
                Burst = Save("FX_Burst.png", FengshenUiArt.Burst()),
                WeakTag = Save("FX_WeakTag.png", FengshenUiArt.WeakTag()),
                EdgeGlow = Save("FX_EdgeGlow.png", FengshenUiArt.EdgeGlow(), 150f, 150f),
                PlaqueRed = LoadUiArt("Plaque_Red"),
                PlaqueDark = LoadUiArt("Plaque_Dark"),
                BtnWine = Save("UI_BtnWine.png", FengshenUiArt.Button("#7c2a30", "#431118", 0.85f), 20f),
                BtnRed = Save("UI_BtnRed.png", FengshenUiArt.Button("#df5a3c", "#a02a22", 0.95f), 20f),
                TileRed = Save("UI_TileRed.png", FengshenUiArt.Tile("#3d1017", "#7a2a31"), 16f, 16f),
                TileBlue = Save("UI_TileBlue.png", FengshenUiArt.Tile("#142a5e", "#2d55a4"), 16f, 16f),
                Banner = Save("UI_Banner.png", FengshenUiArt.Banner()),
                Divider = Save("UI_Divider.png", FengshenUiArt.Divider()),
                BadgeRing = Save("UI_BadgeRing.png", FengshenUiArt.BadgeRing()),
                CardSilk = Save("UI_CardSilk.png", FengshenUiArt.CardSilk()),
                CardOverlay = Save("UI_CardOverlay.png", FengshenUiArt.CardOverlay()),
                Bagua = Save("UI_BaguaRing.png", FengshenUiArt.BaguaRing()),
                GlowRed = Save("UI_GlowRed.png", FengshenUiArt.SoftDot("#ff7a45", 1f)),
                Dust = Save("DustPuff.png", FengshenUiArt.SoftDot("#f3dcae", 0.85f)),
                Circle = CreateOrLoadCirclePng("CircleBadge.png", 64),
                White = AssetDatabase.LoadAssetAtPath<Sprite>(GenDir + "/WhitePixel.png")
            };
        }

        /// <summary>从用户提供的斗气槽图上裁下的部件（Assets/Sprite/UI）。</summary>
        private static Sprite LoadUiArt(string name)
        {
            string path = "Assets/Sprite/UI/" + name + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            if (settings.spriteMeshType != SpriteMeshType.FullRect || importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                settings.textureType = TextureImporterType.Sprite;
                settings.spriteMode = (int)SpriteImportMode.Single;
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.alphaIsTransparency = true;
                settings.mipmapEnabled = true; // 显示时约缩小一半
                settings.filterMode = FilterMode.Bilinear;
                settings.wrapMode = TextureWrapMode.Clamp;
                importer.SetTextureSettings(settings);
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Font _titleFont;

        private static void BuildEntityCanvas(Camera cam, Font font, FengshenGameController ctrl)
        {
            var art = BuildUiSprites();
            _titleFont = font;
            ctrl.dustSprite = art.Dust;

            var canvasGo = new GameObject("UI_Canvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 5f;
            canvas.sortingOrder = 200;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            var root = canvasGo.GetComponent<RectTransform>();
            ctrl.canvasRect = root;

            ctrl.playerGauge = BuildGauge(root, art);
            BuildTopButtons(root, art, ctrl);
            BuildBanner(root, art, font, ctrl);
            ctrl.unitPopup = BuildUnitPopup(root, art, font);
            ctrl.playerSkills = BuildSkillPopup(root, art, font);

            var ghost = AddImage("DragGhost", root, null, new Color(1f, 1f, 1f, 0.85f));
            ghost.preserveAspect = true;
            ghost.rectTransform.sizeDelta = new Vector2(150f, 190f);
            ghost.gameObject.SetActive(false);
            ctrl.dragGhost = ghost;
            ctrl.battleFx = BuildBattleFx(root, art, ctrl.playerGauge);
            BuildPauseMenu(root, art, font, ctrl);
        }

        private static FengshenBattleFx BuildBattleFx(RectTransform root, UiSprites art, FengshenFuryGauge gauge)
        {
            var layer = CreateRect("BattleFx", root);
            Stretch(layer);
            var fx = layer.gameObject.AddComponent<FengshenBattleFx>();
            fx.gauge = gauge;
            fx.softDot = art.GlowWhite;
            fx.burst = art.Burst;
            fx.weakTag = art.WeakTag;
            fx.badgeRing = art.BadgeRing;
            fx.circle = art.Circle;
            fx.edgeGlow = art.EdgeGlow;
            fx.titleFont = _titleFont;
            fx.glowMaterial = EnsureMaterial("SpriteGlowMat", "Fengshen/SpriteGlow");
            return fx;
        }

        private static Material EnsureMaterial(string name, string shaderName)
        {
            string path = GenDir + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(Shader.Find(shaderName));
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        // ---------- 顶部：斗气槽与按钮 ----------

        /// <summary>放在左上角而非正中：上下布阵时顶部中间站着角色。</summary>
        private static FengshenFuryGauge BuildGauge(RectTransform root, UiSprites art)
        {
            const float k = 0.5f; // 原图像素到画布单位
            var rt = CreateRect("FuryGauge", root);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(1380f, 236f) * k;
            rt.anchoredPosition = new Vector2(8f, -6f);
            var gauge = rt.gameObject.AddComponent<FengshenFuryGauge>();

            // 以下坐标量自原图（左上角为原点）
            void PlaceArt(Graphic g, float x, float y, float w, float h) =>
                Place(g, (x + w * 0.5f - 690f) * k, (118f - y - h * 0.5f) * k, w * k, h * k);

            gauge.glow = AddImage("Glow", rt, art.GlowRed, new Color(1f, 1f, 1f, 0f));
            PlaceArt(gauge.glow, 23f, -43f, 320f, 320f);
            var taiji = AddImage("Taiji", rt, art.Taiji, Color.white); // 槽框的盘心已镂空，露出下面的阴阳图
            PlaceArt(taiji, 106f, 38f, 160f, 160f);
            gauge.taiji = taiji.rectTransform;
            Stretch(AddImage("Frame", rt, art.GaugeFrame, Color.white).rectTransform);
            gauge.fill = AddImage("Fill", rt, art.GaugeFill, Color.white);
            PlaceArt(gauge.fill, 302f, 106f, 964f, 46f);
            gauge.fill.type = Image.Type.Filled;
            gauge.fill.fillMethod = Image.FillMethod.Horizontal;
            gauge.fill.fillAmount = 0f;

            gauge.valueText = CreateUIText("Value", rt, "0 / 100", 19, GameConstants.Hex("#fff6e2"), _titleFont, TextAnchor.MiddleCenter);
            AddOutline(gauge.valueText.gameObject, new Color(0.16f, 0.02f, 0.03f, 0.9f), 1.5f);
            PlaceArt(gauge.valueText, 302f, 101f, 964f, 54f);

            var hit = AddImage("MedallionButton", rt, art.Circle, new Color(1f, 1f, 1f, 0f));
            PlaceArt(hit, 73f, 8f, 220f, 220f);
            hit.raycastTarget = true;
            gauge.medallionButton = hit.gameObject.AddComponent<Button>();
            gauge.medallionButton.transition = Selectable.Transition.None;
            return gauge;
        }

        private static void BuildTopButtons(RectTransform root, UiSprites art, FengshenGameController ctrl)
        {
            ctrl.menuButton = PlaqueButton("MenuButton", root, art.PlaqueRed, 0.72f, 30, "开始战斗", out ctrl.menuText);
            PinTopRight(ctrl.menuButton, -10f, -4f);
            ctrl.endTurnButton = PlaqueButton("EndTurnButton", root, art.PlaqueDark, 0.60f, 24, "结束回合", out ctrl.endTurnText);
            PinTopRight(ctrl.endTurnButton, -44f, -134f);
            ctrl.endTurnButton.gameObject.SetActive(false);
        }

        private static void PinTopRight(Button btn, float x, float y)
        {
            var rt = (RectTransform)btn.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.one;
            rt.anchoredPosition = new Vector2(x, y);
        }

        /// <summary>祥云火焰牌匾按钮，用斗气槽右端的纹样左右对称拼成。</summary>
        private static Button PlaqueButton(string name, Transform parent, Sprite plaque, float scale, int fontSize, string text, out Text label)
        {
            var img = AddImage(name, parent, plaque, Color.white);
            img.raycastTarget = true;
            img.rectTransform.sizeDelta = new Vector2(568f, 176f) * scale;
            var btn = img.gameObject.AddComponent<Button>();
            SetButtonColors(btn);
            label = CreateUIText("Label", img.transform, text, fontSize, GameConstants.Hex("#ffeec4"), _titleFont, TextAnchor.MiddleCenter);
            AddOutline(label.gameObject, new Color(0.20f, 0.02f, 0.03f, 0.9f), 1.5f);
            Place(label, 0f, -12f * scale, 320f * scale, 70f * scale); // 匾心略低于图片中心
            return btn;
        }

        private static void BuildPauseMenu(RectTransform root, UiSprites art, Font font, FengshenGameController ctrl)
        {
            var dim = AddImage("PauseMenu", root, art.White, new Color(0.06f, 0.02f, 0.03f, 0.66f));
            Stretch(dim.rectTransform);
            dim.raycastTarget = true; // 挡住下面的一切操作
            ctrl.pauseRoot = dim.rectTransform;
            ctrl.pauseBackdrop = dim.gameObject.AddComponent<Button>();
            ctrl.pauseBackdrop.transition = Selectable.Transition.None;

            var panel = BuildWindow("Panel", dim.rectTransform, art.PanelRed, 480f);
            panel.GetComponent<VerticalLayoutGroup>().spacing = 16f;
            Label("Title", panel, "暂停", 42, TextGold, _titleFont, 56f, 1f, TextAnchor.MiddleCenter);
            AddDivider(panel, art);
            var slot = CreateRect("ResetSlot", panel);
            slot.gameObject.AddComponent<LayoutElement>().preferredHeight = 124f;
            ctrl.resetButton = PlaqueButton("ResetButton", slot, art.PlaqueRed, 0.68f, 28, "重新开始", out _);
            Label("Hint", panel, "回到战斗开始前 · 点击空白处继续", 17, TextDim, font, 26f, 1f, TextAnchor.MiddleCenter);
            dim.gameObject.SetActive(false);
        }

        private static void BuildBanner(RectTransform root, UiSprites art, Font font, FengshenGameController ctrl)
        {
            ctrl.bannerBg = AddImage("Banner", root, art.Banner, Color.white);
            ctrl.bannerRoot = ctrl.bannerBg.rectTransform;
            Place(ctrl.bannerBg, 0f, 60f, 1360f, 212f);
            ctrl.bannerText = CreateUIText("Text", ctrl.bannerRoot, "", 66, GameConstants.Hex("#fbeecb"), _titleFont, TextAnchor.MiddleCenter);
            AddShadow(ctrl.bannerText, 0.8f);
            Stretch(ctrl.bannerText.rectTransform);
            ctrl.bannerRoot.gameObject.SetActive(false);
        }

        // ---------- 角色小窗 ----------

        private static FengshenUnitPopup BuildUnitPopup(RectTransform root, UiSprites art, Font font)
        {
            var panel = BuildWindow("UnitPopup", root, art.PanelRed, 384f);
            var popup = panel.gameObject.AddComponent<FengshenUnitPopup>();
            popup.panel = panel;
            popup.panelImage = panel.GetComponent<Image>();
            popup.playerPanel = art.PanelRed;
            popup.enemyPanel = art.PanelBlue;
            popup.playerTile = art.TileRed;
            popup.enemyTile = art.TileBlue;

            var header = Row("Header", panel, 40f, 10f);
            popup.nameText = Label("Name", header, "哪吒", 32, TextGold, _titleFont, 40f, 0f);
            popup.sideText = Label("Side", header, "我方", 18, TextDim, font, 40f, 1f);
            popup.closeButton = CloseButton(header, art, font);
            popup.closeImage = popup.closeButton.GetComponent<Image>();

            var detail = Column("Detail", panel, 9f);
            popup.detailGroup = detail.gameObject;
            AddDivider(detail, art);
            StatBar("HP", detail, "命", GameConstants.HpColor(Side.Player), art, font, out popup.hpFill, out popup.hpText);
            StatBar("SP", detail, "灵", GameConstants.SpColor(Side.Player), art, font, out popup.spFill, out popup.spText);

            var stats = Row("Stats", detail, 44f, 6f);
            Label("AtkLabel", stats, "攻击", 17, TextDim, font, 44f, 0f);
            popup.atkText = Label("Atk", stats, "28", 28, TextMain, _titleFont, 44f, 1f);
            Label("ElementLabel", stats, "属性", 17, TextDim, font, 44f, 0f);
            Badge("Element", stats, art, font, out popup.elementBadge, out popup.elementText);
            Label("WeakLabel", stats, "  弱点", 17, TextDim, font, 44f, 0f);
            Badge("Weakness", stats, art, font, out popup.weaknessBadge, out popup.weaknessText);

            popup.rangeText = CreateUIText("Range", detail, "", 16, TextMain, font, TextAnchor.UpperLeft);
            popup.rangeText.lineSpacing = 1.34f;
            popup.statusText = CreateUIText("Status", detail, "", 17, GameConstants.Hex("#ffd34d"), font, TextAnchor.UpperLeft);

            popup.hintText = CreateUIText("Hint", panel, "", 17, TextGold, font, TextAnchor.MiddleLeft);

            var actions = Grid("Actions", panel);
            popup.actionGroup = actions.gameObject;
            popup.btnMove = MythButton("Move", actions, art.BtnWine, "移动", font, out _);
            for (int i = 0; i < popup.skillButtons.Length; i++)
                popup.skillButtons[i] = MythButton("Skill_" + i, actions, art.BtnRed, "", font, out popup.skillButtonTexts[i]);
            popup.btnRebirth = MythButton("Rebirth", actions, art.BtnRed, "再燃", font, out popup.btnRebirthText);

            var confirm = Grid("Confirm", panel);
            popup.confirmGroup = confirm.gameObject;
            popup.btnConfirm = MythButton("Yes", confirm, art.BtnRed, "确认", font, out _);
            popup.btnCancel = MythButton("No", confirm, art.BtnWine, "取消", font, out _);

            panel.gameObject.SetActive(false);
            return popup;
        }

        // ---------- 阴阳盘技能窗 ----------

        private static FengshenSkillPopup BuildSkillPopup(RectTransform root, UiSprites art, Font font)
        {
            var panel = BuildWindow("SkillPopup", root, art.PanelRed, 434f);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0f, 1f);
            panel.anchoredPosition = new Vector2(20f, -134f);
            var popup = panel.gameObject.AddComponent<FengshenSkillPopup>();

            // 右上角的星盘水印
            var clip = CreateRect("Watermark", panel);
            clip.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            clip.gameObject.AddComponent<RectMask2D>();
            Stretch(clip, 4f, 4f, 4f, 4f);
            var mark = AddImage("Ring", clip, art.Bagua, new Color(1f, 1f, 1f, 0.045f)).rectTransform;
            mark.anchorMin = mark.anchorMax = new Vector2(1f, 1f);
            mark.sizeDelta = new Vector2(420f, 420f);
            mark.anchoredPosition = new Vector2(-46f, -20f);

            var header = Row("Header", panel, 40f, 10f);
            Label("Title", header, "必杀", 30, TextGold, _titleFont, 40f, 1f);
            popup.closeButton = CloseButton(header, art, font);
            popup.ultHint = CreateUIText("UltHint", panel, "", 16, TextDim, font);

            var cards = Row("Cards", panel, 286f, 12f);
            for (int i = 0; i < 3; i++) BuildUltCard(cards, art, font, popup, i);

            var strategist = Column("Strategist", panel, 9f);
            AddDivider(strategist, art);
            var titleRow = Row("TitleRow", strategist, 34f, 12f);
            Label("Title", titleRow, "军师 · 移阵", 24, TextGold, _titleFont, 34f, 0f);
            popup.strategistHint = Label("Hint", titleRow, "", 15, TextDim, font, 34f, 1f, TextAnchor.MiddleRight);
            var grid = Grid("Layouts", strategist, 4);
            grid.GetComponent<GridLayoutGroup>().cellSize = new Vector2(84f, 92f);
            var labels = new[] { "居左", "居右", "居上", "居下" };
            var mine = new[] { new Vector2(-1, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(0, -1) };
            for (int i = 0; i < 4; i++) popup.layoutButtons[i] = LayoutTile(grid, art, font, labels[i], mine[i]);

            panel.gameObject.SetActive(false);
            return popup;
        }

        /// <summary>竖排彩缎签条：上书招名，下方留白写效果。</summary>
        private static void BuildUltCard(Transform parent, UiSprites art, Font font, FengshenSkillPopup popup, int i)
        {
            var silk = AddImage($"Ult_{i}", parent, art.CardSilk, Color.white);
            silk.raycastTarget = true;
            var le = silk.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 114f;
            le.preferredHeight = 286f;
            popup.ultCards[i] = silk;
            popup.ultGroups[i] = silk.gameObject.AddComponent<CanvasGroup>();
            popup.ultButtons[i] = silk.gameObject.AddComponent<Button>();
            SetButtonColors(popup.ultButtons[i]);
            var colors = popup.ultButtons[i].colors;
            colors.disabledColor = Color.white; // 不可用时由 CanvasGroup 整体压暗
            popup.ultButtons[i].colors = colors;
            Stretch(AddImage("Overlay", silk.transform, art.CardOverlay, Color.white).rectTransform);

            popup.ultCasters[i] = CreateUIText("Caster", silk.transform, "", 15, new Color(1f, 1f, 1f, 0.92f), font, TextAnchor.MiddleCenter);
            Place(popup.ultCasters[i], 0f, 111f, 90f, 22f);
            popup.ultNames[i] = CreateUIText("Name", silk.transform, "", 27, Color.white, _titleFont, TextAnchor.MiddleCenter);
            popup.ultNames[i].lineSpacing = 1f;
            AddShadow(popup.ultNames[i], 0.55f);
            Place(popup.ultNames[i], 0f, 28f, 60f, 144f);
            popup.ultDescs[i] = CreateUIText("Desc", silk.transform, "", 13, GameConstants.Hex("#232c4d"), font, TextAnchor.UpperCenter);
            popup.ultDescs[i].lineSpacing = 1.26f;
            Place(popup.ultDescs[i], 0f, -79f, 108f, 72f);
        }

        /// <summary>移阵按钮：红为我方阵地，蓝为敌方。</summary>
        private static Button LayoutTile(Transform parent, UiSprites art, Font font, string text, Vector2 mine)
        {
            var btn = MythButton("Layout_" + text, parent, art.TileRed, text, font, out var label);
            label.fontSize = 19;
            SetAnchors(label.rectTransform, 0f, 0.06f, 1f, 0.34f);
            var center = new Vector2(0f, 12f);
            Place(AddImage("Mine", btn.transform, art.White, GameConstants.Hex("#ef5038")), center.x + mine.x * 13f, center.y + mine.y * 13f, 20f, 20f);
            Place(AddImage("Foe", btn.transform, art.White, GameConstants.Hex("#4a8af0")), center.x - mine.x * 13f, center.y - mine.y * 13f, 20f, 20f);
            return btn;
        }

        private static void AddShadow(Text text, float alpha)
        {
            var s = text.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0.03f, 0.04f, 0.10f, alpha);
            s.effectDistance = new Vector2(1.5f, -2f);
        }

        // ---------- 组件 ----------

        private static RectTransform BuildWindow(string name, RectTransform root, Sprite sprite, float width)
        {
            var img = AddImage(name, root, sprite, Color.white);
            img.type = Image.Type.Sliced;
            img.raycastTarget = true; // 挡住窗口下方的格子
            var rt = img.rectTransform;
            rt.sizeDelta = new Vector2(width, 100f);
            var layout = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(36, 36, 30, 36);
            layout.spacing = 10f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            var fitter = rt.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return rt;
        }

        private static RectTransform Row(string name, Transform parent, float height, float spacing)
        {
            var rt = CreateRect(name, parent);
            var g = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            g.spacing = spacing;
            g.childAlignment = TextAnchor.MiddleLeft;
            g.childForceExpandWidth = false;
            g.childControlWidth = g.childControlHeight = true;
            g.childForceExpandHeight = false;
            rt.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
            return rt;
        }

        private static RectTransform Column(string name, Transform parent, float spacing)
        {
            var rt = CreateRect(name, parent);
            var g = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            g.spacing = spacing;
            g.childControlWidth = g.childControlHeight = true;
            g.childForceExpandHeight = false;
            return rt;
        }

        private static RectTransform Grid(string name, Transform parent, int columns = 2)
        {
            var rt = CreateRect(name, parent);
            var g = rt.gameObject.AddComponent<GridLayoutGroup>();
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = columns;
            g.spacing = new Vector2(8f, 8f);
            g.cellSize = new Vector2(columns == 2 ? 152f : 84f, 46f);
            return rt;
        }

        private static Text Label(string name, Transform parent, string text, int size, Color color, Font font,
            float height, float flexible, TextAnchor align = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
        {
            var t = CreateUIText(name, parent, text, size, color, font, align, style);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            var le = t.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.flexibleWidth = flexible;
            return t;
        }

        private static void StatBar(string name, Transform parent, string label, Color color, UiSprites art, Font font,
            out Image fill, out Text value)
        {
            var row = Row(name, parent, 28f, 12f);
            Label("Label", row, label, 19, TextGold, _titleFont, 28f, 0f);
            var track = AddImage("Track", row, art.White, new Color(0.02f, 0.03f, 0.08f, 0.85f));
            var le = track.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 9f;
            le.flexibleWidth = 1f;
            fill = AddImage("Fill", track.transform, art.White, color);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            Stretch(fill.rectTransform, 1f, 1f, 1f, 1f);
            value = Label("Value", row, "", 16, TextMain, font, 28f, 0f, TextAnchor.MiddleRight);
            value.GetComponent<LayoutElement>().preferredWidth = 138f;
        }

        private static void Badge(string name, Transform parent, UiSprites art, Font font, out Image badge, out Text label)
        {
            badge = AddImage(name, parent, art.Circle, Color.white);
            var le = badge.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = le.preferredHeight = 40f;
            Stretch(AddImage("Ring", badge.transform, art.BadgeRing, Color.white).rectTransform);
            label = CreateUIText("Label", badge.transform, "炎", 19, Color.white, font, TextAnchor.MiddleCenter);
            Stretch(label.rectTransform);
        }

        private static void AddDivider(Transform parent, UiSprites art)
        {
            var img = AddImage("Divider", parent, art.Divider, Color.white);
            img.gameObject.AddComponent<LayoutElement>().preferredHeight = 14f;
        }

        private static Button CloseButton(Transform parent, UiSprites art, Font font)
        {
            var btn = MythButton("Close", parent, art.TileRed, "×", font, out var label);
            label.fontSize = 29;
            Stretch(label.rectTransform);
            var le = btn.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = le.preferredHeight = 38f;
            return btn;
        }

        private static Button MythButton(string name, Transform parent, Sprite sprite, string text, Font font, out Text label)
        {
            var img = AddImage(name, parent, sprite, Color.white);
            img.type = Image.Type.Sliced;
            img.raycastTarget = true;
            var btn = img.gameObject.AddComponent<Button>();
            SetButtonColors(btn);
            label = CreateUIText("Label", img.transform, text, 18, TextMain, font, TextAnchor.MiddleCenter);
            Stretch(label.rectTransform, 6f, 6f, 2f, 4f);
            return btn;
        }

        private static void SetButtonColors(Button btn)
        {
            var c = btn.colors;
            c.normalColor = new Color(0.93f, 0.93f, 0.93f, 1f);
            c.highlightedColor = Color.white;
            c.selectedColor = c.normalColor;
            c.pressedColor = new Color(0.72f, 0.68f, 0.64f, 1f);
            c.disabledColor = new Color(0.56f, 0.52f, 0.52f, 0.92f);
            btn.colors = c;
        }

        private static Image AddImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var img = CreateRect(name, parent).gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static void Place(Graphic g, float x, float y, float w, float h)
        {
            var rt = g.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x, y);
        }
    }
}
