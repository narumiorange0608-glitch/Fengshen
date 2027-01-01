using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Fengshen
{
    /// <summary>点击阴阳盘后弹出的窗口：发动必杀与军师移阵。</summary>
    public class FengshenSkillPopup : MonoBehaviour
    {
        private static readonly BoardLayout[] Layouts =
            { BoardLayout.Left, BoardLayout.Right, BoardLayout.Up, BoardLayout.Down };

        public Button closeButton;
        public Button[] ultButtons = new Button[3];
        public Text[] ultNames = new Text[3];
        public Text[] ultDescs = new Text[3];
        public Image[] ultCards = new Image[3];
        public CanvasGroup[] ultGroups = new CanvasGroup[3];
        public Text[] ultCasters = new Text[3];
        public Text ultHint;

        [Header("军师技能")]
        public Text strategistHint;
        public Button[] layoutButtons = new Button[4];

        public event Action CloseClicked;
        public event Action<int> UltClicked;            // 施放者 Id
        public event Action<BoardLayout> LayoutClicked;

        private readonly int[] _casterIds = new int[3];

        private void Awake()
        {
            closeButton.onClick.AddListener(() => CloseClicked?.Invoke());
            for (int i = 0; i < ultButtons.Length; i++)
            {
                int slot = i;
                ultButtons[i].onClick.AddListener(() => UltClicked?.Invoke(_casterIds[slot]));
            }
            for (int i = 0; i < layoutButtons.Length; i++)
            {
                var layout = Layouts[i];
                layoutButtons[i].onClick.AddListener(() => LayoutClicked?.Invoke(layout));
            }
        }

        public void Hide() => gameObject.SetActive(false);

        public void Show(FengshenBoardEngine engine)
        {
            gameObject.SetActive(true);
            bool full = engine.PlayerFury >= GameConstants.MaxFury;
            bool canCast = full && !engine.IsPrep && !engine.IsBusy && engine.Turn == Side.Player &&
                           engine.Over == GameOverState.None && !engine.PendingMove.HasValue;

            // 同类角色的必杀相同，只列一次
            var seen = new HashSet<UnitKind>();
            int slot = 0;
            foreach (var u in engine.Units)
            {
                if (slot >= ultButtons.Length) break;
                var ult = u.Template.Ult;
                if (u.Side != Side.Player || ult == null || u.IsExhausted || !seen.Add(u.Kind)) continue;

                _casterIds[slot] = u.Id;
                ultButtons[slot].gameObject.SetActive(true);
                ultButtons[slot].interactable = canCast;
                ultGroups[slot].alpha = canCast ? 1f : 0.85f;
                var silk = CardColor(ult.Element);
                ultCards[slot].color = canCast ? silk : Color.Lerp(silk, new Color(0.32f, 0.15f, 0.17f), 0.45f);
                ultNames[slot].text = string.Join("\n", ult.Name.ToCharArray()); // 竖排
                ultCasters[slot].text = u.Template.Name;
                string element = ult.Element != ElementType.None ? $" · {GameConstants.GetElementLabel(ult.Element)}" : "";
                string extra = u.Kind == UnitKind.JinXia ? "\n我方+30命+20灵"
                    : u.Kind == UnitKind.JiaDing ? "\n我方+25灵" : "";
                ultDescs[slot].text = $"全体伤害{element}\n<size=31>{ult.Damage}</size><size=15>{extra}</size>";
                slot++;
            }
            for (; slot < ultButtons.Length; slot++) ultButtons[slot].gameObject.SetActive(false);

            ultHint.text = full ? "斗气已满，选择一式发动"
                : $"斗气满 {GameConstants.MaxFury} 方可发动";

            strategistHint.text = engine.IsPrep ? "战前移阵不耗斗气"
                : engine.LayoutUsedThisTurn ? "本回合已移阵"
                : $"每回合一次，耗 {GameConstants.LayoutFuryCost} 斗气";
            for (int i = 0; i < layoutButtons.Length; i++)
                layoutButtons[i].interactable = engine.CanChangeLayout() && engine.Layout != Layouts[i];
        }

        /// <summary>签条缎色：比属性色更沉静，适合大面积铺陈。</summary>
        private static Color CardColor(ElementType element)
        {
            switch (element)
            {
                case ElementType.Fire: return GameConstants.Hex("#f0563a");
                case ElementType.Wind: return GameConstants.Hex("#2fb5a8");
                case ElementType.Water: return GameConstants.Hex("#3f8df0");
                case ElementType.Light: return GameConstants.Hex("#e6ae45");
                case ElementType.Dark: return GameConstants.Hex("#7d55c7");
                case ElementType.Earth: return GameConstants.Hex("#b98549");
                default: return GameConstants.Hex("#7480cf");
            }
        }
    }
}
