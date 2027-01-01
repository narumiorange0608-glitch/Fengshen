using UnityEngine;
using UnityEngine.UI;

namespace Fengshen
{
    /// <summary>标题画面：开始游戏、退出游戏。背景是场景里的图时，让镜头始终铺满它。</summary>
    public class FengshenTitleScreen : MonoBehaviour
    {
        public Button startButton;
        public Button quitButton;
        [Tooltip("点「开始游戏」后进入的场景，要在 Build Settings 里")] public string firstScene = "痛打夜叉_战前";

        [Header("镜头")]
        public Camera cam;
        [Tooltip("场景里的背景图；背景画在界面上的版本留空")] public SpriteRenderer background;
        [Tooltip("镜头拍到背景图的多大一部分，1 为铺满整张，越小越近")] [Range(0.3f, 1f)] public float view = 1f;

        private float _aspect;
        private bool _leaving;

        private void Awake()
        {
            startButton.onClick.AddListener(StartGame);
            quitButton.onClick.AddListener(QuitGame);
            FrameBackground();
        }

        private void Update()
        {
            // 窗口比例变化时重新取景
            if (!Mathf.Approximately(_aspect, cam.aspect)) FrameBackground();
        }

        /// <summary>镜头贴着背景图的上沿、左右居中，不拍到图外。</summary>
        public void FrameBackground()
        {
            _aspect = cam.aspect;
            if (background == null) return;
            Bounds b = background.bounds;
            float half = Mathf.Min(b.extents.y, b.extents.x / _aspect) * view;
            cam.orthographicSize = half;
            cam.transform.position = new Vector3(b.center.x, b.max.y - half, cam.transform.position.z);
        }

        private void StartGame()
        {
            if (_leaving) return;
            _leaving = FengshenSceneFader.CanGo(firstScene);
            FengshenSceneFader.Go(firstScene); // 场景不在 Build Settings 里时由它报错，按钮仍可再点
        }

        private static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false; // 编辑器里没有程序可退，改为停止播放
#else
            Application.Quit();
#endif
        }
    }
}
