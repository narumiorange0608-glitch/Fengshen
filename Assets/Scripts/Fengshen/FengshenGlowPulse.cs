using UnityEngine;

namespace Fengshen
{
    /// <summary>火光、珠光的明暗起伏。</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class FengshenGlowPulse : MonoBehaviour
    {
        [Range(0f, 1f)] public float minAlpha = 0.2f;
        [Range(0f, 1f)] public float maxAlpha = 0.45f;
        [Tooltip("起伏一次的秒数")] [Min(0.05f)] public float period = 2.4f;
        [Tooltip("火光那样的不规则闪动")] [Range(0f, 1f)] public float flicker;
        public float phase;

        private SpriteRenderer _renderer;

        private void Awake() => _renderer = GetComponent<SpriteRenderer>();

        private void Update()
        {
            float t = Time.time / period + phase;
            float wave = 0.5f + 0.5f * Mathf.Sin(t * Mathf.PI * 2f);
            float noise = Mathf.PerlinNoise(Time.time * 7f, phase * 13f + 0.5f);
            Color c = _renderer.color;
            c.a = Mathf.Lerp(minAlpha, maxAlpha, Mathf.Lerp(wave, noise, flicker));
            _renderer.color = c;
        }
    }
}
