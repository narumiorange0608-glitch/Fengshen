using UnityEngine;

namespace Fengshen
{
    /// <summary>
    /// 事件场景里的小人。大小、阴影与战斗场景用同一套透视地面（FengshenBoardView）换算，
    /// 因此越靠近镜头越大，和棋盘上的角色一致。
    /// </summary>
    public class FengshenStoryActor : MonoBehaviour
    {
        public string characterId;
        public SpriteRenderer body;
        public SpriteRenderer groundShadow;
        public SpriteRenderer footShadowL;
        public SpriteRenderer footShadowR;
        [Tooltip("脚下阴影偏移，与战斗场景一致")] public Vector2 shadowOffset = new Vector2(0.05f, -0.015f);

        public StoryCharacter Character { get; private set; }
        public Vector2 Ground { get; private set; }
        public bool FacingLeft { get; set; }
        public bool Front { get; set; }
        public string Mood { get; set; } = "";
        public StoryPose Pose { get; private set; }

        /// <summary>身体离地高度（按近大远小前的世界单位）。</summary>
        public float Lift { get; set; }
        /// <summary>出招、受击时身体相对脚下的左右偏移，正数为面朝方向。</summary>
        public float Reach { get; set; }
        public float Alpha { get; set; } = 1f;
        public Color Flash { get; set; } = Color.white;

        private FengshenBoardView _ground;
        private FengshenStoryBackdrop _backdrop;
        private int _frame;

        public void Setup(StoryCharacter character, FengshenBoardView ground)
        {
            Character = character;
            _ground = ground;
        }

        public void Enter(FengshenStoryBackdrop backdrop) => _backdrop = backdrop;

        public void MoveTo(Vector2 ground) => Ground = ground;

        /// <summary>换动作；cycle 每增加 1 播完一轮。</summary>
        public void SetPose(string move, float cycle = 0f)
        {
            Pose = Character.Pose(move, Mood, Front ? "front" : "stand");
            _frame = Pose == null || Pose.frames.Length == 0 ? 0 : (int)(Mathf.Repeat(cycle, 1f) * Pose.frames.Length) % Pose.frames.Length;
        }

        public void SetIdle() => SetPose(Front ? "front" : "stand");

        /// <summary>按当前状态重画。</summary>
        public void Refresh()
        {
            if (Pose == null || _backdrop == null) return;
            Vector3 foot = _ground.ProjectGround(Ground.x, Ground.y, out float persp);
            transform.position = foot;
            float dir = FacingLeft ? -1f : 1f;
            Vector3 bodyFoot = foot + new Vector3(Reach * dir, Lift, 0f) * persp;
            int order = _backdrop.OrderAt(foot.y);

            float standard = _ground.hBaseUnitHeight * persp * Character.heightMultiplier;
            float height = standard * Pose.height;
            body.sprite = Pose.frames[_frame];
            body.flipX = FacingLeft && Pose.move != "front";
            Color tint = _backdrop.actorTint * Flash;
            tint.a = Alpha;
            body.color = tint;
            body.sortingOrder = order + 2;
            FengshenWorldCell.FitSpriteByHeightFootAligned(body, height, bodyFoot, Pose.footprint);

            // 大阴影的宽度取站姿双脚跨度，跑动时不会忽大忽小；倒地时取整个身体
            StoryPose basis = Pose.move == "down" ? Pose : Character.Pose(Front ? "front" : "stand", Mood);
            Rect r = basis.frames[0].rect;
            float width = standard * basis.height * r.width / r.height * basis.footprint.Span * (Pose.move == "down" ? 1.1f : Character.shadowWidthScale);
            float air = 1f / (1f + Mathf.Max(0f, Lift) * 0.6f);
            groundShadow.transform.position = foot + new Vector3(shadowOffset.x + Reach * dir, shadowOffset.y, 0f) * persp;
            groundShadow.transform.localScale = new Vector3(width * air, width * 0.56f * air, 1f);
            groundShadow.sortingOrder = order;
            Tint(groundShadow, 0.6f * Alpha * air);

            PlaceFootShadow(footShadowL, Pose.footprint.left, Pose.footprint.leftWidth, order + 1);
            PlaceFootShadow(footShadowR, Pose.footprint.right, Pose.footprint.rightWidth, order + 1);
        }

        private void PlaceFootShadow(SpriteRenderer shadow, Vector2 foot, float footWidth, int order)
        {
            shadow.enabled = Pose.feetOnGround && Lift < 0.02f;
            if (!shadow.enabled) return;
            Sprite sprite = body.sprite;
            float s = body.transform.localScale.x;
            Vector2 local = Footprint.ToLocal(sprite, foot, body.flipX) * s;
            float w = footWidth * sprite.rect.width / sprite.pixelsPerUnit * s * 1.8f;
            float h = w * 0.42f;
            shadow.transform.position = body.transform.position + new Vector3(local.x, local.y + h * 0.12f, 0f);
            shadow.transform.localScale = new Vector3(w, h * 2f, 1f); // 阴影贴图本身是 2:1
            shadow.sortingOrder = order;
            Tint(shadow, Alpha);
        }

        private void Tint(SpriteRenderer shadow, float alpha)
        {
            Color c = _backdrop.shadowTint;
            c.a *= alpha;
            shadow.color = c;
        }
    }
}
