using System;
using UnityEngine;

namespace HotUpdate.Battle
{
    /// <summary>常规强化与兜底补给类型，枚举顺序也用于图标映射。</summary>
    public enum UpgradeKind
    { 
        /// <summary>炮塔伤害。</summary>
        Damage, 
        /// <summary>炮塔攻速。</summary>
        FireRate, 
        /// <summary>额外射击目标。</summary>
        Multishot, 
        /// <summary>弹丸溅射。</summary>
        Splash, 
        /// <summary>技能伤害。</summary>
        SkillDamage, 
        /// <summary>技能范围。</summary>
        SkillRadius, 
        /// <summary>技能冷却缩减。</summary>
        SkillCooldown, 
        /// <summary>基地生命上限。</summary>
        Reinforce, 
        /// <summary>立即修复。</summary>
        Repair, 
        /// <summary>兜底得分。</summary>
        SpareScore, 
        /// <summary>兜底修复或满血转得分。</summary>
        SpareRepair, 
        /// <summary>兜底技能充能或已就绪转得分。</summary>
        SpareRecharge
    }

    /// <summary>一张强化卡的策划定义；Description 使用占位符，避免调整数值后卡面仍显示旧文本。</summary>
    [Serializable]
    public sealed class UpgradeDefinition
    {
        /// <summary>强化类型；候选去重、叠层统计和效果结算均以此为键。</summary>
        public UpgradeKind Kind;
        /// <summary>卡牌标题及获得强化时的提示名称。</summary>
        public string Name;
        /// <summary>卡牌说明模板，支持 {percent}、{amount}、{radius} 占位符。</summary>
        [TextArea] public string Description;
        /// <summary>强化数值；比例用小数，多重射击用额外目标数，补给得分用整数值。</summary>
        [Tooltip("伤害/攻速/技能/生命填写加成比例，多重射击填写额外弹数。")]
        public float Amount;
        /// <summary>溅射半径，单位为逻辑单位，仅爆裂类强化使用。</summary>
        [Tooltip("爆裂弹的范围。其余强化不使用。")]
        public float Radius = 1.3f;
        /// <summary>该类型最多获得次数；零表示不限制次数，仍受效果硬上限约束。</summary>
        [Min(0)] public int MaxStacks = 3;
        /// <summary>候选抽取权重；零表示不进入随机池。</summary>
        [Min(0)] public float Weight = 1;
        /// <summary>使用配置数值替换占位符后的完整说明。</summary>
        public string DisplayDescription => FormatDescription(Amount);
        /// <summary>根据本次实际生效的数值替换描述占位符，避免卡面宣称超出硬上限的收益。</summary>
        /// <param name="amount">考虑强化硬上限后，本次实际生效的强化数值。</param>
        public string FormatDescription(float amount) => (Description??string.Empty)
            .Replace("{percent}",Mathf.RoundToInt(amount*100).ToString())
            .Replace("{amount}",Mathf.RoundToInt(amount).ToString())
            .Replace("{radius}",Radius.ToString("0.0"));
    }

