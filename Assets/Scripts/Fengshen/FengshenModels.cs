using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fengshen
{
    public enum ElementType
    {
        None,
        Earth,  // 地
        Water,  // 水
        Fire,   // 炎
        Wind,   // 风
        Light,  // 光
        Dark,   // 暗
        Divine, // 神
        Metal,  // 金
        Thunder // 雷
    }

    public enum Side
    {
        Player,
        Enemy
    }

    public enum BoardLayout
    {
        Left,   // 我方在敌方左侧 (3x6)
        Right,  // 我方在敌方右侧 (3x6)
        Up,     // 我方在敌方上方 (6x3)
        Down    // 我方在敌方下方 (6x3)
    }

    public enum ActionMode
    {
        None,
        Move,
        SkillTarget // 正在为单体技能选目标
    }

    public enum GameOverState
    {
        None,
        Win,
        Lose
    }

    public enum UnitKind
    {
        Nezha,     // 哪吒 (nz)
        JinXia,    // 金霞 (he)
        JiaDing,   // 家丁 (jd)
        XiaBing,   // 虾兵 (xb)
        XieJiang,  // 蟹将 (xj)
        YeCha      // 夜叉 (yc)
    }

    public static class GameConstants
    {
        public const int MoveSpCost = 0;         // MV: 移动免费
        public const float HealRate = 0.25f;     // 鹤露回复目标最大 HP 的比例
        public const int HealSp = 20;            // 鹤露回复 SP
        public const int MaxFury = 100;          // MAXF: 斗气上限
        public const int FuryOnWeakness = 10;    // FW: 命中弱点额外积攒斗气（仅我方）
        public const int LayoutFuryCost = 40;    // LC: 移阵消耗斗气
        public const int NezhaColumnBonus = 10;  // 哪吒「先锋压阵」攻击加成

        // 技能伤害档位：攻击力的倍数
        public const float LargePower = 2f;      // 大幅
        public const float MidPower = 1f;        // 中幅
        public const float SmallPower = 0.6f;    // 小幅
        public const float TinyPower = 0.3f;     // 极小

        public const float AtkUpRate = 0.2f;     // 增攻幅度
        public const float DefDownRate = 0.2f;   // 降防：受到的伤害增加
        public const float PoisonRate = 0.1f;    // 中毒每回合扣除的最大 HP 比例（至少留 1 点）

        public static string GetElementLabel(ElementType el)
        {
            switch (el)
            {
                case ElementType.Earth: return "地";
                case ElementType.Water: return "水";
                case ElementType.Fire: return "炎";
                case ElementType.Wind: return "风";
                case ElementType.Light: return "光";
                case ElementType.Dark: return "暗";
                case ElementType.Divine: return "神";
                case ElementType.Metal: return "金";
                case ElementType.Thunder: return "雷";
                default: return "无";
            }
        }

        /// <summary>我方朱红、敌方靛蓝。</summary>
        public static Color HpColor(Side side) => Hex(side == Side.Player ? "#e8402f" : "#3b82ec");

        /// <summary>灵力用同一色系里更浅的颜色，与命值区分。</summary>
        public static Color SpColor(Side side) => Hex(side == Side.Player ? "#f6b26b" : "#8fdcf0");

        public static Color GetElementColor(ElementType el)
        {
            switch (el)
            {
                case ElementType.Earth: return Hex("#a9772e");
                case ElementType.Water: return Hex("#2f7fd1");
                case ElementType.Fire: return Hex("#e0452f");
                case ElementType.Wind: return Hex("#2aa89e");
                case ElementType.Light: return Hex("#d9a81c");
                case ElementType.Dark: return Hex("#7a4bb5");
                case ElementType.Divine: return Hex("#8f86c9");
                case ElementType.Metal: return Hex("#b9a26a");
                case ElementType.Thunder: return Hex("#6a63e0");
                default: return Hex("#777777");
            }
        }

        public static string GetElementHex(ElementType el)
        {
            switch (el)
            {
                case ElementType.Earth: return "#a9772e";
                case ElementType.Water: return "#2f7fd1";
                case ElementType.Fire: return "#e0452f";
                case ElementType.Wind: return "#2aa89e";
                case ElementType.Light: return "#d9a81c";
                case ElementType.Dark: return "#7a4bb5";
                case ElementType.Divine: return "#8f86c9";
                case ElementType.Metal: return "#b9a26a";
                case ElementType.Thunder: return "#6a63e0";
                default: return "#777777";
            }
        }

        public static string GetLayoutLabel(BoardLayout layout)
        {
            switch (layout)
            {
                case BoardLayout.Left: return "左";
                case BoardLayout.Right: return "右";
                case BoardLayout.Up: return "上";
                case BoardLayout.Down: return "下";
                default: return "左";
            }
        }

        public static Color Hex(string hex)
        {
            if (ColorUtility.TryParseHtmlString(hex, out var c))
                return c;
            return Color.white;
        }
    }

    public sealed class UltimateDef
    {
        public string Name;
        public int Damage;
        public ElementType Element;

        public UltimateDef(string name, int damage, ElementType element = ElementType.None)
        {
            Name = name;
            Damage = damage;
            Element = element;
        }
    }

    public enum SkillTarget
    {
        OneInRange,   // 攻击范围内一名敌人
        AllInRange,   // 攻击范围内所有敌人
        OneEnemy,     // 任意一名敌人（不受攻击范围限制）
        AllEnemies,   // 对方全体
        AllyCross,    // 自己及同行同列的我方
        Self
    }

    public enum StatusKind
    {
        Rooted,   // 定身：不能移动，仍可出手
        AtkUp,    // 增攻
        DefDown,  // 降防
        Poison,   // 中毒：自己回合开始时扣血
        Exhausted // 力竭：出招后的下一个自己回合不能行动
    }

    public sealed class SkillDef
    {
        public string Name;
        public string Desc;
        public SkillTarget Target;
        public int SpCost;
        public float HpCostRate;              // 消耗自身最大 HP 的比例
        public float Power;                   // 伤害为攻击力的倍数，0 为不造成伤害
        public ElementType[] Elements = { };  // 任一命中弱点即算弱点
        public float HitRate = 1f;            // 每个目标分别判定
        public StatusKind? Status;
        public int StatusTurns;               // 按中状态者自己的回合计数
        public bool Heals;
        public bool PullsToFront;             // 强制换位到最靠近对手的一列
        public bool FreeAction;               // 不占用本回合的出手机会
        public bool ExhaustsCaster;           // 施放者下回合不能行动
        public Func<Vector2Int, Vector2Int, bool> RangeCheck; // 技能自己的射程，空则用角色的攻击范围

        public bool UsesRange => Target == SkillTarget.OneInRange || Target == SkillTarget.AllInRange;
        public bool NeedsAim => Target == SkillTarget.OneInRange || Target == SkillTarget.OneEnemy;
    }

    public sealed class UnitTemplate
    {
        public UnitKind Kind;
        public string Name;
        public SkillDef[] Skills = { };
        public int MaxSp;          // ms
        public int SpRegen;        // rg
        public int MaxHp;          // hp
        public int Atk;            // atk
        public ElementType Element;// el
        public ElementType Weakness;// wk
        public int IdleFuryGain;   // ig
        public int KillFuryGain;   // kg
        public int RebirthCost;    // rc
        public UltimateDef Ult;    // ult
        public string RangeDesc;   // d
        public Func<Vector2Int, Vector2Int, bool> RawRangeCheck;
    }

    /// <summary>
    /// 从场景中可编辑的 FengshenWorldUnit 物件提取的开局配置快照
    /// </summary>
    public sealed class UnitSpawnConfig
    {
        public string SceneObjectName;
        public UnitKind Kind;
        public Side Side;
        public int StartX;
        public int StartY;
        public UnitTemplate Template;
    }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class UnitDatabase
    {
        private static readonly Dictionary<UnitKind, UnitTemplate> Templates = new Dictionary<UnitKind, UnitTemplate>
        {
            {
                UnitKind.Nezha,
                new UnitTemplate
                {
                    Kind = UnitKind.Nezha,
                    Name = "哪吒",
                    MaxSp = 120,
                    SpRegen = 25,
                    MaxHp = 150,
                    Atk = 28,
                    Element = ElementType.Fire,
                    Weakness = ElementType.Water,
                    IdleFuryGain = 20,
                    KillFuryGain = 25,
                    RebirthCost = 40,
                    Ult = new UltimateDef("三昧真火", 45, ElementType.Fire),
                    Skills = new[]
                    {
                        new SkillDef { Name = "乾坤圈", Desc = "范围内一名敌人，金属性中幅伤害", Target = SkillTarget.OneInRange, SpCost = 20, Power = GameConstants.MidPower, Elements = new[] { ElementType.Metal } },
                        new SkillDef { Name = "混天绫", Desc = "范围内所有敌人，火属性极小伤害，下回合不能移动", Target = SkillTarget.AllInRange, SpCost = 35, Power = GameConstants.TinyPower, Elements = new[] { ElementType.Fire }, Status = StatusKind.Rooted, StatusTurns = 1 },
                        new SkillDef { Name = "现杀相", Desc = "自身攻击小幅上升3回合，不占出手", Target = SkillTarget.Self, HpCostRate = 0.1f, Status = StatusKind.AtkUp, StatusTurns = 3, FreeAction = true }
                    },
                    RangeDesc = "攻击范围：同一行、距离2格以内",
                    RawRangeCheck = (a, t) => a.y == t.y && Mathf.Abs(a.x - t.x) <= 2
                }
            },
            {
                UnitKind.JinXia,
                new UnitTemplate
                {
                    Kind = UnitKind.JinXia,
                    Name = "金霞",
                    MaxSp = 120,
                    SpRegen = 25,
                    MaxHp = 120,
                    Atk = 12,
                    Element = ElementType.Wind,
                    Weakness = ElementType.Earth,
                    IdleFuryGain = 20,
                    KillFuryGain = 25,
                    RebirthCost = 35,
                    Ult = new UltimateDef("万羽风暴", 24, ElementType.Wind),
                    Skills = new[]
                    {
                        new SkillDef { Name = "鹤露", Desc = "自己和同行同列的我方，回复25%命与20灵", Target = SkillTarget.AllyCross, SpCost = 30, Heals = true },
                        new SkillDef { Name = "鹤羽", Desc = "范围内所有敌人，风属性小幅伤害", Target = SkillTarget.AllInRange, SpCost = 30, Power = GameConstants.SmallPower, Elements = new[] { ElementType.Wind } },
                        new SkillDef { Name = "鹤鸣", Desc = "敌方全体，防御小幅降低3回合", Target = SkillTarget.AllEnemies, SpCost = 30, Status = StatusKind.DefDown, StatusTurns = 3 }
                    },
                    RangeDesc = "攻击范围：与自己对称的一列（以两个棋盘的中线镜像），三行都能打到",
                    RawRangeCheck = (a, t) => t.x == 5 - a.x
                }
            },
            {
                UnitKind.JiaDing,
                new UnitTemplate
                {
                    Kind = UnitKind.JiaDing,
                    Name = "家丁",
                    MaxSp = 100,
                    SpRegen = 15,
                    MaxHp = 100,
                    Atk = 7,
                    Element = ElementType.None,
                    Weakness = ElementType.Light,
                    IdleFuryGain = 6,
                    KillFuryGain = 12,
                    RebirthCost = 15,
                    Ult = new UltimateDef("众志成城", 15, ElementType.None),
                    Skills = new[]
                    {
                        new SkillDef { Name = "棍击", Desc = "范围内一名敌人，无属性中幅伤害", Target = SkillTarget.OneInRange, SpCost = 20, Power = GameConstants.MidPower }
                    },
                    RangeDesc = "攻击范围：距离1格（紧邻）",
                    RawRangeCheck = (a, t) => Mathf.Abs(a.x - t.x) + Mathf.Abs(a.y - t.y) <= 1
                }
            },
            {
                UnitKind.XiaBing,
                new UnitTemplate
                {
                    Kind = UnitKind.XiaBing,
                    Name = "虾兵",
                    MaxSp = 100,
                    SpRegen = 15,
                    MaxHp = 80,
                    Atk = 11,
                    Element = ElementType.None,
                    Weakness = ElementType.Fire,
                    IdleFuryGain = 6,
                    KillFuryGain = 12,
                    RebirthCost = 15,
                    Ult = new UltimateDef("潮涌", 18, ElementType.None),
                    Skills = new[]
                    {
                        new SkillDef { Name = "枪击", Desc = "范围内一名敌人，无属性中幅伤害", Target = SkillTarget.OneInRange, SpCost = 20, Power = GameConstants.MidPower },
                        new SkillDef { Name = "投掷虾枪", Desc = "与自己相距2列的一名敌人（三行皆可），无属性大幅伤害，自己下回合不能行动", Target = SkillTarget.OneInRange, SpCost = 30, Power = GameConstants.LargePower, ExhaustsCaster = true, RangeCheck = (a, t) => Mathf.Abs(a.x - t.x) == 2 }
                    },
                    RangeDesc = "攻击范围：距离1格（紧邻）",
                    RawRangeCheck = (a, t) => Mathf.Abs(a.x - t.x) + Mathf.Abs(a.y - t.y) <= 1
                }
            },
            {
                UnitKind.XieJiang,
                new UnitTemplate
                {
                    Kind = UnitKind.XieJiang,
                    Name = "蟹将",
                    MaxSp = 100,
                    SpRegen = 15,
                    MaxHp = 96,
                    Atk = 13,
                    Element = ElementType.Water,
                    Weakness = ElementType.Wind,
                    IdleFuryGain = 8,
                    KillFuryGain = 14,
                    RebirthCost = 22,
                    Ult = new UltimateDef("蟹钳风暴", 20, ElementType.None),
                    Skills = new[]
                    {
                        new SkillDef { Name = "钳击", Desc = "范围内一名敌人，水属性中幅伤害", Target = SkillTarget.OneInRange, SpCost = 20, Power = GameConstants.MidPower, Elements = new[] { ElementType.Water } },
                        new SkillDef { Name = "扫钳", Desc = "范围内所有敌人，水属性小幅伤害，命中率60%", Target = SkillTarget.AllInRange, SpCost = 30, Power = GameConstants.SmallPower, Elements = new[] { ElementType.Water }, HitRate = 0.6f }
                    },
                    RangeDesc = "攻击范围：正前方紧邻的一整列（三行）",
                    RawRangeCheck = (a, t) => t.x == a.x - 1
                }
            },
            {
                UnitKind.YeCha,
                new UnitTemplate
                {
                    Kind = UnitKind.YeCha,
                    Name = "夜叉",
                    MaxSp = 120,
                    SpRegen = 25,
                    MaxHp = 150,
                    Atk = 24,
                    Element = ElementType.Water,
                    Weakness = ElementType.Fire,
                    IdleFuryGain = 20,
                    KillFuryGain = 25,
                    RebirthCost = 40,
                    Ult = new UltimateDef("夜叉索命", 30, ElementType.None),
                    Skills = new[]
                    {
                        new SkillDef { Name = "钢叉", Desc = "范围内所有敌人，水＋雷属性中幅伤害", Target = SkillTarget.AllInRange, SpCost = 40, Power = GameConstants.MidPower, Elements = new[] { ElementType.Water, ElementType.Thunder } },
                        new SkillDef { Name = "毒刺", Desc = "范围内一名敌人，水属性极小伤害，中毒2回合", Target = SkillTarget.OneInRange, SpCost = 25, Power = GameConstants.TinyPower, Elements = new[] { ElementType.Water }, Status = StatusKind.Poison, StatusTurns = 2 },
                        new SkillDef { Name = "挑衅", Desc = "任意一名敌人，强制换位到最靠近自己的一列", Target = SkillTarget.OneEnemy, SpCost = 20, PullsToFront = true }
                    },
                    RangeDesc = "攻击范围：前方3列×2行（从所在行起往下取2行，在最下行时取最下两行）",
                    RawRangeCheck = (a, t) =>
                    {
                        int d = a.x - t.x;
                        int s = Mathf.Min(a.y, 1);
                        return d >= 1 && d <= 3 && t.y >= s && t.y <= s + 1;
                    }
                }
            }
        };

        public static UnitTemplate Get(UnitKind kind) => Templates[kind];
    }

    public sealed class UnitState
    {
        public int Id;
        public string SceneObjectName;
        public UnitKind Kind;
        public Side Side;
        public int X;
        public int Y;
        public int Hp;
        public int MaxHp;
        public int BaseAtk;
        public int Sp;
        public bool HasMoved;     // mv
        public bool HasAttacked;  // at
        public bool HasRebirthed; // rb
        public UnitTemplate TemplateOverride;
        public Dictionary<StatusKind, int> Statuses = new Dictionary<StatusKind, int>(); // 状态 → 剩余回合

        public bool Has(StatusKind status) => Statuses.ContainsKey(status);

        /// <summary>正处于不能行动的那个回合；施放当回合计数为 2，仍可移动或再燃。</summary>
        public bool IsExhausted => Statuses.TryGetValue(StatusKind.Exhausted, out int turns) && turns == 1;

        public UnitTemplate Template => TemplateOverride ?? UnitDatabase.Get(Kind);
        public Vector2Int Pos => new Vector2Int(X, Y);

        public UnitState CloneAt(int x, int y)
        {
            return new UnitState
            {
                Id = Id,
                SceneObjectName = SceneObjectName,
                Kind = Kind,
                Side = Side,
                X = x,
                Y = y,
                Hp = Hp,
                MaxHp = MaxHp,
                BaseAtk = BaseAtk,
                Sp = Sp,
                HasMoved = HasMoved,
                HasAttacked = HasAttacked,
                HasRebirthed = HasRebirthed,
                TemplateOverride = TemplateOverride,
                Statuses = Statuses
            };
        }
    }

    public struct PendingMove
    {
        public int UnitId;
        public int TargetX;
        public int TargetY;
    }

    public struct FloatingTextEvent
    {
        public int X;
        public int Y;
        public string Text;
        public bool IsWeakness;
        public ElementType WeakElement; // 被命中的弱点属性
        public bool IsHeal;
        public bool TriggerHitFlash;
        public bool IsNote; // 技能名、未中等说明文字
    }

    public static class BoardMath
    {
        public static Vector2Int ConvertForLayout(Vector2Int o, BoardLayout layout)
        {
            bool isPlayerHalf = o.x < 3;
            switch (layout)
            {
                case BoardLayout.Right:
                    return isPlayerHalf ? new Vector2Int(2 - o.x, o.y) : new Vector2Int(8 - o.x, o.y);
                case BoardLayout.Up:
                    return isPlayerHalf ? new Vector2Int(o.y, o.x) : new Vector2Int(o.y + 3, o.x - 3);
                case BoardLayout.Down:
                    return isPlayerHalf ? new Vector2Int(2 - o.y, o.x) : new Vector2Int(5 - o.y, o.x - 3);
                default:
                    return o;
            }
        }

        public static bool InRange(UnitKind kind, SkillDef skill, Vector2Int attackerPos, Vector2Int targetPos, BoardLayout layout)
        {
            var check = skill.RangeCheck ?? UnitDatabase.Get(kind).RawRangeCheck;
            return check(ConvertForLayout(attackerPos, layout), ConvertForLayout(targetPos, layout));
        }

        /// <summary>角色任一按射程选目标的技能能打到该格。</summary>
        public static bool InAnyRange(UnitState u, Vector2Int targetPos, BoardLayout layout)
        {
            foreach (var skill in u.Template.Skills)
                if (skill.UsesRange && InRange(u.Kind, skill, u.Pos, targetPos, layout)) return true;
            return false;
        }

        /// <summary>某格沿同一条线推到最靠近对手的那一列后的位置。</summary>
        public static Vector2Int FrontCell(Vector2Int pos, BoardLayout layout)
        {
            int half = pos.x < 3 ? 0 : 3;
            var goal = new Vector2Int(pos.x < 3 ? 2 : 3, ConvertForLayout(pos, layout).y);
            for (int x = half; x < half + 3; x++)
            for (int y = 0; y < 3; y++)
            {
                var cell = new Vector2Int(x, y);
                if (ConvertForLayout(cell, layout) == goal) return cell;
            }
            return pos;
        }

        public static bool HitsWeakness(ElementType[] elements, ElementType weakness) =>
            weakness != ElementType.None && Array.IndexOf(elements, weakness) >= 0;

        public static int CalcDamage(int baseDamage, bool isWeakness) =>
            isWeakness ? Mathf.CeilToInt(baseDamage * 1.5f) : baseDamage;
    }
}
