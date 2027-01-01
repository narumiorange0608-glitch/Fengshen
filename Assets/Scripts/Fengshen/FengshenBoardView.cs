using System.Collections.Generic;
using UnityEngine;

namespace Fengshen
{
    /// <summary>
    /// 双方 3x3 棋盘在地面上的中心位置。x=左右（格），y=纵深（格，正数靠近镜头）。
    /// </summary>
    public struct BoardPose
    {
        public Vector2 Player;
        public Vector2 Enemy;
    }

    /// <summary>
    /// 棋盘透视布局。所有布阵共用同一块透视地面，双方棋盘是在地面上整体平移的 3x3 方块，
    /// 因此切换布阵不会改变格子与角色在地图上的大小，只由镜头负责取景。
    /// </summary>
    public class FengshenBoardView : MonoBehaviour
    {
        [Header("透视地面（以左右布阵的三行为基准）")]
        public float hTopY = 1.917f;            // 三行区域的远端
        public float hBottomY = -3.425f;        // 三行区域的近端
        public float hHalfWidthTop = 7.357f;    // 远端半宽
        public float hHalfWidthBottom = 10.058f; // 近端半宽
        [Range(0f, 1f)] public float midGapCells = 0.35f;   // 双方棋盘间隔（格）
        [Range(0f, 0.2f)] public float cellGapCells = 0.05f; // 相邻格间隔（格）
        public float hBaseUnitHeight = 2.03f;  // 标准角色基准高度（世界单位）
        public float perspScaleNear = 1.327f;   // 近端处的角色缩放，其余位置按透视推算

        [Header("场景子物件引用")]
        public List<FengshenWorldCell> cells = new List<FengshenWorldCell>(18); // 下标 = y * 6 + x

        private float BlockOffset => 1.5f + midGapCells * 0.5f;

        // ---------- 布阵位置 ----------

        /// <summary>我方棋盘相对战场中心的方位角：右 0°、上 90°、左 180°、下 270°。</summary>
        public static float LayoutAngle(BoardLayout layout)
        {
            switch (layout)
            {
                case BoardLayout.Right: return 0f;
                case BoardLayout.Up: return 90f;
                case BoardLayout.Down: return 270f;
                default: return 180f;
            }
        }

        /// <summary>
        /// 任意方位角下的双方位置。沿方形轨道绕行（而非圆形），保证途中两块棋盘始终不会重叠。
        /// </summary>
        public BoardPose PoseAt(float angleDeg)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Cos(rad), -Mathf.Sin(rad));
            dir *= BlockOffset / Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.y));
            return new BoardPose { Player = dir, Enemy = -dir };
        }

        public BoardPose PoseOf(BoardLayout layout) => PoseAt(LayoutAngle(layout));

        // ---------- 投影 ----------

        /// <summary>地面坐标（格）→ 世界坐标。屏幕宽度与深度成反比，所有纵线汇聚于同一消失点。</summary>
        public Vector3 ProjectGround(float gx, float gy, out float perspScale)
        {
            float zTop = 1f / hHalfWidthTop;
            float zBottom = 1f / hHalfWidthBottom;
            float z = Mathf.LerpUnclamped(zTop, zBottom, (gy + 1.5f) / 3f);
            float halfWidth = 1f / Mathf.Max(0.02f, z);
            float t = (halfWidth - hHalfWidthTop) / (hHalfWidthBottom - hHalfWidthTop);
            float cellWidth = halfWidth / (3f + midGapCells * 0.5f);

            perspScale = perspScaleNear * halfWidth / hHalfWidthBottom;
            return transform.position + new Vector3(gx * cellWidth, Mathf.LerpUnclamped(hTopY, hBottomY, t), 0f);
        }

        /// <summary>ProjectGround 的反算：世界坐标 → 地面坐标（格）。</summary>
        public Vector2 GroundAt(Vector3 world)
        {
            Vector3 local = world - transform.position;
            float t = (local.y - hTopY) / (hBottomY - hTopY);
            float halfWidth = Mathf.Max(0.5f, Mathf.LerpUnclamped(hHalfWidthTop, hHalfWidthBottom, t));
            float zTop = 1f / hHalfWidthTop;
            float zBottom = 1f / hHalfWidthBottom;
            float gy = (1f / halfWidth - zTop) / (zBottom - zTop) * 3f - 1.5f;
            return new Vector2(local.x / (halfWidth / (3f + midGapCells * 0.5f)), gy);
        }

        /// <summary>格子中心的地面坐标。</summary>
        public static Vector2 CellGround(Vector2Int cell, BoardPose pose) =>
            (cell.x < 3 ? pose.Player : pose.Enemy) + new Vector2(cell.x % 3 - 1f, cell.y - 1f);

        public CellQuad GetCellQuad(int lx, int ly, BoardPose pose) => GetQuadAt(CellGround(new Vector2Int(lx, ly), pose));

        /// <summary>以任意地面坐标为中心的一格，角色在格子之间奔跑时使用。</summary>
        public CellQuad GetQuadAt(Vector2 ground)
        {
            float gx = ground.x;
            float gy = ground.y;
            float half = 0.5f - cellGapCells * 0.5f;

            ProjectGround(gx, gy, out float scale);
            float depthRange = BlockOffset + 1.5f;
            return new CellQuad
            {
                TL = ProjectGround(gx - half, gy - half, out _),
                TR = ProjectGround(gx + half, gy - half, out _),
                BR = ProjectGround(gx + half, gy + half, out _),
                BL = ProjectGround(gx - half, gy + half, out _),
                DepthV = Mathf.InverseLerp(-depthRange, depthRange, gy),
                PerspectiveScale = scale
            };
        }

        /// <summary>双方棋盘连同最远排角色头顶的世界范围，供镜头取景。</summary>
        public Rect GetContentRect(BoardPose pose)
        {
            float xMin = float.MaxValue, xMax = float.MinValue, yMin = float.MaxValue, yMax = float.MinValue;
            foreach (var c in new[] { pose.Player, pose.Enemy })
            {
                foreach (float dy in new[] { -1.5f, 1.5f })
                {
                    Vector3 l = ProjectGround(c.x - 1.5f, c.y + dy, out float scale);
                    Vector3 r = ProjectGround(c.x + 1.5f, c.y + dy, out _);
                    xMin = Mathf.Min(xMin, l.x);
                    xMax = Mathf.Max(xMax, r.x);
                    yMin = Mathf.Min(yMin, l.y);
                    if (dy < 0f) yMax = Mathf.Max(yMax, l.y + hBaseUnitHeight * 0.85f * scale);
                }
            }
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }
    }
}
