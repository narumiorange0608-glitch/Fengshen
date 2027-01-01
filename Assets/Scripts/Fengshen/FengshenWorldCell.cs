using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Fengshen
{
    public struct CellQuad
    {
        public Vector3 TL; // 左上（远）
        public Vector3 TR; // 右上（远）
        public Vector3 BR; // 右下（近）
        public Vector3 BL; // 左下（近）
        public float DepthV; // 中心归一化深度 0=最远, 1=最近
        public float PerspectiveScale; // 透视缩放因子

        public Vector3 Center => (TL + TR + BR + BL) * 0.25f;
        public Vector3 BottomMid => (BL + BR) * 0.5f;
        public float ApproxWidth => ((TR.x - TL.x) + (BR.x - BL.x)) * 0.5f;
        public float ApproxHeight => ((TL.y + TR.y) - (BL.y + BR.y)) * 0.5f;

        public Vector3 LerpBilinear(float u, float v)
        {
            Vector3 top = Vector3.Lerp(TL, TR, u);
            Vector3 bot = Vector3.Lerp(BL, BR, u);
            return Vector3.Lerp(top, bot, v);
        }

        public CellQuad Inset(float insetU, float insetV)
        {
            return new CellQuad
            {
                TL = LerpBilinear(insetU, insetV),
                TR = LerpBilinear(1f - insetU, insetV),
                BR = LerpBilinear(1f - insetU, 1f - insetV),
                BL = LerpBilinear(insetU, 1f - insetV),
                DepthV = DepthV,
                PerspectiveScale = PerspectiveScale
            };
        }
    }

    [RequireComponent(typeof(PolygonCollider2D))]
    public class FengshenWorldCell : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [Header("当前逻辑坐标（运行时动态映射）")]
        public int logicalX;
        public int logicalY;

        [Header("线条颜色配置（无色块，纯线条透视）")]
        public Color playerLineColor = new Color(0.72f, 0.13f, 0.10f, 0.95f); // 朱红
        public Color enemyLineColor = new Color(0.02f, 0.36f, 0.72f, 0.95f);  // 靛蓝
        public Color selectColor = new Color(1f, 0.84f, 0.36f, 1f);           // 鎏金
        public Color moveColor = new Color(0.94f, 0.27f, 0.12f, 0.95f);       // 亮朱
        public Color pendingColor = new Color(1f, 0.58f, 0.14f, 1f);
        public Color playerRangeColor = new Color(0.86f, 0.14f, 0.10f, 0.80f); // 我方射程，画在敌方棋盘上
        public Color enemyRangeColor = new Color(0.00f, 0.42f, 0.90f, 0.85f);  // 敌方射程，画在我方棋盘上
        public Color targetNormalColor = new Color(0.93f, 0.50f, 0.10f, 1f);
        public Color targetAttackColor = new Color(0.90f, 0.12f, 0.10f, 1f);
        public Color weaknessColor = new Color(1f, 0.84f, 0.30f, 1f);

        [Header("线宽参数（线条贴图带柔边，看上去会比数值略细）")]
        public float baseLineWidth = 0.062f;
        public float innerLineWidth = 0.032f;
        public float highlightLineWidth = 0.085f;

        [Header("格框形状（以格子边长为 1）")]
        [Range(0f, 0.2f)] public float notchSize = 0.065f; // 四角内折
        [Range(0f, 0.2f)] public float innerInset = 0.055f; // 内侧细线的退距

        [Header("子物件引用（编辑器中可见可改）")]
        public PolygonCollider2D hitCollider;
        public LineRenderer baseBorderLine;
        public LineRenderer innerBorderLine; // 内侧细线，与外框组成一粗一细的双线
        public LineRenderer cornerKnotLine;  // 回纹角花，只出现在每块棋盘最外侧的四角
        public LineRenderer selectInnerLine;
        public LineRenderer stateFrameLine;
        public LineRenderer weakOuterLine;
        public LineRenderer rangeCrossLineA; // 透视斜线 1（替代色块）
        public LineRenderer rangeCrossLineB; // 透视斜线 2（替代色块）
        public LineRenderer rangeCrossLineC; // 透视中斜线 3
        public LineRenderer rangeCrossLineD; // 透视中斜线 4
        public SpriteRenderer previewSprite;
        public SpriteRenderer previewShadow;

        public CellQuad CurrentQuad { get; private set; }

        private Action<FengshenWorldCell, PointerEventData> _onPointerDown;
        private Action<FengshenWorldCell, PointerEventData> _onDrag;
        private Action<FengshenWorldCell, PointerEventData> _onPointerUp;

        private bool _isPulsingTarget;
        private Color _baseTargetColor;

        public void BindCallbacks(
            Action<FengshenWorldCell, PointerEventData> onPointerDown,
            Action<FengshenWorldCell, PointerEventData> onDrag,
            Action<FengshenWorldCell, PointerEventData> onPointerUp)
        {
            _onPointerDown = onPointerDown;
            _onDrag = onDrag;
            _onPointerUp = onPointerUp;
        }

        public void ApplyQuad(CellQuad quad)
        {
            CurrentQuad = quad;
            Vector3 center = quad.Center;
            transform.position = new Vector3(center.x, center.y, 0f);

            // 更新精准贴合透视梯形的碰撞体
            if (hitCollider != null)
            {
                Vector2[] pts = new Vector2[4];
                pts[0] = (Vector2)(quad.TL - center);
                pts[1] = (Vector2)(quad.TR - center);
                pts[2] = (Vector2)(quad.BR - center);
                pts[3] = (Vector2)(quad.BL - center);
                hitCollider.points = pts;
            }
        }

        /// <summary>四角内折的格框。形状在格子的地面坐标里计算，因此会随透视一起变形。</summary>
        private void SetLineFrame(LineRenderer lr, CellQuad q, float inset, Color color, float width, int sortingOrder)
        {
            float a = inset, b = inset + notchSize;
            float c = 1f - a, d = 1f - b;
            SetLinePath(lr, q, true, color, width, sortingOrder,
                new Vector2(b, a), new Vector2(d, a), new Vector2(d, b), new Vector2(c, b),
                new Vector2(c, d), new Vector2(d, d), new Vector2(d, c), new Vector2(b, c),
                new Vector2(b, d), new Vector2(a, d), new Vector2(a, b), new Vector2(b, b));
        }

        /// <summary>棋盘最外角的一枚回纹；格子不在棋盘角上时隐藏。</summary>
        private void SetCornerKnot(CellQuad q, int lx, int ly, Color color, float width, int sortingOrder)
        {
            int col = lx % 3;
            if (col == 1 || ly == 1)
            {
                HideLine(cornerKnotLine);
                return;
            }
            var path = new[]
            {
                new Vector2(0.115f, 0.25f), new Vector2(0.115f, 0.115f), new Vector2(0.25f, 0.115f),
                new Vector2(0.25f, 0.22f), new Vector2(0.165f, 0.22f), new Vector2(0.165f, 0.168f), new Vector2(0.21f, 0.168f)
            };
            for (int i = 0; i < path.Length; i++)
            {
                if (col == 2) path[i].x = 1f - path[i].x;
                if (ly == 2) path[i].y = 1f - path[i].y;
            }
            SetLinePath(cornerKnotLine, q, false, color, width, sortingOrder, path);
        }

        private static void SetLinePath(LineRenderer lr, CellQuad q, bool loop, Color color, float width, int sortingOrder, params Vector2[] path)
        {
            if (lr == null) return;
            lr.gameObject.SetActive(true);
            lr.useWorldSpace = true;
            lr.loop = loop;
            lr.positionCount = path.Length;
            for (int i = 0; i < path.Length; i++)
            {
                Vector3 p = q.LerpBilinear(path[i].x, path[i].y);
                lr.SetPosition(i, new Vector3(p.x, p.y, 0f));
            }
            lr.startColor = color;
            lr.endColor = color;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.sortingOrder = sortingOrder;
        }

        private void SetLineSegment(LineRenderer lr, Vector3 a, Vector3 b, Color color, float width, int sortingOrder)
        {
            if (lr == null) return;
            lr.gameObject.SetActive(true);
            lr.useWorldSpace = true;
            lr.loop = false;
            lr.positionCount = 2;
            lr.SetPosition(0, new Vector3(a.x, a.y, 0f));
            lr.SetPosition(1, new Vector3(b.x, b.y, 0f));
            lr.startColor = color;
            lr.endColor = color;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.sortingOrder = sortingOrder;
        }

        private static void HideLine(LineRenderer lr)
        {
            if (lr != null) lr.gameObject.SetActive(false);
        }

        public void RenderState(
            int lx,
            int ly,
            CellQuad quad,
            bool isSelected,
            bool isInRangeLine,
            bool isMoveValid,
            bool isTargetHighlight,
            bool isAttackModeTarget,
            bool isWeaknessHit,
            bool isPendingTarget,
            Sprite previewTex,
            Sprite shadowTex,
            bool flipPreviewX,
            float unitBaseHeight,
            Footprint previewFootprint = default)
        {
            logicalX = lx;
            logicalY = ly;
            ApplyQuad(quad);

            bool isPlayerHalf = lx < 3;
            float depthWidthScale = Mathf.Lerp(0.84f, 1.12f, quad.DepthV);
            float baseW = baseLineWidth * depthWidthScale;
            float hiW = highlightLineWidth * depthWidthScale;

            // 1. 底层格框：外粗内细的双线，外角配回纹（纯线条，无色块！）
            Color baseCol = isPlayerHalf ? playerLineColor : enemyLineColor;
            SetLineFrame(baseBorderLine, quad, 0f, baseCol, isInRangeLine ? hiW * 0.85f : baseW, isInRangeLine ? 4 : 2);
            float fineW = innerLineWidth * depthWidthScale;
            Color fineCol = new Color(baseCol.r, baseCol.g, baseCol.b, baseCol.a * 0.85f);
            SetLineFrame(innerBorderLine, quad, innerInset, fineCol, fineW, 2);
            SetCornerKnot(quad, lx, ly, fineCol, fineW, 2);

            // 2. 攻击范围：用精致透视平行斜直线表达（完全不铺色块！）
            if (isInRangeLine)
            {
                Color sc = isPlayerHalf ? enemyRangeColor : playerRangeColor; // 斜线用攻击方的颜色
                float sw = baseW * 0.72f;
                // 三条顺着透视网格切开的平行斜线，收在内框以内
                CellQuad area = quad.Inset(innerInset * 2f, innerInset * 2f);
                SetLineSegment(rangeCrossLineA, area.LerpBilinear(0.0f, 0.50f), area.LerpBilinear(0.50f, 0.0f), sc, sw, 3);
                SetLineSegment(rangeCrossLineB, area.LerpBilinear(0.0f, 1.0f), area.LerpBilinear(1.0f, 0.0f), sc, sw, 3);
                SetLineSegment(rangeCrossLineC, area.LerpBilinear(0.50f, 1.0f), area.LerpBilinear(1.0f, 0.50f), sc, sw, 3);
                HideLine(rangeCrossLineD);
            }
            else if (isMoveValid)
            {
                // 移动模式可用格：柔和菱形引导十字斜线
                Color mc = new Color(moveColor.r, moveColor.g, moveColor.b, 0.75f);
                float mw = baseW * 0.78f;
                SetLineSegment(rangeCrossLineA, quad.LerpBilinear(0.5f, 0.14f), quad.LerpBilinear(0.86f, 0.5f), mc, mw, 3);
                SetLineSegment(rangeCrossLineB, quad.LerpBilinear(0.86f, 0.5f), quad.LerpBilinear(0.5f, 0.86f), mc, mw, 3);
                SetLineSegment(rangeCrossLineC, quad.LerpBilinear(0.5f, 0.86f), quad.LerpBilinear(0.14f, 0.5f), mc, mw, 3);
                SetLineSegment(rangeCrossLineD, quad.LerpBilinear(0.14f, 0.5f), quad.LerpBilinear(0.5f, 0.14f), mc, mw, 3);
            }
            else
            {
                HideLine(rangeCrossLineA);
                HideLine(rangeCrossLineB);
                HideLine(rangeCrossLineC);
                HideLine(rangeCrossLineD);
            }

            // 3. 选中双层金框
            if (isSelected)
                SetLineFrame(selectInnerLine, quad, innerInset, selectColor, hiW * 0.9f, 7);
            else
                HideLine(selectInnerLine);

            // 4. 弱点命中亮金外框
            if (isTargetHighlight && isWeaknessHit)
                SetLineFrame(weakOuterLine, quad, -0.03f, weaknessColor, hiW * 1.05f, 8);
            else
                HideLine(weakOuterLine);

            // 5. 主状态高亮框（攻击目标 / 待确认移动 / 可移动）
            _isPulsingTarget = isTargetHighlight && isAttackModeTarget;
            if (isTargetHighlight)
            {
                _baseTargetColor = isAttackModeTarget ? targetAttackColor : targetNormalColor;
                SetLineFrame(stateFrameLine, quad, 0.02f, _baseTargetColor, hiW * 1.05f, 9);
            }
            else if (isPendingTarget)
            {
                SetLineFrame(stateFrameLine, quad, 0.02f, pendingColor, hiW * 1.05f, 9);
            }
            else if (isMoveValid)
            {
                SetLineFrame(stateFrameLine, quad, 0.02f, moveColor, hiW * 0.8f, 6);
            }
            else
            {
                HideLine(stateFrameLine);
            }

            // 6. 待确认移动半透明预览立绘 + 脚下阴影
            if (previewSprite != null)
            {
                bool showPv = isPendingTarget && previewTex != null;
                previewSprite.gameObject.SetActive(showPv);
                if (previewShadow != null) previewShadow.gameObject.SetActive(showPv && shadowTex != null);

                if (showPv)
                {
                    Vector3 footWorld = quad.LerpBilinear(0.5f, 0.62f);
                    float targetH = unitBaseHeight * quad.PerspectiveScale;

                    previewSprite.sprite = previewTex;
                    previewSprite.flipX = flipPreviewX;
                    FitSpriteByHeightFootAligned(previewSprite, targetH, footWorld, previewFootprint);
                    previewSprite.sortingOrder = 38 + Mathf.RoundToInt(quad.DepthV * 24f) * 2;

                    if (previewShadow != null && shadowTex != null)
                    {
                        previewShadow.sprite = shadowTex;
                        previewShadow.transform.position = new Vector3(footWorld.x + 0.03f * quad.PerspectiveScale, footWorld.y - 0.01f, 0f);
                        float shW = targetH * 0.66f;
                        previewShadow.transform.localScale = new Vector3(shW, shW * 0.28f * 2f, 1f);
                        previewShadow.sortingOrder = 14 + Mathf.RoundToInt(quad.DepthV * 24f);
                    }
                }
            }
        }

        /// <summary>按高度缩放立绘，并让双脚中点（而非图片底边中点）落在 footWorldPos。需先设置 flipX。</summary>
        public static void FitSpriteByHeightFootAligned(SpriteRenderer sr, float targetHeight, Vector3 footWorldPos, Footprint footprint)
        {
            if (sr == null || sr.sprite == null) return;
            Bounds b = sr.sprite.bounds;
            float s = targetHeight / Mathf.Max(0.001f, b.size.y);
            sr.transform.localScale = new Vector3(s, s, 1f);
            Vector2 anchor = Footprint.ToLocal(sr.sprite, footprint.Center, sr.flipX) * s;
            sr.transform.position = new Vector3(footWorldPos.x - anchor.x, footWorldPos.y - anchor.y, 0f);
        }

        private void Update()
        {
            if (_isPulsingTarget && stateFrameLine != null && stateFrameLine.gameObject.activeSelf)
            {
                float t = 0.5f + 0.5f * Mathf.Sin(Time.time * 8f);
                Color c = Color.Lerp(_baseTargetColor, new Color(1f, 0.72f, 0.62f, 1f), t);
                stateFrameLine.startColor = c;
                stateFrameLine.endColor = c;
            }
        }

        public void OnPointerDown(PointerEventData eventData) => _onPointerDown?.Invoke(this, eventData);
        public void OnDrag(PointerEventData eventData) => _onDrag?.Invoke(this, eventData);
        public void OnPointerUp(PointerEventData eventData) => _onPointerUp?.Invoke(this, eventData);
    }
}
