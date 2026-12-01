using QFramework;

namespace HotUpdate.Battle
{
    /// <summary>命令只承载玩家意图并转交 System，所有状态校验和数值结算留在 System 内。</summary>
    public sealed class StartBattleCommand : AbstractCommand
    {
        /// <summary>要在开局时复制与校验的战斗配置。</summary>
        private readonly BattleSettings _settings;
        /// <summary>捕获本次开局配置，执行时由战斗系统生成独立快照。</summary>
        /// <param name="settings">开局时复制与校验的战斗参数。</param>
        public StartBattleCommand(BattleSettings settings) { _settings = settings; }
        /// <summary>将开局意图转交战斗系统，不在命令内改写模型。</summary>
        protected override void OnExecute() => this.GetSystem<IBattleSystem>().StartBattle(_settings);
    }
    /// <summary>主动技能请求，返回战斗系统是否接受释放。</summary>
    public sealed class CastSkillCommand : AbstractCommand<bool>
    {
        /// <summary>请求战斗系统释放技能，返回是否通过状态与冷却检查。</summary>
        protected override bool OnExecute() => this.GetSystem<IBattleSystem>().CastSkill();
    }
    /// <summary>玩家或生命周期触发的暂停/继续请求。</summary>
    public sealed class PauseBattleCommand : AbstractCommand
    {
        /// <summary>目标暂停状态；恢复时由战斗系统还原暂停前状态。</summary>
        private readonly bool _paused;
        /// <summary>捕获需要应用的暂停状态。</summary>
        /// <param name="paused">是否进入暂停；假表示显式请求继续。</param>
        public PauseBattleCommand(bool paused) { _paused = paused; }
        /// <summary>将暂停或继续请求交给战斗系统。</summary>
        protected override void OnExecute() => this.GetSystem<IBattleSystem>().SetPaused(_paused);
    }
    /// <summary>停止单局并清理运行状态的命令。</summary>
    public sealed class StopBattleCommand : AbstractCommand
    {
        /// <summary>请求战斗系统停止当前局并回收逻辑对象。</summary>
        protected override void OnExecute() => this.GetSystem<IBattleSystem>().StopBattle();
    }

    /// <summary>携带索引与令牌的强化提交请求，避免过期回调重复生效。</summary>
    public sealed class ChooseUpgradeCommand : AbstractCommand<bool>
    {
        /// <summary>
        /// _index：当前三项候选中的零基卡牌索引。
        /// _token：点击时捕获的候选令牌，用于拒绝过期或重复提交。
        /// </summary>
        private readonly int _index,_token;
        /// <summary>捕获玩家选中的卡位及本轮候选令牌。</summary>
        /// <param name="index">零基列表或卡位索引。</param>
        /// <param name="token">当前候选令牌，必须与模型一致。</param>
        public ChooseUpgradeCommand(int index,int token){_index=index;_token=token;}
        /// <summary>将带令牌的选卡请求交给战斗系统，返回是否成功结算。</summary>
        protected override bool OnExecute()=>this.GetSystem<IBattleSystem>().ChooseUpgrade(_index,_token);
    }
}
