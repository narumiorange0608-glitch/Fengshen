using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Fengshen
{
    /// <summary>一次斗气增减，供特效使用。</summary>
    public sealed class FuryEvent
    {
        public Side Side;
        public string SceneObjectName; // 获得或使用斗气的角色
        public int Amount;
    }

    public sealed class ActionResult
    {
        public bool Executed;
        public float PauseDuration;
        public bool CallEnemyNext;
        public string BannerText;
        public bool IsEnemyBanner;
        public List<FloatingTextEvent> FloatingTexts = new List<FloatingTextEvent>();
        public FuryEvent FurySpend; // 先于行动效果发生
        public List<FuryEvent> FuryGains = new List<FuryEvent>();
    }

    public sealed class FengshenBoardEngine
    {
        public List<UnitState> Units { get; private set; } = new List<UnitState>();
        public int PlayerFury { get; private set; }
        public int EnemyFury { get; private set; }
        public BoardLayout Layout { get; private set; }
        public bool LayoutUsedThisTurn { get; private set; } // ly
        public bool IsPrep { get; private set; }
        public PendingMove? PendingMove { get; private set; }
        public Side Turn { get; private set; }
        public int? SelectedUnitId { get; set; }
        public ActionMode Mode { get; set; }
        public SkillDef AimingSkill { get; private set; } // 仅在 Mode 为 SkillTarget 时有意义
        public bool IsBusy { get; set; }
        public GameOverState Over { get; private set; }
        public int TurnNumber { get; private set; }
        public string LogText { get; private set; }

        private int _nextId;

        public void Reset(List<UnitSpawnConfig> spawnConfigs = null, BoardLayout initialLayout = BoardLayout.Left)
        {
            _nextId = 0;
            Units = new List<UnitState>();

            if (spawnConfigs != null && spawnConfigs.Count > 0)
            {
                foreach (var cfg in spawnConfigs)
                {
                    var tpl = cfg.Template ?? UnitDatabase.Get(cfg.Kind);
                    Units.Add(new UnitState
                    {
                        Id = _nextId++,
                        SceneObjectName = cfg.SceneObjectName,
                        Kind = cfg.Kind,
                        Side = cfg.Side,
                        X = cfg.StartX,
                        Y = cfg.StartY,
                        Hp = tpl.MaxHp,
                        MaxHp = tpl.MaxHp,
                        BaseAtk = tpl.Atk,
                        Sp = tpl.MaxSp,
                        TemplateOverride = tpl
                    });
                }
            }
            else
            {
                AddInitial(UnitKind.Nezha, Side.Player, 2, 1);
                AddInitial(UnitKind.JinXia, Side.Player, 1, 0);
                AddInitial(UnitKind.JiaDing, Side.Player, 2, 0);
                AddInitial(UnitKind.JiaDing, Side.Player, 2, 2);
                AddInitial(UnitKind.JiaDing, Side.Player, 1, 1);

                AddInitial(UnitKind.XiaBing, Side.Enemy, 3, 0);
                AddInitial(UnitKind.XiaBing, Side.Enemy, 3, 2);
                AddInitial(UnitKind.XieJiang, Side.Enemy, 3, 1);
                AddInitial(UnitKind.XieJiang, Side.Enemy, 4, 2);
                AddInitial(UnitKind.YeCha, Side.Enemy, 4, 0);
            }

            PlayerFury = 0;
            EnemyFury = 0;
            Layout = initialLayout;
            LayoutUsedThisTurn = false;
            IsPrep = true;
            PendingMove = null;
            Turn = Side.Player;
            SelectedUnitId = null;
            Mode = ActionMode.None;
            IsBusy = false;
            Over = GameOverState.None;
            TurnNumber = 1;
            LogText = "战前准备：点击任意棋子查看状态与攻击范围，选中己方棋子后点「移动」可免费调整站位。准备好后点「开始战斗」。每个棋子每回合可各移动一次、攻击一次，全部行动完后点「结束回合」。技能属性命中敌人弱点时伤害×1.5并积攒斗气；斗气满100可点阴阳盘发动必杀。";
        }

        private void AddInitial(UnitKind kind, Side side, int x, int y)
        {
            var tpl = UnitDatabase.Get(kind);
            Units.Add(new UnitState
            {
                Id = _nextId++,
                Kind = kind,
                Side = side,
                X = x,
                Y = y,
                Hp = tpl.MaxHp,
                MaxHp = tpl.MaxHp,
                BaseAtk = tpl.Atk,
                Sp = tpl.MaxSp
            });
        }

        public UnitState GetUnit(int? id)
        {
            if (!id.HasValue) return null;
            for (int i = 0; i < Units.Count; i++)
            {
                if (Units[i].Id == id.Value) return Units[i];
            }
            return null;
        }

        public UnitState GetAt(int x, int y)
        {
            for (int i = 0; i < Units.Count; i++)
            {
                if (Units[i].X == x && Units[i].Y == y) return Units[i];
            }
            return null;
        }

        public UnitState GetSelectedForDisplay()
        {
            var s0 = GetUnit(SelectedUnitId);
            if (s0 != null && PendingMove.HasValue && PendingMove.Value.UnitId == s0.Id)
            {
                return s0.CloneAt(PendingMove.Value.TargetX, PendingMove.Value.TargetY);
            }
            return s0;
        }

        public int GetAtkOf(UnitState u)
        {
            if (u == null) return 0;
            int atk = u.BaseAtk;
            if (u.Kind == UnitKind.Nezha)
            {
                bool fullCol = true;
                for (int y = 0; y < 3; y++)
                {
                    if (y != u.Y && GetAt(u.X, y) == null)
                    {
                        fullCol = false;
                        break;
                    }
                }
                if (fullCol) atk += GameConstants.NezhaColumnBonus;
            }
            if (u.Has(StatusKind.AtkUp)) atk = Mathf.RoundToInt(atk * (1f + GameConstants.AtkUpRate));
            return atk;
        }

        public List<UnitState> GetTargets(UnitState u)
        {
            var result = new List<UnitState>();
            if (u == null) return result;
            for (int i = 0; i < Units.Count; i++)
            {
                var t = Units[i];
                if (t.Side != u.Side && BoardMath.InAnyRange(u, t.Pos, Layout))
                    result.Add(t);
            }
            return result;
        }

        /// <summary>技能此刻能作用到的单位；单体技能返回全部可选目标。</summary>
        public List<UnitState> GetSkillTargets(UnitState u, SkillDef skill)
        {
            if (u == null || skill == null) return new List<UnitState>();
            switch (skill.Target)
            {
                case SkillTarget.OneInRange:
                case SkillTarget.AllInRange:
                    return Units.Where(t => t.Side != u.Side && BoardMath.InRange(u.Kind, skill, u.Pos, t.Pos, Layout)).ToList();
                case SkillTarget.OneEnemy:
                    return Units.Where(t => t.Side != u.Side &&
                        (!skill.PullsToFront || BoardMath.FrontCell(t.Pos, Layout) != t.Pos)).ToList();
                case SkillTarget.AllEnemies:
                    return Units.Where(t => t.Side != u.Side).ToList();
                case SkillTarget.AllyCross:
                    return Units.Where(t => t.Side == u.Side && (t.X == u.X || t.Y == u.Y)).ToList();
                default:
                    return Units.Where(t => t.Id == u.Id).ToList();
            }
        }

        public static int HpCostOf(UnitState u, SkillDef skill) => Mathf.RoundToInt(u.MaxHp * skill.HpCostRate);

        public bool CanUseSkill(UnitState u, SkillDef skill)
        {
            if (u.IsExhausted || (u.HasAttacked && !skill.FreeAction)) return false;
            if (u.Sp < skill.SpCost || (skill.HpCostRate > 0f && u.Hp <= HpCostOf(u, skill))) return false;
            if (skill.Target == SkillTarget.Self && skill.Status.HasValue && u.Has(skill.Status.Value)) return false; // 效果不叠加
            return GetSkillTargets(u, skill).Count > 0;
        }

        /// <summary>对某目标的伤害，已计入增攻、弱点与降防。</summary>
        public int GetSkillDamage(UnitState attacker, SkillDef skill, UnitState target)
        {
            int raw = Mathf.Max(1, Mathf.RoundToInt(GetAtkOf(attacker) * skill.Power));
            return WithDefDown(target, BoardMath.CalcDamage(raw, BoardMath.HitsWeakness(skill.Elements, target.Template.Weakness)));
        }

        /// <summary>当前瞄准的技能（未瞄准时为任一伤害技能）能否命中目标弱点。</summary>
        public bool CanHitWeakness(UnitState attacker, UnitState target)
        {
            if (Mode == ActionMode.SkillTarget)
                return AimingSkill.Power > 0f && BoardMath.HitsWeakness(AimingSkill.Elements, target.Template.Weakness);
            return attacker.Template.Skills.Any(s => s.Power > 0f && BoardMath.HitsWeakness(s.Elements, target.Template.Weakness));
        }

        private static int WithDefDown(UnitState target, int damage) =>
            target.Has(StatusKind.DefDown) ? Mathf.CeilToInt(damage * (1f + GameConstants.DefDownRate)) : damage;

        public bool CanChangeLayout()
        {
            if (Turn != Side.Player || IsBusy || Over != GameOverState.None || PendingMove.HasValue)
                return false;
            return IsPrep || (!LayoutUsedThisTurn && PlayerFury >= GameConstants.LayoutFuryCost);
        }

        public bool TrySetLayout(BoardLayout newLayout)
        {
            if (newLayout == Layout || !CanChangeLayout()) return false;
            if (!IsPrep)
            {
                PlayerFury -= GameConstants.LayoutFuryCost;
                LayoutUsedThisTurn = true;
            }
            Layout = newLayout;
            Mode = ActionMode.None;
            LogText = $"军师移阵！我方棋盘移到了敌方棋盘的{GameConstants.GetLayoutLabel(newLayout)}侧，各棋子的攻击范围按新的相对位置重新计算。";
            return true;
        }

        public void StartBattle()
        {
            if (!IsPrep || Over != GameOverState.None) return;
            IsPrep = false;
            PendingMove = null;
            SelectedUnitId = null;
            Mode = ActionMode.None;
            LogText = "战斗开始！你先手。";
        }

        public void ToggleMoveMode()
        {
            var s = GetUnit(SelectedUnitId);
            if (s == null || s.Side != Side.Player || Turn != Side.Player || IsBusy || Over != GameOverState.None)
                return;
            Mode = Mode == ActionMode.Move ? ActionMode.None : ActionMode.Move;
        }

        /// <summary>我方点下技能按钮：单体技能进入选目标，其余立即施放。</summary>
        public ActionResult UseSkill(SkillDef skill)
        {
            var s = GetUnit(SelectedUnitId);
            if (s == null || s.Side != Side.Player || IsPrep || IsBusy || PendingMove.HasValue ||
                Turn != Side.Player || Over != GameOverState.None || !CanUseSkill(s, skill))
                return new ActionResult();

            if (!skill.NeedsAim) return ExecuteSkill(s, skill, GetSkillTargets(s, skill));
            Mode = ActionMode.SkillTarget;
            AimingSkill = skill;
            LogText = $"选择「{skill.Name}」的目标。";
            return new ActionResult();
        }

        public ActionResult HandleCellTap(int x, int y)
        {
            var res = new ActionResult();
            if (Over != GameOverState.None || IsBusy || Turn != Side.Player)
                return res;

            var clickedUnit = GetAt(x, y);
            var selected = GetUnit(SelectedUnitId);

            if (Mode == ActionMode.SkillTarget)
            {
                if (clickedUnit != null && GetSkillTargets(selected, AimingSkill).Contains(clickedUnit))
                    return ExecuteSkill(selected, AimingSkill, new List<UnitState> { clickedUnit });
                Mode = ActionMode.None;
            }

            if (clickedUnit != null)
            {
                SelectedUnitId = (SelectedUnitId == clickedUnit.Id) ? (int?)null : clickedUnit.Id;
                if (Mode == ActionMode.Move) Mode = ActionMode.None;
            }
            else if (selected != null && selected.Side == Side.Player && x <= 2 && Mode == ActionMode.Move)
            {
                AskMove(selected, x, y);
            }

            res.Executed = true;
            return res;
        }

        public void AskMove(UnitState u, int x, int y)
        {
            if (u == null || x > 2 || x < 0 || y < 0 || y > 2) return;
            if (u.X == x && u.Y == y)
            {
                PendingMove = null;
                return;
            }
            if (IsPrep)
            {
                var other = GetAt(x, y);
                if (other != null)
                {
                    other.X = u.X;
                    other.Y = u.Y;
                }
                u.X = x;
                u.Y = y;
                SelectedUnitId = u.Id;
                Mode = ActionMode.None;
                LogText = "已调整站位。";
                return;
            }
            if (u.IsExhausted)
            {
                PendingMove = null;
                LogText = "该棋子力竭，本回合不能行动。";
                return;
            }
            if (u.HasMoved)
            {
                PendingMove = null;
                LogText = "该棋子本回合已移动过。";
                return;
            }
            if (u.Sp < GameConstants.MoveSpCost)
            {
                PendingMove = null;
                LogText = "SP不足，无法移动。";
                return;
            }
            if (u.Has(StatusKind.Rooted) || IsRootedAt(x, y))
            {
                PendingMove = null;
                LogText = "被定身的棋子无法移动或换位。";
                return;
            }
            PendingMove = new PendingMove { UnitId = u.Id, TargetX = x, TargetY = y };
            SelectedUnitId = u.Id;
            Mode = ActionMode.Move;
        }

        private bool IsRootedAt(int x, int y)
        {
            var other = GetAt(x, y);
            return other != null && other.Has(StatusKind.Rooted);
        }

        public void ConfirmMove()
        {
            if (!PendingMove.HasValue) return;
            var pm = PendingMove.Value;
            var u = GetUnit(pm.UnitId);
            PendingMove = null;
            if (u == null) return;
            ExecuteMove(u, pm.TargetX, pm.TargetY);
        }

        public void CancelMove()
        {
            PendingMove = null;
            Mode = ActionMode.None;
            LogText = "已取消移动。";
        }

        public ActionResult ExecuteMove(UnitState u, int x, int y)
        {
            var res = new ActionResult { Executed = true };
            if (u.X == x && u.Y == y) return res;
            if (u.HasMoved)
            {
                LogText = "该棋子本回合已移动过。";
                return res;
            }
            if (u.Side == Side.Player && u.Sp < GameConstants.MoveSpCost)
            {
                LogText = "SP不足，无法移动。";
                return res;
            }
            var other = GetAt(x, y);
            SwapInto(u, x, y);
            u.HasMoved = true;
            u.Sp -= GameConstants.MoveSpCost;

            string sideName = u.Side == Side.Player ? "你" : "敌方";
            string swapText = other != null ? $"，与{other.Template.Name}交换了位置" : "";
            LogText = $"{sideName}移动了{u.Template.Name}{swapText}。";

            if (u.Side == Side.Player)
            {
                SelectedUnitId = u.Id;
                Mode = ActionMode.None;
            }
            else
            {
                SelectedUnitId = null;
                res.PauseDuration = 0.8f;
                res.CallEnemyNext = true;
            }
            return res;
        }

        private void GainFury(UnitState u, int amount, ActionResult res)
        {
            bool mine = u.Side == Side.Player;
            int gained = Mathf.Min(amount, GameConstants.MaxFury - (mine ? PlayerFury : EnemyFury));
            if (gained <= 0) return;
            if (mine) PlayerFury += gained;
            else EnemyFury += gained;
            res.FuryGains.Add(new FuryEvent { Side = u.Side, SceneObjectName = u.SceneObjectName, Amount = gained });
        }

        private void SpendFury(UnitState u, int amount, ActionResult res)
        {
            if (u.Side == Side.Player) PlayerFury -= amount;
            else EnemyFury -= amount;
            res.FurySpend = new FuryEvent { Side = u.Side, SceneObjectName = u.SceneObjectName, Amount = amount };
        }

        public ActionResult TryRebirth()
        {
            var s = GetUnit(SelectedUnitId);
            if (s == null || s.Side != Side.Player || !(s.HasMoved || s.HasAttacked) || s.HasRebirthed ||
                PlayerFury < s.Template.RebirthCost || PendingMove.HasValue || IsPrep || IsBusy || Turn != Side.Player || Over != GameOverState.None)
                return new ActionResult();

            var res = new ActionResult { Executed = true, PauseDuration = 0.1f };
            SpendFury(s, s.Template.RebirthCost, res);
            IsBusy = true;
            s.HasMoved = false;
            s.HasAttacked = false;
            s.HasRebirthed = true;
            Mode = ActionMode.None;
            LogText = $"{s.Template.Name}斗气再燃！本回合可以再移动并攻击一次。";
            return res;
        }

        public ActionResult ExecutePlayerUltimate()
        {
            var res = new ActionResult();
            var s = GetUnit(SelectedUnitId);
            if (s == null || s.Side != Side.Player || s.IsExhausted || PlayerFury < GameConstants.MaxFury || s.Template.Ult == null ||
                PendingMove.HasValue || IsPrep || IsBusy || Turn != Side.Player || Over != GameOverState.None)
                return res;

            var ult = s.Template.Ult;
            var targets = Units.Where(t => t.Side == Side.Enemy).ToList();
            SpendFury(s, PlayerFury, res);
            IsBusy = true;
            Mode = ActionMode.None;

            int weakHits = 0;
            var dead = new List<UnitState>();
            foreach (var t in targets)
            {
                bool isWeak = BoardMath.HitsWeakness(new[] { ult.Element }, t.Template.Weakness);
                int dmg = WithDefDown(t, BoardMath.CalcDamage(ult.Damage, isWeak));
                if (isWeak) weakHits++;
                t.Hp -= dmg;
                if (t.Hp <= 0) dead.Add(t);

                res.FloatingTexts.Add(new FloatingTextEvent
                {
                    X = t.X,
                    Y = t.Y,
                    Text = $"-{dmg}",
                    IsWeakness = isWeak,
                    WeakElement = t.Template.Weakness,
                    TriggerHitFlash = true
                });
            }

            if (s.Kind == UnitKind.JinXia)
            {
                foreach (var u in Units)
                {
                    if (u.Side == Side.Player)
                    {
                        u.Hp = Mathf.Min(u.MaxHp, u.Hp + 30);
                        u.Sp = Mathf.Min(u.Template.MaxSp, u.Sp + 20);
                    }
                }
            }
            else if (s.Kind == UnitKind.JiaDing)
            {
                foreach (var u in Units)
                {
                    if (u.Side == Side.Player)
                    {
                        u.Sp = Mathf.Min(u.Template.MaxSp, u.Sp + 25);
                    }
                }
            }

            int killGain = dead.Sum(d => d.Template.KillFuryGain);
            GainFury(s, weakHits * GameConstants.FuryOnWeakness + killGain, res);
            Units.RemoveAll(t => t.Hp <= 0);

            string weakStr = weakHits > 0 ? "（命中弱点！）" : "";
            string deadStr = dead.Count > 0 ? $"，{string.Join("、", dead.Select(d => d.Template.Name))}倒下了！" : "。";
            LogText = $"必杀！{s.Template.Name}发动「{ult.Name}」，全体敌人受到伤害{weakStr}{deadStr}";

            res.Executed = true;
            res.BannerText = $"必杀·{ult.Name}";
            res.IsEnemyBanner = false;
            res.PauseDuration = 1.3f;
            return res;
        }

        private ActionResult ExecuteSkill(UnitState caster, SkillDef skill, List<UnitState> targets)
        {
            var res = new ActionResult { Executed = true };
            caster.Sp -= skill.SpCost;
            int hpCost = HpCostOf(caster, skill);
            caster.Hp -= hpCost;
            if (!skill.FreeAction) caster.HasAttacked = true;
            if (skill.ExhaustsCaster) caster.Statuses[StatusKind.Exhausted] = 2; // 本回合结束减为 1，下回合生效
            res.FloatingTexts.Add(new FloatingTextEvent { X = caster.X, Y = caster.Y, Text = skill.Name, IsNote = true });

            int weakHits = 0;
            var dead = new List<UnitState>();
            foreach (var t in targets)
            {
                if (skill.HitRate < 1f && UnityEngine.Random.value >= skill.HitRate)
                {
                    res.FloatingTexts.Add(new FloatingTextEvent { X = t.X, Y = t.Y, Text = "未中" });
                    continue;
                }

                var parts = new List<string>();
                var fx = new FloatingTextEvent();
                if (hpCost > 0) parts.Add($"-{hpCost}"); // 目前只有自身增益会耗血
                if (skill.Power > 0f)
                {
                    int dmg = GetSkillDamage(caster, skill, t);
                    fx.IsWeakness = BoardMath.HitsWeakness(skill.Elements, t.Template.Weakness);
                    fx.TriggerHitFlash = true;
                    if (fx.IsWeakness)
                    {
                        weakHits++;
                        fx.WeakElement = t.Template.Weakness;
                    }
                    t.Hp -= dmg;
                    if (t.Hp <= 0) dead.Add(t);
                    parts.Add($"-{dmg}");
                }
                if (skill.Heals)
                {
                    int heal = Mathf.RoundToInt(t.MaxHp * GameConstants.HealRate);
                    t.Hp = Mathf.Min(t.MaxHp, t.Hp + heal);
                    t.Sp = Mathf.Min(t.Template.MaxSp, t.Sp + GameConstants.HealSp);
                    fx.IsHeal = true;
                    parts.Add($"+{heal}");
                }
                if (skill.Status.HasValue && t.Hp > 0)
                {
                    t.Statuses[skill.Status.Value] = skill.StatusTurns;
                    parts.Add(StatusName(skill.Status.Value));
                }
                if (skill.PullsToFront)
                {
                    var front = BoardMath.FrontCell(t.Pos, Layout);
                    SwapInto(t, front.x, front.y);
                    parts.Add("换位");
                }
                fx.X = t.X;
                fx.Y = t.Y;
                fx.Text = string.Join(" ", parts);
                res.FloatingTexts.Add(fx);
            }

            int killGain = dead.Sum(d => d.Template.KillFuryGain);
            GainFury(caster, killGain + (caster.Side == Side.Player ? weakHits * GameConstants.FuryOnWeakness : 0), res);

            Units.RemoveAll(t => t.Hp <= 0);

            string sidePrefix = caster.Side == Side.Player ? "你的" : "敌方的";
            string deadStr = dead.Count > 0 ? $"，{string.Join("、", dead.Select(d => d.Template.Name))}倒下了！" : "。";
            LogText = $"{sidePrefix}{caster.Template.Name}对{string.Join("、", targets.Select(t => t.Template.Name))}施展「{skill.Name}」{deadStr}";

            SelectedUnitId = caster.Side == Side.Player ? (int?)caster.Id : null;
            Mode = ActionMode.None;
            IsBusy = true;

            res.PauseDuration = 0.8f;
            res.CallEnemyNext = caster.Side == Side.Enemy;
            return res;
        }

        public static string StatusName(StatusKind status)
        {
            switch (status)
            {
                case StatusKind.Rooted: return "定身";
                case StatusKind.AtkUp: return "增攻";
                case StatusKind.DefDown: return "降防";
                case StatusKind.Exhausted: return "力竭";
                default: return "中毒";
            }
        }

        private void SwapInto(UnitState u, int x, int y)
        {
            var other = GetAt(x, y);
            if (other != null)
            {
                other.X = u.X;
                other.Y = u.Y;
            }
            u.X = x;
            u.Y = y;
        }

        public void CheckVictoryAndFinishPause(bool wasEnemyStep)
        {
            if (!Units.Any(u => u.Side == Side.Enemy))
            {
                Over = GameOverState.Win;
                IsBusy = true;
                return;
            }
            if (!Units.Any(u => u.Side == Side.Player))
            {
                Over = GameOverState.Lose;
                IsBusy = true;
                return;
            }
            if (!wasEnemyStep)
            {
                IsBusy = false;
            }
        }

        public ActionResult EndPlayerTurn()
        {
            if (Turn != Side.Player || IsBusy || IsPrep || PendingMove.HasValue || Over != GameOverState.None)
                return new ActionResult();

            var res = new ActionResult { Executed = true };
            foreach (var u in Units)
            {
                if (u.Side == Side.Player && !u.IsExhausted && !(u.HasMoved || u.HasAttacked || u.HasRebirthed))
                    GainFury(u, u.Template.IdleFuryGain, res);
            }
            int gain = res.FuryGains.Sum(g => g.Amount);
            LogText = "你结束了回合" + (gain > 0 ? $"，未行动的棋子积攒了{gain}点斗气。" : "。");
            SelectedUnitId = null;
            Mode = ActionMode.None;
            EndTurnInternal(Side.Player, res);
            return res;
        }

        private void EndTurnInternal(Side side, ActionResult res)
        {
            if (!Units.Any(u => u.Side == Side.Enemy))
            {
                Over = GameOverState.Win;
                IsBusy = true;
                return;
            }
            if (!Units.Any(u => u.Side == Side.Player))
            {
                Over = GameOverState.Lose;
                IsBusy = true;
                return;
            }

            // 状态在承受者自己的回合结束时减一
            foreach (var u in Units)
            {
                if (u.Side != side) continue;
                foreach (var status in u.Statuses.Keys.ToList())
                    if (--u.Statuses[status] <= 0) u.Statuses.Remove(status);
            }

            if (side == Side.Player)
            {
                Turn = Side.Enemy;
                IsBusy = true;
                SelectedUnitId = null;
                Mode = ActionMode.None;
            }
            else
            {
                Turn = Side.Player;
                IsBusy = false;
                TurnNumber++;
                LayoutUsedThisTurn = false;
            }

            foreach (var u in Units)
            {
                if (u.Side != Turn) continue;
                u.HasMoved = false;
                u.HasAttacked = false;
                u.HasRebirthed = false;
                u.Sp = Mathf.Min(u.Template.MaxSp, u.Sp + u.Template.SpRegen);
                if (u.IsExhausted)
                    res.FloatingTexts.Add(new FloatingTextEvent { X = u.X, Y = u.Y, Text = StatusName(StatusKind.Exhausted), IsNote = true });
                if (!u.Has(StatusKind.Poison) || u.Hp <= 1) continue;
                int loss = Mathf.Min(PoisonDamage(u), u.Hp - 1);
                u.Hp -= loss;
                res.FloatingTexts.Add(new FloatingTextEvent { X = u.X, Y = u.Y, Text = $"中毒 -{loss}", TriggerHitFlash = true });
            }
        }

        private static int PoisonDamage(UnitState u) => Mathf.Max(1, Mathf.RoundToInt(u.MaxHp * GameConstants.PoisonRate));

        private struct EnemyCandidate
        {
            public float Score;
            public Func<ActionResult> Run;
        }

        public ActionResult ExecuteEnemyStep()
        {
            var enemies = Units.Where(u => u.Side == Side.Enemy).ToList();
            var players = Units.Where(u => u.Side == Side.Player).ToList();

            if (enemies.Count == 0 || players.Count == 0)
            {
                var ended = new ActionResult();
                EndTurnInternal(Side.Enemy, ended);
                return ended;
            }

            if (EnemyFury >= GameConstants.MaxFury)
            {
                var caster = enemies.Where(u => !u.IsExhausted).OrderByDescending(u => u.Template.Ult.Damage).FirstOrDefault();
                int d = caster?.Template.Ult.Damage ?? 0;
                if (caster != null && (players.Count >= 2 || players.Any(p => p.Hp <= d)))
                {
                    return ExecuteEnemyUltimate(caster);
                }
            }

            float EvalTargetValue(UnitState t, int d)
            {
                return Mathf.Min(t.Hp, d) + (t.Hp <= d ? 60 + t.Template.KillFuryGain * 2 : 0) + t.Template.KillFuryGain * 0.8f;
            }

            // 一个伤害技能对一组目标的价值：命中率、中毒的后续扣血都折算进去
            float SkillValue(UnitState u, SkillDef skill, IEnumerable<UnitState> targets)
            {
                float Value(UnitState t)
                {
                    float v = EvalTargetValue(t, GetSkillDamage(u, skill, t));
                    if (skill.Status == StatusKind.Poison && !t.Has(StatusKind.Poison))
                        v += PoisonDamage(t) * skill.StatusTurns * 0.8f;
                    return v * skill.HitRate;
                }
                var values = targets.Select(Value).ToList();
                if (values.Count == 0) return 0f;
                float extraCost = (skill.SpCost - 20) * 0.3f;
                return (skill.NeedsAim ? values.Max() : values.Sum()) - extraCost;
            }

            // 站在 (x, y) 时，力竭类或普通伤害技能中最好的一次出手
            float BestHit(UnitState u, int x, int y, bool exhausting)
            {
                var vPos = new Vector2Int(x, y);
                float best = 0f;
                foreach (var skill in u.Template.Skills)
                    if (skill.Power > 0f && skill.ExhaustsCaster == exhausting)
                        best = Mathf.Max(best, SkillValue(u, skill, players.Where(t => BoardMath.InRange(u.Kind, skill, vPos, t.Pos, Layout))));
                return best;
            }

            // 站在 (x, y) 时最好的一次出手；力竭类技能要扣掉下回合少打的那一次普通出手
            float Opportunity(UnitState u, int x, int y)
            {
                if (u.IsExhausted) return 0f;
                float normal = BestHit(u, x, y, false);
                return Mathf.Max(normal, BestHit(u, x, y, true) - normal);
            }

            // 把目标拽到前列后，其他还没出手的同伴能多打出多少
            float PullValue(UnitState caster, UnitState target)
            {
                float TeamValue() => enemies.Where(e => e != caster && !e.HasAttacked && e.Sp >= CheapestSkill(e)).Sum(e => Opportunity(e, e.X, e.Y));
                float before = TeamValue();
                var from = target.Pos;
                var front = BoardMath.FrontCell(from, Layout);
                SwapInto(target, front.x, front.y);
                float after = TeamValue();
                SwapInto(target, from.x, from.y);
                return (after - before) * 0.8f;
            }

            float Danger(UnitState u, int x, int y)
            {
                float sum = 0;
                var pos = new Vector2Int(x, y);
                foreach (var p in players)
                {
                    sum += p.Template.Skills.Where(s => s.Power > 0f && BoardMath.InRange(p.Kind, s, p.Pos, pos, Layout))
                        .Select(s => GetSkillDamage(p, s, u)).DefaultIfEmpty(0).Max();
                }
                return sum;
            }

            float PosScore(UnitState u, int x, int y)
            {
                float dng = Danger(u, x, y);
                return Opportunity(u, x, y) - dng * 0.35f - (dng >= u.Hp ? 40f : 0f);
            }

            var candidates = new List<EnemyCandidate>();
            foreach (var u in enemies)
            {
                if (u.IsExhausted) continue;
                float idleThreshold = u.Template.IdleFuryGain + 6f;
                var ts = GetTargets(u);

                // 敌方目前只有伤害类与换位类技能
                foreach (var skill in u.Template.Skills)
                {
                    if (!CanUseSkill(u, skill)) continue;
                    var options = GetSkillTargets(u, skill);
                    var groups = skill.NeedsAim ? options.Select(t => new List<UnitState> { t }) : new[] { options };
                    foreach (var group in groups)
                    {
                        float sc = skill.PullsToFront ? PullValue(u, group[0]) : skill.Power > 0f ? SkillValue(u, skill, group) : 0f;
                        if (skill.ExhaustsCaster) sc -= BestHit(u, u.X, u.Y, false);
                        if (sc <= idleThreshold) continue;
                        candidates.Add(new EnemyCandidate { Score = sc, Run = () => ExecuteSkill(u, skill, group) });
                    }
                }

                if (!u.HasMoved && !u.Has(StatusKind.Rooted) && u.Sp >= GameConstants.MoveSpCost)
                {
                    float curScore = PosScore(u, u.X, u.Y);
                    for (int x = 3; x < 6; x++)
                    {
                        for (int y = 0; y < 3; y++)
                        {
                            if (x == u.X && y == u.Y) continue;
                            var o = GetAt(x, y);
                            float dl = PosScore(u, x, y) - curScore;
                            if (o != null)
                            {
                                if (o.Side != Side.Enemy || o.Has(StatusKind.Rooted)) continue;
                                dl += PosScore(o, u.X, u.Y) - PosScore(o, o.X, o.Y);
                            }
                            if (!u.HasAttacked && Opportunity(u, x, y) > 0 && u.Sp < GameConstants.MoveSpCost + CheapestSkill(u))
                                dl -= 15f;
                            dl -= 6f;
                            if (dl > 8f)
                            {
                                var unitCap = u;
                                int tx = x, ty = y;
                                candidates.Add(new EnemyCandidate
                                {
                                    Score = dl + UnityEngine.Random.Range(0f, 4f),
                                    Run = () => ExecuteMove(unitCap, tx, ty)
                                });
                            }
                        }
                    }
                }

                if (u.HasAttacked && !u.HasRebirthed && EnemyFury >= u.Template.RebirthCost &&
                    ts.Count > 0)
                {
                    var hits = u.Template.Skills.Where(s => s.Power > 0f && s.SpCost <= u.Sp)
                        .SelectMany(s => GetSkillTargets(u, s).Select(t => (target: t, damage: GetSkillDamage(u, s, t)))).ToList();
                    float bestVal = hits.Count > 0 ? hits.Max(h => EvalTargetValue(h.target, h.damage)) : 0f;
                    bool canKill = hits.Any(h => h.target.Hp <= h.damage);
                    if ((canKill || bestVal >= 50f) && (EnemyFury < 70 || canKill))
                    {
                        var unitCap = u;
                        candidates.Add(new EnemyCandidate
                        {
                            Score = bestVal + 20f,
                            Run = () => ExecuteEnemyRebirth(unitCap)
                        });
                    }
                }
            }

            if (candidates.Count == 0)
            {
                var ended = new ActionResult { Executed = true };
                foreach (var u in enemies)
                {
                    if (!u.IsExhausted && !(u.HasMoved || u.HasAttacked || u.HasRebirthed))
                        GainFury(u, u.Template.IdleFuryGain, ended);
                }
                int gain = ended.FuryGains.Sum(g => g.Amount);
                string prefix = LogText.StartsWith("敌方") ? LogText + " " : "";
                LogText = prefix + "敌方回合结束" + (gain > 0 ? $"（积攒了{gain}点斗气）" : "") + "，轮到你了。";
                EndTurnInternal(Side.Enemy, ended);
                return ended;
            }

            candidates.Sort((a, b) => b.Score.CompareTo(a.Score));
            return candidates[0].Run();
        }

        private static int CheapestSkill(UnitState u) => u.Template.Skills.Select(s => s.SpCost).DefaultIfEmpty(0).Min();

        private ActionResult ExecuteEnemyRebirth(UnitState u)
        {
            var res = new ActionResult { Executed = true, PauseDuration = 0.1f, CallEnemyNext = true };
            SpendFury(u, u.Template.RebirthCost, res);
            u.HasMoved = false;
            u.HasAttacked = false;
            u.HasRebirthed = true;
            LogText = $"敌方{u.Template.Name}斗气再燃，再次行动！";
            return res;
        }

        private ActionResult ExecuteEnemyUltimate(UnitState caster)
        {
            var res = new ActionResult { Executed = true };
            var ult = caster.Template.Ult;
            var targets = Units.Where(t => t.Side == Side.Player).ToList();
            SpendFury(caster, EnemyFury, res);
            IsBusy = true;
            SelectedUnitId = null;
            Mode = ActionMode.None;

            var dead = new List<UnitState>();
            foreach (var t in targets)
            {
                int dmg = WithDefDown(t, ult.Damage);
                t.Hp -= dmg;
                if (t.Hp <= 0) dead.Add(t);
                res.FloatingTexts.Add(new FloatingTextEvent
                {
                    X = t.X,
                    Y = t.Y,
                    Text = $"-{dmg}",
                    TriggerHitFlash = true
                });
            }

            int killGain = dead.Sum(d => d.Template.KillFuryGain);
            GainFury(caster, killGain, res);
            Units.RemoveAll(t => t.Hp <= 0);

            string deadStr = dead.Count > 0 ? $"，{string.Join("、", dead.Select(d => d.Template.Name))}倒下了！" : "。";
            LogText = $"敌方必杀！{caster.Template.Name}发动「{ult.Name}」，我方全体受到{ult.Damage}点伤害{deadStr}";

            res.BannerText = $"敌方必杀·{ult.Name}";
            res.IsEnemyBanner = true;
            res.PauseDuration = 1.3f;
            res.CallEnemyNext = true;
            return res;
        }
    }
}
