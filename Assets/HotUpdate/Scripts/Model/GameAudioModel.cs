using QFramework;
using HotUpdate.Utility;

namespace HotUpdate.Audio
{
    /// <summary>供 UI 读取的音乐与音效独立偏好。</summary>
    public interface IGameAudioModel : IModel
    {
        /// <summary>音乐偏好开关；默认开启，保存后跨启动保留。</summary>
        IReadonlyBindableProperty<bool> MusicEnabled {get;}
        /// <summary>音效偏好开关；与音乐开关独立。</summary>
        IReadonlyBindableProperty<bool> SoundEnabled {get;}
    }
    /// <summary>保存当前音频偏好；实际 PlayerPrefs 读写交给 Utility，避免状态层绑定具体存储方式。</summary>
    public sealed class GameAudioModel : AbstractModel,IGameAudioModel
    {
        /// <summary>
        /// MusicKey：音乐偏好的持久化键，保持旧键以兼容已有设置。
        /// SoundKey：音效偏好的持久化键。
        /// </summary>
        public const string MusicKey="CardboardKeep.Audio.Music.v1",SoundKey="CardboardKeep.Audio.Sound.v1";
        /// <summary>音乐偏好开关；默认开启，保存后跨启动保留。</summary>
        public BindableProperty<bool> MusicEnabled { get; } = new BindableProperty<bool>(true);
        /// <summary>音乐开关的只读监听入口。</summary>
        IReadonlyBindableProperty<bool> IGameAudioModel.MusicEnabled => MusicEnabled;
        /// <summary>音效偏好开关；与音乐开关独立。</summary>
        public BindableProperty<bool> SoundEnabled { get; } = new BindableProperty<bool>(true);
        /// <summary>音效开关的只读监听入口。</summary>
        IReadonlyBindableProperty<bool> IGameAudioModel.SoundEnabled => SoundEnabled;
        /// <summary>由架构注入的持久化 Utility，Model 不直接调用 PlayerPrefs。</summary>
        private IPreferenceStorage _storage;
        /// <summary>通过存储 Utility 恢复音乐与音效偏好，缺省均开启。</summary>
        protected override void OnInit()
        {_storage=this.GetUtility<IPreferenceStorage>();MusicEnabled.Value=_storage.GetInt(MusicKey,1)!=0;SoundEnabled.Value=_storage.GetInt(SoundKey,1)!=0;}
        /// <summary>把两个独立音频开关写入 Utility 并提交持久化。</summary>
        internal void Save(){_storage.SetInt(MusicKey,MusicEnabled.Value?1:0);_storage.SetInt(SoundKey,SoundEnabled.Value?1:0);_storage.Save();}
    }
}
