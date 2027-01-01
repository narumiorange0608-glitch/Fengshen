using System;
using UnityEngine;

namespace Fengshen.Editor
{
    /// <summary>以距离场程序绘制新中式界面贴图：琉璃底、香槟金细线、八卦环、彩缎签条。</summary>
    internal static class FengshenUiArt
    {
        private static readonly Color GoldLow = Hex("#a98652");
        private static readonly Color GoldHigh = Hex("#fbeecb");
        private static readonly Color InkDeep = Hex("#0c1122");
        private static readonly Color Ink = Hex("#1b2545");

        private static Color Hex(string h) => GameConstants.Hex(h);

        // ---------- 绘制基础 ----------

        private static Texture2D Paint(int w, int h, Func<Vector2, Color> shade)
        {
            const int ss = 3;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float r = 0, g = 0, b = 0, a = 0;
                for (int j = 0; j < ss; j++)
                for (int i = 0; i < ss; i++)
                {
                    Color c = shade(new Vector2(x + (i + 0.5f) / ss, y + (j + 0.5f) / ss));
                    r += c.r * c.a; g += c.g * c.a; b += c.b * c.a; a += c.a;
                }
                pixels[y * w + x] = a > 0f ? new Color(r / a, g / a, b / a, a / (ss * ss)) : Color.clear;
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static Color Over(Color top, Color bottom)
        {
            float a = top.a + bottom.a * (1f - top.a);
            if (a <= 0f) return Color.clear;
            Color c = (top * top.a + bottom * (bottom.a * (1f - top.a))) / a;
            c.a = a;
            return c;
        }

        private static Color Alpha(Color c, float a) { c.a = a; return c; }

        /// <summary>香槟金：t 越大越亮。</summary>
        private static Color Gold(float t, float alpha = 1f) =>
            Alpha(Color.Lerp(GoldLow, GoldHigh, Mathf.Clamp01(t)), alpha);

        private static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
            return (p - a - ab * t).magnitude;
        }

        /// <summary>切角矩形。</summary>
        private static float Chamfer(Vector2 p, Vector2 half, float cut)
        {
            float x = Mathf.Abs(p.x), y = Mathf.Abs(p.y);
            return Mathf.Max(Mathf.Max(x - half.x, y - half.y), (x + y - (half.x + half.y - cut)) * 0.7071f);
        }

        /// <summary>两端收尖的长条（竖向）；横向时交换 x、y 传入。</summary>
        private static float Blade(Vector2 p, float halfWidth, float halfLength, float tip)
        {
            float x = Mathf.Abs(p.x), y = Mathf.Abs(p.y);
            float slant = (x * tip + (y - halfLength) * halfWidth) / Mathf.Sqrt(tip * tip + halfWidth * halfWidth);
            return Mathf.Max(x - halfWidth, slant);
        }

        private static float Diamond(Vector2 p, float r) => (Mathf.Abs(p.x) + Mathf.Abs(p.y) - r) * 0.7071f;

        private static bool Stroke(float d, float halfWidth) => Mathf.Abs(d) < halfWidth;

        private static float Bell(float x, float width) => Mathf.Exp(-(x * x) / (width * width));

        private static float Fbm(float x, float y) =>
            Mathf.PerlinNoise(x, y) * 0.55f + Mathf.PerlinNoise(x * 2.3f + 9f, y * 2.3f) * 0.3f + Mathf.PerlinNoise(x * 5.1f, y * 5.1f + 4f) * 0.15f;

        // ---------- 棋盘与血条 ----------

        /// <summary>沿长度方向可平铺的墨线：边缘微毛，浓淡略有起伏。</summary>
        public static Texture2D InkLine()
        {
            const int w = 512, h = 32;
            const float tau = Mathf.PI * 2f;
            return Paint(w, h, px =>
            {
                // 在圆周上取噪声，首尾自然相接
                float ang = px.x / w * tau;
                float cx = Mathf.Cos(ang), sy = Mathf.Sin(ang);
                float side = px.y > h * 0.5f ? 20f : 0f;
                float edge = Mathf.PerlinNoise(cx * 7f + 30f + side, sy * 7f + 30f);
                float tone = Mathf.PerlinNoise(cx * 2.2f + 60f, sy * 2.2f + 60f);
                float half = Mathf.Lerp(9.5f, 14f, edge);
                float a = Mathf.Clamp01((half - Mathf.Abs(px.y - h * 0.5f)) / 3f);
                return new Color(1f, 1f, 1f, a * Mathf.Lerp(0.78f, 1f, tone));
            });
        }

