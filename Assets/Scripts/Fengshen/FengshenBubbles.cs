using UnityEngine;

namespace Fengshen
{
    /// <summary>殿内缓缓上升的水泡。每颗的路线由编号决定，不需要随机数。</summary>
    public class FengshenBubbles : MonoBehaviour
    {
        public Sprite sprite;
        [Range(0, 60)] public int count = 22;
        [Tooltip("水泡活动的范围（世界单位，以本物件为中心）")] public Vector2 area = new Vector2(20f, 11f);
        [Tooltip("上升速度范围")] public Vector2 speed = new Vector2(0.35f, 0.9f);
        [Tooltip("水泡大小范围")] public Vector2 size = new Vector2(0.06f, 0.17f);
        [Range(0f, 1f)] public float alpha = 0.55f;
        public int sortingOrder = 5000;

        private SpriteRenderer[] _bubbles;

        private void Start()
        {
            _bubbles = new SpriteRenderer[count];
            for (int i = 0; i < count; i++)
            {
                var sr = new GameObject("Bubble").AddComponent<SpriteRenderer>();
                sr.transform.SetParent(transform, false);
                sr.sprite = sprite;
                sr.sortingOrder = sortingOrder;
                float s = Mathf.Lerp(size.x, size.y, Hash(i, 1)) / sprite.bounds.size.x;
                sr.transform.localScale = new Vector3(s, s, 1f);
                _bubbles[i] = sr;
            }
            Update();
        }

        private void Update()
        {
            for (int i = 0; i < _bubbles.Length; i++)
            {
                float rise = Mathf.Lerp(speed.x, speed.y, Hash(i, 2));
                float path = Time.time * rise / area.y + Hash(i, 3);
                float p = Mathf.Repeat(path, 1f);
                float lane = Hash(i, 4 + Mathf.FloorToInt(path)); // 每升完一趟换一条路线
                float sway = Mathf.Sin(Time.time * (0.8f + Hash(i, 5)) + i) * 0.16f;
                _bubbles[i].transform.localPosition = new Vector3((lane - 0.5f) * area.x + sway, (p - 0.5f) * area.y, 0f);
                _bubbles[i].color = new Color(1f, 1f, 1f, alpha * Mathf.Clamp01(Mathf.Min(p, 1f - p) * 6f));
            }
        }

        private static float Hash(int i, int salt) => Mathf.Repeat(Mathf.Sin(i * 12.9898f + salt * 78.233f) * 43758.547f, 1f);
    }
}
