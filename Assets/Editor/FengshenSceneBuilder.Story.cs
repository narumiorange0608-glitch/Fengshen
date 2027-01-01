using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Fengshen.Editor
{
    /// <summary>事件场景：布景、小人和剧情界面。海滩直接沿用战斗场景里调好的那一套。</summary>
    public static partial class FengshenSceneBuilder
    {
        private const string BattleScene = "Assets/Scenes/痛打夜叉_战斗.unity";
        private const string BeachId = "bgp";
        private const string PalaceName = "龙宫";

        [MenuItem("Tools/Fengshen/重建事件场景")]
        public static void BuildStoryScenes()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EnsureFolders();
            var scripts = FengshenStoryImporter.Import();
            foreach (var script in scripts) BuildStoryScene(script);
            UpdateBuildSettings(scripts);
            EditorSceneManager.OpenScene(ScenePath(scripts[0].title));
        }

        private static string ScenePath(string title) => $"Assets/Scenes/{title}.unity";

        private static void BuildStoryScene(FengshenStoryScript script)
        {
            string path = ScenePath(script.title);
            // 场景已存在时覆盖内容而不是删掉重建，保住它的 GUID
            if (File.Exists(path)) File.Copy(BattleScene, path, true);
            else AssetDatabase.CopyAsset(BattleScene, path);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var scene = EditorSceneManager.OpenScene(path);

            foreach (string name in new[] { "GameManager", "Units", "UI_Canvas" }) DestroyIfExists(name);
            var ground = Object.FindAnyObjectByType<FengshenBoardView>();
            ground.gameObject.name = "PerspectiveGround"; // 只留透视数据，不要格子
            ground.cells.Clear();
            for (int i = ground.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(ground.transform.GetChild(i).gameObject);
            var cam = Camera.main;
            Object.DestroyImmediate(cam.GetComponent<FengshenCameraFramer>());
            Object.DestroyImmediate(cam.GetComponent<Physics2DRaycaster>());

            var playerGo = new GameObject("StoryPlayer");
            var player = playerGo.AddComponent<FengshenStoryPlayer>();
            player.script = script;
            player.ground = ground;
            player.cam = cam;
            player.music = playerGo.AddComponent<AudioSource>();
            player.music.loop = true;
            player.music.playOnAwake = false;
            player.sounds = playerGo.AddComponent<AudioSource>();
            player.sounds.playOnAwake = false;

            // 布景
            var beach = GameObject.Find("Environment");
            var beachBg = GameObject.Find("Background_BGP").GetComponent<SpriteRenderer>();
            var used = new List<string> { script.background };
            used.AddRange(script.events.Where(e => e.op == StoryOp.Background).Select(e => e.background));
            foreach (string id in used.Distinct())
            {
                if (id == BeachId || id == "bgp_full") player.backdrops.Add(SetUpBeach(beach, beachBg, id));
                else player.backdrops.Add(BuildBackdrop(id, beachBg.bounds));
            }
            if (!player.backdrops.Exists(b => b.gameObject == beach)) Object.DestroyImmediate(beach);
            foreach (var b in player.backdrops) b.gameObject.SetActive(b.id == script.background);

            // 小人
            var actorsRoot = new GameObject("Actors").transform;
            var shadow = AssetDatabase.LoadAssetAtPath<Sprite>(GenDir + "/GroundShadow.png");
            foreach (var c in script.characters)
            {
                if (c.poses.Count == 0) continue;
                var go = new GameObject(c.name);
                go.transform.SetParent(actorsRoot, false);
                var actor = go.AddComponent<FengshenStoryActor>();
                actor.characterId = c.id;
                actor.groundShadow = CreateChildSprite("GroundShadow", go.transform, shadow, Color.white, 100, SpriteDrawMode.Simple);
                actor.footShadowL = CreateChildSprite("FootShadow_L", go.transform, shadow, Color.white, 101, SpriteDrawMode.Simple);
                actor.footShadowR = CreateChildSprite("FootShadow_R", go.transform, shadow, Color.white, 101, SpriteDrawMode.Simple);
                actor.body = CreateChildSprite("Body", go.transform, c.poses[0].frames[0], Color.white, 102, SpriteDrawMode.Simple);
                go.SetActive(false);
                player.actors.Add(actor);
            }

            BuildStoryCanvas(player);
            var view = player.backdrops[0].background.bounds;
            cam.orthographicSize = Mathf.Min(view.extents.y, view.extents.x * 9f / 16f);
            cam.transform.position = new Vector3(view.center.x, view.center.y, cam.transform.position.z);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void UpdateBuildSettings(List<FengshenStoryScript> scripts)
        {
            // 标题画面留在最前，然后按剧情顺序：战前 → 战斗 → 战后，其余原有场景排在后面
            var order = new List<string>();
            foreach (var s in scripts)
            {
                foreach (string title in new[] { s.title, s.nextScene })
                    if (!string.IsNullOrEmpty(title) && !order.Contains(ScenePath(title)) && File.Exists(ScenePath(title))) order.Add(ScenePath(title));
            }
            var list = EditorBuildSettings.scenes.Where(s => IsTitleScene(s.path)).ToList();
            list.AddRange(order.Select(p => new EditorBuildSettingsScene(p, true)));
            list.AddRange(EditorBuildSettings.scenes.Where(s => !order.Contains(s.path) && !IsTitleScene(s.path)));
            EditorBuildSettings.scenes = list.ToArray();
        }

        // ---------- 布景 ----------

        private static FengshenStoryBackdrop SetUpBeach(GameObject root, SpriteRenderer bg, string id)
        {
            var backdrop = root.GetComponent<FengshenStoryBackdrop>();
            if (backdrop == null) backdrop = root.AddComponent<FengshenStoryBackdrop>();
            backdrop.id = id;
            backdrop.background = bg;
            // 石头按各自的落地线排进小人的前后顺序；海浪、流沙、草丛仍是战斗场景里的动画
            foreach (var piece in ReadLayout(SceneAnimFolder + "Rocks"))
                PlaceOnBackground(bg, piece, LoadSceneSprite($"{SceneAnimFolder}Rocks/{piece.Name}.png"), BackgroundCropOrigin,
                    FengshenStoryBackdrop.OrderOf(piece.Base / bg.sprite.rect.height) + 3).color = ShadeTint();
            return backdrop;
        }

        private static FengshenStoryBackdrop BuildBackdrop(string id, Bounds frame)
        {
            string name = FengshenStoryImporter.BackgroundName(id);
            bool palace = name.Contains(PalaceName);
            var root = new GameObject("Environment_" + name);
            var backdrop = root.AddComponent<FengshenStoryBackdrop>();
            backdrop.id = id;
            var bg = CreateChildSprite("Background", root.transform,
                palace ? LoadSceneSprite("Assets/Sprite/DragonPalace.png") : FengshenStoryImporter.BackgroundSprite(id), Color.white, -100, SpriteDrawMode.Simple);
            float scale = Mathf.Max(frame.size.y / bg.sprite.bounds.size.y, frame.size.x / bg.sprite.bounds.size.x);
            bg.transform.localScale = new Vector3(scale, scale, 1f);
            bg.transform.position = new Vector3(frame.center.x, frame.center.y, 0f);
            backdrop.background = bg;
            if (palace) DressPalace(backdrop, bg);
            return backdrop;
        }

        /// <summary>龙宫：瀑布、池水、窗外海水、火盆是循环动画；柱子、栏杆、贝台等按落地线与小人互相遮挡。</summary>
        private static void DressPalace(FengshenStoryBackdrop backdrop, SpriteRenderer bg)
        {
            const string folder = SceneAnimFolder + "Palace";
            backdrop.actorTint = new Color(0.90f, 0.97f, 1f, 1f);
            backdrop.shadowTint = new Color(0.25f, 0.6f, 1f, 1f);
            float height = bg.sprite.rect.height;
            foreach (var piece in ReadLayout(folder))
            {
                bool standing = piece.Base > 1f; // 0、1 是贴在地上的水面和瀑布
                int order = standing ? FengshenStoryBackdrop.OrderOf(piece.Base / height) + 3 : 10 + (int)piece.Base;
                if (!piece.Loop)
                {
                    PlaceOnBackground(bg, piece, LoadSceneSprite($"{folder}/{piece.Name}.png"), Vector2.zero, order);
                    continue;
                }
                var frames = Enumerable.Range(0, 8).Select(i => LoadSceneSprite($"{folder}/{piece.Name}_{i}.png")).ToArray();
                var sr = PlaceOnBackground(bg, piece, frames[0], Vector2.zero, order);
                var loop = sr.gameObject.AddComponent<FengshenLoopSprite>();
                loop.frames = frames;
                loop.framesPerSecond = piece.Fps;
            }

            var fire = new Color(1f, 0.56f, 0.20f);
            var pearl = new Color(1f, 0.93f, 0.78f);
            int fireOrder = FengshenStoryBackdrop.OrderOf(1043f / height) + 3;
            int clamOrder = FengshenStoryBackdrop.OrderOf(1700f / height) + 3;
            Glow(bg, "GlowFireL", new Vector2(1257f, 800f), 560f, fire, fireOrder, 0.20f, 0.42f, 1.1f, 0.7f, 0f);
            Glow(bg, "GlowFireR", new Vector2(2151f, 806f), 560f, fire, fireOrder, 0.20f, 0.42f, 1.1f, 0.7f, 0.37f);
            Glow(bg, "GlowClamL", new Vector2(1197f, 1518f), 330f, pearl, clamOrder, 0.15f, 0.55f, 3.2f, 0f, 0f);
            Glow(bg, "GlowClamR", new Vector2(2211f, 1518f), 330f, pearl, clamOrder, 0.15f, 0.55f, 3.2f, 0f, 0.5f);
            Glow(bg, "GlowPearl", new Vector2(1706f, 288f), 460f, new Color(0.86f, 1f, 0.95f), 11, 0.08f, 0.42f, 4.2f, 0f, 0.2f);

            var bubbles = new GameObject("Bubbles").AddComponent<FengshenBubbles>();
            bubbles.transform.SetParent(backdrop.transform, false);
            bubbles.transform.position = bg.bounds.center;
            bubbles.area = bg.bounds.size;
            bubbles.sprite = SaveAndImportSprite("FX_Bubble.png", BubbleTexture(), Vector4.zero, FilterMode.Point);
        }

        private static void Glow(SpriteRenderer bg, string name, Vector2 center, float size, Color color, int order,
            float min, float max, float period, float flicker, float phase)
        {
            var piece = new ScenePiece { Name = name, Area = new Rect(center - Vector2.one * size * 0.5f, Vector2.one * size) };
            color.a = min;
            var sr = PlaceOnBackground(bg, piece, AssetDatabase.LoadAssetAtPath<Sprite>(GenDir + "/FX_SoftDot.png"), Vector2.zero, order);
            sr.color = color;
            var pulse = sr.gameObject.AddComponent<FengshenGlowPulse>();
            pulse.minAlpha = min;
            pulse.maxAlpha = max;
            pulse.period = period;
            pulse.flicker = flicker;
            pulse.phase = phase;
        }

        private static Texture2D BubbleTexture()
        {
            const int n = 14;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), Vector2.one * (n - 1) * 0.5f);
                    Color c = d > 6.6f ? Color.clear : d > 5.3f ? new Color(0.78f, 0.97f, 1f, 0.95f) : new Color(0.55f, 0.88f, 1f, 0.22f);
                    if (x >= 3 && x <= 5 && y >= 8 && y <= 10 && x - y >= -6) c = Color.white; // 左上高光
                    tex.SetPixel(x, y, c);
                }
            tex.Apply();
            return tex;
        }

        private struct ScenePiece
        {
            public string Name;
            public bool Loop;
            public Rect Area;  // 背景图里的像素范围，左上角为原点
            public float Base; // 落地线的像素高度
            public float Fps;
        }

        private static IEnumerable<ScenePiece> ReadLayout(string folder)
        {
            foreach (string line in File.ReadAllLines(folder + "/layout.txt"))
            {
                var f = line.Split(' ');
                if (f.Length < 7) continue;
                yield return new ScenePiece
                {
                    Loop = f[0] == "loop", Name = f[1],
                    Area = new Rect(float.Parse(f[2]), float.Parse(f[3]), float.Parse(f[4]), float.Parse(f[5])),
                    Base = float.Parse(f[6]), Fps = f.Length > 7 ? float.Parse(f[7]) : 0f
                };
            }
        }

        private static SpriteRenderer PlaceOnBackground(SpriteRenderer bg, ScenePiece piece, Sprite sprite, Vector2 origin, int order)
        {
            float ppu = bg.sprite.pixelsPerUnit;
            Vector2 size = bg.sprite.rect.size, center = piece.Area.center - origin;
            var sr = CreateChildSprite(piece.Name, bg.transform, sprite, Color.white, order, SpriteDrawMode.Simple);
            sr.sharedMaterial = bg.sharedMaterial;
            sr.transform.localPosition = new Vector3(center.x - size.x * 0.5f, size.y * 0.5f - center.y, 0f) / ppu;
            Vector2 native = sprite.rect.size / sprite.pixelsPerUnit;
            sr.transform.localScale = new Vector3(piece.Area.width / ppu / native.x, piece.Area.height / ppu / native.y, 1f);
            return sr;
        }

        private static Sprite LoadSceneSprite(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single || importer.maxTextureSize != 4096)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100f;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Bilinear;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.maxTextureSize = 4096;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // ---------- 剧情界面 ----------

        private static void BuildStoryCanvas(FengshenStoryPlayer player)
        {
            var font = EnsureProjectChineseFont();
            _titleFont = font;
            var canvasGo = new GameObject("UI_Canvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; // 换场时只拍布景，不拍界面
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            Transform root = canvasGo.transform;

            var click = AddImage("ClickArea", root, null, Color.clear);
            Stretch(click.rectTransform);
            click.raycastTarget = true;
            player.advanceButton = click.gameObject.AddComponent<Button>();
            player.advanceButton.transition = Selectable.Transition.None;
            NoNavigation(player.advanceButton);

            var fade = CreateRect("WorldFade", root);
            Stretch(fade);
            player.worldFade = fade.gameObject.AddComponent<RawImage>();
            player.worldFade.raycastTarget = false;

            player.portraitRoot = Stage("Portraits", root);

            player.illustrationRoot = CreateRect("Illustration", root);
            Stretch(player.illustrationRoot);
            player.illustrationBacking = AddImage("Backing", player.illustrationRoot, null, new Color(0.04f, 0.055f, 0.06f, 0f));
            Stretch(player.illustrationBacking.rectTransform);
            player.illustrationBack = Illustration("Previous", player.illustrationRoot);
            player.illustrationFront = Illustration("Current", player.illustrationRoot);

            player.black = Cover("Black", root, Color.black);
            player.curtain = Cover("Curtain", root, Color.black);

            // 画面中央的旁白
            var center = Cover("CenterNarration", root, new Color(0.04f, 0.055f, 0.06f, 0.62f));
            player.centerGroup = center.gameObject.AddComponent<CanvasGroup>();
            player.centerText = CreateUIText("Text", center.transform, "", 44, GameConstants.Hex("#f6efdc"), _titleFont, TextAnchor.MiddleCenter);
            player.centerText.lineSpacing = 1.74f;
            AddShadow(player.centerText, 0.8f);
            Stretch(player.centerText.rectTransform, 160f, 160f, 80f, 80f);
            var centerMark = AddImage("NextMark", center.transform, StoryUi("NextMark"), Color.white).rectTransform;
            centerMark.anchorMin = centerMark.anchorMax = new Vector2(0.5f, 0f);
            centerMark.sizeDelta = new Vector2(72f, 54f);
            centerMark.anchoredPosition = new Vector2(0f, 96f);
            player.centerMark = centerMark;

            player.dialogue = BuildDialogueBox(root, font);

            // 分支选项
            player.choiceRoot = CreateRect("Choices", root);
            player.choiceRoot.anchorMin = player.choiceRoot.anchorMax = new Vector2(0.5f, 0.58f);
            player.choiceRoot.sizeDelta = new Vector2(860f, 460f);
            var list = player.choiceRoot.gameObject.AddComponent<VerticalLayoutGroup>();
            list.spacing = 16f;
            list.childAlignment = TextAnchor.MiddleCenter;
            list.childControlHeight = list.childControlWidth = true;
            list.childForceExpandHeight = false;
            var option = AddImage("Option", player.choiceRoot, StoryUi("Bar", 70f), Color.white);
            option.type = Image.Type.Sliced;
            option.raycastTarget = true;
            option.gameObject.AddComponent<LayoutElement>().preferredHeight = 90f;
            player.choiceTemplate = option.gameObject.AddComponent<Button>();
            player.choiceTemplate.transition = Selectable.Transition.SpriteSwap;
            var lit = StoryUi("Bar_On", 70f);
            player.choiceTemplate.spriteState = new SpriteState { highlightedSprite = lit, pressedSprite = lit };
            Stretch(CreateUIText("Label", option.transform, "选项", 34, PaleGold, _titleFont, TextAnchor.MiddleCenter).rectTransform, 80f, 80f, 6f, 10f);

            player.flash = Cover("Flash", root, Color.white);

            // 跳过
            var skip = AddImage("SkipButton", root, StoryUi("Bar", 70f), Color.white);
            skip.type = Image.Type.Sliced;
            skip.pixelsPerUnitMultiplier = 1.45f;
            skip.raycastTarget = true;
            skip.rectTransform.sizeDelta = new Vector2(176f, 62f);
            player.skipButton = skip.gameObject.AddComponent<Button>();
            SetButtonColors(player.skipButton);
            NoNavigation(player.skipButton);
            PinTopRight(player.skipButton, -28f, -22f);
            Stretch(CreateUIText("Label", skip.transform, "跳过", 26, PaleGold, _titleFont, TextAnchor.MiddleCenter).rectTransform, 0f, 0f, 0f, 4f);

            // 到此结束
            var end = CreateRect("End", root);
            Stretch(end);
            player.endGroup = end.gameObject.AddComponent<CanvasGroup>();
            player.endGroup.blocksRaycasts = false;
            Stretch(CreateUIText("Hint", end, "点击回到开头", 26, TextDim, font, TextAnchor.MiddleCenter).rectTransform);
        }

        // ---------- 对话框 ----------

        private const string StoryUiDir = "Assets/Sprite/UI/Story";
        private static readonly Color InkText = GameConstants.Hex("#2f2620");
        private static readonly Color PaleGold = GameConstants.Hex("#f6e6c0");

                private static Sprite StoryUi(string file, float sideBorder = 0f)
        {
            string path = $"{StoryUiDir}/{file}.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var border = new Vector4(sideBorder, 0f, sideBorder, 0f);
            if (importer.textureType != TextureImporterType.Sprite || importer.spritePixelsPerUnit != 100f || importer.spriteBorder != border || importer.maxTextureSize != 4096)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100f;
                importer.spriteBorder = border;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.maxTextureSize = 4096;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>1920x1080、贴着画面底边居中的排版区。</summary>
        private static RectTransform Stage(string name, Transform root)
        {
            var rt = CreateRect(name, root);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(1920f, 1080f);
            rt.anchoredPosition = Vector2.zero;
            return rt;
        }

        /// <summary>
        /// 边框由 Tools/UiArt/fr.cs 从 Story 提供的三张素材生成。这里的坐标换算自素材像素：
        /// 火焰框缩放 0.66，莲花框和山林框缩放 0.92。
        /// </summary>
        private static FengshenDialogueBox BuildDialogueBox(Transform root, Font font)
        {
            var stage = Stage("Dialogue", root);
            var box = stage.gameObject.AddComponent<FengshenDialogueBox>();
            FengshenDialogueBox.Frame Flame(string side) => new FengshenDialogueBox.Frame
            {
                back = StoryUi($"Frame_{side}"), front = StoryUi($"Frame_{side}_Front"),
                size = new Vector2(1899f, 440f), bottom = -20f,
                text = new Vector4(235f, 284f, 1628f, 78f), textBesidePortrait = 735f,
                plate = new Vector2(832f, 336f), plateWidth = 200f, mark = new Vector2(1560f, 92f)
            };
            FengshenDialogueBox.Frame Lotus(string file, float taller) => new FengshenDialogueBox.Frame
            {
                back = StoryUi(file), size = new Vector2(1840f, 498f + taller), bottom = -33f,
                text = new Vector4(480f, 300f + taller, 1640f, 98f), textBesidePortrait = 480f,
                plate = new Vector2(500f, 356f + taller), plateWidth = 300f, mark = new Vector2(1705f, 143f)
            };
            box.frames = new[]
            {
                Flame("Ally"), Flame("Enemy"), Flame("Neutral"), Lotus("Frame_Narration", 0f),
                new FengshenDialogueBox.Frame
                {
                    back = StoryUi("Frame_System"), size = new Vector2(1840f, 490f), bottom = -28f,
                    text = new Vector4(290f, 268f, 1270f, 68f), textBesidePortrait = 290f, mark = new Vector2(1719f, 84f)
                }
            };
            box.narrationTall = Lotus("Frame_Narration_Tall", 119.6f);

            RectTransform Layer(string name)
            {
                var rt = CreateRect(name, stage);
                Stretch(rt);
                return rt;
            }
            T At<T>(T graphic, Vector2 pivot) where T : Graphic
            {
                var rt = graphic.rectTransform;
                rt.anchorMin = rt.anchorMax = Vector2.zero;
                rt.pivot = pivot;
                return graphic;
            }
            var bottom = new Vector2(0.5f, 0f);
            var middle = new Vector2(0.5f, 0.5f);

            var back = Layer("Back");
            box.back = back.gameObject.AddComponent<CanvasGroup>();
            box.panel = At(AddImage("Frame", back, box.frames[0].back, Color.white), bottom);

            box.speakerLayer = Layer("Speaker");

            var front = Layer("Front");
            box.front = front.gameObject.AddComponent<CanvasGroup>();
            box.rim = At(AddImage("Ornament", front, box.frames[0].front, Color.white), bottom);
            box.nameText = At(CreateUIText("Name", front, "", 36, PaleGold, _titleFont, TextAnchor.MiddleCenter), middle);
            box.nameText.rectTransform.sizeDelta = new Vector2(340f, 60f);
            box.nameText.horizontalOverflow = HorizontalWrapMode.Overflow;
            box.lineText = At(CreateUIText("Line", front, "", 36, InkText, _titleFont, TextAnchor.UpperLeft), new Vector2(0f, 1f));
            box.lineText.lineSpacing = 1.3f;
            var mark = At(AddImage("NextMark", front, StoryUi("NextMark"), Color.white), middle);
            mark.rectTransform.sizeDelta = new Vector2(72f, 54f);
            box.nextMark = mark.rectTransform;
            return box;
        }

        /// <summary>空格键用来推进剧情，不能同时触发被选中的按钮。</summary>
        private static void NoNavigation(Button button) => button.navigation = new Navigation { mode = Navigation.Mode.None };

        private static Image Cover(string name, Transform root, Color color)
        {
            var img = AddImage(name, root, null, color);
            Stretch(img.rectTransform);
            return img;
        }

        private static Image Illustration(string name, Transform root)
        {
            var img = Cover(name, root, Color.white);
            var fitter = img.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            return img;
        }
    }
}
