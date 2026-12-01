namespace HotUpdate.Battle
{
    /// <summary>本局累计加成；百分比按基础值相加，额外目标数为整数，每次开局重新创建。</summary>
    public sealed class RunModifiers
    {
        /// <summary>炮塔伤害累计加成比例，按基础伤害相加。</summary>
        public float DamageBonus { get; internal set; }
        /// <summary>攻击速度累计加成比例；实际间隔为基础间隔除以一加该值。</summary>
        public float FireRateBonus { get; internal set; }
        /// <summary>每轮额外攻击的不同目标数。</summary>
        public int ExtraShots { get; internal set; }
        /// <summary>溅射伤害占直击伤害的累计比例，不重复伤害直击目标。</summary>
        public float SplashRatio { get; internal set; }
        /// <summary>溅射半径，单位为逻辑单位；多次强化取最大半径。</summary>
        public float SplashRadius { get; internal set; }
        /// <summary>主动技能伤害的累计加成比例。</summary>
        public float SkillDamageBonus { get; internal set; }
        /// <summary>主动技能半径的累计加成比例。</summary>
        public float SkillRadiusBonus { get; internal set; }
        /// <summary>主动技能冷却累计缩减比例，受成长配置硬上限约束。</summary>
        public float CooldownReduction { get; internal set; }
        /// <summary>基地生命上限累计加成比例。</summary>
        public float HealthBonus { get; internal set; }
    }
}
