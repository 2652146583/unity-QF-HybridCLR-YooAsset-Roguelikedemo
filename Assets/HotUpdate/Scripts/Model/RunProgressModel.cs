using System.Collections.Generic;
using QFramework;

namespace HotUpdate.Battle
{
    /// <summary>供控制器和 UI 读取的本局经验、等级与强化状态。</summary>
    public interface IRunProgressModel : IModel
    {
        /// <summary>本局等级，从一级开始，生成一轮候选时升一级。</summary>
        IReadonlyBindableProperty<int> Level { get; }
        /// <summary>当前等级尚未消耗的经验，包含可触发连续升级的溢出经验。</summary>
        IReadonlyBindableProperty<int> Experience { get; }
        /// <summary>下次升级需要消耗的经验；满级时为零。</summary>
        IReadonlyBindableProperty<int> RequiredExperience { get; }
        /// <summary>本局累计获得的有效经验，不随升级消耗减少。</summary>
        int TotalExperience { get; }
        /// <summary>是否有等待玩家提交的强化候选。</summary>
        bool ChoicePending { get; }
        /// <summary>当前候选令牌；重开与新一轮候选都会使旧回调失效。</summary>
        int OfferToken { get; }
        /// <summary>是否已达到本局配置的等级上限。</summary>
        bool MaxLevelReached { get; }
        /// <summary>本局成长配置快照；未开局时为空。</summary>
        GrowthSettings Config { get; }
        /// <summary>本局累计强化数值，战斗 Model 共享读取。</summary>
        RunModifiers Modifiers { get; }
        /// <summary>当前三选一候选的只读列表。</summary>
        IReadOnlyList<UpgradeDefinition> Choices { get; }
        /// <summary>读取某种强化已获得次数；尚未获得时返回零。</summary>
        /// <param name="kind">需要查询已获得次数的强化类型。</param>
        int StackCount(UpgradeKind kind);
    }
    /// <summary>本局等级、溢出经验、叠层和待选候选；OfferToken 让过期 UI 回调失效。</summary>
    public sealed class RunProgressModel : AbstractModel, IRunProgressModel
    {
        /// <summary>本局等级，从一级开始，生成一轮候选时升一级。</summary>
        public BindableProperty<int> Level { get; } = new BindableProperty<int>(1);
        /// <summary>等级只读监听入口，界面不能通过接口写入。</summary>
        IReadonlyBindableProperty<int> IRunProgressModel.Level => Level;
        /// <summary>当前等级尚未消耗的经验，包含可触发连续升级的溢出经验。</summary>
        public BindableProperty<int> Experience { get; } = new BindableProperty<int>();
        /// <summary>当前经验只读监听入口。</summary>
        IReadonlyBindableProperty<int> IRunProgressModel.Experience => Experience;
        /// <summary>下次升级需要消耗的经验；满级时为零。</summary>
        public BindableProperty<int> RequiredExperience { get; } = new BindableProperty<int>(100);
        /// <summary>升级阈值只读监听入口，配置变化时可单独刷新经验条。</summary>
        IReadonlyBindableProperty<int> IRunProgressModel.RequiredExperience => RequiredExperience;
        /// <summary>本局累计获得的有效经验，不随升级消耗减少。</summary>
        public int TotalExperience { get; internal set; }
        /// <summary>是否有等待玩家提交的强化候选。</summary>
        public bool ChoicePending { get; internal set; }
        /// <summary>当前候选令牌；重开与新一轮候选都会使旧回调失效。</summary>
        public int OfferToken { get; internal set; }
        /// <summary>是否已达到本局配置的等级上限。</summary>
        public bool MaxLevelReached => Config != null && Level.Value >= Config.MaxLevel;
        /// <summary>本局成长配置快照；未开局时为空。</summary>
        public GrowthSettings Config { get; internal set; }
        /// <summary>本局累计强化数值，战斗 Model 共享读取。</summary>
        public RunModifiers Modifiers { get; internal set; } = new RunModifiers();
        /// <summary>当前三选一候选的只读列表。</summary>
        public IReadOnlyList<UpgradeDefinition> Choices => Options;
        /// <summary>由成长系统维护的候选容器，选中后清空。</summary>
        internal readonly List<UpgradeDefinition> Options = new List<UpgradeDefinition>(3);
        /// <summary>按强化类型记录本局已选择次数，用于上限判断与卡面显示。</summary>
        internal readonly Dictionary<UpgradeKind,int> Stacks = new Dictionary<UpgradeKind,int>();
        /// <summary>读取某种强化已获得次数；尚未获得时返回零。</summary>
        /// <param name="kind">需要查询已获得次数的强化类型。</param>
        public int StackCount(UpgradeKind kind) => Stacks.TryGetValue(kind,out var value)?value:0;
        /// <summary>成长模型使用字段初始值，具体单局状态由 StartRun 重置。</summary>
        protected override void OnInit() { }
    }
}
