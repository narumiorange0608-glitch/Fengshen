using UnityEngine;
using UnityEngine.UI;

namespace Fengshen
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class FengshenUIFactory
    {
        private static Font _cachedFont;
        private static Sprite _stripeSprite;
        private static Sprite _circleSprite;
        private static Sprite _roundedRectSprite;
        private static Sprite _dashedBorderSprite;
        private static Sprite _solidBorderSprite;
        private static Sprite _playerFuryGrad;
        private static Sprite _enemyFuryGrad;

        public static Font GetChineseFont()
        {
            if (_cachedFont != null) return _cachedFont;
            var candidates = new[] { "Microsoft YaHei", "Noto Sans SC", "SimHei", "DengXian", "Arial" };
            _cachedFont = Font.CreateDynamicFontFromOSFont(candidates, 24);
            if (_cachedFont == null)
                _cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return _cachedFont;
        }

        public static Sprite GetStripeSprite()
        {
            if (_stripeSprite != null) return _stripeSprite;
            const int size = 24;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Point
            };
            var cA = new Color(0.90f, 0.22f, 0.21f, 0.42f);
            var cB = new Color(0.90f, 0.22f, 0.21f, 0.14f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int mod = (x + y) % 12;
                    tex.SetPixel(x, y, mod < 5 ? cA : cB);
                }
            }
            tex.Apply();
            _stripeSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _stripeSprite;
        }

        public static Sprite GetCircleSprite()
        {
            if (_circleSprite != null) return _circleSprite;
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear
            };
            float center = (size - 1) * 0.5f;
            float r = center - 1f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                    float a = Mathf.Clamp01(r - d + 0.8f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            _circleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _circleSprite;
        }

        public static Sprite GetRoundedRectSprite()
        {
            if (_roundedRectSprite != null) return _roundedRectSprite;
            const int size = 32;
            const float radius = 6f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear
            };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x - (size - 1) * 0.5f) - ((size - 1) * 0.5f - radius));
                    float dy = Mathf.Max(0f, Mathf.Abs(y - (size - 1) * 0.5f) - ((size - 1) * 0.5f - radius));
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(radius - dist + 0.6f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            _roundedRectSprite = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(8, 8, 8, 8)
            );
            return _roundedRectSprite;
        }

        public static Sprite GetSolidBorderSprite()
        {
            if (_solidBorderSprite != null) return _solidBorderSprite;
            const int size = 32;
            const int thickness = 4;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point
            };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool onEdge = x < thickness || x >= size - thickness || y < thickness || y >= size - thickness;
                    tex.SetPixel(x, y, onEdge ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            _solidBorderSprite = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(6, 6, 6, 6)
            );
            return _solidBorderSprite;
        }

        public static Sprite GetDashedBorderSprite()
        {
            if (_dashedBorderSprite != null) return _dashedBorderSprite;
            const int size = 48;
            const int thickness = 4;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point
            };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool onTop = y >= size - thickness;
                    bool onBottom = y < thickness;
                    bool onLeft = x < thickness;
                    bool onRight = x >= size - thickness;
                    bool draw = false;
                    if (onTop || onBottom) draw = ((x / 6) % 2 == 0);
                    else if (onLeft || onRight) draw = ((y / 6) % 2 == 0);
                    tex.SetPixel(x, y, draw ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            _dashedBorderSprite = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(6, 6, 6, 6)
            );
            return _dashedBorderSprite;
        }

        public static Sprite GetGradientSprite(bool isEnemy)
        {
            if (isEnemy && _enemyFuryGrad != null) return _enemyFuryGrad;
            if (!isEnemy && _playerFuryGrad != null) return _playerFuryGrad;

            const int w = 64;
            var tex = new Texture2D(w, 2, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            Color c0 = isEnemy ? GameConstants.Hex("#8a5cd6") : GameConstants.Hex("#ff9d2e");
            Color c1 = GameConstants.Hex("#e8412f");
            for (int x = 0; x < w; x++)
            {
                float t = x / (float)(w - 1);
                var c = Color.Lerp(c0, c1, t);
                tex.SetPixel(x, 0, c);
                tex.SetPixel(x, 1, c);
            }
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, w, 2), new Vector2(0.5f, 0.5f), 100f);
            if (isEnemy) _enemyFuryGrad = sp;
            else _playerFuryGrad = sp;
            return sp;
        }

        public static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        public static void Stretch(RectTransform rt, float left = 0, float right = 0, float top = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        public static Image CreateImage(string name, Transform parent, Color color, Sprite sprite = null)
        {
            var rt = CreateRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.sprite = sprite;
            img.raycastTarget = false;
            return img;
        }

        public static Text CreateText(string name, Transform parent, string text, int fontSize, Color color,
            TextAnchor align = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
        {
            var rt = CreateRect(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = GetChineseFont();
            t.text = text;
            t.fontSize = fontSize;
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        public static Button CreateButton(string name, Transform parent, string label, int fontSize,
            Color bgColor, Color textColor, Color borderColor, out Text labelText, out Image bgImage, out Outline borderOutline)
        {
            var rt = CreateRect(name, parent);
            bgImage = rt.gameObject.AddComponent<Image>();
            bgImage.sprite = GetRoundedRectSprite();
            bgImage.type = Image.Type.Sliced;
            bgImage.color = bgColor;
            bgImage.raycastTarget = true;

            borderOutline = rt.gameObject.AddComponent<Outline>();
            borderOutline.effectColor = borderColor;
            borderOutline.effectDistance = new Vector2(1.5f, -1.5f);

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bgImage;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.96f, 0.88f, 1f);
            colors.pressedColor = new Color(0.85f, 0.80f, 0.72f, 1f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.45f);
            btn.colors = colors;

            labelText = CreateText("Label", rt, label, fontSize, textColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(labelText.rectTransform, 8, 8, 2, 2);
            return btn;
        }
    }
}
