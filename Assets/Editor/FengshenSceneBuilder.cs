using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Fengshen.Editor
{
    public static partial class FengshenSceneBuilder
    {
        private const string GenDir = "Assets/GeneratedSprites";
        private const string PrefabDir = "Assets/Prefabs";

        [MenuItem("Tools/Fengshen/重建场景物件")]
        public static void BuildCompleteScene()
        {
            EnsureFolders();

            // 1. 持久化辅助贴图与线条材质
            var whiteSp = CreateOrLoadSolidPng("WhitePixel.png", 4, 4, Color.white, Vector4.zero, FilterMode.Point);
            var shadowSp = CreateOrLoadSoftShadowPng("GroundShadow.png", 128, 64);
            var lineMat = EnsureLineMaterial();
            SaveBoardStyleTextures();

            // 2. 加载原版素材库主体 Sprite（规避杂点切图）
            var bgSprite = LoadLargestSprite("Assets/Sprite/BGP.png");

            // 2.5 持久化中文字体资产（保证 Prefab/场景重启/打包永不丢字体）
            var font = EnsureProjectChineseFont();

            // 3. 生成可复用的透视棋格 BoardCell 和带脚下阴影的 BoardUnit Prefab
            var cellPrefab = BuildCellPrefab(lineMat, shadowSp);
            var unitPrefab = BuildUnitPrefab(whiteSp, shadowSp);

            // 4. 清理旧场景对象（保留 Main Camera 和 Global Light 2D）
            DestroyIfExists("FengshenCanvas");
            DestroyIfExists("EventSystem");
            DestroyIfExists("GameManager");
            DestroyIfExists("Environment");
            DestroyIfExists("Board");
            DestroyIfExists("Units");
            DestroyIfExists("UI_Canvas");
            DestroyIfExists("Cube");

            // 5. 主相机（正交 16:9，挂载 Physics2DRaycaster 支持点击透视多边形棋格）
            var cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.10f, 0.08f, 0.07f, 1f);
            if (cam.GetComponent<Physics2DRaycaster>() == null) cam.gameObject.AddComponent<Physics2DRaycaster>();

            // 6. EventSystem（适配项目 activeInputHandler = 1 新输入系统）
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            var inputModType = System.Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (inputModType != null) esGo.AddComponent(inputModType);
            else esGo.AddComponent<StandaloneInputModule>();

            // 7. Environment -> Background_BGP（清爽通透，不再压暗美丽沙滩！）
            var envGo = new GameObject("Environment");
            var bgGo = new GameObject("Background_BGP");
            bgGo.transform.SetParent(envGo.transform, false);
            var bgSr = bgGo.AddComponent<SpriteRenderer>();
            bgSr.sprite = bgSprite;
            bgSr.sortingOrder = -100;
            bgGo.transform.position = new Vector3(0.022f, 1.1907f, 0f);
            bgGo.transform.localScale = new Vector3(1.0178f, 1.035f, 1f);
            // 轻柔的氛围遮罩（默认极低透明度，保留沙滩明媚阳光感）
            var shadeGo = new GameObject("BackgroundShade");
            shadeGo.transform.SetParent(envGo.transform, false);
            var shadeSr = shadeGo.AddComponent<SpriteRenderer>();
            shadeSr.sprite = whiteSp;
            shadeSr.color = new Color(0.08f, 0.05f, 0.03f, 0.08f);
            shadeSr.sortingOrder = -99;
            shadeGo.transform.localScale = new Vector3(60f, 40f, 1f);

            // 8. Board -> 18 个纯直线透视棋格
            var boardGo = new GameObject("Board");
            var boardView = boardGo.AddComponent<FengshenBoardView>();
            boardView.cells = new List<FengshenWorldCell>(18);

            for (int i = 0; i < 18; i++)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(cellPrefab, boardGo.transform);
                inst.name = $"Cell_{i}";
                boardView.cells.Add(inst.GetComponent<FengshenWorldCell>());
            }

            // 9. Units -> 10 个独立角色物件（带脚下阴影 + 近大远小透视 + 纵深排序）
            var unitsRoot = new GameObject("Units");
            var unitSpecs = new[]
            {
                // 名称,        类型,              阵营,         x, y
                ("Nezha",      UnitKind.Nezha,    Side.Player, 2, 1),
                ("JinXia",     UnitKind.JinXia,   Side.Player, 1, 0),
                ("JiaDing_1",  UnitKind.JiaDing,  Side.Player, 2, 0),
                ("JiaDing_2",  UnitKind.JiaDing,  Side.Player, 2, 2),
                ("JiaDing_3",  UnitKind.JiaDing,  Side.Player, 1, 1),
                ("XiaBing_1",  UnitKind.XiaBing,  Side.Enemy,  3, 0),
                ("XiaBing_2",  UnitKind.XiaBing,  Side.Enemy,  3, 2),
                ("XieJiang_1", UnitKind.XieJiang, Side.Enemy,  3, 1),
                ("XieJiang_2", UnitKind.XieJiang, Side.Enemy,  4, 2),
                ("YeCha",      UnitKind.YeCha,    Side.Enemy,  4, 0),
            };

            var worldUnits = new List<FengshenWorldUnit>();
            foreach (var spec in unitSpecs)
            {
                var uGo = (GameObject)PrefabUtility.InstantiatePrefab(unitPrefab, unitsRoot.transform);
                uGo.name = spec.Item1;
                var wu = uGo.GetComponent<FengshenWorldUnit>();
                var tpl = UnitDatabase.Get(spec.Item2);

                wu.kind = spec.Item2;
                wu.side = spec.Item3;
                wu.startX = spec.Item4;
                wu.startY = spec.Item5;
                AssignUnitArt(wu);
                wu.shadowOffset = new Vector2(0.05f, -0.015f);

                wu.displayName = tpl.Name;
                wu.maxHp = tpl.MaxHp;
                wu.baseAtk = tpl.Atk;
                wu.maxSp = tpl.MaxSp;
                wu.spRegen = tpl.SpRegen;
                wu.attackElement = tpl.Element;
                wu.weakness = tpl.Weakness;
                wu.idleFuryGain = tpl.IdleFuryGain;
                wu.killFuryGain = tpl.KillFuryGain;
                wu.rebirthCost = tpl.RebirthCost;
                wu.ultName = tpl.Ult != null ? tpl.Ult.Name : "";
                wu.ultDamage = tpl.Ult != null ? tpl.Ult.Damage : 0;
                wu.ultElement = tpl.Ult != null ? tpl.Ult.Element : ElementType.None;
                wu.rangeDescription = tpl.RangeDesc;

                EditorUtility.SetDirty(wu);
                worldUnits.Add(wu);
            }

            // 10. GameManager + 轻巧通透的全实体化 UI_Canvas
            var gmGo = new GameObject("GameManager");
            var ctrl = gmGo.AddComponent<FengshenGameController>();
            ctrl.boardView = boardView;
            ctrl.worldUnits = worldUnits;
            ctrl.initialLayout = BoardLayout.Left;
            ctrl.shadowSprite = shadowSp;

            BuildEntityCanvas(cam, font, ctrl);
            RefreshScenePreview();

            EditorUtility.SetDirty(ctrl);
            EditorUtility.SetDirty(boardView);

            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            Debug.Log("[FengshenSceneBuilder] 已重建 2D-3D 伪立体透视场景（直线透视棋盘 + 脚下阴影 + 近大远小 + 全实体可编辑物件）！");
        }

        // BGP.png 是从 BGP_Full.png 里裁出的左右布阵画面，这是裁切框左上角在完整画面里的像素位置
        private static readonly Vector2 BackgroundCropOrigin = new Vector2(477f, 0f);

        /// <summary>
        /// 背景的完整画面（BGP_Full.png），垫在左右布阵画面后面，供上下布阵移动、拉远镜头时露出。
        /// 是背景的子物件，会跟着背景一起移动、缩放。
        /// </summary>
        private static void EnsureBackgroundExtension(SpriteRenderer bg)
        {
            foreach (var old in new[] { "SandBelow", "SideLeft", "SideRight", "SandLeft", "SandRight" })
                foreach (var t in bg.GetComponentsInChildren<Transform>(true))
                    if (t != null && t.name == old) Object.DestroyImmediate(t.gameObject);

            var full = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprite/BGP_Full.png");
            Vector2 crop = bg.sprite.rect.size, size = full.rect.size;
            float x = size.x * 0.5f - (BackgroundCropOrigin.x + crop.x * 0.5f);
            float y = BackgroundCropOrigin.y + crop.y * 0.5f - size.y * 0.5f;
            PlaceBackgroundPiece(bg, "FullView", full, false, new Vector3(x, y, 0f) / full.pixelsPerUnit, 1);

            // 流沙在棋盘线（2~9）下面；海水、石头、草丛在棋盘线上面、角色阴影（12 起）下面，所以会挡住棋盘线
            PlaceSceneLoop(bg, "SandDrift", "Sand", new Rect(0f, 0f, size.x, size.y), -98, 8f);
            PlaceSceneLoop(bg, "Water", "Water", new Rect(920f, 0f, 2600f, 728f), 10, 5f);
            var objects = AssetDatabase.LoadAssetAtPath<Sprite>(SceneAnimFolder + "Objects.png");
            PlaceBackgroundPiece(bg, "Objects", objects, false, new Vector3(x, y, 0f) / full.pixelsPerUnit, bg.sortingOrder - 11).color = ShadeTint();
            PlaceSceneLoop(bg, "GrassLeft", "GrassL", new Rect(0f, 0f, 880f, 500f), 12, 7f);
            PlaceSceneLoop(bg, "GrassRight", "GrassR", new Rect(3460f, 90f, 480f, 400f), 12, 7f);
        }

        private const string SceneAnimFolder = "Assets/Sprite/SceneAnim/";

        /// <summary>摆一层 8 帧循环动画；area 是它在完整画面里的像素范围（左上角为原点）。</summary>
        private static void PlaceSceneLoop(SpriteRenderer bg, string name, string file, Rect area, int order, float fps)
        {
            var frames = new Sprite[8];
            for (int i = 0; i < frames.Length; i++) frames[i] = AssetDatabase.LoadAssetAtPath<Sprite>(SceneAnimFolder + file + "_" + i + ".png");

            Vector2 crop = bg.sprite.rect.size;
            float ppu = bg.sprite.pixelsPerUnit;
            var pos = new Vector3(area.center.x - BackgroundCropOrigin.x - crop.x * 0.5f, BackgroundCropOrigin.y + crop.y * 0.5f - area.center.y, 0f) / ppu;
            var sr = PlaceBackgroundPiece(bg, name, frames[0], false, pos, bg.sortingOrder - order);
            Vector2 native = frames[0].bounds.size;
            sr.transform.localScale = new Vector3(area.width / ppu / native.x, area.height / ppu / native.y, 1f);
            if (order > -99) sr.color = ShadeTint();

            var loop = sr.GetComponent<FengshenLoopSprite>();
            if (loop == null)
            {
                loop = sr.gameObject.AddComponent<FengshenLoopSprite>();
                loop.framesPerSecond = fps; // 之后以场景里手调的为准
            }
            loop.frames = frames;
            EditorUtility.SetDirty(loop);
        }

        /// <summary>盖在氛围遮罩上面的图层照不到遮罩，用同等程度的压暗补上，颜色才能和背景对齐。</summary>
        private static Color ShadeTint()
        {
            var shade = GameObject.Find("BackgroundShade");
            float keep = shade != null && shade.activeInHierarchy ? 1f - shade.GetComponent<SpriteRenderer>().color.a : 1f;
            if (QualitySettings.activeColorSpace == ColorSpace.Linear) keep = Mathf.LinearToGammaSpace(keep);
            return new Color(keep, keep, keep, 1f);
        }

        private static SpriteRenderer PlaceBackgroundPiece(SpriteRenderer bg, string name, Sprite sprite, bool mirrored, Vector3 localPos, int behind)
        {
            // 延伸画面可能被手动归到别的层级下，所以按名字在所有子级里找
            Transform child = null;
            foreach (var t in bg.GetComponentsInChildren<Transform>(true))
                if (t.name == name) child = t;
            if (child == null)
            {
                child = new GameObject(name).transform;
                child.SetParent(bg.transform, false);
            }
            var sr = child.GetComponent<SpriteRenderer>();
            if (sr == null) sr = child.gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.flipX = mirrored;
            sr.sharedMaterial = bg.sharedMaterial;
            sr.color = bg.color;
            sr.sortingLayerID = bg.sortingLayerID;
            sr.sortingOrder = bg.sortingOrder - behind;
            child.position = bg.transform.TransformPoint(localPos);
            EditorUtility.SetDirty(sr);
            EditorUtility.SetDirty(child);
            return sr;
        }

        /// <summary>按当前参数重排背景、镜头、棋格与角色（编辑模式预览，与运行时开局一致）。</summary>
        [MenuItem("Tools/Fengshen/刷新场景预览")]
        public static void RefreshScenePreview()
        {
            var ctrl = Object.FindAnyObjectByType<FengshenGameController>();
            if (ctrl == null) return;
            var board = ctrl.boardView;
            var cam = Camera.main;

            // 背景的位置与缩放以场景里手调的为准，这里只负责垫上完整画面
            var bg = GameObject.Find("Background_BGP").GetComponent<SpriteRenderer>();
            EnsureBackgroundExtension(bg);
            // 氛围遮罩盖满完整画面，避免镜头移动时露出边缘
            var shade = GameObject.Find("BackgroundShade");
            if (shade != null)
            {
                Bounds area = bg.bounds;
                foreach (var piece in bg.GetComponentsInChildren<SpriteRenderer>()) area.Encapsulate(piece.bounds);
                shade.transform.position = new Vector3(area.center.x, area.center.y, 0f);
                shade.transform.localScale = new Vector3(area.size.x + 1f, area.size.y + 1f, 1f);
                EditorUtility.SetDirty(shade.transform);
            }

            var pose = board.PoseOf(ctrl.initialLayout);
            var framer = cam.GetComponent<FengshenCameraFramer>();
            if (framer == null) framer = cam.gameObject.AddComponent<FengshenCameraFramer>();
            framer.background = bg;
            bool tall = ctrl.initialLayout == BoardLayout.Up || ctrl.initialLayout == BoardLayout.Down;
            framer.Frame(board.GetContentRect(board.PoseOf(BoardLayout.Left)), tall ? 1f : 0f);
            ctrl.cameraFramer = framer;

            for (int i = 0; i < board.cells.Count; i++)
            {
                int x = i % 6, y = i / 6;
                board.cells[i].RenderState(x, y, board.GetCellQuad(x, y, pose), false, false, false, false, false, false, false,
                    null, ctrl.shadowSprite, false, board.hBaseUnitHeight);
            }
            foreach (var wu in ctrl.worldUnits)
            {
                var state = new UnitState
                {
                    Kind = wu.kind, Side = wu.side, X = wu.startX, Y = wu.startY,
                    Hp = wu.maxHp, MaxHp = wu.maxHp, BaseAtk = wu.baseAtk, Sp = wu.maxSp
                };
                wu.SyncVisualToQuad(board.GetCellQuad(wu.startX, wu.startY, pose), board.hBaseUnitHeight, state,
                    FengshenWorldUnit.FacingFor(wu.side, ctrl.initialLayout));
            }

            foreach (var c in board.GetComponentsInChildren<Component>(true)) MarkPreviewDirty(c);
            foreach (var wu in ctrl.worldUnits)
                foreach (var c in wu.GetComponentsInChildren<Component>(true)) MarkPreviewDirty(c);
            foreach (var c in cam.GetComponents<Component>()) EditorUtility.SetDirty(c);
            EditorUtility.SetDirty(ctrl);
            EditorSceneManager.MarkSceneDirty(ctrl.gameObject.scene);
        }

        /// <summary>给场景里的角色重新套用 Assets/Sprite/Units 下的立绘、脚底落点与阴影宽度，不改站位和数值。</summary>
        [MenuItem("Tools/Fengshen/更新角色立绘")]
        public static void ApplyUnitArt()
        {
            var ctrl = Object.FindAnyObjectByType<FengshenGameController>();
            foreach (var wu in ctrl.worldUnits) AssignUnitArt(wu);
            RefreshScenePreview();
        }

        internal static void AssignUnitArt(FengshenWorldUnit wu)
        {
            wu.sidePose = new UnitPose { sprite = LoadUnitSprite(wu.kind + "_Side"), footprint = Footprint.For(wu.kind, false) };
            wu.frontPose = new UnitPose { sprite = LoadUnitSprite(wu.kind + "_Front"), footprint = Footprint.For(wu.kind, true) };
            AssignRunFrames(wu);
            switch (wu.kind)
            {
                case UnitKind.Nezha: wu.heightMultiplier = 1.04f; wu.shadowWidthScale = 1.30f; break;
                case UnitKind.JinXia: wu.heightMultiplier = 1.04f; wu.shadowWidthScale = 1.65f; break;
                case UnitKind.JiaDing: wu.heightMultiplier = 0.96f; wu.shadowWidthScale = 1.25f; break;
                case UnitKind.XiaBing: wu.heightMultiplier = 0.845f; wu.shadowWidthScale = 1.35f; break;
                case UnitKind.XieJiang: wu.heightMultiplier = 0.82f; wu.shadowWidthScale = 1.50f; break;
                case UnitKind.YeCha: wu.heightMultiplier = 0.975f; wu.shadowWidthScale = 1.45f; break;
            }
        }

        /// <summary>奔跑帧（Assets/Sprite/Units/Run）：轴心为脚下落点；像素密度按头部大小与侧面立绘对齐得出，换图后需重新填写。</summary>
        public static void AssignRunFrames(FengshenWorldUnit wu)
        {
            Vector2 pivot;
            float ppu;
            switch (wu.kind)
            {
                case UnitKind.Nezha: pivot = new Vector2(0.610f, 0.011f); ppu = 35.43f; break;
                case UnitKind.JinXia: pivot = new Vector2(0.551f, 0.015f); ppu = 37.05f; break;
                case UnitKind.JiaDing: pivot = new Vector2(0.419f, 0.012f); ppu = 40.51f; break;
                case UnitKind.XiaBing: pivot = new Vector2(0.415f, 0.012f); ppu = 30.98f; break;
                case UnitKind.XieJiang: pivot = new Vector2(0.492f, 0.008f); ppu = 30.08f; break;
                default: pivot = new Vector2(0.383f, 0.011f); ppu = 30.53f; break;
            }
            var frames = new List<Sprite>();
            for (int i = 0; ; i++)
            {
                string path = $"Assets/Sprite/Units/Run/{wu.kind}_Run_{i}.png";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) break;
                if (importer.spritePivot != pivot || !Mathf.Approximately(importer.spritePixelsPerUnit, ppu))
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    var settings = new TextureImporterSettings();
                    importer.ReadTextureSettings(settings);
                    settings.spriteAlignment = (int)SpriteAlignment.Custom;
                    settings.spritePivot = pivot;
                    settings.spritePixelsPerUnit = ppu;
                    importer.SetTextureSettings(settings);
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = false;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.textureCompression = TextureImporterCompression.CompressedHQ;
                    importer.SaveAndReimport();
                }
                frames.Add(AssetDatabase.LoadAssetAtPath<Sprite>(path));
            }
            wu.runFrames = frames.ToArray();
            MarkPreviewDirty(wu);
        }

        private static Sprite LoadUnitSprite(string name)
        {
            string path = "Assets/Sprite/Units/" + name + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single
                || importer.textureCompression != TextureImporterCompression.CompressedHQ)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100f;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static void MarkPreviewDirty(Component c)
        {
            EditorUtility.SetDirty(c);
            PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }

        /// <summary>重新生成格框与血条贴图，并把样式套用到现有预制体。场景里的摆位与数值不受影响。</summary>
        [MenuItem("Tools/Fengshen/更新棋盘与血条样式")]
        public static void ApplyBoardStyle()
        {
            SaveBoardStyleTextures();
            EditPrefab("BoardCell.prefab", StyleCell);
            EditPrefab("BoardUnit.prefab", StyleUnit);
            RefreshScenePreview();
        }

        private static void EditPrefab(string file, System.Action<GameObject> edit)
        {
            string path = PrefabDir + "/" + file;
            var root = PrefabUtility.LoadPrefabContents(path);
            edit(root);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static void SaveBoardStyleTextures()
        {
            SaveAndImportSprite("InkLine.png", FengshenUiArt.InkLine(), Vector4.zero, FilterMode.Bilinear, 100f, TextureWrapMode.Repeat, true);
            var slice = new Vector4(36f, 0f, 36f, 0f);
            SaveAndImportSprite("Bar_BackMain.png", FengshenUiArt.BarBack(true), slice, FilterMode.Bilinear, 256f, TextureWrapMode.Clamp, true);
            SaveAndImportSprite("Bar_BackThin.png", FengshenUiArt.BarBack(false), slice, FilterMode.Bilinear, 256f, TextureWrapMode.Clamp, true);
            SaveAndImportSprite("Bar_Fill.png", FengshenUiArt.BarFill(), new Vector4(18f, 0f, 18f, 0f), FilterMode.Bilinear, 256f, TextureWrapMode.Clamp, true);

            var mat = EnsureLineMaterial();
            mat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(GenDir + "/InkLine.png");
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssetIfDirty(mat);
        }

        private static void StyleCell(GameObject root)
        {
            var wc = root.GetComponent<FengshenWorldCell>();
            var mat = EnsureLineMaterial();
            if (wc.innerBorderLine == null) wc.innerBorderLine = CreateChildLine("InnerBorderLine", root.transform, mat, 2);
            if (wc.cornerKnotLine == null) wc.cornerKnotLine = CreateChildLine("CornerKnotLine", root.transform, mat, 2);

            // 颜色、线宽以脚本里的默认值为准
            var temp = new GameObject("Defaults");
            var def = temp.AddComponent<FengshenWorldCell>();
            wc.playerLineColor = def.playerLineColor;
            wc.enemyLineColor = def.enemyLineColor;
            wc.selectColor = def.selectColor;
            wc.moveColor = def.moveColor;
            wc.pendingColor = def.pendingColor;
            wc.playerRangeColor = def.playerRangeColor;
            wc.enemyRangeColor = def.enemyRangeColor;
            wc.targetNormalColor = def.targetNormalColor;
            wc.targetAttackColor = def.targetAttackColor;
            wc.weaknessColor = def.weaknessColor;
            wc.baseLineWidth = def.baseLineWidth;
            wc.innerLineWidth = def.innerLineWidth;
            wc.highlightLineWidth = def.highlightLineWidth;
            wc.notchSize = def.notchSize;
            wc.innerInset = def.innerInset;
            Object.DestroyImmediate(temp);

            foreach (var lr in root.GetComponentsInChildren<LineRenderer>(true))
            {
                lr.textureMode = LineTextureMode.Tile;
                lr.textureScale = new Vector2(0.06f, 1f);
            }
        }

        private static void StyleUnit(GameObject root)
        {
            foreach (string old in new[] { "WeakBadge", "HudCanvas" })
            {
                var t = root.transform.Find(old);
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }
            var wu = root.GetComponent<FengshenWorldUnit>();
            StyleBar(wu.hpBgRenderer, "Bar_BackMain.png");
            StyleBar(wu.spBgRenderer, "Bar_BackThin.png");
            StyleBar(wu.hpFillRenderer, "Bar_Fill.png");
            StyleBar(wu.spFillRenderer, "Bar_Fill.png");
        }

        private static void StyleBar(SpriteRenderer sr, string file)
        {
            sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(GenDir + "/" + file);
            sr.drawMode = SpriteDrawMode.Sliced;
            sr.color = Color.white;
        }

        private static GameObject BuildCellPrefab(Material lineMat, Sprite shadowSp)
        {
            var root = new GameObject("BoardCell");
            var col = root.AddComponent<PolygonCollider2D>();

            var wc = root.AddComponent<FengshenWorldCell>();
            wc.hitCollider = col;

            wc.baseBorderLine = CreateChildLine("BaseBorderLine", root.transform, lineMat, 2);
            wc.rangeCrossLineA = CreateChildLine("RangeCrossLineA", root.transform, lineMat, 3);
            wc.rangeCrossLineB = CreateChildLine("RangeCrossLineB", root.transform, lineMat, 3);
            wc.rangeCrossLineC = CreateChildLine("RangeCrossLineC", root.transform, lineMat, 3);
            wc.rangeCrossLineD = CreateChildLine("RangeCrossLineD", root.transform, lineMat, 3);
            wc.selectInnerLine = CreateChildLine("SelectInnerLine", root.transform, lineMat, 7);
            wc.weakOuterLine = CreateChildLine("WeakOuterLine", root.transform, lineMat, 8);
            wc.stateFrameLine = CreateChildLine("StateFrameLine", root.transform, lineMat, 9);

            wc.rangeCrossLineA.gameObject.SetActive(false);
            wc.rangeCrossLineB.gameObject.SetActive(false);
            wc.rangeCrossLineC.gameObject.SetActive(false);
            wc.rangeCrossLineD.gameObject.SetActive(false);
            wc.selectInnerLine.gameObject.SetActive(false);
            wc.weakOuterLine.gameObject.SetActive(false);
            wc.stateFrameLine.gameObject.SetActive(false);

            wc.previewShadow = CreateChildSprite("PreviewShadow", root.transform, shadowSp, new Color(1f, 1f, 1f, 0.55f), 14, SpriteDrawMode.Simple);
            wc.previewShadow.gameObject.SetActive(false);

            wc.previewSprite = CreateChildSprite("PreviewSprite", root.transform, null, new Color(1f, 1f, 1f, 0.55f), 18, SpriteDrawMode.Simple);
            wc.previewSprite.gameObject.SetActive(false);

            StyleCell(root);

            string prefabPath = PrefabDir + "/BoardCell.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject BuildUnitPrefab(Sprite whiteSp, Sprite shadowSp)
        {
            var root = new GameObject("BoardUnit");
            var wu = root.AddComponent<FengshenWorldUnit>();

            wu.groundShadowRenderer = CreateChildSprite("GroundShadow", root.transform, shadowSp, new Color(1f, 1f, 1f, 0.6f), 15, SpriteDrawMode.Simple);
            wu.leftFootShadowRenderer = CreateChildSprite("FootShadow_L", root.transform, shadowSp, Color.white, 16, SpriteDrawMode.Simple);
            wu.rightFootShadowRenderer = CreateChildSprite("FootShadow_R", root.transform, shadowSp, Color.white, 16, SpriteDrawMode.Simple);
            wu.bodyRenderer = CreateChildSprite("Body", root.transform, null, Color.white, 20, SpriteDrawMode.Simple);

            var spRoot = new GameObject("SpBar").transform;
            spRoot.SetParent(root.transform, false);
            wu.spBarRoot = spRoot;
            wu.spBgRenderer = CreateChildSprite("Bg", spRoot, whiteSp, new Color(0f, 0f, 0f, 0.65f), 25, SpriteDrawMode.Simple);
            wu.spFillRenderer = CreateChildSprite("Fill", spRoot, whiteSp, GameConstants.Hex("#4aa8ff"), 26, SpriteDrawMode.Simple);

            var hpRoot = new GameObject("HpBar").transform;
            hpRoot.SetParent(root.transform, false);
            wu.hpBarRoot = hpRoot;
            wu.hpBgRenderer = CreateChildSprite("Bg", hpRoot, whiteSp, new Color(0f, 0f, 0f, 0.65f), 25, SpriteDrawMode.Simple);
            wu.hpFillRenderer = CreateChildSprite("Fill", hpRoot, whiteSp, GameConstants.Hex("#5ec26a"), 26, SpriteDrawMode.Simple);

            StyleUnit(root);

            string prefabPath = PrefabDir + "/BoardUnit.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static LineRenderer CreateChildLine(string name, Transform parent, Material mat, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = mat;
            lr.useWorldSpace = true;
            lr.numCornerVertices = 4;
            lr.numCapVertices = 4;
            lr.sortingOrder = sortingOrder;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        private static Material EnsureLineMaterial()
        {
            string path = GenDir + "/BoardLineMat.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            var shader = Shader.Find("Sprites/Default");
            var mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static SpriteRenderer CreateChildSprite(string name, Transform parent, Sprite sp, Color color, int order, SpriteDrawMode mode)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.color = color;
            sr.sortingOrder = order;
            sr.drawMode = mode;
            return sr;
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        private static void SetAnchors(RectTransform rt, float xMin, float yMin, float xMax, float yMax)
        {
            rt.anchorMin = new Vector2(xMin, yMin);
            rt.anchorMax = new Vector2(xMax, yMax);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void Stretch(RectTransform rt, float left = 0, float right = 0, float top = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        private static Text CreateUIText(string name, Transform parent, string text, int size, Color color, Font font,
            TextAnchor align = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
        {
            var rt = CreateRect(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.text = text;
            t.fontSize = Mathf.RoundToInt(size * BrushScale);
            t.lineSpacing = BrushScale;
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        private static void AddOutline(GameObject go, Color color, float dist)
        {
            var o = go.AddComponent<Outline>();
            o.effectColor = color;
            o.effectDistance = new Vector2(dist, -dist);
        }

        private static void DestroyIfExists(string name)
        {
            var go = GameObject.Find(name);
            if (go != null) Object.DestroyImmediate(go);
        }

        private static Sprite LoadLargestSprite(string path)
        {
            var objs = AssetDatabase.LoadAllAssetsAtPath(path);
            Sprite best = null;
            float bestArea = -1f;
            foreach (var o in objs)
            {
                if (o is Sprite s)
                {
                    float area = s.rect.width * s.rect.height;
                    if (area > bestArea) { bestArea = area; best = s; }
                }
            }
            return best;
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder(GenDir)) AssetDatabase.CreateFolder("Assets", "GeneratedSprites");
            if (!AssetDatabase.IsValidFolder(PrefabDir)) AssetDatabase.CreateFolder("Assets", "Prefabs");
            if (!AssetDatabase.IsValidFolder("Assets/Fonts")) AssetDatabase.CreateFolder("Assets", "Fonts");
        }

        /// <summary>毛笔楷书字面小、行高紧，字号和行距都按这个倍数放大才和黑体一样好读。</summary>
        private const float BrushScale = 1.2f;

        /// <summary>
        /// 全部文字统一用马善政毛笔楷书（SIL OFL 开源字体，覆盖 GB2312 全部汉字）；
        /// 它没有的「·」「≤」和生僻字由霞鹜臻楷补上（记在字体的导入设置里）。
        /// </summary>
        private static Font EnsureProjectChineseFont() =>
            AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/MaShanZheng-Regular.ttf");

        [MenuItem("Tools/Fengshen/统一所有场景的字体")]
        public static void ApplyFontEverywhere()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var font = EnsureProjectChineseFont();
            string opened = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            foreach (var guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scenes" }))
            {
                var scene = EditorSceneManager.OpenScene(AssetDatabase.GUIDToAssetPath(guid));
                int count = 0;
                foreach (var text in Object.FindObjectsByType<Text>(FindObjectsInactive.Include))
                {
                    if (text.font == font) continue;
                    text.font = font;
                    text.fontSize = Mathf.RoundToInt(text.fontSize * BrushScale);
                    text.lineSpacing = Mathf.Max(1f, text.lineSpacing * BrushScale);
                    text.fontStyle = FontStyle.Normal; // 毛笔字再加粗会糊
                    EditorUtility.SetDirty(text);
                    count++;
                }
                foreach (var fx in Object.FindObjectsByType<FengshenBattleFx>(FindObjectsInactive.Include))
                {
                    if (fx.titleFont == font) continue;
                    fx.titleFont = font;
                    EditorUtility.SetDirty(fx);
                    count++;
                }
                if (count > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
                Debug.Log($"[Fengshen] {scene.name}：换了 {count} 处字体");
            }
            if (!string.IsNullOrEmpty(opened)) EditorSceneManager.OpenScene(opened);
        }

        private static Sprite SaveAndImportSprite(string fileName, Texture2D tex, Vector4 border, FilterMode filterMode, float ppu = 100f, TextureWrapMode wrapMode = TextureWrapMode.Clamp, bool mipmaps = false)
        {
            string path = GenDir + "/" + fileName;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ppu;
            importer.spriteBorder = border;
            importer.filterMode = filterMode;
            importer.wrapMode = wrapMode;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = mipmaps;
            // 九宫格拉伸要求整矩形网格，紧贴轮廓的网格会画错
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = border == Vector4.zero ? SpriteMeshType.Tight : SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();

            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Sprite CreateOrLoadSolidPng(string fileName, int w, int h, Color c, Vector4 border, FilterMode filter)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, c);
            tex.Apply();
            return SaveAndImportSprite(fileName, tex, border, filter, 4f);
        }

        private static Sprite CreateOrLoadCirclePng(string fileName, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float center = (size - 1) * 0.5f;
            float r = center - 1.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                    float a = Mathf.Clamp01(r - d + 0.8f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return SaveAndImportSprite(fileName, tex, Vector4.zero, FilterMode.Bilinear, size);
        }

        /// <summary>
        /// 生成柔和自然、中心深边缘羽化的深暖褐色椭圆地面接触阴影（契合金色沙滩色温）
        /// </summary>
        private static Sprite CreateOrLoadSoftShadowPng(string fileName, int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            float cx = (w - 1) * 0.5f;
            float cy = (h - 1) * 0.5f;
            float rx = w * 0.48f;
            float ry = h * 0.46f;
            Color shadowRgb = new Color(0.20f, 0.12f, 0.06f, 1f); // 暖深棕褐，比纯黑更高级融合沙滩！
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = (x - cx) / rx;
                    float ny = (y - cy) / ry;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float falloff = Mathf.Clamp01(1f - d);
                    float alpha = Mathf.SmoothStep(0f, 1f, falloff * 1.5f) * 0.70f;
                    tex.SetPixel(x, y, new Color(shadowRgb.r, shadowRgb.g, shadowRgb.b, alpha));
                }
            }
            tex.Apply();
            return SaveAndImportSprite(fileName, tex, Vector4.zero, FilterMode.Bilinear, w);
        }
    }
}
