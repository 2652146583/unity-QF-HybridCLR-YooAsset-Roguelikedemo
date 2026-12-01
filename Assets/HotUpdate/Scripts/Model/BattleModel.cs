using System.Collections.Generic;
using QFramework;
using UnityEngine;

namespace HotUpdate.Battle
{
    /// <summary>表现层只读视图；可变列表和计时器仅由 BattleSystem 写入。</summary>
    public interface IBattleModel : IModel
    {
        /// <summary>当前单局状态；决定是否推进战斗及是否接受技能/选卡。</summary>
        BattleStatus Status { get; }
        /// <summary>本局校验后的配置快照；不直接引用可编辑资产中的可变参数。</summary>
        BattleSettings Config { get; }
        /// <summary>基地当前生命，归零判负。</summary>
        IReadonlyBindableProperty<int> Health { get; }
        /// <summary>包含本局加固强化后的基地生命上限。</summary>
        int MaxHealth { get; }
        /// <summary>包含本局强化并取整后的炮弹直击伤害。</summary>
        int AttackDamage { get; }
        /// <summary>包含攻速强化及最小间隔约束的射击间隔，单位为秒。</summary>
        float FireInterval { get; }
        /// <summary>包含本局强化并取整后的范围技能伤害。</summary>
        int SkillDamage { get; }
        /// <summary>包含本局强化后的技能半径，单位为逻辑单位。</summary>
        float SkillRadius { get; }
        /// <summary>包含缩减比例和最小冷却约束的技能冷却，单位为秒。</summary>
        float SkillCooldown { get; }
        /// <summary>本局累计强化，与成长 Model 共享同一实例；重开重新创建。</summary>
        RunModifiers Modifiers { get; }
        /// <summary>已推进的有效战斗秒数，不含暂停和选卡时间。</summary>
        float Elapsed { get; }
        /// <summary>距离本局生存目标的剩余秒数，最低为零。</summary>
        float Remaining { get; }
        /// <summary>本局当前总分，包含生存、击杀、补给和胜利奖励。</summary>
        IReadonlyBindableProperty<int> Score { get; }
        /// <summary>向上取整的剩余秒数，只在显示秒数变化时通知 HUD。</summary>
        IReadonlyBindableProperty<int> RemainingSeconds { get; }
        /// <summary>技能剩余冷却秒数。</summary>
        float SkillRemaining { get; }
        /// <summary>是否有尚未完成伤害结算的技能，防止重复释放。</summary>
        bool SkillPending { get; }
        /// <summary>技能范围提示阶段剩余秒数。</summary>
        float SkillWarningRemaining { get; }
        /// <summary>技能释放后距离伤害结算的剩余秒数。</summary>
        float SkillImpactRemaining { get; }
        /// <summary>炮塔当前瞄准方向的单位向量。</summary>
        Vector2 TurretDirection { get; }
        /// <summary>供表现层读取的存活敌人列表，列表增删由战斗系统负责。</summary>
        IReadOnlyList<EnemyState> Enemies { get; }
        /// <summary>供表现层读取的活动弹丸列表。</summary>
        IReadOnlyList<ProjectileState> Projectiles { get; }
        /// <summary>本局累计成功生成的敌人数。</summary>
        int Spawned { get; }
        /// <summary>本局累计击杀敌人数。</summary>
        int Killed { get; }
        /// <summary>本局累计成功释放的主动技能次数。</summary>
        int SkillCasts { get; }
    }

