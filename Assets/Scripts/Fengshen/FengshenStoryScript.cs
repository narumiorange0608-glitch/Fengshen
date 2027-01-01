using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fengshen
{
    public enum StoryOp { Say, Narrate, Choice, Branch, Portrait, Act, Background, Illustration, Effect, Sound, Wait, SetFlag, Goto, None }

    /// <summary>
    /// 一个事件场景的剧本。由菜单「Tools/Fengshen/导入剧本」从 Story/剧本数据.json 生成，
    /// 重新导入会整份覆盖，所以台词和站位请在剧本编辑器里改。
    /// </summary>
    public class FengshenStoryScript : ScriptableObject
    {
        public string title;
        [Tooltip("开场背景，对应场景里 FengshenStoryBackdrop 的 id")] public string background;
        [Tooltip("演完后进入的 Unity 场景；空 = 到此结束")] public string nextScene;
        public List<StoryCharacter> characters = new List<StoryCharacter>();
        public List<StoryEvent> events = new List<StoryEvent>();

        public StoryCharacter Find(string id) => characters.Find(c => c.id == id);
    }

    [Serializable]
    public class StoryCharacter
    {
        public string id;
        public string name;
        [Tooltip("ally 我方红，enemy 敌方蓝，其余青绿")] public string side;
        [Tooltip("立绘默认站位")] public string slot;
        [Tooltip("身高系数，与战斗场景一致")] public float heightMultiplier = 1f;
        public float shadowWidthScale = 1.35f;
        public List<StoryPortrait> portraits = new List<StoryPortrait>();
        public List<StoryPose> poses = new List<StoryPose>();

        /// <summary>选中的表情；没有就用第一张。</summary>
        public StoryPortrait Portrait(string pic) =>
            portraits.Find(p => p.id == pic) ?? (portraits.Count > 0 ? portraits[0] : null);

        /// <summary>找某动作、某表情的帧；没有就退到同动作的其他表情，再退到 fallback、站立。</summary>
        public StoryPose Pose(string move, string mood, string fallback = "stand")
        {
            foreach (string m in new[] { move, fallback, "stand" })
            {
                if (string.IsNullOrEmpty(m)) continue;
                var found = poses.Find(p => (p.move == m || p.moveId == m) && p.mood == mood) ??
                            poses.Find(p => p.move == m || p.moveId == m);
                if (found != null) return found;
            }
            return poses.Count > 0 ? poses[0] : null;
        }
    }

    [Serializable]
    public class StoryPortrait
    {
        public string id;
        public string name;
        public Sprite sprite;
        public bool flip;
    }

    /// <summary>某个动作在某个表情下的一组帧。原图一律朝右。</summary>
    [Serializable]
    public class StoryPose
    {
        public string name;
        public string moveId;
        [Tooltip("stand / front / run / walk / attack / down，自定义动作为空")] public string move;
        public string mood;
        public Sprite[] frames;
        [Tooltip("整张图相对该角色标准站立高度的倍数")] public float height = 1f;
        public Footprint footprint;
        [Tooltip("双脚着地，需要每只脚的接触阴影")] public bool feetOnGround;
    }

    [Serializable]
    public class StoryChoice
    {
        public string text;
        public StoryCondition condition = new StoryCondition();
        public int target;
    }

    [Serializable]
    public class StoryCondition
    {
        [Tooltip("空 = 无条件")] public string flag;
        public string compare = "=";
        public string value;
    }

    [Serializable]
    public class StoryEvent
    {
        [Tooltip("在剧本编辑器里是第几条")] public string number;
        public StoryOp op;
        [Tooltip("和上一条同时开始")] public bool sync;
        [Tooltip("动作的具体种类，沿用编辑器里的叫法")] public string action;
        public string character;
        [Tooltip("临时改用的称呼")] public string alias;
        [TextArea(1, 6)] public string text;
        [Tooltip("旁白放在画面中央")] public bool centered;
        [Tooltip("系统提示，用山林框")] public bool system;
        public string pic;
        public string slot;
        public bool hidePortrait;
        [Tooltip("脚底在背景图上的位置，百分比，左上角为原点")] public Vector2 position;
        [Tooltip("右 / 左 / 正面，画面上实际看到的朝向")] public string facing;
        public string mood;
        public string move;
        public string note;
        public string background;
        public Sprite image;
        [Tooltip("完整显示图片，不裁切")] public bool wholeImage;
        public string stay;
        public string transition;
        public float seconds;
        public float hold;
        public AudioClip clip;
        public StoryCondition condition = new StoryCondition();
        public List<StoryChoice> choices = new List<StoryChoice>();
        [Tooltip("跳到第几条（从 0 数）；-1 = 剧本结束")] public int target = -1;
        public int elseTarget = -1;
        [Tooltip("跳到别的 Unity 场景")] public string scene;
    }
}
