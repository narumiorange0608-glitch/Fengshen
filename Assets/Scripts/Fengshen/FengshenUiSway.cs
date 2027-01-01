using UnityEngine;

namespace Fengshen
{
    /// <summary>让一层界面图在原位附近来回轻轻晃动（标题画面的海浪、云、乾坤圈）。</summary>
    public class FengshenUiSway : MonoBehaviour
    {
        [Tooltip("左右、上下最多离开原位多远")] public Vector2 amount = new Vector2(20f, 0f);
        [Tooltip("来回一次的秒数")] [Min(0.1f)] public float period = 8f;
        [Tooltip("错开各层的步调，0 到 1")] [Range(0f, 1f)] public float phase;

        private RectTransform _rect;
        private Vector2 _home;

        private void Awake()
        {
            _rect = (RectTransform)transform;
            _home = _rect.anchoredPosition;
        }

        private void Update()
        {
            _rect.anchoredPosition = _home + amount * Mathf.Sin((Time.time / period + phase) * Mathf.PI * 2f);
        }
    }
}
