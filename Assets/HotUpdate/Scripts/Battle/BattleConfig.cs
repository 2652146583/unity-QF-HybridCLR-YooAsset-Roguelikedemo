using System;
using UnityEngine;

namespace HotUpdate.Battle
{
    /// <summary>敌人攻击方式；近战直接扣血，远程发射弹丸。</summary>
    public enum EnemyAttack
    { 
        /// <summary>贴近目标后直接伤害基地。</summary>
        Contact, 
        /// <summary>在射程内停下并发射弹丸。</summary>
        Ranged
    }

    /// <summary>一种敌人的基础策划参数，生成时再叠加波次倍率。</summary>
    [Serializable]
    public sealed class EnemySettings
    {
        /// <summary>敌人显示名称。</summary>
        public string Name = "纸飞机";
        /// <summary>攻击方式：贴近基地直接伤害，或停在射程内发射弹丸。</summary>
        public EnemyAttack Attack;
        /// <summary>基础生命；出生时乘以当前阶段生命倍率。</summary>
        [Min(1)] public int Health = 45;
        /// <summary>基础移动速度，单位为逻辑单位/秒。</summary>
        [Min(.01f)] public float Speed = 1.25f;
        /// <summary>单次基础伤害；出生时乘以阶段伤害倍率。</summary>
        [Min(1)] public int Damage = 18;
        /// <summary>攻击间隔，单位为秒。</summary>
        [Min(.05f)] public float AttackInterval = .9f;
        /// <summary>距目标点多近时停止移动并攻击，单位为逻辑单位。</summary>
        [Min(.1f)] public float AttackRange = .8f;
        /// <summary>远程弹丸速度，单位为逻辑单位/秒；接触攻击不使用。</summary>
        [Min(.1f)] public float ProjectileSpeed = 4.5f;
        /// <summary>击杀该敌人增加的分数。</summary>
        [Min(0)] public int Score = 30;
        /// <summary>击杀该敌人提供的经验，成长关闭时不累计。</summary>
        [Min(0)] public int Experience = 10;
    }

    /// <summary>按战斗秒数生效的刷怪阶段；倍率仅在新敌人出生时应用。</summary>
    [Serializable]
    public sealed class SpawnPhase
    {
        /// <summary>阶段起始战斗秒数；校验后排序，首阶段从零秒开始。</summary>
        [Tooltip("从开局第几秒开始；运行时按此值排序。"), Min(0)] public float StartSecond;
        /// <summary>两批敌人的生成间隔，单位为秒。</summary>
        [Min(.05f)] public float Interval = 1.2f;
        /// <summary>每批尝试生成的数量；同时受场上敌人数上限约束。</summary>
        [Range(1, 8)] public int Batch = 1;
        /// <summary>生成橡皮坦克的概率，范围为 0～1，其余生成纸飞机。</summary>
        [Tooltip("橡皮坦克的出现概率，其余为纸飞机。"), Range(0, 1)] public float TankChance;
        /// <summary>本阶段新敌人的生命倍率，不追溯修改已有敌人。</summary>
        [Header("本阶段新生成敌人的属性倍率")]
        [Min(.1f)] public float HealthMultiplier = 1;
        /// <summary>本阶段新敌人的攻击伤害倍率。</summary>
        [Min(.1f)] public float DamageMultiplier = 1;
        /// <summary>本阶段新敌人的移动速度倍率。</summary>
        [Min(.1f)] public float SpeedMultiplier = 1;
    }

    /// <summary>炮塔自动射击的基础策划参数。</summary>
    [Serializable]
    public sealed class TurretSettings
    {
        /// <summary>每颗炮弹的基础直击伤害。</summary>
        [Min(1)] public int Damage = 30;
        /// <summary>基础射击间隔，单位为秒；强化攻速后由 Model 计算实际间隔。</summary>
        [Min(.05f)] public float FireInterval = .44f;
        /// <summary>自动选敌的最大距离，单位为逻辑单位。</summary>
        [Min(.1f)] public float Range = 11;
        /// <summary>炮弹飞行速度，单位为逻辑单位/秒。</summary>
        [Min(.1f)] public float ProjectileSpeed = 15;
    }