    /// <summary>经验曲线、候选权重和强化硬上限；每局随 BattleSettings 一起复制，运行时不修改资产。</summary>
    [Serializable]
    public sealed class GrowthSettings
    {
        /// <summary>是否启用本局经验与三选一成长。</summary>
        public bool Enabled = true;
        /// <summary>本局等级上限；达到后不再获得经验或发起升级。</summary>
        [Range(2, 30)] public int MaxLevel = 12;
        /// <summary>从一级开始每次升级所需经验，超出数组后按增长系数延展。</summary>
        [Tooltip("从1级起，每次升级所需经验；不足时按最后一项和增长系数延展。")]
        public int[] ExperienceCurve = { 100, 140, 190, 250, 320, 400, 490, 590, 700, 820, 950 };
        /// <summary>经验曲线超出配置数组后的逐级增长倍率。</summary>
        [Min(1)] public float CurveGrowth = 1.25f;
        /// <summary>额外射击目标数硬上限，不含每轮原有的一发。</summary>
        [Header("强化效果上限")]
        [Range(0,6)] public int MaxExtraShots=2;
        /// <summary>溅射伤害相对直击伤害的累计比例上限。</summary>
        [Range(.1f,5)] public float MaxSplashRatio=1.5f;
        /// <summary>技能冷却缩减比例硬上限，防止冷却降至零。</summary>
        [Range(0,.9f)] public float MaxCooldownReduction=.65f;
        /// <summary>强化后的最小射击间隔，单位为秒；不会反向削弱更快的基础配置。</summary>
        [Min(.02f)] public float MinimumFireInterval=.08f;
        /// <summary>强化后的最小技能冷却，单位为秒；不会反向削弱更短的基础配置。</summary>
        [Min(.05f)] public float MinimumSkillCooldown=.3f;
        /// <summary>兜底得分补给的分数，也用于满血/技能已就绪时转换奖励。</summary>
        [Header("候选不足三项时的补给（不绕过强化叠加上限）")]
        [Min(1)] public int SupplyScore=50;
        /// <summary>兜底修补包按当前生命上限恢复的比例。</summary>
        [Range(.01f,1)] public float SupplyRepairRatio=.2f;
        /// <summary>常规强化定义池；按类型去重后加权抽取。</summary>
        public UpgradeDefinition[] Upgrades = Defaults();
        /// <summary>创建默认常规强化定义，每次返回独立数组与卡牌对象。</summary>
        public static UpgradeDefinition[] Defaults() => new[] {
            new UpgradeDefinition { Kind=UpgradeKind.Damage, Name="蜡笔加粗", Description="炮塔伤害增加{percent}%", Amount=.25f, MaxStacks=0 },
            new UpgradeDefinition { Kind=UpgradeKind.FireRate, Name="发条加速", Description="炮塔攻击速度增加{percent}%", Amount=.18f, MaxStacks=0 },
            new UpgradeDefinition { Kind=UpgradeKind.Multishot, Name="双联炮架", Description="每轮额外攻击{amount}个不同目标", Amount=1, MaxStacks=2, Weight=.7f },
            new UpgradeDefinition { Kind=UpgradeKind.Splash, Name="颜料开花", Description="炮弹命中后在{radius}格内造成{percent}%额外伤害", Amount=.35f, Radius=1.3f, MaxStacks=3, Weight=.8f },
            new UpgradeDefinition { Kind=UpgradeKind.SkillDamage, Name="重磅印章", Description="涂鸦冲击伤害增加{percent}%", Amount=.4f, MaxStacks=4 },
            new UpgradeDefinition { Kind=UpgradeKind.SkillRadius, Name="大号画圈", Description="涂鸦冲击范围增加{percent}%", Amount=.15f, MaxStacks=3 },
            new UpgradeDefinition { Kind=UpgradeKind.SkillCooldown, Name="速干颜料", Description="技能冷却减少{percent}%，立即缩短剩余冷却", Amount=.1f, MaxStacks=5 },
            new UpgradeDefinition { Kind=UpgradeKind.Reinforce, Name="纸箱加固", Description="生命上限增加{percent}%，并补充增加的生命", Amount=.2f, MaxStacks=0 },
            new UpgradeDefinition { Kind=UpgradeKind.Repair, Name="应急胶带", Description="立即修复{percent}%基地生命", Amount=.3f, MaxStacks=0, Weight=.6f }
        };
        /// <summary>创建三种兜底补给，使常规候选不足时仍能提供三个不同选项。</summary>
        public UpgradeDefinition[] Supplies()=>new[]{
            new UpgradeDefinition{Kind=UpgradeKind.SpareScore,Name="战利品印章",Description="本局得分增加{amount}",Amount=SupplyScore,MaxStacks=0},
            new UpgradeDefinition{Kind=UpgradeKind.SpareRepair,Name="备用修补包",Description="修复{percent}%生命，满血时增加得分",Amount=SupplyRepairRatio,MaxStacks=0},
            new UpgradeDefinition{Kind=UpgradeKind.SpareRecharge,Name="备用颜料罐",Description="技能立即就绪，已就绪时增加得分",Amount=1,MaxStacks=0}
        };
        /// <summary>校验经验曲线、强化硬上限、权重和卡牌数值。</summary>
        public void Validate()
        {
            MaxLevel = Mathf.Clamp(MaxLevel, 2, 30);
            if (ExperienceCurve == null || ExperienceCurve.Length == 0) ExperienceCurve = new[] { 100 };
            for (int i=0;i<ExperienceCurve.Length;i++) ExperienceCurve[i]=Mathf.Clamp(ExperienceCurve[i],1,1000000);
            CurveGrowth = float.IsNaN(CurveGrowth) || float.IsInfinity(CurveGrowth) ? 1.25f : Mathf.Clamp(CurveGrowth,1,3);
            MaxExtraShots=Mathf.Clamp(MaxExtraShots,0,6);
            MaxSplashRatio=Finite(MaxSplashRatio,1.5f,.1f,5);
            MaxCooldownReduction=Finite(MaxCooldownReduction,.65f,0,.9f);
            MinimumFireInterval=Finite(MinimumFireInterval,.08f,.02f,10);
            MinimumSkillCooldown=Finite(MinimumSkillCooldown,.3f,.05f,30);
            SupplyScore=Mathf.Clamp(SupplyScore,1,100000);SupplyRepairRatio=Finite(SupplyRepairRatio,.2f,.01f,1);
            if (Upgrades == null || Upgrades.Length == 0) Upgrades=Defaults();
            foreach(var u in Upgrades)
            {
                if(u==null) continue;
                u.Amount = float.IsNaN(u.Amount) || float.IsInfinity(u.Amount) ? .1f : Mathf.Clamp(u.Amount,.01f,u.Kind==UpgradeKind.SpareScore?100000:3);
                u.Weight = float.IsNaN(u.Weight) || float.IsInfinity(u.Weight) ? 1 : Mathf.Clamp(u.Weight,0,100);
                u.Radius = float.IsNaN(u.Radius) || float.IsInfinity(u.Radius) ? 1.3f : Mathf.Clamp(u.Radius,.1f,10);
                u.MaxStacks=Mathf.Clamp(u.MaxStacks,0,30);
                if(u.Kind==UpgradeKind.SpareScore)u.Amount=Mathf.Clamp(u.Amount,1,100000);
                if(u.Kind==UpgradeKind.Multishot)u.Amount=Mathf.Clamp(Mathf.RoundToInt(u.Amount),1,6);
            }
        }
        /// <summary>将非法浮点数替换为指定默认值，并裁剪至允许范围。</summary>
        /// <param name="value">需要校验或写入的数值。</param>
        /// <param name="fallback">遇到非有限浮点数时使用的默认值。</param>
        /// <param name="min">允许的最小值。</param>
        /// <param name="max">允许的最大值。</param>
        private static float Finite(float value,float fallback,float min,float max)=>float.IsNaN(value)||float.IsInfinity(value)?fallback:Mathf.Clamp(value,min,max);
    }
}
