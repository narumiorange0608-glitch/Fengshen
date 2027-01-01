using System.Collections;
using UnityEngine;

namespace Fengshen
{
    public class FengshenWorldUnit : MonoBehaviour
    {
        [Header("角色基础配置（可直接在此修改数值与站位）")]
        public UnitKind kind;
        public Side side;
        [Range(0, 5)] public int startX;
        [Range(0, 2)] public int startY;

        [Header("立绘（两张图须为同一绘制比例，正面沿用侧面的缩放）")]
        [Tooltip("左右布阵：侧面，原图朝右")]
        public UnitPose sidePose;
        [Tooltip("上下布阵：正面")]
        public UnitPose frontPose;
        [Tooltip("奔跑循环：侧面，原图朝右。轴心在脚下，像素密度已按侧面立绘的大小换算")]
        public Sprite[] runFrames;

        [Header("透视与脚下阴影微调")]
        [Tooltip("立绘脚掌相对格点脚位的微调（米）")]
        public float feetYOffset = 0f;
        [Tooltip("立绘身高系数（例如夜叉/蟹将可略高更威武）")]
        public float heightMultiplier = 1.0f;
        [Tooltip("脚下大阴影的宽度，相对双脚跨度的倍数")]
        public float shadowWidthScale = 1.35f;
        [Tooltip("脚下阴影偏移（契合背景左上/上方光源）")]
        public Vector2 shadowOffset = new Vector2(0.04f, -0.015f);

        [Header("战斗数值（Play时自动读取）")]
        public string displayName;
        public int maxHp = 100;
        public int baseAtk = 10;
        public int maxSp = 100;
        public int spRegen = 15;
        public ElementType attackElement = ElementType.None;
        public ElementType weakness = ElementType.None;
        public int idleFuryGain = 10;
        public int killFuryGain = 15;
        public int rebirthCost = 20;

        [Header("必杀技")]
        public string ultName;
        public int ultDamage;
        public ElementType ultElement = ElementType.None;
        [TextArea(2, 4)] public string rangeDescription;

        [Header("子物件引用（编辑器中可见可改）")]
        public SpriteRenderer bodyRenderer;
        public SpriteRenderer groundShadowRenderer;
        public SpriteRenderer leftFootShadowRenderer;
        public SpriteRenderer rightFootShadowRenderer;
        public Transform hpBarRoot;
        public SpriteRenderer hpBgRenderer;
        public SpriteRenderer hpFillRenderer;
        public Transform spBarRoot;
        public SpriteRenderer spBgRenderer;
        public SpriteRenderer spFillRenderer;

        private Coroutine _hitCoroutine;
        private Coroutine _glowCoroutine;
        private SpriteRenderer _glowBody; // 罩在立绘上的纯色剪影
        private SpriteRenderer _glowAura; // 身后的光晕

        /// <summary>当前立绘的双脚落点。</summary>
        public Footprint CurrentFootprint { get; private set; }

        /// <summary>当前立绘高度相对标准角色高度的倍数。</summary>
        public float CurrentHeightFactor { get; private set; } = 1f;

        /// <summary>指定布阵下的朝向：左右布阵面向对手，上下布阵一律正面。</summary>
        public static UnitFacing FacingFor(Side side, BoardLayout layout)
        {
            if (layout == BoardLayout.Up || layout == BoardLayout.Down) return UnitFacing.Front;
            return (side == Side.Player) == (layout == BoardLayout.Left) ? UnitFacing.Right : UnitFacing.Left;
        }

        public UnitSpawnConfig BuildSpawnConfig()
        {
            var defaultTpl = UnitDatabase.Get(kind);
            var tpl = new UnitTemplate
            {
                Kind = kind,
                Name = string.IsNullOrEmpty(displayName) ? defaultTpl.Name : displayName,
                Skills = defaultTpl.Skills,
                MaxSp = Mathf.Max(1, maxSp),
                SpRegen = Mathf.Max(0, spRegen),
                MaxHp = Mathf.Max(1, maxHp),
                Atk = Mathf.Max(0, baseAtk),
                Element = attackElement,
                Weakness = weakness,
                IdleFuryGain = Mathf.Max(0, idleFuryGain),
                KillFuryGain = Mathf.Max(0, killFuryGain),
                RebirthCost = Mathf.Max(0, rebirthCost),
                Ult = string.IsNullOrEmpty(ultName) ? defaultTpl.Ult : new UltimateDef(ultName, ultDamage, ultElement),
                RangeDesc = string.IsNullOrEmpty(rangeDescription) ? defaultTpl.RangeDesc : rangeDescription,
                RawRangeCheck = defaultTpl.RawRangeCheck
            };

            return new UnitSpawnConfig
            {
                SceneObjectName = gameObject.name,
                Kind = kind,
                Side = side,
                StartX = startX,
                StartY = startY,
                Template = tpl
            };
        }

