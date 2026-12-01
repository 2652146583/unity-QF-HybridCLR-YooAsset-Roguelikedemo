using UnityEngine;

namespace HotUpdate.Battle
{
    /// <summary>单局生命周期状态；仅 Running 推进规则，选卡与暂停均冻结。</summary>
    public enum BattleStatus
    { 
        /// <summary>未开局或已停止。</summary>
        Idle, 
        /// <summary>正常推进战斗。</summary>
        Running, 
        /// <summary>等待玩家确认继续。</summary>
        Paused, 
        /// <summary>生存到目标时长获胜。</summary>
        Won, 
        /// <summary>基地生命归零失败。</summary>
        Lost, 
        /// <summary>等待选择强化并冻结战斗。</summary>
        ChoosingUpgrade
    }

    /// <summary>复用的敌人逻辑对象；Definition 作为基础模板只读使用，出生属性独立锁定，位置与当前生命持续更新。</summary>
    public sealed class EnemyState
    {
        /// <summary>本局唯一对象编号，用于弹丸追踪及表现关联；对象池复用时重新分配。</summary>
        public int Id { get; internal set; }
        /// <summary>是否为橡皮坦克，用于选择外观与反馈。</summary>
        public bool IsTank { get; internal set; }
        /// <summary>当前战场逻辑坐标。</summary>
        public Vector2 Position { get; internal set; }
        /// <summary>当前生命，受到伤害后最低为零。</summary>
        public int Health { get; internal set; }
        /// <summary>出生时确定的生命上限，包含阶段倍率，用于真实血条比例。</summary>
        public int MaxHealth { get; internal set; }
        /// <summary>出生时确定的攻击伤害，包含阶段倍率。</summary>
        public int AttackDamage { get; internal set; }
        /// <summary>出生时确定的移动速度，单位为逻辑单位/秒。</summary>
        public float MoveSpeed { get; internal set; }
        /// <summary>本局基础敌人模板引用；出生后不回写模板。</summary>
        public EnemySettings Definition { get; internal set; }
        /// <summary>距离下次允许攻击的秒数，随固定步递减。</summary>
        internal float AttackTimer;
        /// <summary>基地附近的目标位置；用于移动和攻击距离判断。</summary>
        internal Vector2 Destination;

        /// <summary>交回 QF 池时清空本次出生数据，避免空闲对象保留上一局配置引用。</summary>
        internal void ResetForPool()
        {
            Id = Health = MaxHealth = AttackDamage = 0;
            IsTank = false;
            MoveSpeed = AttackTimer = 0;
            Position = Destination = Vector2.zero;
            Definition = null;
        }
    }
    /// <summary>弹丸发射时记录伤害和溅射属性，后续强化不追溯修改已发射的弹丸。</summary>
    public sealed class ProjectileState
    {
        /// <summary>本局唯一弹丸编号；对象池复用时重新分配。</summary>
        public int Id { get; internal set; }
        /// <summary>是否为敌方弹丸；敌弹攻击基地，友弹跟踪指定敌人。</summary>
        public bool Hostile { get; internal set; }
        /// <summary>弹丸当前战场逻辑坐标。</summary>
        public Vector2 Position { get; internal set; }
        /// <summary>本步飞行方向的单位向量，用于移动和外观旋转。</summary>
        public Vector2 Direction { get; internal set; }
        /// <summary>
        /// TargetId：友方弹丸追踪的敌人编号；敌方弹丸使用零。
        /// Damage：发射时锁定的直击伤害，后续强化不追溯修改。
        /// </summary>
        internal int TargetId, Damage;
        /// <summary>
        /// Speed：飞行速度，单位为逻辑单位/秒。
        /// Lifetime：剩余存活秒数；超时自动回收。
        /// </summary>
        internal float Speed, Lifetime;
        /// <summary>
        /// SplashRatio：发射时锁定的溅射伤害比例；敌方弹丸为零。
        /// SplashRadius：发射时锁定的溅射半径，单位为逻辑单位。
        /// </summary>
        internal float SplashRatio,SplashRadius;

        /// <summary>交回 QF 池时清空目标、伤害、寿命和溅射，避免敌我弹丸交替复用时残留。</summary>
        internal void ResetForPool()
        {
            Id = TargetId = Damage = 0;
            Hostile = false;
            Position = Direction = Vector2.zero;
            Speed = Lifetime = SplashRatio = SplashRadius = 0;
        }
    }
}