    /// <summary>单局快照及实时状态。派生属性按“基础值 + 累计强化”计算，不回写配置资产。</summary>
    public sealed class BattleModel : AbstractModel, IBattleModel
    {
        /// <summary>当前单局状态；决定是否推进战斗及是否接受技能/选卡。</summary>
        public BattleStatus Status { get; internal set; }
        /// <summary>本局校验后的配置快照；不直接引用可编辑资产中的可变参数。</summary>
        public BattleSettings Config { get; internal set; }
        /// <summary>基地当前生命，归零判负。</summary>
        public BindableProperty<int> Health { get; } = new BindableProperty<int>();
        /// <summary>通过 Model 接口只允许读取和监听，数值修改由 System 执行。</summary>
        IReadonlyBindableProperty<int> IBattleModel.Health => Health;
        /// <summary>本局累计强化，与成长 Model 共享同一实例；重开重新创建。</summary>
        public RunModifiers Modifiers {get;internal set;} = new RunModifiers();
        /// <summary>包含本局加固强化后的基地生命上限。</summary>
        public int MaxHealth => Config==null?0:Mathf.CeilToInt(Config.BaseHealth*(1+Modifiers.HealthBonus));
        /// <summary>包含本局强化并取整后的炮弹直击伤害。</summary>
        public int AttackDamage => Config==null?0:Mathf.Max(1,Mathf.RoundToInt(Config.Turret.Damage*(1+Modifiers.DamageBonus)));
        /// <summary>包含攻速强化及最小间隔约束的射击间隔，单位为秒。</summary>
        public float FireInterval => Config==null?1:Mathf.Max(Mathf.Min(Config.Turret.FireInterval,Config.Growth.MinimumFireInterval),Config.Turret.FireInterval/(1+Modifiers.FireRateBonus));
        /// <summary>包含本局强化并取整后的范围技能伤害。</summary>
        public int SkillDamage => Config==null?0:Mathf.Max(1,Mathf.RoundToInt(Config.Skill.Damage*(1+Modifiers.SkillDamageBonus)));
        /// <summary>包含本局强化后的技能半径，单位为逻辑单位。</summary>
        public float SkillRadius => Config==null?0:Config.Skill.Radius*(1+Modifiers.SkillRadiusBonus);
        /// <summary>包含缩减比例和最小冷却约束的技能冷却，单位为秒。</summary>
        public float SkillCooldown => Config==null?1:Mathf.Max(Mathf.Min(Config.Skill.Cooldown,Config.Growth.MinimumSkillCooldown),Config.Skill.Cooldown*(1-Modifiers.CooldownReduction));
        /// <summary>已推进的有效战斗秒数，不含暂停和选卡时间。</summary>
        public float Elapsed
        {
            get => _elapsed;
            internal set
            {
                _elapsed = value;
                // 连续计时仍用于模拟，整数投影只在跨秒时触发监听。
                RemainingSeconds.Value = Mathf.CeilToInt(Remaining);
            }
        }
        /// <summary>有效战斗秒数；不为每个固定步建立浮点属性广播。</summary>
        private float _elapsed;
        /// <summary>距离本局生存目标的剩余秒数，最低为零。</summary>
        public float Remaining => Config == null ? 0 : Mathf.Max(0, Config.RoundSeconds - Elapsed);
        /// <summary>本局当前总分，包含生存、击杀、补给和胜利奖励。</summary>
        public BindableProperty<int> Score { get; } = new BindableProperty<int>();
        /// <summary>得分只读监听入口。</summary>
        IReadonlyBindableProperty<int> IBattleModel.Score => Score;
        /// <summary>HUD 的整数倒计时投影；由 Elapsed 写入时同步。</summary>
        public BindableProperty<int> RemainingSeconds { get; } = new BindableProperty<int>();
        /// <summary>倒计时只读监听入口。</summary>
        IReadonlyBindableProperty<int> IBattleModel.RemainingSeconds => RemainingSeconds;
        /// <summary>技能剩余冷却秒数。</summary>
        public float SkillRemaining { get; internal set; }
        /// <summary>是否有尚未完成伤害结算的技能，防止重复释放。</summary>
        public bool SkillPending { get; internal set; }
        /// <summary>技能范围提示阶段剩余秒数。</summary>
        public float SkillWarningRemaining { get; internal set; }
        /// <summary>技能释放后距离伤害结算的剩余秒数。</summary>
        public float SkillImpactRemaining { get; internal set; }
        /// <summary>本次释放时锁定的技能中心，单位为逻辑坐标。</summary>
        internal Vector2 SkillCenter;
        /// <summary>炮塔当前瞄准方向的单位向量。</summary>
        public Vector2 TurretDirection { get; internal set; } = Vector2.up;
        /// <summary>供表现层读取的存活敌人列表，列表增删由战斗系统负责。</summary>
        public IReadOnlyList<EnemyState> Enemies => EnemyList;
        /// <summary>供表现层读取的活动弹丸列表。</summary>
        public IReadOnlyList<ProjectileState> Projectiles => BulletList;
        /// <summary>本局累计成功生成的敌人数。</summary>
        public int Spawned { get; internal set; }
        /// <summary>本局累计击杀敌人数。</summary>
        public int Killed { get; internal set; }
        /// <summary>本局累计成功释放的主动技能次数。</summary>
        public int SkillCasts { get; internal set; }
        /// <summary>战斗系统可写的敌人容器；结束或重开时将成员放回逻辑对象池。</summary>
        internal readonly List<EnemyState> EnemyList = new List<EnemyState>(100);
        /// <summary>战斗系统可写的弹丸容器；移除时回收逻辑对象。</summary>
        internal readonly List<ProjectileState> BulletList = new List<ProjectileState>(256);
        /// <summary>将未开局状态设为 Idle，等待开始命令。</summary>
        protected override void OnInit() { Status = BattleStatus.Idle; }
        
       
    }
}