        /// <summary>血条底：墨色琉璃、香槟金细边、两端收尖；主条两端各缀一枚小菱。</summary>
        public static Texture2D BarBack(bool ornate)
        {
            const int w = 256, h = 48;
            return Paint(w, h, px =>
            {
                Vector2 p = px - new Vector2(w * 0.5f, h * 0.5f);
                float d = Blade(new Vector2(p.y, p.x), 22f, 120f, 20f);
                Color gold = Color.Lerp(Hex("#b57f2c"), Hex("#f6d683"), px.y / h);
                if (ornate)
                {
                    float gem = Diamond(new Vector2(Mathf.Abs(p.x) - 115f, p.y), 12f);
                    if (gem < -3f) return Hex("#f6d683");
                    if (gem < 0f) return InkDeep;
                }
                if (d > 0f) return Color.clear;
                if (d > -3f || d < -7.5f) return Alpha(InkDeep, 0.96f);
                return gold;
            });
        }

        /// <summary>血条能量：灰度图，由脚本染色；上缘一线高光，下缘压暗。</summary>
        public static Texture2D BarFill()
        {
            const int w = 128, h = 28;
            return Paint(w, h, px =>
            {
                Vector2 p = px - new Vector2(w * 0.5f, h * 0.5f);
                if (Blade(new Vector2(p.y, p.x), h * 0.5f, w * 0.5f, 14f) > 0f) return Color.clear;
                float v = px.y / h;
                float tone = Mathf.Lerp(0.62f, 0.90f, v) + 0.16f * Bell(v - 0.72f, 0.12f);
                tone = Mathf.Min(1f, tone);
                return new Color(tone, tone, tone, 1f);
            });
        }

        // ---------- 斗气槽 ----------

        // ---------- 浑天阴阳盘 ----------

        /// <summary>先天八卦，只留细笔画，缓慢逆行。三爻由内向外。</summary>
        public static Texture2D BaguaRing()
        {
            const int n = 400;
            int[] trigrams = { 7, 6, 5, 4, 0, 1, 2, 3 }; // 乾兑离震坤艮坎巽
            return Paint(n, n, px =>
            {
                Vector2 p = (px - new Vector2(n * 0.5f, n * 0.5f)) / (n * 0.5f);
                float ang = Mathf.Atan2(p.x, p.y) * Mathf.Rad2Deg;
                int idx = ((Mathf.RoundToInt(ang / 45f) % 8) + 8) % 8;
                float a0 = idx * 45f * Mathf.Deg2Rad;
                var axis = new Vector2(Mathf.Sin(a0), Mathf.Cos(a0));
                float along = Vector2.Dot(p, axis);
                float across = Mathf.Abs(Vector2.Dot(p, new Vector2(axis.y, -axis.x)));
                for (int line = 0; line < 3; line++)
                {
                    if (Mathf.Abs(along - (0.645f + line * 0.058f)) > 0.0125f || across > 0.105f) continue;
                    bool yang = (trigrams[idx] >> (2 - line) & 1) == 1;
                    if (yang || across > 0.022f) return Gold(0.7f, 0.95f);
                }
                return Color.clear;
            });
        }

        // ---------- 窗口与控件 ----------

        /// <summary>小窗底板：琉璃底色（下深上浅）、切角、单线描金，仅左上与右下加角饰。九宫格边距 56。</summary>
        public static Texture2D Panel(string bottom, string top)
        {
            const int n = 192;
            var half = new Vector2(n * 0.5f - 2f, n * 0.5f - 2f);
            return Paint(n, n, px =>
            {
                Vector2 p = px - new Vector2(n * 0.5f, n * 0.5f);
                float d = Chamfer(p, half, 20f);
                if (d > 0f) return Color.clear;
                if (d > -1.7f) return Gold(0.30f + 0.5f * px.y / n);
                Color body = Alpha(Color.Lerp(Hex(bottom), Hex(top), Mathf.SmoothStep(0f, 1f, px.y / n)), 1f);
                bool accent = p.x * p.y < 0f; // 左上、右下
                float fromCorner = (half.x - Mathf.Abs(p.x)) + (half.y - Mathf.Abs(p.y));
                if (accent && Stroke(d + 8f, 1.1f) && fromCorner < 60f) return Gold(0.95f);
                return body;
            });
        }