    /// <summary>主动范围技能的规则参数，独立于视觉表现配置。</summary>
    [Serializable]
    public sealed class SkillSettings
    {
        /// <summary>范围提示阶段时长，单位为秒；随战斗暂停。</summary>
        [Tooltip("范围提示后才结算伤害，暂停时停止蓄力。"), Min(.05f)] public float WarningSeconds = .45f;
        /// <summary>释放到伤害结算的延迟，单位为秒；零表示立即命中。</summary>
        [Tooltip("释放到实际命中的时间；形成提示、释放、命中三个阶段。"), Min(0)] public float ImpactDelay = .12f;
        /// <summary>主动技能的基础冷却时间，单位为秒。</summary>
        [Min(.1f)] public float Cooldown = 12;
        /// <summary>范围内每个敌人受到的基础技能伤害。</summary>
        [Min(1)] public int Damage = 150;
        /// <summary>技能基础半径，单位为战场逻辑单位。</summary>
        [Min(.1f)] public float Radius = 3.2f;
    }

    /// <summary>完整的单局策划参数。Snapshot 校验并深拷贝，保证三局连玩时配置与强化互不污染。</summary>
    [Serializable]
    public sealed class BattleSettings
    {
        /// <summary>本局生存目标时长，单位为秒；到时且基地存活则获胜。</summary>
        [Header("单局")]
        [Min(1)] public float RoundSeconds = 90;
        /// <summary>基地基础生命上限，开局补满。</summary>
        [Min(1)] public int BaseHealth = 1000;
        /// <summary>刷怪随机种子；零使用本局时间种子，非零用于复现。</summary>
        [Tooltip("0 为每局随机；非零可复现同一刷怪序列。")]
        public int RandomSeed;
        /// <summary>出生区域左右半宽，单位为逻辑单位。</summary>
        [Header("战场（逻辑单位）")]
        [Min(1)] public float HalfWidth = 4.4f;
        /// <summary>敌人出生线相对基地的纵坐标，单位为逻辑单位。</summary>
        [Min(3)] public float SpawnY = 14;
        /// <summary>场上敌人数上限；达到上限的刷怪机会直接消耗。</summary>
        [Range(1, 100)] public int MaxEnemies = 64;
        /// <summary>双方弹丸的共同数量上限，避免无限增加对象。</summary>
        [Range(8, 256)] public int MaxProjectiles = 128;
        /// <summary>快速接触攻击敌人的基础模板。</summary>
        [Header("敌人：快的近战 / 慢的远程")]
        public EnemySettings Plane = new EnemySettings();
        /// <summary>慢速远程攻击敌人的基础模板。</summary>
        public EnemySettings Tank = new EnemySettings { Name = "橡皮坦克", Attack = EnemyAttack.Ranged,
            Health = 170, Speed = .65f, Damage = 24, AttackInterval = 1.8f, AttackRange = 4, Score = 100, Experience = 25 };
        /// <summary>按时间切换的刷怪与难度阶段，最后一段持续至本局结束。</summary>
        [Header("刷怪阶段：自动沿用最后阶段到本局结束")]
        public SpawnPhase[] Phases = {
            new SpawnPhase { StartSecond = 0, Interval = 1.25f },
            new SpawnPhase { StartSecond = 20, Interval = .9f, TankChance = .22f, HealthMultiplier=1.35f, DamageMultiplier=1.25f, SpeedMultiplier=1.06f },
            new SpawnPhase { StartSecond = 45, Interval = .65f, TankChance = .3f, HealthMultiplier=1.8f, DamageMultiplier=1.55f, SpeedMultiplier=1.12f },
            new SpawnPhase { StartSecond = 70, Interval = .46f, TankChance = .38f, HealthMultiplier=2.35f, DamageMultiplier=2, SpeedMultiplier=1.2f }
        };
        /// <summary>炮塔基础伤害、射速、射程和弹速参数。</summary>
        [Header("炮塔 / 涂鸦冲击（自动瞄准最密集敌群）")]
        public TurretSettings Turret = new TurretSettings();
        /// <summary>主动技能的提示时长、冷却、伤害和范围参数。</summary>
        public SkillSettings Skill = new SkillSettings();
        /// <summary>本局经验曲线、卡牌定义及强化效果上限。</summary>
        [Header("单局肉鸽成长")]
        public GrowthSettings Growth = new GrowthSettings();

        /// <summary>每局复制配置，不污染 Inspector；编辑值在下一局生效。</summary>
        public BattleSettings Snapshot()
        {
            // JSON 深拷贝隔离嵌套数组与配置对象，本局强化不污染 Inspector 资产。
            var copy = JsonUtility.FromJson<BattleSettings>(JsonUtility.ToJson(this));
            copy.Validate();
            return copy;
        }

        /// <summary>将非法浮点数替换为下限，并确保结果不低于下限。</summary>
        /// <param name="value">需要校验或写入的数值。</param>
        /// <param name="minimum">允许的数值下限。</param>
        private static float Positive(float value, float minimum) =>
            float.IsNaN(value) || float.IsInfinity(value) ? minimum : Mathf.Max(minimum, value);

