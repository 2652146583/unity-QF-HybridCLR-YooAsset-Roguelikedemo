using System;
using System.Collections.Generic;
using QFramework;
using UnityEngine;

namespace HotUpdate.Battle
{
    /// <summary>QF 单局成长规则接口，负责经验阈值与候选生成/提交。</summary>
    public interface IRunProgressSystem : ISystem
    {
        /// <summary>重置本局成长并建立独立随机源，保持刷怪序列不受抽卡次数影响。</summary>
        /// <param name="config">本局使用的配置。</param>
        /// <param name="seed">本局随机种子；强化系统会派生独立随机序列。</param>
        void StartRun(GrowthSettings config, int seed);
        /// <summary>清空等级、经验、候选与强化，递增令牌使旧局回调失效。</summary>
        void StopRun();
        /// <summary>累计正数经验并限制整数溢出；关闭成长或满级时忽略。</summary>
        /// <param name="amount">本次获得的经验点数；非正值、关闭成长或满级时忽略。</param>
        void AddExperience(int amount);
        /// <summary>是否可在固定步末尾生成一轮升级候选。</summary>
        bool NeedsChoice { get; }
        /// <summary>消耗一次升级阈值并保留溢出经验，加权无放回生成三个不同候选。</summary>
        /// <param name="health">当前基地生命。</param>
        /// <param name="maximum">基地生命上限。</param>
        void OpenChoice(int health, int maximum);
        /// <summary>用索引与令牌校验提交，累计持续强化并清空候选；即时恢复由战斗系统处理。</summary>
        /// <param name="index">零基列表或卡位索引。</param>
        /// <param name="token">当前候选令牌，必须与模型一致。</param>
        /// <param name="selected">成功时返回选中的强化定义，失败时为空。</param>
        bool TryChoose(int index, int token, out UpgradeDefinition selected);
    }
    /// <summary>经验与随机强化规则；不访问场景或 UI，使用独立种子保证可复现且不打乱刷怪随机序列。</summary>
    public sealed class RunProgressSystem : AbstractSystem, IRunProgressSystem
    {
        /// <summary>成长系统持有的可写本局成长状态。</summary>
        private RunProgressModel _model;
        /// <summary>强化候选专用随机源，不消耗刷怪随机序列。</summary>
        private System.Random _random;
        /// <summary>跨局递增的候选令牌计数，避免旧界面回调在重开后仍有效。</summary>
        private int _token;
        /// <summary>获取本系统唯一写入的成长 Model。</summary>
        protected override void OnInit() { _model=(RunProgressModel)this.GetModel<IRunProgressModel>(); }
        /// <summary>重置本局成长并建立独立随机源，保持刷怪序列不受抽卡次数影响。</summary>
        /// <param name="config">本局使用的配置。</param>
        /// <param name="seed">本局随机种子；强化系统会派生独立随机序列。</param>
        public void StartRun(GrowthSettings config,int seed)
        {
            StopRun(); _model.Config=config;
            _model.RequiredExperience.Value=Requirement(1);
            _random=new System.Random(seed ^ 0x4b1da);
        }
        /// <summary>清空等级、经验、候选与强化，递增令牌使旧局回调失效。</summary>
        public void StopRun()
        {
            _model.Config=null;
            _model.Level.Value=1;_model.Experience.Value=_model.TotalExperience=0;
            _model.RequiredExperience.Value=100;_model.ChoicePending=false;_model.OfferToken=++_token;
            _model.Options.Clear();_model.Stacks.Clear();_model.Modifiers=new RunModifiers();
        }
        /// <summary>累计正数经验并限制整数溢出；关闭成长或满级时忽略。</summary>
        /// <param name="amount">本次获得的经验点数；非正值、关闭成长或满级时忽略。</param>
        public void AddExperience(int amount)
        {
            if(_model.Config==null||!_model.Config.Enabled||_model.MaxLevelReached||amount<=0) return;
            _model.Experience.Value=(int)Math.Min(100000000L,(long)_model.Experience.Value+amount);
            _model.TotalExperience=(int)Math.Min(int.MaxValue,(long)_model.TotalExperience+amount);
        }
        /// <summary>是否满足升级阈值且尚无待选候选；关闭成长或满级时始终为假。</summary>
        public bool NeedsChoice => _model.Config!=null&&_model.Config.Enabled&&!_model.ChoicePending&&!_model.MaxLevelReached&&_model.Experience.Value>=_model.RequiredExperience.Value;
        /// <summary>读取指定等级的升级阈值，超出经验数组后按增长系数延展并限制上限。</summary>
        /// <param name="level">当前等级，从一级开始。</param>
        private int Requirement(int level)
        {
            var c=_model.Config;
            if(level-1<c.ExperienceCurve.Length) return c.ExperienceCurve[level-1];
            return Mathf.Clamp(Mathf.CeilToInt(c.ExperienceCurve[c.ExperienceCurve.Length-1]*Mathf.Pow(c.CurveGrowth,level-c.ExperienceCurve.Length)),1,1000000);
        }
        /// <summary>消耗一次升级阈值并保留溢出经验，加权无放回生成三个不同候选。</summary>
        /// <param name="health">当前基地生命。</param>
        /// <param name="maximum">基地生命上限。</param>
        public void OpenChoice(int health,int maximum)
        {
            // 每轮只消耗当前阈值，保留超额经验；按类型去重并排除封顶/满血无效选项。
            if(!NeedsChoice) return;
            _model.Experience.Value-=_model.RequiredExperience.Value;_model.Level.Value++;
            _model.RequiredExperience.Value=_model.MaxLevelReached?0:Requirement(_model.Level.Value);
            // 按类型去重后的可抽候选；seen 同时记录常规强化和补给，保证三个不同类型。
            var pool=new List<UpgradeDefinition>();var seen=new HashSet<UpgradeKind>();
            foreach(var u in _model.Config.Upgrades)
            {
                if(u==null||u.Weight<=0||!Enum.IsDefined(typeof(UpgradeKind),u.Kind)||seen.Contains(u.Kind)) continue;
                if(u.MaxStacks>0&&_model.StackCount(u.Kind)>=u.MaxStacks) continue;
                //满血跳过
                if(u.Kind==UpgradeKind.Repair&&health>=maximum) continue;
                //额外攻击对于最大跳过
                if(u.Kind==UpgradeKind.Multishot&&_model.Modifiers.ExtraShots>=_model.Config.MaxExtraShots) continue;
                //技能达到缩减阈值跳过
                if(u.Kind==UpgradeKind.SkillCooldown&&_model.Modifiers.CooldownReduction>=_model.Config.MaxCooldownReduction) continue;
                //溅射伤害达到阈值跳过
                if(u.Kind==UpgradeKind.Splash&&_model.Modifiers.SplashRatio>=_model.Config.MaxSplashRatio)continue;
                seen.Add(u.Kind);pool.Add(u);
            }
            // 即使自定义池过小或全部封顶，也保证三个不同且有效的选择。
            foreach(var fallback in _model.Config.Supplies())
            {
                if(pool.Count>=3) break;
                if(seen.Add(fallback.Kind))pool.Add(fallback);
            }
            _model.Options.Clear();
            for(int n=0;n<3;n++)
            {
                // 当前剩余候选的总权重，每抽中一项就移除，下一轮重新累计。
                float total=0;foreach(var u in pool)total+=u.Weight;
                // 在总权重内取随机落点，逐项扣权重定位命中区间；默认索引用于浮点边界兜底。
                double value=_random.NextDouble()*total;int index=pool.Count-1;
                for(int i=0;i<pool.Count;i++){value-=pool[i].Weight;if(value<=0){index=i;break;}}
                _model.Options.Add(pool[index]);pool.RemoveAt(index);
            }
            _model.ChoicePending=true;_model.OfferToken=++_token;
            this.SendEvent(new UpgradeOfferedEvent{Token=_model.OfferToken});
        }
        /// <summary>用索引与令牌校验提交，累计持续强化并清空候选；即时恢复由战斗系统处理。</summary>
        /// <param name="index">零基列表或卡位索引。</param>
        /// <param name="token">当前候选令牌，必须与模型一致。</param>
        /// <param name="selected">成功时返回选中的强化定义，失败时为空。</param>
        public bool TryChoose(int index,int token,out UpgradeDefinition selected)
        {
            // 令牌校验先于一切数值修改，重复点击和上一局残留回调都会返回 false。
            selected=null;
            if(!_model.ChoicePending||token!=_model.OfferToken||index<0||index>=_model.Options.Count)return false;
            selected=_model.Options[index];var m=_model.Modifiers;float a=selected.Amount;
            switch(selected.Kind)
            {
                case UpgradeKind.Damage:m.DamageBonus+=a;break;
                case UpgradeKind.FireRate:m.FireRateBonus+=a;break;
                case UpgradeKind.Multishot:m.ExtraShots=Mathf.Clamp(m.ExtraShots+Mathf.RoundToInt(a),0,_model.Config.MaxExtraShots);break;
                case UpgradeKind.Splash:m.SplashRatio=Mathf.Min(_model.Config.MaxSplashRatio,m.SplashRatio+a);m.SplashRadius=Mathf.Max(m.SplashRadius,selected.Radius);break;
                case UpgradeKind.SkillDamage:m.SkillDamageBonus+=a;break;
                case UpgradeKind.SkillRadius:m.SkillRadiusBonus+=a;break;
                case UpgradeKind.SkillCooldown:m.CooldownReduction=Mathf.Min(_model.Config.MaxCooldownReduction,m.CooldownReduction+a);break;
                case UpgradeKind.Reinforce:m.HealthBonus+=a;break;
            }
            _model.Stacks[selected.Kind]=_model.StackCount(selected.Kind)+1;
            _model.ChoicePending=false;_model.Options.Clear();return true;
        }
    }
}