        /// <summary>签条按钮：两端收尖，单线描边。左右九宫格边距 20。</summary>
        public static Texture2D Button(string top, string bottom, float line)
        {
            const int w = 112, h = 60;
            return Paint(w, h, px =>
            {
                Vector2 p = px - new Vector2(w * 0.5f, h * 0.5f);
                float d = Blade(new Vector2(p.y, p.x), h * 0.5f - 2f, w * 0.5f - 1f, 13f);
                if (d > 0f) return Color.clear;
                if (d > -1.9f) return Gold(0.35f + 0.6f * px.y / h, line);
                Color c = Color.Lerp(Hex(bottom), Hex(top), px.y / h);
                return p.y > 0f && d < -4f && d > -6f ? Color.Lerp(c, Color.white, 0.22f) : c;
            });
        }

        /// <summary>方形切角格（移阵、关闭）。九宫格边距 16。</summary>
        public static Texture2D Tile(string bottom, string top)
        {
            const int n = 64;
            return Paint(n, n, px =>
            {
                Vector2 p = px - new Vector2(n * 0.5f, n * 0.5f);
                float d = Chamfer(p, new Vector2(30f, 30f), 9f);
                if (d > 0f) return Color.clear;
                return d > -1.6f ? Gold(0.3f + 0.5f * px.y / n, 0.9f) : Color.Lerp(Hex(bottom), Hex(top), px.y / n);
            });
        }

        private static float CardShape(Vector2 px, int w, int h)
        {
            // 顶端平弧、底端燕尾
            Vector2 p = px - new Vector2(w * 0.5f, h * 0.5f);
            float side = Mathf.Abs(p.x) - (w * 0.5f - 6f);
            float arch = p.y - (h * 0.5f - 6f) + 14f * Mathf.Pow(Mathf.Abs(p.x) / (w * 0.5f), 2f);
            float swallow = -(p.y + h * 0.5f - 6f) + 22f * (1f - Mathf.Abs(p.x) / (w * 0.5f));
            return Mathf.Max(side, Mathf.Max(arch, swallow));
        }

        /// <summary>必杀签条的缎面（白底，运行时按属性染色）。</summary>
        public static Texture2D CardSilk()
        {
            const int w = 224, h = 560;
            return Paint(w, h, px =>
            {
                if (CardShape(px, w, h) > 0f) return Color.clear;
                float v = px.y / h;
                float sheen = 0.10f * Mathf.Sin(px.x * 0.022f + px.y * 0.008f) + 0.06f * Fbm(px.x * 0.02f, px.y * 0.006f);
                float k = Mathf.Clamp01(0.66f + 0.22f * Mathf.Abs(v - 0.45f) + sheen);
                return new Color(k, k, k, 1f);
            });
        }

