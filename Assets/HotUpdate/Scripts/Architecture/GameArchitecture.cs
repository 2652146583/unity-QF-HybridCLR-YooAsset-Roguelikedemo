using QFramework;
using UnityEngine;

namespace HotUpdate
{
    /// <summary>
    /// 热更新业务的唯一 QF 架构入口。Utility 提供持久化边界，Model 保存状态，System 实现规则。
    /// 注册先于各模块初始化；UI 通过命令和事件交互，不直接改写 Model 的内部字段。
    /// </summary>
    public class GameArchitecture : Architecture<GameArchitecture>
    {
#if UNITY_EDITOR
        /// <summary>进入编辑器播放前释放旧架构，兼容关闭 Domain Reload 的重复运行。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEditorPlayState()
        {
            // 兼容关闭 Domain Reload 的编辑器：清理上一轮事件、音频句柄及静态架构实例。
            if (mArchitecture != null) mArchitecture.Deinit();
        }
#endif

        /// <summary>注册持久化 Utility、Model 和 System，并指定 YooAsset 面板加载器。</summary>
        protected override void Init()
        {
            // 保持旧存档键；替换本地存储实现只需替换此注册点。
            var storage=RegisterUtility<Utility.IPreferenceStorage>(new Utility.PlayerPrefsStorage());
            RegisterUtility<Utility.IBestScoreStore>(new Utility.BestScoreStore(storage));
            UIKit.Config.PanelLoaderPool = new YooAssetPanelLoaderPool();
            RegisterModel<Battle.IBattleModel>(new Battle.BattleModel());
            RegisterModel<Battle.IRunProgressModel>(new Battle.RunProgressModel());
            RegisterSystem<Battle.IRunProgressSystem>(new Battle.RunProgressSystem());
            RegisterSystem<Battle.IBattleSystem>(new Battle.BattleSystem());
            RegisterModel<Audio.IGameAudioModel>(new Audio.GameAudioModel());
            RegisterSystem<Audio.IGameAudioSystem>(new Audio.GameAudioSystem());
        }
    }
}
