using UnityEngine;

namespace HotUpdate.Battle
{
    /// <summary>战斗规则向 UI 和音频发出的表现类型，不参与伤害计算。</summary>
    public enum BattleEffect
    { 
        /// <summary>炮塔开火。</summary>
        TurretShot, 
        /// <summary>敌人开火。</summary>
        EnemyShot, 
        /// <summary>普通受击。</summary>
        Hit, 
        /// <summary>敌人死亡。</summary>
        Death, 
        /// <summary>基地受击。</summary>
        BaseHit, 
        /// <summary>技能释放。</summary>
        Skill, 
        /// <summary>技能范围提示。</summary>
        SkillWarning, 
        /// <summary>目标技能受击。</summary>
        SkillHit, 
        /// <summary>弹丸溅射。</summary>
        Splash, 
        /// <summary>技能主落印时刻。</summary>
        SkillImpact
    }

    /// <summary>逻辑向表现广播的一次反馈；位置和范围为战场逻辑单位，不依赖 UI 像素尺寸。</summary>
    public struct BattleVisualEvent
    {
        /// <summary>需要播放的表现类型。</summary>
        public BattleEffect Kind;
        /// <summary>事件中心的战场逻辑坐标，表现层再映射为像素。</summary>
        public Vector2 Position;
        /// <summary>反馈尺寸或半径参数；含义随类型解释，技能事件传逻辑半径。</summary>
        public float Size;
        /// <summary>来源是否为坦克，用于区分反馈外观。</summary>
        public bool Tank;
        /// <summary>该阶段持续时间，单位为秒；技能提示/释放使用。</summary>
        public float Duration;
        /// <summary>创建一次与 UI 像素无关的战斗反馈数据。</summary>
        /// <param name="kind">业务类型枚举。</param>
        /// <param name="position">本次反馈的位置。</param>
        /// <param name="size">本次反馈的尺寸参数。</param>
        /// <param name="tank">是否使用坦克来源标识。</param>
        /// <param name="duration">本阶段持续时间，单位为秒。</param>
        public BattleVisualEvent(BattleEffect kind, Vector2 position, float size = 1, bool tank = false, float duration = 0)
        { Kind = kind; Position = position; Size = size; Tank = tank; Duration = duration; }
    }
    /// <summary>单局唯一结算通知；界面及音频订阅此事件，不能反过来决定胜负。</summary>
    public struct BattleEndedEvent
    {
        /// <summary>本局是否获胜。</summary>
        public bool Won;
        /// <summary>所有结算奖励计入后的最终分数。</summary>
        public int Score;
        /// <summary>本局有效生存秒数，不含暂停和选卡时间。</summary>
        public float Seconds;
    }
    /// <summary>难度阶段切换通知，用于波次提示与高压音乐。</summary>
    public struct BattleWaveChangedEvent
    { 
        /// <summary>已经切换到的零基难度阶段索引。</summary>
        public int PhaseIndex;
    }
}