        public void SyncVisualToQuad(CellQuad quad, float baseUnitHeight, UnitState state, UnitFacing facing)
        {
            if (state == null || state.Hp <= 0)
            {
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);

            // 角色脚底落在透视格子中偏下位置（更有立体站立感）
            Vector3 footPos = quad.LerpBilinear(0.5f, 0.64f);
            float perspScale = quad.PerspectiveScale;
            UnitPose pose = facing == UnitFacing.Front ? frontPose : sidePose;
            Footprint footprint = pose.footprint;
            CurrentFootprint = footprint;
            CurrentHeightFactor = heightMultiplier * pose.sprite.rect.height / sidePose.sprite.rect.height;
            float targetH = baseUnitHeight * perspScale * CurrentHeightFactor;
            transform.position = new Vector3(footPos.x, footPos.y, 0f);

            // 深度排序：前排遮挡后排，阴影在身体下方
            int depthBand = Mathf.RoundToInt(quad.DepthV * 24f); // 0..24
            int baseOrder = 40 + depthBand * 2; // 始终高于所有阴影（12..37）

            // 1. 脚下扁平柔和接触阴影（随透视近大远小，偏移契合光源）
            if (groundShadowRenderer != null)
            {
                float shW = targetH * pose.sprite.rect.width / pose.sprite.rect.height * footprint.Span * shadowWidthScale;
                float shH = shW * 0.28f * 2f; // 目标高宽比 0.28；阴影贴图本身是 2:1，故乘 2
                groundShadowRenderer.transform.position = new Vector3(
                    footPos.x + shadowOffset.x * perspScale,
                    footPos.y + shadowOffset.y * perspScale,
                    0f);
                groundShadowRenderer.transform.localScale = new Vector3(shW, shH, 1f);
                groundShadowRenderer.sortingOrder = 12 + depthBand;
            }

            // 2. 角色立绘（脚掌严格对齐 footPos，挺拔立在 3D 透视地面上！）
            if (bodyRenderer != null)
            {
                bodyRenderer.transform.localRotation = Quaternion.identity;
                bodyRenderer.sprite = pose.sprite;
                bodyRenderer.flipX = facing == UnitFacing.Left;
                bodyRenderer.color = Color.white;
                bodyRenderer.sortingOrder = baseOrder;
                FengshenWorldCell.FitSpriteByHeightFootAligned(
                    bodyRenderer,
                    targetH,
                    new Vector3(footPos.x, footPos.y + feetYOffset * perspScale, 0f),
                    footprint);

                // 每只脚各一块接触阴影，位置取自立绘实际脚掌
                PlaceFootShadow(leftFootShadowRenderer, footprint.left, footprint.leftWidth, 13 + depthBand);
                PlaceFootShadow(rightFootShadowRenderer, footprint.right, footprint.rightWidth, 13 + depthBand);
            }

            // 3. 脚下的灵力条与血条：墨底金边、两端收尖，随透视缩放
            float hpRatio = (float)state.Hp / Mathf.Max(1, state.MaxHp);
            float spRatio = (float)state.Sp / Mathf.Max(1, state.Template.MaxSp);
            PlaceBar(spBarRoot, spBgRenderer, spFillRenderer, -0.140f, 0.125f, 0.056f, spRatio,
                GameConstants.SpColor(state.Side), perspScale, baseOrder);
            PlaceBar(hpBarRoot, hpBgRenderer, hpFillRenderer, -0.300f, 0.190f, 0.094f, hpRatio,
                GameConstants.HpColor(state.Side), perspScale, baseOrder);
        }

        private static void PlaceBar(Transform root, SpriteRenderer back, SpriteRenderer fill,
            float y, float height, float fillHeight, float ratio, Color color, float perspScale, int baseOrder)
        {
            if (root == null || back == null || fill == null) return;
            const float width = 1.12f;
            const float fillWidth = 0.98f;
            ratio = Mathf.Clamp01(ratio);

            root.localPosition = new Vector3(0f, y * perspScale, 0f);
            root.localScale = new Vector3(perspScale, perspScale, 1f);

            back.transform.localPosition = Vector3.zero;
            back.transform.localScale = Vector3.one;
            back.size = new Vector2(width, height);
            back.sortingOrder = baseOrder + 3;

            // 只要没见底就留一小截，避免残血看上去像空条
            float w = ratio > 0f ? Mathf.Max(fillWidth * ratio, 0.06f) : 0f;
            fill.enabled = w > 0.001f;
            fill.transform.localPosition = new Vector3((w - fillWidth) * 0.5f, 0f, -0.01f);
            fill.transform.localScale = Vector3.one;
            fill.size = new Vector2(Mathf.Max(w, 0.001f), fillHeight);
            fill.color = color;
            fill.sortingOrder = baseOrder + 4;
        }

