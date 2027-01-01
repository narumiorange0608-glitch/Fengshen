using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Fengshen
{
    /// <summary>点击角色后在其身旁弹出的小窗：数值、属性、弱点、射程与行动按钮。</summary>
    public class FengshenUnitPopup : MonoBehaviour
    {
        [Header("标题")]
        public RectTransform panel;
        public Text nameText;
        public Text sideText;
        public Button closeButton;

        [Header("敌我配色：我方朱红，敌方黛蓝")]
        public Image panelImage;
        public Image closeImage;
        public Sprite playerPanel;
        public Sprite enemyPanel;
        public Sprite playerTile;
        public Sprite enemyTile;

        [Header("详情（选目标/选落点时收起，避免挡住棋盘）")]
        public GameObject detailGroup;
        public Image hpFill;
        public Text hpText;
        public Image spFill;
        public Text spText;
        public Text atkText;
        public Image elementBadge;
        public Text elementText;
        public Image weaknessBadge;
        public Text weaknessText;
        public Text rangeText;
        public Text statusText;

        [Header("行动按钮")]
        public GameObject actionGroup;
        public Button btnMove;
        public Button[] skillButtons = new Button[3];
        public Text[] skillButtonTexts = new Text[3];
        public Button btnRebirth;
        public Text btnRebirthText;

        [Header("确认 / 取消")]
        public Text hintText;
        public GameObject confirmGroup;
        public Button btnConfirm;
        public Button btnCancel;

        private const float Margin = 16f;
        private const float TopReserve = 134f;    // 顶部斗气槽
        private const float ButtonReserve = 430f; // 右上角按钮

        public event Action CloseClicked;
        public event Action MoveClicked;
        public event Action<SkillDef> SkillClicked;
        public event Action RebirthClicked;
        public event Action ConfirmClicked;
        public event Action CancelClicked;

        private SkillDef[] _skills = { };

        private void Awake()
        {
            closeButton.onClick.AddListener(() => CloseClicked?.Invoke());
            btnMove.onClick.AddListener(() => MoveClicked?.Invoke());
            for (int i = 0; i < skillButtons.Length; i++)
            {
                int slot = i;
                skillButtons[i].onClick.AddListener(() => SkillClicked?.Invoke(_skills[slot]));
            }
            btnRebirth.onClick.AddListener(() => RebirthClicked?.Invoke());
            btnConfirm.onClick.AddListener(() => ConfirmClicked?.Invoke());
            btnCancel.onClick.AddListener(() => CancelClicked?.Invoke());
        }

        public void Hide() => gameObject.SetActive(false);

        public void Show(FengshenBoardEngine engine, UnitState unit)
        {
            gameObject.SetActive(true);
            var tpl = unit.Template;
            int atk = engine.GetAtkOf(unit);
            int targets = engine.GetTargets(unit).Count;

            bool mine = unit.Side == Side.Player;
            nameText.text = tpl.Name;
            sideText.text = mine ? "我方" : "敌方";
            sideText.color = GameConstants.Hex(mine ? "#ff9d80" : "#8fc7ff");

            panelImage.sprite = mine ? playerPanel : enemyPanel;
            closeImage.sprite = mine ? playerTile : enemyTile;
            hpFill.color = GameConstants.HpColor(unit.Side);
            spFill.color = GameConstants.SpColor(unit.Side);

            hpFill.fillAmount = Mathf.Clamp01(unit.Hp / (float)Mathf.Max(1, unit.MaxHp));
            hpText.text = $"{unit.Hp}/{unit.MaxHp}";
            spFill.fillAmount = Mathf.Clamp01(unit.Sp / (float)Mathf.Max(1, tpl.MaxSp));
            spText.text = $"{unit.Sp}/{tpl.MaxSp} <size=16><color=#c9bfb4>+{tpl.SpRegen}/回合</color></size>";
            atkText.text = atk > unit.BaseAtk ? $"<color=#ffd34d>{atk}</color>" : atk.ToString();
            SetBadge(elementBadge, elementText, tpl.Element);
            SetBadge(weaknessBadge, weaknessText, tpl.Weakness);

            _skills = tpl.Skills;
            string desc = tpl.RangeDesc;
            if (unit.Kind == UnitKind.Nezha)
                desc += $"\n<color=#f3ddaa>先锋压阵</color>\u00A0\u00A0所在列站满3人时攻击+{GameConstants.NezhaColumnBonus}";
            foreach (var skill in _skills) desc += $"\n<color=#f3ddaa>{skill.Name}</color>\u00A0\u00A0{skill.Desc}";
            rangeText.text = desc;

            var statuses = new List<string>();
            foreach (var s in unit.Statuses)
                statuses.Add(FengshenBoardEngine.StatusName(s.Key) + (s.Key != StatusKind.Exhausted ? $"（余{s.Value}回合）"
                    : unit.IsExhausted && engine.Turn == unit.Side ? "（本回合不能行动）" : "（下回合不能行动）"));
            statusText.text = string.Join("  ", statuses);
            statusText.gameObject.SetActive(statuses.Count > 0);

            bool canCommand = mine && engine.Turn == Side.Player && !engine.IsBusy && engine.Over == GameOverState.None;
            bool pending = canCommand && engine.PendingMove.HasValue;
            bool choosing = canCommand && (pending || engine.Mode != ActionMode.None);

            detailGroup.SetActive(!choosing);
            actionGroup.SetActive(canCommand && !choosing);
            confirmGroup.SetActive(choosing);
            btnConfirm.gameObject.SetActive(pending);

            if (canCommand && !choosing)
            {
                bool battle = !engine.IsPrep;
                btnMove.interactable = engine.IsPrep ||
                    (!unit.HasMoved && !unit.IsExhausted && !unit.Has(StatusKind.Rooted) && unit.Sp >= GameConstants.MoveSpCost);
                for (int i = 0; i < skillButtons.Length; i++)
                {
                    bool shown = battle && i < _skills.Length;
                    skillButtons[i].gameObject.SetActive(shown);
                    if (!shown) continue;
                    var skill = _skills[i];
                    skillButtons[i].interactable = engine.CanUseSkill(unit, skill);
                    skillButtonTexts[i].text = skill.HpCostRate > 0f
                        ? $"{skill.Name} {FengshenBoardEngine.HpCostOf(unit, skill)}命"
                        : $"{skill.Name} {skill.SpCost}灵";
                }
                btnRebirth.gameObject.SetActive(battle && (unit.HasMoved || unit.HasAttacked) && !unit.HasRebirthed);
                btnRebirth.interactable = engine.PlayerFury >= tpl.RebirthCost;
                btnRebirthText.text = $"再燃 {tpl.RebirthCost}斗气";
            }

            string hint = "";
            if (pending) hint = "移动到此处？";
            else if (choosing) hint = engine.Mode == ActionMode.Move ? "点击或拖到己方格子" : $"选择「{engine.AimingSkill.Name}」的目标";
            else if (canCommand && !engine.IsPrep)
                hint = unit.IsExhausted ? "力竭，本回合不能行动" : unit.HasAttacked ? "本回合已出手" : targets == 0 ? "射程内没有敌人" : $"射程内有 {targets} 个敌人";
            hintText.text = hint;
            hintText.gameObject.SetActive(hint.Length > 0);
        }

        /// <summary>贴着角色放置：优先朝战场外侧弹出以免挡住对手，外侧放不下时改朝内侧。</summary>
        public void PlaceBeside(RectTransform canvas, Vector2 unitLocalPos, float unitHalfWidth)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
            Vector2 size = panel.rect.size;
            Rect area = canvas.rect;
            const float sideReserve = Margin;

            float outward = unitLocalPos.x > 0f ? 1f : -1f;
            float room = area.xMax - sideReserve - Mathf.Abs(unitLocalPos.x) - unitHalfWidth;
            float direction = room >= size.x ? outward : -outward;
            float x = unitLocalPos.x + direction * (unitHalfWidth + size.x * 0.5f);
            x = Mathf.Clamp(x, area.xMin + sideReserve + size.x * 0.5f, area.xMax - sideReserve - size.x * 0.5f);
            float y = Mathf.Clamp(unitLocalPos.y, area.yMin + Margin + size.y * 0.5f, area.yMax - TopReserve - size.y * 0.5f);
            panel.anchoredPosition = new Vector2(x, y);
        }

        /// <summary>选落点时放到棋盘外：左侧有空位就贴在我方棋盘左边，否则（左右布阵占满画面）放到我方棋盘上方。</summary>
        public void PlaceOutside(RectTransform canvas, Rect playerBoard, Rect allBoards)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
            Vector2 size = panel.rect.size;
            Rect area = canvas.rect;
            float top = area.yMax - TopReserve - size.y * 0.5f;
            if (allBoards.xMin - area.xMin >= size.x + Margin * 2f)
            {
                float y = Mathf.Clamp(playerBoard.center.y, area.yMin + Margin + size.y * 0.5f, top);
                panel.anchoredPosition = new Vector2(allBoards.xMin - Margin - size.x * 0.5f, y);
            }
            else
            {
                float x = Mathf.Min(playerBoard.center.x, area.xMax - ButtonReserve - size.x * 0.5f);
                panel.anchoredPosition = new Vector2(x, top);
            }
        }

        private static void SetBadge(Image badge, Text label, ElementType element)
        {
            badge.color = GameConstants.GetElementColor(element);
            label.text = GameConstants.GetElementLabel(element);
        }
    }
}
