using System;
using UnityEngine;
using UnityEngine.UI;

namespace Fengshen
{
    /// <summary>
    /// 剧情对话框。人物台词用火焰纹边框（我方红、敌方蓝、其他绿），旁白用莲花框，系统用山林框。
    /// 说话人的立绘夹在底框和左下角前景纹样之间；立绘在右时整个框左右翻转。
    /// </summary>
    public class FengshenDialogueBox : MonoBehaviour
    {
        public enum Side { None, Left, Right }
        public enum Style { Ally, Enemy, Other, Narration, System }

        /// <summary>一种边框的图和排版；坐标以 1920 宽画面的左下角为原点。</summary>
        [Serializable]
        public class Frame
        {
            public Sprite back;
            public Sprite front;
            public Vector2 size;
            public float bottom;
            [Tooltip("文字范围：左、上、右、下")] public Vector4 text;
            [Tooltip("左侧有立绘时文字从这里开始")] public float textBesidePortrait;
            [Tooltip("名牌中心；宽为 0 表示没有名牌")] public Vector2 plate;
            public float plateWidth;
            public Vector2 mark;
        }

        [Header("层次：底框、说话人立绘、前景与文字")]
        public CanvasGroup back;
        public RectTransform speakerLayer;
        public CanvasGroup front;

        [Header("部件")]
        public Image panel;
        public Image rim;
        public Text nameText;
        public Text lineText;
        public RectTransform nextMark;

        [Header("边框：我方、敌方、其他、旁白、系统")]
        public Frame[] frames = new Frame[5];
        [Tooltip("旁白行数多时换成这个加高的")] public Frame narrationTall;

        [Header("台词字号；整句放不下时逐级缩小")]
        public int fontSize = 44;
        public int minFontSize = 28;
        public int nameSize = 43;

        private Vector2 _mark;

        public void Arrange(Style style, Side side, string speaker, string line)
        {
            Place(frames[(int)style], side, speaker);
            if (style == Style.Narration && !FitText(line, fontSize - 2))
            {
                Place(narrationTall, side, speaker);
            }
            FitText(line, minFontSize);
        }

        private void Place(Frame f, Side side, string speaker)
        {
            // 没有立绘时，敌方仍保持自己的朝向
            bool flip = side == Side.Right || side == Side.None && (f == frames[1] || f == frames[2]);
            float X(float x) => flip ? 1920f - x : x;

            foreach (var img in new[] { panel, rim })
            {
                img.rectTransform.sizeDelta = f.size;
                img.rectTransform.anchoredPosition = new Vector2(960f, f.bottom);
                img.rectTransform.localScale = new Vector3(flip ? -1f : 1f, 1f, 1f);
            }
            panel.sprite = f.back;
            rim.sprite = f.front;
            rim.enabled = f.front != null;

            float a = X(side == Side.None ? f.text.x : f.textBesidePortrait), b = X(f.text.z);
            var rt = lineText.rectTransform;
            rt.anchoredPosition = new Vector2(Mathf.Min(a, b), f.text.y);
            rt.sizeDelta = new Vector2(Mathf.Abs(b - a), f.text.y - f.text.w);
            _mark = new Vector2(flip && side == Side.Right ? X(f.textBesidePortrait) - 20f : X(f.mark.x), f.mark.y);

            bool named = f.plateWidth > 0f && !string.IsNullOrEmpty(speaker);
            nameText.gameObject.SetActive(named);
            if (!named) return;
            nameText.rectTransform.anchoredPosition = new Vector2(X(f.plate.x), f.plate.y);
            nameText.text = speaker;
            nameText.fontSize = nameSize;
            while (nameText.fontSize > 18 && nameText.preferredWidth > f.plateWidth) nameText.fontSize -= 2;
        }

        /// <summary>按整句定字号，打字过程中不再变化；返回是否放得下。</summary>
        private bool FitText(string line, int smallest)
        {
            lineText.text = line;
            for (lineText.fontSize = fontSize; ; lineText.fontSize -= 2)
            {
                if (lineText.preferredHeight <= lineText.rectTransform.rect.height) return true;
                if (lineText.fontSize - 2 < smallest) return false;
            }
        }

        public void ShowMark(bool on)
        {
            nextMark.gameObject.SetActive(on);
            if (on) nextMark.anchoredPosition = _mark + new Vector2(0f, Mathf.Sin(Time.time * 4f) * 4f);
        }
    }
}
