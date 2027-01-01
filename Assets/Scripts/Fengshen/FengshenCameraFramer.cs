using UnityEngine;

namespace Fengshen
{
    /// <summary>正交镜头取景：以左右布阵画面为基准，切到上下布阵时向下平移并稍微拉远，且不拍到背景之外。</summary>
    [RequireComponent(typeof(Camera))]
    public class FengshenCameraFramer : MonoBehaviour
    {
        [Tooltip("左右布阵时棋盘两侧各留白的屏幕比例，越大镜头越远；镜头同时受背景大小限制")] [Range(0f, 0.3f)] public float sideRoom = 0.01f;
        [Tooltip("棋盘上下合计留白的一半，越大镜头越远")] [Range(0f, 0.3f)] public float verticalRoom = 0.1f;
        [Tooltip("左右布阵：棋盘下沿到画面底边的比例（要让开右下角按钮）")] [Range(0f, 0.4f)] public float bottomRoom = 0.12f;
        [Tooltip("上下布阵时镜头向下平移的距离（世界单位）")] [Range(0f, 4f)] public float panDown = 2.8f;
        [Tooltip("上下布阵时镜头拉远的倍数，1 为不拉远")] [Range(1f, 1.5f)] public float tallZoomOut = 1.212f;
        [Tooltip("背景图。左右布阵只拍它本身；上下布阵可以拍到它的子物件（两侧和下方的延伸画面）")] public SpriteRenderer background;

        private Camera _cam;
        private Rect _content;
        private float _pan;
        private float _aspect;
        private bool _hasContent;

        /// <summary>按左右布阵的棋盘范围取景；pan 为 0 时是左右布阵画面，为 1 时是下移并拉远后的上下布阵画面。</summary>
        public void Frame(Rect sideBySideContent, float pan)
        {
            if (_cam == null) _cam = GetComponent<Camera>();
            _content = sideBySideContent;
            _pan = pan;
            _aspect = _cam.aspect;
            _hasContent = true;

            Vector3 view = Solve(sideBySideContent);
            var tall = new Vector3(view.x, view.y - panDown, view.z * tallZoomOut);
            if (background != null)
            {
                Bounds area = background.bounds;
                foreach (var piece in background.GetComponentsInChildren<SpriteRenderer>()) area.Encapsulate(piece.bounds);
                tall.z = Mathf.Max(view.z, Mathf.Min(tall.z, area.extents.y, area.extents.x / _aspect));
                tall.x = ClampCenter(tall.x, area.min.x, area.max.x, tall.z * _aspect);
                tall.y = ClampCenter(tall.y, area.min.y, area.max.y, tall.z);
            }
            view = Vector3.Lerp(view, tall, pan);
            _cam.orthographicSize = view.z;
            transform.position = new Vector3(view.x, view.y, transform.position.z);
        }

        /// <summary>返回 (中心x, 中心y, 正交半高)。</summary>
        private Vector3 Solve(Rect content)
        {
            float sizeByWidth = content.width / (2f * _aspect * (1f - 2f * sideRoom));
            float sizeByHeight = content.height / (2f * (1f - 2f * verticalRoom));
            float size = Mathf.Max(sizeByWidth, sizeByHeight);
            Vector2 center = content.center;

            if (background != null)
            {
                Bounds b = background.bounds;
                size = Mathf.Min(size, b.extents.y, b.extents.x / _aspect);
                center.x = ClampCenter(center.x, b.min.x, b.max.x, size * _aspect);
                center.y = content.yMin + size * (1f - 2f * bottomRoom);
                center.y = ClampCenter(center.y, b.min.y, b.max.y, size);
            }
            return new Vector3(center.x, center.y, size);
        }

        private static float ClampCenter(float value, float min, float max, float half)
        {
            return min + half > max - half ? (min + max) * 0.5f : Mathf.Clamp(value, min + half, max - half);
        }

        private void LateUpdate()
        {
            // 窗口比例变化时重新取景
            if (_hasContent && !Mathf.Approximately(_aspect, _cam.aspect)) Frame(_content, _pan);
        }
    }
}
