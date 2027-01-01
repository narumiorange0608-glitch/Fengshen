using System;
using UnityEngine;

namespace Fengshen
{
    /// <summary>
    /// 立绘双脚的落点。坐标按 sprite 矩形归一化：x 0=左 1=右，y 0=底 1=顶（以未翻转的原图为准）。
    /// 立绘常被武器/钳子撑宽或在底部留白，所以不能拿矩形底边中点当脚底。
    /// </summary>
    [Serializable]
    public struct Footprint
    {
        [Tooltip("左脚：x=脚掌中心，y=脚底高度")] public Vector2 left;
        [Tooltip("右脚：x=脚掌中心，y=脚底高度")] public Vector2 right;
        [Tooltip("左脚掌宽度")] public float leftWidth;
        [Tooltip("右脚掌宽度")] public float rightWidth;

        public Footprint(float leftX, float leftY, float leftWidth, float rightX, float rightY, float rightWidth)
        {
            left = new Vector2(leftX, leftY);
            right = new Vector2(rightX, rightY);
            this.leftWidth = leftWidth;
            this.rightWidth = rightWidth;
        }

        /// <summary>双脚中点，即角色站立的锚点。</summary>
        public Vector2 Center => (left + right) * 0.5f;

        /// <summary>各角色立绘的默认落点（由裁切后的图片 alpha 轮廓量得，换图后需重新填写）。</summary>
        public static Footprint For(UnitKind kind, bool front)
        {
            switch (kind)
            {
                case UnitKind.Nezha:
                    return front ? new Footprint(0.333f, 0.001f, 0.165f, 0.682f, 0.001f, 0.165f)
                                 : new Footprint(0.268f, 0.040f, 0.207f, 0.820f, 0.000f, 0.128f);
                case UnitKind.JinXia:
                    return front ? new Footprint(0.244f, 0.001f, 0.264f, 0.715f, 0.001f, 0.262f)
                                 : new Footprint(0.260f, 0.001f, 0.195f, 0.750f, 0.017f, 0.285f);
                case UnitKind.JiaDing:
                    return front ? new Footprint(0.231f, 0.000f, 0.323f, 0.787f, 0.000f, 0.321f)
                                 : new Footprint(0.077f, 0.000f, 0.154f, 0.671f, 0.027f, 0.247f);
                case UnitKind.XiaBing:
                    return front ? new Footprint(0.400f, 0.018f, 0.223f, 0.765f, 0.000f, 0.155f)
                                 : new Footprint(0.224f, 0.000f, 0.102f, 0.590f, 0.040f, 0.173f);
                case UnitKind.XieJiang:
                    return front ? new Footprint(0.313f, 0.020f, 0.174f, 0.704f, 0.000f, 0.139f)
                                 : new Footprint(0.200f, 0.000f, 0.122f, 0.652f, 0.038f, 0.191f);
                case UnitKind.YeCha:
                    return front ? new Footprint(0.345f, 0.001f, 0.212f, 0.780f, 0.001f, 0.195f)
                                 : new Footprint(0.135f, 0.000f, 0.125f, 0.599f, 0.034f, 0.189f);
                default: return new Footprint(0.35f, 0f, 0.15f, 0.65f, 0f, 0.15f);
            }
        }

        /// <summary>双脚连同脚掌的总跨度，占图片宽度的比例。</summary>
        public float Span => Mathf.Abs(right.x - left.x) + (leftWidth + rightWidth) * 0.5f;

        /// <summary>归一化点 → sprite 本地坐标（已考虑 pivot 与水平翻转）。</summary>
        public static Vector2 ToLocal(Sprite sprite, Vector2 normalized, bool flipX)
        {
            float x = (normalized.x * sprite.rect.width - sprite.pivot.x) / sprite.pixelsPerUnit;
            float y = (normalized.y * sprite.rect.height - sprite.pivot.y) / sprite.pixelsPerUnit;
            return new Vector2(flipX ? -x : x, y);
        }
    }

    /// <summary>角色朝向：左右布阵用侧面立绘（原图朝右，朝左时翻转），上下布阵用正面立绘。</summary>
    public enum UnitFacing { Right, Left, Front }

    /// <summary>一张立绘和它的双脚落点。</summary>
    [Serializable]
    public struct UnitPose
    {
        public Sprite sprite;
        public Footprint footprint;
    }
}
