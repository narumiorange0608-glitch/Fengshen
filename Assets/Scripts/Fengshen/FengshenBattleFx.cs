using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Fengshen
{
    /// <summary>战斗特效：弱点命中提示、斗气光球、屏幕边缘闪光。所有等待按 Time.deltaTime 计时，暂停时一并停住。</summary>
    public class FengshenBattleFx : MonoBehaviour
    {
        public FengshenFuryGauge gauge;
        public Sprite softDot;     // 白色柔光点
        public Sprite burst;       // 白色放射笔触
        public Sprite weakTag;     // 弱点提示的墨底签条
        public Sprite badgeRing;
        public Sprite circle;
        public Sprite edgeGlow;    // 九宫格边缘光
        public Font titleFont;
        public Material glowMaterial;

        [Header("斗气特效时长（秒）")]
        public float bodyGlowSeconds = 0.4f;
        public float orbFlySeconds = 0.55f;
        public float spinSeconds = 0.6f;

        private const float GlowPeak = 0.45f; // 发光到这个比例时最亮，光球此刻离身

        private int _active;      // 进行中的斗气特效
        private int _orbsToGauge; // 还没飞到阴阳盘的光球
        private int _pendingGain; // 已飞到、还没计入斗气槽的斗气
        private bool _rising;

        private RectTransform Layer => (RectTransform)transform;

        /// <summary>斗气特效播放中，此时斗气槽的数值由特效推进。</summary>
        public bool FuryBusy => _active > 0;

        private static Color Bright(Side side) => GameConstants.Hex(side == Side.Player ? "#fff0c4" : "#e6f8ff");

        public void ResetAll()
        {
            StopAllCoroutines();
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
            _active = _orbsToGauge = _pendingGain = 0;
            _rising = false;
            gauge.ResetSpin();
        }

        // ---------- 斗气获取 ----------

        /// <summary>角色发光后放出光球：我方飞向阴阳盘，敌方飞向 enemyEdge 一侧的屏幕边缘。</summary>
        public void PlayGain(Side side, FengshenWorldUnit unit, Vector2 body, Vector2 enemyEdge, int amount, float delay)
        {
            _active++;
            if (side == Side.Player) _orbsToGauge++;
            StartCoroutine(GainRoutine(side, unit, body, enemyEdge, amount, delay));
        }

        private IEnumerator GainRoutine(Side side, FengshenWorldUnit unit, Vector2 body, Vector2 enemyEdge, int amount, float delay)
        {
            yield return Wait(delay);
            Glow(unit, side);
            yield return Wait(bodyGlowSeconds * GlowPeak);
            if (side == Side.Player)
            {
                yield return Orb(side, body, MedallionPos());
                _orbsToGauge--;
                _pendingGain += amount;
                if (!_rising) StartCoroutine(RiseRoutine());
            }
            else
            {
                Vector2 edge = EdgePoint(body, enemyEdge);
                yield return Orb(side, body, edge);
                yield return EdgeFlash(side, edge);
            }
            _active--;
        }

        /// <summary>同一批光球到齐后，阴阳盘顺时针转一圈，斗气槽再上升。</summary>
        private IEnumerator RiseRoutine()
        {
            _rising = true;
            _active++;
            while (_pendingGain > 0 || _orbsToGauge > 0)
            {
                while (_orbsToGauge > 0) yield return null;
                int amount = _pendingGain;
                _pendingGain = 0;
                yield return gauge.Spin(-360f, spinSeconds);
                gauge.Add(amount);
                yield return Wait(0.3f);
            }
            _active--;
            _rising = false;
        }

        // ---------- 斗气使用 ----------

        /// <summary>我方：阴阳盘逆转、斗气槽下降、光球飞向使用者；敌方：光球从屏幕边缘飞入。unit 为空表示军师，光球飞向屏幕下缘。</summary>
        public IEnumerator Spend(Side side, FengshenWorldUnit unit, Vector2 body, Vector2 enemyEdge, int amount)
        {
            _active++;
            return SpendRoutine(side, unit, body, enemyEdge, amount);
        }

        private IEnumerator SpendRoutine(Side side, FengshenWorldUnit unit, Vector2 body, Vector2 enemyEdge, int amount)
        {
            while (_active > 1) yield return null; // 先等获取的光球都入槽
            Vector2 from;
            if (side == Side.Player)
            {
                yield return gauge.Spin(360f, spinSeconds);
                gauge.Add(-amount);
                yield return Wait(0.3f);
                from = MedallionPos();
            }
            else
            {
                from = EdgePoint(body, enemyEdge);
                StartCoroutine(EdgeFlash(side, from));
                yield return Wait(0.18f);
            }

            if (unit != null)
            {
                yield return Orb(side, from, body);
                Glow(unit, side);
                yield return Wait(bodyGlowSeconds);
            }
            else
            {
                Vector2 edge = EdgePoint(Vector2.zero, Vector2.down);
                yield return Orb(side, from, edge);
                yield return EdgeFlash(side, edge);
            }
            _active--;
        }

        // ---------- 光球与闪光 ----------

        private void Glow(FengshenWorldUnit unit, Side side)
        {
            if (unit != null && unit.gameObject.activeInHierarchy)
                unit.PlayGlow(Bright(side), GameConstants.HpColor(side), glowMaterial, softDot, bodyGlowSeconds, GlowPeak);
        }

        private Vector2 MedallionPos() => Layer.InverseTransformPoint(gauge.taiji.position);

        private Vector2 EdgePoint(Vector2 near, Vector2 dir)
        {
            Vector2 half = Layer.rect.size * 0.5f;
            return dir.x != 0f ? new Vector2(half.x * dir.x, near.y) : new Vector2(near.x, half.y * dir.y);
        }

        private IEnumerator Orb(Side side, Vector2 from, Vector2 to)
        {
            const int tail = 12;
            Color color = GameConstants.HpColor(side);
            var root = Node("FuryOrb");
            var trail = new Image[tail];
            for (int i = tail - 1; i >= 0; i--)
            {
                float k = 1f - i / (float)tail;
                trail[i] = Dot(root, softDot, Color.Lerp(color, GameConstants.SpColor(side), k), 34f + 66f * k);
            }
            var halo = Dot(root, softDot, color, 190f);
            var body = Dot(root, softDot, GameConstants.SpColor(side), 104f);
            var core = Dot(root, circle, Bright(side), 34f);

            Vector2 dir = to - from;
            Vector2 bend = new Vector2(-dir.y, dir.x).normalized * Mathf.Min(150f, dir.magnitude * 0.22f);
            if (bend.y < 0f) bend = -bend; // 弧线一律朝上
            Vector2 control = (from + to) * 0.5f + bend;
            Vector2 At(float p)
            {
                p = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(p));
                return (1f - p) * (1f - p) * from + 2f * p * (1f - p) * control + p * p * to;
            }

            for (float t = 0f; t < orbFlySeconds; t += Time.deltaTime)
            {
                float p = t / orbFlySeconds;
                Vector2 pos = At(p);
                float swell = Mathf.Min(1f, 0.35f + p * 5f) * (1f + 0.08f * Mathf.Sin(t * 50f));
                foreach (var img in new[] { halo, body, core })
                {
                    img.rectTransform.anchoredPosition = pos;
                    img.rectTransform.localScale = Vector3.one * swell;
                }
                for (int i = 0; i < tail; i++)
                {
                    trail[i].rectTransform.anchoredPosition = At(p - (i + 1) * 0.026f);
                    trail[i].color = WithAlpha(trail[i].color, 0.85f * (1f - i / (float)tail));
                }
                yield return null;
            }
            Destroy(root.gameObject);
            StartCoroutine(Pop(to, side));
        }

        /// <summary>光球落点的一小圈迸光。</summary>
        private IEnumerator Pop(Vector2 pos, Side side)
        {
            var img = Dot(Layer, softDot, Bright(side), 150f);
            img.rectTransform.anchoredPosition = pos;
            for (float t = 0f; t < 0.25f; t += Time.deltaTime)
            {
                float p = t / 0.25f;
                img.rectTransform.localScale = Vector3.one * (0.6f + p);
                img.color = WithAlpha(img.color, 1f - p);
                yield return null;
            }
            Destroy(img.gameObject);
        }

        private IEnumerator EdgeFlash(Side side, Vector2 hit)
        {
            const float duration = 0.5f;
            var root = Node("EdgeFlash");
            root.SetAsFirstSibling();
            var frame = Dot(root, edgeGlow, GameConstants.HpColor(side), 0f);
            frame.type = Image.Type.Sliced;
            frame.rectTransform.anchorMin = Vector2.zero;
            frame.rectTransform.anchorMax = Vector2.one;
            frame.rectTransform.sizeDelta = Vector2.zero;
            var wide = Dot(root, softDot, GameConstants.HpColor(side), 760f);
            var hot = Dot(root, softDot, Bright(side), 340f);
            wide.rectTransform.anchoredPosition = hot.rectTransform.anchoredPosition = hit;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float p = t / duration;
                float a = p < 0.18f ? p / 0.18f : 1f - Mathf.SmoothStep(0f, 1f, (p - 0.18f) / 0.82f);
                frame.color = WithAlpha(frame.color, a);
                wide.color = WithAlpha(wide.color, a);
                hot.color = WithAlpha(hot.color, a);
                hot.rectTransform.localScale = Vector3.one * (0.8f + 0.5f * p);
                yield return null;
            }
            Destroy(root.gameObject);
        }

        // ---------- 弱点命中 ----------

        /// <summary>属性色笔触在身上炸开，「弱点」签条砸在头顶，伤害数字放大弹出。</summary>
        public void PlayWeakHit(Vector2 body, Vector2 head, ElementType element, string damage) =>
            StartCoroutine(WeakHitRoutine(body, head, element, damage));

        private IEnumerator WeakHitRoutine(Vector2 body, Vector2 head, ElementType element, string damage)
        {
            const float duration = 1.25f;
            const int sparkCount = 10;
            Color color = GameConstants.GetElementColor(element);
            var root = Node("WeakHit");

            var glow = Dot(root, softDot, color, 360f);
            var rays = Dot(root, burst, color, 380f);
            var raysCore = Dot(root, burst, GameConstants.Hex("#fff6dc"), 230f);
            foreach (var img in new[] { glow, rays, raysCore }) img.rectTransform.anchoredPosition = body;
            float turn = Random.Range(0f, 360f);
            var sparks = new Image[sparkCount];
            var sparkDirs = new Vector2[sparkCount];
            for (int i = 0; i < sparkCount; i++)
            {
                float ang = (i + Random.Range(-0.3f, 0.3f)) * Mathf.PI * 2f / sparkCount;
                sparkDirs[i] = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Random.Range(120f, 190f);
                sparks[i] = Dot(root, softDot, Color.Lerp(color, Color.white, 0.35f), Random.Range(20f, 34f));
            }

            var tag = Dot(root, weakTag, Color.white, 0f).rectTransform;
            tag.sizeDelta = new Vector2(208f, 64f);
            var tagGroup = tag.gameObject.AddComponent<CanvasGroup>();
            var badge = Dot(tag, circle, color, 42f);
            badge.rectTransform.anchoredPosition = new Vector2(-54f, 0f);
            Dot(badge.transform, badgeRing, Color.white, 50f);
            Label(badge.transform, GameConstants.GetElementLabel(element), 23, Color.white, 0f);
            Label(tag, "弱点", 36, GameConstants.Hex("#ffe9b0"), 0f).rectTransform.anchoredPosition = new Vector2(24f, 1f);

            var number = Label(root, damage, 58, GameConstants.Hex("#ffd84a"), 3f);
            var numberGroup = number.gameObject.AddComponent<CanvasGroup>();

            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float b = Mathf.Clamp01(t / 0.45f);
                float open = 1f - Mathf.Pow(1f - b, 3f);
                rays.rectTransform.localScale = Vector3.one * (0.35f + 0.8f * open);
                raysCore.rectTransform.localScale = Vector3.one * (0.3f + 0.75f * open);
                rays.rectTransform.localEulerAngles = raysCore.rectTransform.localEulerAngles = new Vector3(0f, 0f, turn + 14f * open);
                float fade = 1f - b * b;
                glow.color = WithAlpha(glow.color, 0.8f * fade);
                rays.color = WithAlpha(rays.color, fade);
                raysCore.color = WithAlpha(raysCore.color, fade);
                for (int i = 0; i < sparkCount; i++)
                {
                    sparks[i].rectTransform.anchoredPosition = body + sparkDirs[i] * open;
                    sparks[i].color = WithAlpha(sparks[i].color, fade);
                }

                float outro = Mathf.Clamp01((t - 0.95f) / (duration - 0.95f));
                tag.anchoredPosition = head + new Vector2(0f, 40f + 14f * outro);
                tag.localScale = Vector3.one * Slam(t / 0.2f, 2.1f);
                tagGroup.alpha = Mathf.Clamp01(t / 0.08f) * (1f - outro);

                float n = t - 0.08f;
                number.rectTransform.anchoredPosition = head + new Vector2(0f, -22f + 14f * outro);
                number.rectTransform.localScale = Vector3.one * Slam(n / 0.2f, 1.8f);
                numberGroup.alpha = Mathf.Clamp01(n / 0.06f) * (1f - outro);
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>从大砸到略小于原尺寸，再弹回 1。</summary>
        private static float Slam(float p, float from)
        {
            if (p >= 1f) return 1f;
            return p < 0.65f ? Mathf.Lerp(from, 0.9f, Mathf.Clamp01(p) / 0.65f) : Mathf.Lerp(0.9f, 1f, (p - 0.65f) / 0.35f);
        }

        // ---------- 小工具 ----------

        private static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null;
        }

        private static Color WithAlpha(Color c, float a) { c.a = a; return c; }

        private RectTransform Node(string nodeName)
        {
            var rt = (RectTransform)new GameObject(nodeName, typeof(RectTransform)).transform;
            rt.SetParent(transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero;
            return rt;
        }

        private static Image Dot(Transform parent, Sprite sprite, Color color, float size)
        {
            var go = new GameObject(sprite.name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            return img;
        }

        private Text Label(Transform parent, string text, int size, Color color, float outline)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = titleFont;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            if (outline > 0f)
            {
                var o = go.AddComponent<Outline>();
                o.effectColor = GameConstants.Hex("#4a0d08");
                o.effectDistance = new Vector2(outline, -outline);
            }
            return t;
        }
    }
}
