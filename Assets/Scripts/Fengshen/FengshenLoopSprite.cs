using UnityEngine;

namespace Fengshen
{
    /// <summary>循环播放一组图片（海浪、流沙、草丛等场景动画）。暂停游戏时跟着停。</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class FengshenLoopSprite : MonoBehaviour
    {
        [Tooltip("首尾相接的动画帧")] public Sprite[] frames;
        [Tooltip("每秒播放的帧数，越大动得越快")] [Range(0f, 24f)] public float framesPerSecond = 6f;

        private SpriteRenderer _renderer;
        private int _shown = -1;

        private void Awake()
        {
            _renderer = GetComponent<SpriteRenderer>();
        }

        private void Update()
        {
            if (frames == null || frames.Length == 0) return;
            int index = Mathf.FloorToInt(Time.time * framesPerSecond) % frames.Length;
            if (index == _shown) return;
            _shown = index;
            _renderer.sprite = frames[index];
        }
    }
}