        /// <summary>换成奔跑帧，cycle 每增加 1 播完一轮。需在 SyncVisualToQuad（侧面朝向）之后调用。</summary>
        public void ApplyRunPose(float cycle, float perspScale)
        {
            if (bodyRenderer == null || runFrames == null || runFrames.Length == 0) return;
            bodyRenderer.sprite = runFrames[(int)(Mathf.Repeat(cycle, 1f) * runFrames.Length) % runFrames.Length];
            bodyRenderer.transform.position = transform.position + new Vector3(0f, feetYOffset * perspScale, 0f);
            leftFootShadowRenderer.enabled = rightFootShadowRenderer.enabled = false; // 双脚离地，只留身下的大阴影
        }

        private void PlaceFootShadow(SpriteRenderer shadow, Vector2 foot, float footWidth, int sortingOrder)
        {
            if (shadow == null || bodyRenderer.sprite == null) return;
            shadow.enabled = true;
            Sprite sprite = bodyRenderer.sprite;
            float s = bodyRenderer.transform.localScale.x;
            Vector2 local = Footprint.ToLocal(sprite, foot, bodyRenderer.flipX) * s;
            float w = footWidth * sprite.rect.width / sprite.pixelsPerUnit * s * 1.8f;
            float h = w * 0.42f;
            Vector3 bodyPos = bodyRenderer.transform.position;
            // 略微上移，让脚底踩在阴影中间而不是上沿
            shadow.transform.position = new Vector3(bodyPos.x + local.x, bodyPos.y + local.y + h * 0.12f, 0f);
            shadow.transform.localScale = new Vector3(w, h * 2f, 1f); // 阴影贴图本身是 2:1
            shadow.sortingOrder = sortingOrder;
        }

        public Vector3 GetHeadWorldPosition(float perspScale, float baseUnitHeight)
        {
            return transform.position + new Vector3(0f, baseUnitHeight * perspScale * heightMultiplier * 0.9f, 0f);
        }

        /// <summary>全身发光一瞬，在 peak（0–1）处最亮。</summary>
        public void PlayGlow(Color bright, Color aura, Material silhouette, Sprite auraSprite, float seconds, float peak)
        {
            if (_glowBody == null)
            {
                _glowBody = new GameObject("GlowBody").AddComponent<SpriteRenderer>();
                _glowBody.sharedMaterial = silhouette;
                _glowAura = new GameObject("GlowAura").AddComponent<SpriteRenderer>();
                _glowAura.sprite = auraSprite;
                _glowBody.transform.SetParent(bodyRenderer.transform, false);
                _glowAura.transform.SetParent(bodyRenderer.transform, false);
            }
            if (_glowCoroutine != null) StopCoroutine(_glowCoroutine);
            _glowCoroutine = StartCoroutine(GlowRoutine(bright, aura, seconds, peak));
        }

        private IEnumerator GlowRoutine(Color bright, Color aura, float seconds, float peak)
        {
            _glowBody.enabled = _glowAura.enabled = true;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float p = t / seconds;
                float a = p < peak ? p / peak : 1f - (p - peak) / (1f - peak);
                var body = bodyRenderer.sprite.bounds;
                _glowBody.sprite = bodyRenderer.sprite;
                _glowBody.flipX = bodyRenderer.flipX;
                _glowBody.sortingOrder = bodyRenderer.sortingOrder + 1;
                _glowBody.color = new Color(bright.r, bright.g, bright.b, a * 0.9f);
                _glowAura.sortingOrder = bodyRenderer.sortingOrder - 1;
                _glowAura.color = new Color(aura.r, aura.g, aura.b, a);
                float size = body.size.y * 1.7f / _glowAura.sprite.bounds.size.y;
                _glowAura.transform.localPosition = body.center;
                _glowAura.transform.localScale = new Vector3(size, size, 1f);
                yield return null;
            }
            HideGlow();
        }

        private void HideGlow()
        {
            if (_glowBody != null) _glowBody.enabled = _glowAura.enabled = false;
            _glowCoroutine = null;
        }

        private void OnDisable() => HideGlow();

        public void PlayHitFlash()
        {
            if (!gameObject.activeInHierarchy || bodyRenderer == null) return;
            if (_hitCoroutine != null) StopCoroutine(_hitCoroutine);
            _hitCoroutine = StartCoroutine(HitFlashRoutine());
        }

        private IEnumerator HitFlashRoutine()
        {
            Vector3 origLocalPos = bodyRenderer.transform.localPosition;
            float elapsed = 0f;
            const float duration = 0.4f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float p = elapsed / duration;
                float shake = Mathf.Sin(p * Mathf.PI * 4f) * 0.09f;
                bodyRenderer.transform.localPosition = origLocalPos + new Vector3(shake, 0f, 0f);
                bodyRenderer.color = p < 0.75f ? new Color(1f, 0.76f, 0.70f, 1f) : Color.white;
                yield return null;
            }
            bodyRenderer.transform.localPosition = origLocalPos;
            bodyRenderer.color = Color.white;
            _hitCoroutine = null;
        }
    }
}
