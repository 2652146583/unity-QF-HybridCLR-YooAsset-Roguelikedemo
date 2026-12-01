namespace HotUpdate.Battle
{
    /// <summary>新的三选一候选已就绪；UI 用 Token 识别这一轮，实际内容从成长 Model 读取。</summary>
    public struct UpgradeOfferedEvent
    { 
        /// <summary>新候选的唯一令牌；UI 提交时必须携带同一值。</summary>
        public int Token;
    }
}
