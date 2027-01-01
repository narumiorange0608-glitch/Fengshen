using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Fengshen
{
    /// <summary>黑幕落下、换场景、黑幕拉开。</summary>
    public class FengshenSceneFader : MonoBehaviour
    {
        private Image _black;

        public static bool CanGo(string scene) => !string.IsNullOrEmpty(scene) && Application.CanStreamedLevelBeLoaded(scene);

        public static void Go(string scene, float seconds = 0.6f)
        {
            if (!CanGo(scene))
            {
                Debug.LogError($"[Fengshen] 场景「{scene}」不在 Build Settings 里，无法进入。");
                return;
            }
            var go = new GameObject("SceneFader");
            DontDestroyOnLoad(go);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;
            go.AddComponent<GraphicRaycaster>();
            var fader = go.AddComponent<FengshenSceneFader>();
            fader._black = FengshenUIFactory.CreateImage("Black", go.transform, Color.clear);
            FengshenUIFactory.Stretch(fader._black.rectTransform);
            fader._black.raycastTarget = true; // 换场途中不接受点击
            fader.StartCoroutine(fader.Run(scene, seconds));
        }

        private IEnumerator Run(string scene, float seconds)
        {
            yield return Fade(0f, 1f, seconds);
            yield return SceneManager.LoadSceneAsync(scene);
            yield return null;
            yield return Fade(1f, 0f, seconds);
            Destroy(gameObject);
        }

        private IEnumerator Fade(float from, float to, float seconds)
        {
            for (float t = 0f; t < seconds; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f))
            {
                _black.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, t / seconds));
                yield return null;
            }
            _black.color = new Color(0f, 0f, 0f, to);
        }
    }
}
