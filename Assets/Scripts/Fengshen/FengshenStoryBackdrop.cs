using UnityEngine;

namespace Fengshen
{
    /// <summary>事件场景里的一处布景：背景图、循环动画和按落地线排好前后的遮挡物都挂在它下面。</summary>
    public class FengshenStoryBackdrop : MonoBehaviour
    {
        [Tooltip("剧本编辑器里的背景 id")] public string id;
        public SpriteRenderer background;
        [Tooltip("环境光对小人的染色")] public Color actorTint = Color.white;
        [Tooltip("脚下阴影的颜色")] public Color shadowTint = Color.white;

        /// <summary>背景图上的百分比位置 → 世界坐标。</summary>
        public Vector3 ToWorld(Vector2 percent)
        {
            Bounds b = background.bounds;
            return new Vector3(b.min.x + b.size.x * percent.x / 100f, b.max.y - b.size.y * percent.y / 100f, 0f);
        }

        /// <summary>落地线越靠近镜头，排得越靠上。小人与遮挡物共用这一套顺序，所以能互相遮挡。</summary>
        public int OrderAt(float worldY)
        {
            Bounds b = background.bounds;
            return OrderOf((b.max.y - worldY) / b.size.y);
        }

        public static int OrderOf(float fraction) => 100 + Mathf.RoundToInt(Mathf.Clamp(fraction, 0f, 1.6f) * 1000f) * 4;
    }
}