        /// <summary>补齐缺失配置、约束数值并排序刷怪阶段，确保开局参数可用。</summary>
        public void Validate()
        {
            Growth=Growth??new GrowthSettings();Growth.Validate();
            RoundSeconds = Positive(RoundSeconds, 1); BaseHealth = Mathf.Max(1, BaseHealth);
            HalfWidth = Positive(HalfWidth, 1); SpawnY = Positive(SpawnY, 3);
            MaxEnemies = Mathf.Clamp(MaxEnemies, 1, 100); MaxProjectiles = Mathf.Clamp(MaxProjectiles, 8, 256);
            Plane = Plane ?? new EnemySettings(); Tank = Tank ?? new EnemySettings { Attack = EnemyAttack.Ranged };
            ValidateEnemy(Plane); ValidateEnemy(Tank);
            Turret = Turret ?? new TurretSettings(); Skill = Skill ?? new SkillSettings();
            Turret.Damage = Mathf.Max(1, Turret.Damage); Turret.FireInterval = Positive(Turret.FireInterval, .05f);
            Turret.Range = Positive(Turret.Range, .1f); Turret.ProjectileSpeed = Positive(Turret.ProjectileSpeed, .1f);
            Skill.Damage = Mathf.Max(1, Skill.Damage); Skill.Cooldown = Positive(Skill.Cooldown, .1f);
            Skill.WarningSeconds = Positive(Skill.WarningSeconds, .05f);
            Skill.ImpactDelay = Positive(Skill.ImpactDelay, 0);
            Skill.Radius = Positive(Skill.Radius, .1f);
            if (Phases == null || Phases.Length == 0) Phases = new[] { new SpawnPhase() };
            for (int i = 0; i < Phases.Length; i++)
            {
                // 补齐当前阶段对象，再统一限制时间、批量和难度倍率。
                var phase = Phases[i] = Phases[i] ?? new SpawnPhase();
                phase.StartSecond = Positive(phase.StartSecond, 0); phase.Interval = Positive(phase.Interval, .05f);
                phase.Batch = Mathf.Clamp(phase.Batch, 1, 8);
                phase.TankChance = float.IsNaN(phase.TankChance) ? 0 : Mathf.Clamp01(phase.TankChance);
                phase.HealthMultiplier = Multiplier(phase.HealthMultiplier, 10);
                phase.DamageMultiplier = Multiplier(phase.DamageMultiplier, 10);
                phase.SpeedMultiplier = Multiplier(phase.SpeedMultiplier, 3);
            }
            Array.Sort(Phases, (a, b) => a.StartSecond.CompareTo(b.StartSecond));
            Phases[0].StartSecond = 0;
        }

        /// <summary>将非法倍率恢复为一，并限制在允许区间。</summary>
        /// <param name="value">需要校验或写入的数值。</param>
        /// <param name="max">允许的最大值。</param>
        private static float Multiplier(float value,float max) =>
            float.IsNaN(value)||float.IsInfinity(value)?1:Mathf.Clamp(value,.1f,max);

        /// <summary>校验单种敌人的生命、攻击、移动和击杀奖励参数。</summary>
        /// <param name="enemy">要处理的敌人模板或逻辑对象。</param>
        private static void ValidateEnemy(EnemySettings enemy)
        {
            enemy.Health = Mathf.Max(1, enemy.Health); enemy.Damage = Mathf.Max(1, enemy.Damage);
            enemy.Speed = Positive(enemy.Speed, .01f); enemy.AttackInterval = Positive(enemy.AttackInterval, .05f);
            enemy.AttackRange = Positive(enemy.AttackRange, .1f); enemy.ProjectileSpeed = Positive(enemy.ProjectileSpeed, .1f);
            enemy.Score = Mathf.Max(0, enemy.Score);
            enemy.Experience=Mathf.Clamp(enemy.Experience,0,1000000);
        }
    }

    /// <summary>战斗参数资产，供 Inspector 调整并在每次开局复制。</summary>
    [CreateAssetMenu(menuName = "纸箱堡垒/战斗配置", fileName = "BattleConfig")]
    public sealed class BattleConfig : ScriptableObject
    {
        /// <summary>可在 Inspector 编辑的战斗参数；开局深拷贝后使用。</summary>
        public BattleSettings Settings = new BattleSettings();
        /// <summary>在 Inspector 修改后补齐战斗配置并执行参数校验。</summary>
        private void OnValidate() { if (Settings == null) Settings = new BattleSettings(); Settings.Validate(); }
    }
}