        /// <summary>签条覆层：下半化为月白留白，双线描边，底部淡云水纹。</summary>
        public static Texture2D CardOverlay()
        {
            const int w = 224, h = 560;
            return Paint(w, h, px =>
            {
                float d = CardShape(px, w, h);
                if (d > 0f) return Color.clear;
                float v = px.y / h;
                if (d > -3f) return Gold(0.55f + 0.45f * v);
                if (Stroke(d + 12f, 1.1f)) return Gold(0.9f, 0.75f);
                float mist = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.20f, 0.52f, v + 0.10f * (Fbm(px.x * 0.014f, px.y * 0.012f) - 0.5f)));
                Color c = Alpha(Hex("#f7f3e8"), mist * 0.96f);
                // 顶部圆月暗纹
                float moon = Vector2.Distance(px, new Vector2(w * 0.72f, h * 0.80f));
                if (moon < 74f && v > 0.5f) c = Over(new Color(1f, 1f, 1f, 0.10f), c);
                if (Stroke(moon - 86f, 1.1f) && v > 0.5f && d < -14f) c = Over(new Color(1f, 1f, 1f, 0.28f), c);
                return c;
            });
        }

        /// <summary>横幅：一笔飞白浓墨，上下各一道渐隐金线。</summary>
        public static Texture2D Banner()
        {
            const int w = 1024, h = 160;
            return Paint(w, h, px =>
            {
                float u = Mathf.Abs(px.x / w * 2f - 1f), v = (px.y / h * 2f - 1f);
                float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, u));
                if (Stroke(Mathf.Abs(v) - 0.80f, 0.011f)) return Gold(0.9f, fade * fade);
                float bristle = Mathf.PerlinNoise(px.x * 0.006f, px.y * 0.22f);
                float dry = Mathf.Clamp01(1.25f - Mathf.InverseLerp(0.30f, 1f, u) * (0.75f + 1.1f * bristle));
                float edge = Mathf.Clamp01((0.70f + 0.10f * Fbm(px.x * 0.02f, 2f) - Mathf.Abs(v)) * 9f);
                return Alpha(Color.Lerp(Ink, InkDeep, Mathf.Abs(v)), 0.93f * dry * edge * Mathf.Clamp01((1f - u) * 5f));
            });
        }

        /// <summary>柔光圆，兼作斗气满时的光晕与扬尘。</summary>
        public static Texture2D SoftDot(string color, float strength)
        {
            const int n = 128;
            return Paint(n, n, px =>
            {
                float r = Vector2.Distance(px, new Vector2(n * 0.5f, n * 0.5f)) / (n * 0.5f);
                return Alpha(Hex(color), strength * Mathf.SmoothStep(0f, 1f, 1f - r));
            });
        }

        /// <summary>放射状笔触：长短粗细不一的尖锋从中心迸出。</summary>
        public static Texture2D Burst()
        {
            const int n = 256, rays = 18;
            return Paint(n, n, px =>
            {
                Vector2 p = (px - new Vector2(n * 0.5f, n * 0.5f)) / (n * 0.5f);
                float r = p.magnitude;
                float ang = (Mathf.Atan2(p.y, p.x) / (Mathf.PI * 2f) + 1f) * rays;
                int id = Mathf.RoundToInt(ang) % rays;
                float len = 0.55f + 0.43f * Mathf.PerlinNoise(id * 3.7f + 0.5f, 2.3f);
                float width = (0.20f + 0.26f * Mathf.PerlinNoise(id * 5.3f + 0.5f, 7.1f)) * (1f - r / len);
                float ray = Mathf.Clamp01((width - Mathf.Abs(ang - Mathf.Round(ang))) * r * 40f);
                float hollow = Mathf.SmoothStep(0f, 1f, (r - 0.10f) / 0.18f); // 中心留空，不糊住立绘
                return new Color(1f, 1f, 1f, r < len ? ray * hollow : 0f);
            });
        }

        /// <summary>「弱点」签条：两端收尖的深红墨底，上下金线。</summary>
        public static Texture2D WeakTag()
        {
            const int w = 416, h = 128;
            return Paint(w, h, px =>
            {
                Vector2 p = px - new Vector2(w * 0.5f, h * 0.5f);
                float d = Blade(new Vector2(p.y, p.x), 46f, 200f, 46f);
                if (d > 0f) return Color.clear;
                if (d > -4f) return Alpha(InkDeep, 0.95f);
                if (d > -8f) return Gold(0.55f + p.y / h);
                return Alpha(Color.Lerp(Hex("#3a0a10"), Hex("#a3202a"), 0.5f + p.y / 80f), 0.97f);
            });
        }

        /// <summary>屏幕边缘光：越靠边越亮，九宫格拉伸。</summary>
        public static Texture2D EdgeGlow()
        {
            const int n = 320;
            return Paint(n, n, px =>
            {
                float x = Mathf.Clamp01(1f - Mathf.Min(px.x, n - px.x) / 145f);
                float y = Mathf.Clamp01(1f - Mathf.Min(px.y, n - px.y) / 145f);
                return new Color(1f, 1f, 1f, 1f - (1f - x * x) * (1f - y * y));
            });
        }

        /// <summary>属性圆牌的细金环。</summary>
        public static Texture2D BadgeRing()
        {
            const int n = 96;
            return Paint(n, n, px =>
            {
                Vector2 p = (px - new Vector2(n * 0.5f, n * 0.5f)) / (n * 0.5f);
                float r = p.magnitude;
                if (r > 0.97f || r < 0.80f) return Color.clear;
                return r > 0.915f ? Gold(0.6f + 0.4f * p.y) : Alpha(InkDeep, 0.95f);
            });
        }

        /// <summary>两端渐隐的细线，中间双菱相扣。</summary>
        public static Texture2D Divider()
        {
            const int w = 640, h = 28;
            return Paint(w, h, px =>
            {
                Vector2 p = px - new Vector2(w * 0.5f, h * 0.5f);
                if (Stroke(Diamond(new Vector2(Mathf.Abs(p.x) - 7f, p.y), 10f), 1.2f)) return Gold(0.9f);
                if (Mathf.Abs(p.x) < 24f || Mathf.Abs(p.y) > 1.1f) return Color.clear;
                return Gold(0.6f, 1f - Mathf.Abs(p.x) / (w * 0.5f));
            });
        }
    }
}
