using QFramework;
using UnityEngine;

namespace HotUpdate.Utility
{
    /// <summary>最高分存取 Utility 接口，与战斗和界面生命周期分离。</summary>
    public interface IBestScoreStore : IUtility
    {
        /// <summary>读取并归一化最高分；没有存档或存档为负数时返回零。</summary>
        int Load();
        /// <summary>仅在本局分数超过旧纪录时写入并保存，返回最终最高分。</summary>
        /// <param name="score">本局分数，负数按零处理。</param>
        /// <param name="isNewRecord">返回本次是否严格超过旧最高分。</param>
        int Record(int score,out bool isNewRecord);
    }
    /// <summary>最高分的存取规则：负数归零，仅在打破纪录时保存，保留原存档键兼容旧数据。</summary>
    public sealed class BestScoreStore : IBestScoreStore
    {
        /// <summary>最高分存档键，保持不变以兼容既有存档。</summary>
        public const string Key = "CardboardKeep.BestScore.v1";
        /// <summary>构造时注入的持久化边界，可替换为其他存储实现。</summary>
        private readonly IPreferenceStorage _storage;
        /// <summary>注入持久化工具，使最高分规则与具体存储方式分离。</summary>
        /// <param name="storage">通过 QF Utility 注入的本地存储接口。</param>
        public BestScoreStore(IPreferenceStorage storage){_storage=storage;}
        /// <summary>读取并归一化最高分；没有存档或存档为负数时返回零。</summary>
        public int Load() => Mathf.Max(0, _storage.GetInt(Key, 0));

        /// <summary>仅在本局分数超过旧纪录时写入并保存，返回最终最高分。</summary>
        /// <param name="score">本局分数，负数按零处理。</param>
        /// <param name="isNewRecord">返回本次是否严格超过旧最高分。</param>
        public int Record(int score, out bool isNewRecord)
        {
            // 先读取旧纪录，只在严格提高时写入与保存，减少无效存储操作。
            var previous = Load();
            score = Mathf.Max(0, score);
            isNewRecord = score > previous;
            if (!isNewRecord) return previous;
            _storage.SetInt(Key, score);
            _storage.Save();
            return score;
        }
    }
}
