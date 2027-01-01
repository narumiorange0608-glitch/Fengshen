using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Fengshen.Editor
{
    /// <summary>标题画面：四个版本各一个场景，挑中哪个就把它设为游戏开头。</summary>
    public static partial class FengshenSceneBuilder
    {
        private const string TitlePrefix = "标题画面_";

        [MenuItem("Tools/Fengshen/标题画面/生成四个版本")]
        public static void BuildTitleScenes()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EnsureFolders();
            BuildTitleScene("B_夜叉出海", DressTitleIllustration);
            BuildTitleScene("C_龙宫对峙", DressTitlePalace);
            BuildTitleScene("D_乾坤圈", DressTitleInk);
            BuildTitleScene("A_海滩哪吒", DressTitleBeach); // 最后生成，生成完停在这一版
            Debug.Log("[Fengshen] 四个标题画面已生成，在 Assets/Scenes 里。打开想用的那个，再点「把当前场景设为游戏开头」。");
        }

        [MenuItem("Tools/Fengshen/标题画面/把当前场景设为游戏开头")]
        public static void UseCurrentTitle()
        {
            string path = EditorSceneManager.GetActiveScene().path;
            if (!IsTitleScene(path))
            {
                Debug.LogError("[Fengshen] 请先打开想用的那个标题画面场景，再点这个菜单。");
                return;
            }
            var list = EditorBuildSettings.scenes.Where(s => !IsTitleScene(s.path)).ToList();
            list.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
            Debug.Log($"[Fengshen] 游戏会从「{Path.GetFileNameWithoutExtension(path)}」开始。");
        }

        private static bool IsTitleScene(string path) => Path.GetFileName(path).StartsWith(TitlePrefix);

        private static void BuildTitleScene(string name, System.Action<FengshenTitleScreen, RectTransform> dress)
        {
            string path = ScenePath(TitlePrefix + name);
            // 从战斗场景复制，沿用它的镜头、灯光和输入设置；场景已存在时覆盖内容，保住它的 GUID
            if (File.Exists(path)) File.Copy(BattleScene, path, true);
            else AssetDatabase.CopyAsset(BattleScene, path);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var scene = EditorSceneManager.OpenScene(path);

            foreach (string old in new[] { "GameManager", "Units", "UI_Canvas", "Board" }) DestroyIfExists(old);
            var cam = Camera.main;
            Object.DestroyImmediate(cam.GetComponent<FengshenCameraFramer>());
            Object.DestroyImmediate(cam.GetComponent<Physics2DRaycaster>());

            var title = new GameObject("TitleScreen").AddComponent<FengshenTitleScreen>();
            title.cam = cam;
            dress(title, BuildTitleCanvas());
            title.FrameBackground();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static RectTransform BuildTitleCanvas()
        {
            _titleFont = EnsureProjectChineseFont();
            var canvasGo = new GameObject("UI_Canvas");
            canvasGo.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            return canvasGo.GetComponent<RectTransform>();
        }

        // ---------- 四个版本。坐标以 1920x1080 画面的中心为原点，y 向上 ----------

        /// <summary>A：战斗场景里的动态海滩，哪吒站在右边。</summary>
        private static void DressTitleBeach(FengshenTitleScreen title, RectTransform root)
        {
            title.background = GameObject.Find("Environment").GetComponentsInChildren<SpriteRenderer>().First(r => r.name == "FullView");
            title.view = 0.866f;

            SideShade("Shade", root, GameConstants.Hex("#2a0d08"), 0.80f, 0.68f, false);
            var stage = Stage("Stage", root);
            TitleArt("Nezha", stage, StoryPortraitArt("哪吒_开心"), 410f, -56f, 1060f);
            TitleArt("Logo", stage, LoadUiArt("Title_Logo_H"), -430f, 240f, 889f);
            TitlePlaques(title, stage, new Vector2(-430f, -149f), 0.90f, new Vector2(-430f, -310f), 0.72f);
        }

        /// <summary>B：整张「夜叉出海」插画。</summary>
        private static void DressTitleIllustration(FengshenTitleScreen title, RectTransform root)
        {
            DestroyIfExists("Environment");
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Story/插画/痛打夜叉_夜叉出海.jpg");
            FullPicture("Illustration", root, sprite).rectTransform.localScale = Vector3.one * 1.03f; // 藏住四角的纸边

            var stage = Stage("Stage", root);
            Place(AddImage("Shade", stage, SoftDotArt(), WithAlpha("#0e161e", 0.85f)), 430f, 120f, 1500f, 1300f);
            TitleArt("Logo", stage, LoadUiArt("Title_Logo_H"), 430f, 215f, 867f);
            title.startButton = TitleButton("StartButton", stage, StoryUi("Bar_On", 70f), "开始游戏", 35, 430f, -145f, new Vector2(396f, 90f));
            title.quitButton = TitleButton("QuitButton", stage, StoryUi("Bar", 70f), "退出游戏", 35, 430f, -257f, new Vector2(396f, 90f));
        }

        /// <summary>C：龙宫里，哪吒与龙王左右对峙。</summary>
        private static void DressTitlePalace(FengshenTitleScreen title, RectTransform root)
        {
            DestroyIfExists("Environment");
            var backdrop = new GameObject("Environment_" + PalaceName).AddComponent<FengshenStoryBackdrop>();
            var bg = CreateChildSprite("Background", backdrop.transform, LoadSceneSprite("Assets/Sprite/DragonPalace.png"), Color.white, -100, SpriteDrawMode.Simple);
            bg.transform.localScale = Vector3.one * (20f / bg.sprite.bounds.size.x); // 与剧情里的龙宫差不多大，水泡的大小才合适
            backdrop.background = bg;
            DressPalace(backdrop, bg);
            title.background = bg;

            Stretch(AddImage("Dim", root, null, WithAlpha("#05070c", 0.72f)).rectTransform);
            SideShade("ShadeRed", root, GameConstants.Hex("#7a140e"), 0.55f, 0.62f, false);
            SideShade("ShadeBlue", root, GameConstants.Hex("#0a2c6a"), 0.55f, 0.62f, true);
            var stage = Stage("Stage", root);
            TitleArt("Nezha", stage, StoryPortraitArt("哪吒_严肃"), -590f, -114f, 900f);
            TitleArt("DragonKing", stage, StoryPortraitArt("龙王_平静"), 600f, -90f, 960f);
            Place(AddImage("Shade", stage, SoftDotArt(), WithAlpha("#08050a", 0.85f)), 0f, 120f, 1100f, 1300f);
            TitleArt("Logo", stage, LoadUiArt("Title_Logo_V"), 0f, 178f, 405f);
            TitlePlaques(title, stage, new Vector2(0f, -271f), 0.79f, new Vector2(0f, -413f), 0.65f);
        }

        /// <summary>D：全部由 Tools/UiArt/title_scene.py 用代码画出来，不用现有素材。海浪、云和乾坤圈会轻轻晃。</summary>
        private static void DressTitleInk(FengshenTitleScreen title, RectTransform root)
        {
            DestroyIfExists("Environment");
            FullPicture("Sky", root, LoadUiArt("Title_Ink_Sky"));
            var stage = Stage("Stage", root);
            Sway(TitleArt("Clouds", stage, LoadUiArt("Title_Ink_Clouds"), 0f, 250f, 2020f), new Vector2(18f, 0f), 23f, 0f);
            Sway(TitleArt("Ring", stage, LoadUiArt("Title_Ink_Ring"), 0f, 100f, 2020f), new Vector2(0f, 7f), 6f, 0f);
            WaveLayer("WaveBack", root, 0f, 16f, 11f, 0f);
            WaveLayer("WaveMid", root, -20f, -24f, 9f, 0.2f);
            WaveLayer("WaveFront", root, -40f, 32f, 7.5f, 0.45f);

            var buttons = Stage("Buttons", root);
            var size = new Vector2(420f, 120f);
            title.startButton = TitleButton("StartButton", buttons, LoadUiArt("Title_Ink_BtnStart"), "开始游戏", 36, -230f, -400f, size);
            title.quitButton = TitleButton("QuitButton", buttons, LoadUiArt("Title_Ink_BtnQuit"), "退出游戏", 36, 230f, -400f, size);
        }

        // ---------- 组件 ----------

        /// <summary>按宽度等比缩放摆一张图。</summary>
        private static Image TitleArt(string name, Transform parent, Sprite sprite, float x, float y, float width)
        {
            var img = AddImage(name, parent, sprite, Color.white);
            Place(img, x, y, width, width * sprite.rect.height / sprite.rect.width);
            return img;
        }

        /// <summary>铺满屏幕的整张图，比例不合时裁掉多出的部分。</summary>
        private static Image FullPicture(string name, Transform root, Sprite sprite)
        {
            var img = Illustration(name, root);
            img.sprite = sprite;
            img.GetComponent<AspectRatioFitter>().aspectRatio = sprite.rect.width / sprite.rect.height;
            return img;
        }

        /// <summary>从屏幕一侧往里渐渐变淡的暗色，width 是占屏幕宽度的比例。</summary>
        private static void SideShade(string name, Transform root, Color color, float alpha, float width, bool fromRight)
        {
            color.a = alpha;
            var rt = AddImage(name, root, SideFadeArt(), color).rectTransform;
            SetAnchors(rt, fromRight ? 1f - width : 0f, 0f, fromRight ? 1f : width, 1f);
            if (fromRight) rt.localScale = new Vector3(-1f, 1f, 1f);
        }

        private static Sprite SideFadeArt()
        {
            const int n = 256;
            var tex = new Texture2D(n, 4, TextureFormat.RGBA32, false);
            for (int x = 0; x < n; x++)
                for (int y = 0; y < 4; y++)
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(1f, 0f, x / (n - 1f))));
            tex.Apply();
            return SaveAndImportSprite("UI_SideFade.png", tex, Vector4.zero, FilterMode.Bilinear);
        }

        /// <summary>横贯屏幕的一层海浪，两边各多出 50，晃动时不露边。</summary>
        private static void WaveLayer(string name, Transform root, float bottom, float sway, float period, float phase)
        {
            var sprite = LoadUiArt("Title_Ink_" + name);
            var img = AddImage(name, root, sprite, Color.white);
            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(100f, sprite.rect.height);
            rt.anchoredPosition = new Vector2(0f, bottom);
            Sway(img, new Vector2(sway, 5f), period, phase);
        }

        private static void Sway(Image img, Vector2 amount, float period, float phase)
        {
            var sway = img.gameObject.AddComponent<FengshenUiSway>();
            sway.amount = amount;
            sway.period = period;
            sway.phase = phase;
        }

        private static void TitlePlaques(FengshenTitleScreen title, Transform stage, Vector2 startAt, float startScale, Vector2 quitAt, float quitScale)
        {
            title.startButton = PlaqueButton("StartButton", stage, LoadUiArt("Plaque_Red"), startScale, Mathf.RoundToInt(46f * startScale), "开始游戏", out _);
            title.quitButton = PlaqueButton("QuitButton", stage, LoadUiArt("Plaque_Dark"), quitScale, Mathf.RoundToInt(42f * quitScale), "退出游戏", out _);
            ((RectTransform)title.startButton.transform).anchoredPosition = startAt;
            ((RectTransform)title.quitButton.transform).anchoredPosition = quitAt;
        }

        private static Button TitleButton(string name, Transform stage, Sprite sprite, string text, int fontSize, float x, float y, Vector2 size)
        {
            var img = AddImage(name, stage, sprite, Color.white);
            img.raycastTarget = true;
            Place(img, x, y, size.x, size.y);
            var btn = img.gameObject.AddComponent<Button>();
            SetButtonColors(btn);
            Stretch(CreateUIText("Label", img.transform, text, fontSize, PaleGold, _titleFont, TextAnchor.MiddleCenter).rectTransform, 0f, 0f, 0f, 4f);
            return btn;
        }

        private static Sprite StoryPortraitArt(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Story/立绘/{name}.png");

        private static Sprite SoftDotArt() => AssetDatabase.LoadAssetAtPath<Sprite>(GenDir + "/FX_SoftDot.png");

        private static Color WithAlpha(string hex, float alpha)
        {
            Color c = GameConstants.Hex(hex);
            c.a = alpha;
            return c;
        }
    }
}
