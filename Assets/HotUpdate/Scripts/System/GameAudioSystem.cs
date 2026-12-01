using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using HotUpdate.Battle;
using QFramework;
using UnityEngine;
using YooAsset;

namespace HotUpdate.Audio
{
    /// <summary>QF 音频编排接口，统一用户偏好、生命周期与业务反馈。</summary>
    public interface IGameAudioSystem : ISystem
    {
        /// <summary>音频库和播放器是否均已就绪。</summary>
        bool Ready {get;} 
        /// <summary>运行时 AudioKit 适配组件，由系统统一创建和销毁。</summary>
        CardboardAudioPlayer Player {get;}
        /// <summary>异步加载并持有音频库，创建 AudioKit 适配器并补同步当前偏好与生命周期状态。</summary>
        UniTask InitializeAsync();
        /// <summary>音频就绪后播放业务音效；资源未就绪时直接跳过，不阻塞战斗。</summary>
        /// <param name="cue">需要查找或播放的业务音效类型。</param>
        void Play(AudioCue cue);
        /// <summary>记录有效用户手势，并允许播放器开始发声。</summary>
        void Unlock();
        /// <summary>切换期望音乐模式，菜单或新局开始时清理旧暂停/选卡状态。</summary>
        /// <param name="mode">目标音乐业务模式。</param>
        void SetMode(GameMusic mode);
        /// <summary>同步玩家确认式暂停，与后台状态合并决定是否挂起音频。</summary>
        /// <param name="paused">是否进入暂停；假表示显式请求继续。</param>
        void SetPaused(bool paused);
        /// <summary>同步选卡状态，压低音乐并停止/过滤战斗短音效。</summary>
        /// <param name="choosing">是否正处于玩家选卡阶段。</param>
        void SetChoosing(bool choosing);
        /// <summary>同步平台前后台状态，后台期间暂停音乐并清空短音效。</summary>
        /// <param name="background">应用是否在后台。</param>
        void SetBackground(bool background);
        /// <summary>切换音乐偏好并通过 Utility 保存，再同步播放器。</summary>
        void ToggleMusic();
        /// <summary>切换音效偏好并通过 Utility 保存，再同步播放器。</summary>
        void ToggleSound();
    }
    /// <summary>QF 表现系统；YooAsset 持有音频库，声音不参与任何战斗数值。</summary>
    public sealed class GameAudioSystem : AbstractSystem,IGameAudioSystem
    {
        /// <summary>可写音频偏好 Model，切换开关后统一保存。</summary>
        private GameAudioModel _settings;
        /// <summary>YooAsset 音频库资源句柄，跨面板复用并在系统释放时归还。</summary>
        private AssetHandle _handle;
        /// <summary>音频异步初始化的取消源，销毁系统时取消等待。</summary>
        private CancellationTokenSource _cts;
        /// <summary>异步加载的音频配置及剪辑依赖。</summary>
        private CardboardAudioBank _bank;
        /// <summary>
        /// _initializing：初始化重入锁，防止重复加载音频库。
        /// _disposed：系统是否已释放，阻止异步回调重新创建播放器。
        /// _paused：玩家确认式暂停状态。
        /// _choosing：选卡状态，播放器就绪前也保留以便补同步。
        /// _background：平台是否处于后台；与玩家暂停合并决定音频挂起。
        /// _unlocked：是否已发生有效用户手势，加载完成后同步给播放器。
        /// </summary>
        private bool _initializing,_disposed,_paused,_choosing,_background,_unlocked;
        /// <summary>当前期望的音乐模式。</summary>
        private GameMusic _mode=GameMusic.Menu;
        /// <summary>
        /// _visual：战斗表现事件订阅，映射射击、受击与技能音效。
        /// _upgrade：升级候选事件订阅，播放升级提示。
        /// _wave：波次事件订阅，播放警报并切换高压音乐。
        /// _end：结算事件订阅，播放胜利或失败提示。
        /// </summary>
        private IUnRegister _visual,_upgrade,_wave,_end;
        /// <summary>音频偏好监听；即使由其他设置入口改变，也同步给已加载的播放器。</summary>
        private IUnRegister _musicBinding, _soundBinding;
        /// <summary>运行时 AudioKit 适配组件，由系统统一创建和销毁。</summary>
        public CardboardAudioPlayer Player {get;private set;}
        /// <summary>音频库和播放器是否均已就绪。</summary>
        public bool Ready=>_bank!=null&&Player!=null;
        /// <summary>获取偏好模型，订阅战斗视觉、升级、波次和结算事件。</summary>
        protected override void OnInit()
        {
            _settings=(GameAudioModel)this.GetModel<IGameAudioModel>();
            _musicBinding = _settings.MusicEnabled.Register(_ => ApplySettings());
            _soundBinding = _settings.SoundEnabled.Register(_ => ApplySettings());
            _visual=this.RegisterEvent<BattleVisualEvent>(OnVisual);
            _upgrade=this.RegisterEvent<UpgradeOfferedEvent>(_=>Play(AudioCue.LevelUp));
            _wave=this.RegisterEvent<BattleWaveChangedEvent>(wave=>
            {Play(AudioCue.Wave);if(_bank!=null&&wave.PhaseIndex>=_bank.DangerPhaseIndex)SetMode(GameMusic.Danger);});
            _end=this.RegisterEvent<BattleEndedEvent>(result=>
            {SetChoosing(false);SetPaused(false);SetMode(GameMusic.Result);Play(result.Won?AudioCue.Win:AudioCue.Lose);});
        }
        /// <summary>异步加载并持有音频库，创建 AudioKit 适配器并补同步当前偏好与生命周期状态。</summary>
        public async UniTask InitializeAsync()
        {
            // 系统持有唯一资源句柄，面板切换和重开复用声音库；销毁时取消等待并统一释放。
            if(Ready||_initializing||_disposed)return;
            _initializing=true;_cts=new CancellationTokenSource();
            try
            {
                _handle=YooKit.Package.LoadAssetAsync<CardboardAudioBank>("CardboardAudioBank");
                await UniTask.WaitUntil(()=>_handle.IsDone,cancellationToken:_cts.Token);
                if(_disposed)return;
                if(_handle.Status!=EOperationStatus.Succeeded)throw new InvalidOperationException(_handle.Error);
                _bank=_handle.GetAssetObject<CardboardAudioBank>();
                if(_bank==null)throw new InvalidOperationException("音频配置资源为空");
                var go=new GameObject("[CardboardAudio]");UnityEngine.Object.DontDestroyOnLoad(go);
                Player=go.AddComponent<CardboardAudioPlayer>();Player.Initialize(_bank,Unlock);
                Player.SetEnabled(_settings.MusicEnabled.Value,_settings.SoundEnabled.Value);
                Player.SetUnlocked(_unlocked);Player.ChangeMusic(_mode);
                Player.SetChoosing(_choosing);Player.SetSuspended(_paused||_background);
            }
            catch(OperationCanceledException){}
            catch(Exception error){Debug.LogWarning("[Audio] 音频加载失败，游戏继续："+error.Message);_handle?.Release();_handle=null;}
            finally{_initializing=false;}
        }
        /// <summary>记录有效用户手势，并允许播放器开始发声。</summary>
        public void Unlock(){_unlocked=true;if(Player!=null)Player.SetUnlocked(true);}
        /// <summary>音频就绪后播放业务音效；资源未就绪时直接跳过，不阻塞战斗。</summary>
        /// <param name="cue">需要查找或播放的业务音效类型。</param>
        public void Play(AudioCue cue){if(Ready)Player.Play(cue);}
        /// <summary>切换期望音乐模式，菜单或新局开始时清理旧暂停/选卡状态。</summary>
        /// <param name="mode">目标音乐业务模式。</param>
        public void SetMode(GameMusic mode)
        {
            _mode=mode;
            if(mode==GameMusic.Menu||mode==GameMusic.Battle){_paused=false;_choosing=false;}
            if(Player!=null){Player.SetChoosing(_choosing);Player.SetSuspended(_paused||_background);Player.ChangeMusic(mode);}
        }
        /// <summary>同步玩家确认式暂停，与后台状态合并决定是否挂起音频。</summary>
        /// <param name="paused">是否进入暂停；假表示显式请求继续。</param>
        public void SetPaused(bool paused){_paused=paused;if(Player!=null)Player.SetSuspended(_paused||_background);}
        /// <summary>同步选卡状态，压低音乐并停止/过滤战斗短音效。</summary>
        /// <param name="choosing">是否正处于玩家选卡阶段。</param>
        public void SetChoosing(bool choosing){_choosing=choosing;if(Player!=null)Player.SetChoosing(choosing);}
        /// <summary>同步平台前后台状态，后台期间暂停音乐并清空短音效。</summary>
        /// <param name="background">应用是否在后台。</param>
        public void SetBackground(bool background){_background=background;if(Player!=null)Player.SetSuspended(_paused||_background);}
        /// <summary>切换音乐偏好并通过 Utility 保存，再同步播放器。</summary>
        public void ToggleMusic(){Unlock();_settings.MusicEnabled.Value=!_settings.MusicEnabled.Value;_settings.Save();Play(AudioCue.Click);}
        /// <summary>切换音效偏好并通过 Utility 保存，再同步播放器。</summary>
        public void ToggleSound(){Unlock();_settings.SoundEnabled.Value=!_settings.SoundEnabled.Value;_settings.Save();Play(AudioCue.Click);}
        /// <summary>将音乐与音效两个独立偏好同步给已创建的播放器。</summary>
        private void ApplySettings(){if(Player!=null)Player.SetEnabled(_settings.MusicEnabled.Value,_settings.SoundEnabled.Value);}
        /// <summary>将战斗表现阶段映射为音效；技能重击按主命中事件播放，避免每个目标叠音。</summary>
        /// <param name="e">由战斗系统广播的表现事件。</param>
        private void OnVisual(BattleVisualEvent e)
        {
            switch(e.Kind)
            {
                case BattleEffect.TurretShot:Play(AudioCue.Shot);break;
                case BattleEffect.EnemyShot:Play(AudioCue.TankShot);break;
                case BattleEffect.Hit:Play(AudioCue.Hit);break;
                case BattleEffect.Death:Play(AudioCue.EnemyPop);break;
                case BattleEffect.BaseHit:Play(AudioCue.BaseHit);break;
                case BattleEffect.SkillWarning:Play(AudioCue.SkillDraw);break;
                case BattleEffect.Skill:Play(AudioCue.SkillSwing);break;
                case BattleEffect.SkillImpact:Play(AudioCue.SkillStamp);break;
                // 一次技能多个目标只保留一个主重击；空放也有落地声。
                case BattleEffect.Splash:Play(AudioCue.Splash);break;
            }
        }
        /// <summary>取消异步等待、注销事件、销毁播放器并释放 YooAsset 资源句柄。</summary>
        protected override void OnDeinit()
        {
            _disposed=true;_cts?.Cancel();_cts?.Dispose();_cts=null;
            _musicBinding?.UnRegister(); _soundBinding?.UnRegister();
            _musicBinding = _soundBinding = null;
            _visual?.UnRegister();_upgrade?.UnRegister();_wave?.UnRegister();_end?.UnRegister();
            if(Player!=null){Player.Shutdown();UnityEngine.Object.Destroy(Player.gameObject);Player=null;}
            _bank=null;_handle?.Release();_handle=null;
        }
    }
}
