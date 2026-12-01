using System;
using QFramework;
using UnityEngine;

namespace HotUpdate.Audio
{
    /// <summary>AudioKit 适配器：并发上限、变体、淡入淡出与后台策略，不另建 AudioSource。</summary>
    public sealed class CardboardAudioPlayer : MonoBehaviour
    {
        /// <summary>AudioKit 短音效声部记录，保存抢占与复用所需状态。</summary>
        private sealed class Voice
        {
            /// <summary>AudioKit 分配的播放对象，回收后该声部可复用。</summary>
            public AudioPlayer Player;
            /// <summary>当前音效优先级，用于满额时选择被替换声部。</summary>
            public int Priority;
            /// <summary>是否属于战斗音效，选卡时只停止此类声部。</summary>
            public bool Combat;
            /// <summary>预计播放结束的真实时间点，用于同优先级抢占排序。</summary>
            public float Until;
        }
        /// <summary>初始化时绑定的音频配置库。</summary>
        private CardboardAudioBank _bank;
        /// <summary>有限数量的声部记录，底层播放对象由 AudioKit 池管理。</summary>
        private Voice[] _voices;
        /// <summary>按音效枚举编号保存最近播放的真实时间，用于限频。</summary>
        private readonly float[] _last=new float[32];
        /// <summary>各类音效的变体轮换计数。</summary>
        private readonly int[] _variants=new int[32];
        /// <summary>首次检测到点击/触摸时调用的音频解锁回调。</summary>
        private Action _unlock;
        /// <summary>
        /// _musicOn：当前音乐偏好开关。
        /// _soundOn：当前音效偏好开关。
        /// _unlocked：是否已收到用户手势并允许发声。
        /// _suspended：是否因玩家暂停或切后台而挂起音频。
        /// _choosing：是否处于选卡状态；压低音乐并过滤战斗音效。
        /// _shut：是否已关闭或退出，防止销毁阶段重新创建 AudioKit 单例。
        /// </summary>
        private bool _musicOn=true,_soundOn=true,_unlocked,_suspended,_choosing,_shut;
        /// <summary>
        /// _wanted：目标音乐剪辑，等待当前音乐淡出后切换。
        /// _playing：当前已交给 AudioKit 的音乐剪辑。
        /// </summary>
        private AudioClip _wanted,_playing;
        /// <summary>
        /// _gain：当前淡入淡出的音量系数，范围为 0～1。
        /// _duckUntil：技能压低音乐效果结束的真实时间点。
        /// _resultAt：结算提示后切回菜单音乐的真实时间点；负数表示未安排。
        /// </summary>
        private float _gain,_duckUntil,_resultAt=-1;
        /// <summary>当前业务音乐模式。</summary>
        public GameMusic Mode {get;private set;}
        /// <summary>是否挂起播放，供流程验证读取。</summary>
        public bool Suspended=>_suspended;
        /// <summary>是否已通过用户交互解锁音频。</summary>
        public bool Unlocked=>_unlocked;
        /// <summary>成功交给 AudioKit 播放的短音效累计次数。</summary>
        public int PlayedCount {get;private set;}
        /// <summary>尚未回收到 AudioKit 池的活动短音效数量。</summary>
        public int ActiveVoiceCount {get{int n=0;if(_voices!=null)foreach(var v in _voices)if(v.Player!=null&&!v.Player.IsRecycled)n++;return n;}}
        /// <summary>初始化后的短音效并发容量。</summary>
        public int VoiceCapacity=>_voices==null?0:_voices.Length;
        /// <summary>AudioKit 当前音乐源；退出后返回空，避免创建新单例。</summary>
        public AudioSource ActiveMusic=>_shut?null:AudioKit.MusicPlayer.AudioSource;
        /// <summary>绑定音频库并预热 AudioKit 声音池，配置有限并发声部。</summary>
        /// <param name="bank">包含剪辑、音量、限频和优先级的音频库。</param>
        /// <param name="unlock">首次检测到用户手势时调用的解锁回调。</param>
        public void Initialize(CardboardAudioBank bank,Action unlock)
        {
            _bank=bank;_unlock=unlock;_voices=new Voice[Mathf.Clamp(bank.VoiceCount,4,10)];
            for(int i=0;i<_voices.Length;i++)_voices[i]=new Voice();
            for(int i=0;i<_last.Length;i++)_last[i]=-100;
            // 用点击剪辑静音预热全部声部，再一起停止，确保实际分配到足够的池对象。
            var warm=bank.Find(AudioCue.Click);
            if(warm!=null&&warm.Clips.Length>0)
            {
                // 同时分配再停止，预热 AudioKit 的声音池，战斗中复用。
                foreach(var v in _voices)v.Player=AudioKit.PlaySound(warm.Clips[0],loop:true,volume:0,playSoundMode:AudioKit.PlaySoundModes.EveryOne);
                StopVoices();
            }
        }
        /// <summary>设置音乐和音效独立开关，关闭音效时立即清空短音。</summary>
        /// <param name="music">是否启用音乐。</param>
        /// <param name="sound">是否启用音效。</param>
        public void SetEnabled(bool music,bool sound)
        {
            _musicOn=music;_soundOn=sound;if(!sound)StopVoices();
            if(!music)AudioKit.PauseMusic();else if(_unlocked&&!_suspended)AudioKit.ResumeMusic();
        }
        /// <summary>同步用户手势解锁状态，满足开关及生命周期条件后恢复音乐。</summary>
        /// <param name="unlocked">是否已收到允许音频播放的用户手势。</param>
        public void SetUnlocked(bool unlocked)
        {_unlocked=unlocked;if(_unlocked&&_musicOn&&!_suspended)AudioKit.ResumeMusic();}
        /// <summary>挂起时停止短音并暂停音乐，恢复时延续音乐播放位置。</summary>
        /// <param name="suspended">是否挂起音频，挂起期间不推进播放控制。</param>
        public void SetSuspended(bool suspended)
        {
            if(_shut)return;
            if(_suspended==suspended)return;_suspended=suspended;
            if(suspended){StopVoices();AudioKit.PauseMusic();}
            else if(_unlocked&&_musicOn)AudioKit.ResumeMusic();
        }
        /// <summary>进入选卡时停止战斗短音，界面交互音仍可播放。</summary>
        /// <param name="choosing">是否正处于玩家选卡阶段。</param>
        public void SetChoosing(bool choosing)
        {if(_choosing==choosing)return;_choosing=choosing;if(choosing)StopVoices(true);}
        /// <summary>更新目标曲目；结算时留出提示音时间，再自动返回菜单音乐。</summary>
        /// <param name="mode">目标音乐业务模式。</param>
        public void ChangeMusic(GameMusic mode)
        {
            if(Mode==mode&&(_wanted!=null||mode==GameMusic.Result))return;
            Mode=mode;
            if(mode==GameMusic.Result){StopVoices();_wanted=null;_resultAt=Time.unscaledTime+2.1f;return;}
            _resultAt=-1;
            if(mode==GameMusic.Menu||mode==GameMusic.Battle)StopVoices();
            _wanted=mode==GameMusic.Menu?_bank.MenuMusic:mode==GameMusic.Danger?_bank.DangerMusic:_bank.BattleMusic;
        }
        /// <summary>判断音效是否属于选卡期间需要过滤的战斗反馈。</summary>
        /// <param name="c">待判断的业务音效类型。</param>
        private static bool IsCombat(AudioCue c)=>c==AudioCue.Shot||c==AudioCue.Hit||c==AudioCue.EnemyPop||c==AudioCue.TankShot||c==AudioCue.BaseHit||c==AudioCue.Splash||c==AudioCue.SkillDraw||c==AudioCue.SkillSwing||c==AudioCue.SkillStamp||c==AudioCue.Wave;
        /// <summary>依次检查解锁、开关、暂停和限频，再按优先级从 AudioKit 声部池播放音效变体。</summary>
        /// <param name="cue">需要查找或播放的业务音效类型。</param>
        public void Play(AudioCue cue)
        {
            // 先做交互/静音/暂停/限频检查，再从 AudioKit 池中选声部；重要反馈可替换低优先短音。
            if(_shut||!_unlocked||!_soundOn||_suspended||(_choosing&&IsCombat(cue)))return;
            // 未配置或没有有效剪辑时直接跳过，不让音效缺失影响战斗流程。
            var config=_bank.Find(cue);if(config==null||config.Clips==null||config.Clips.Length==0)return;
            // 按音效枚举编号索引限频记录，使用真实时间避免选卡冻结交互音。
            int id=(int)cue;float now=Time.unscaledTime;
            if(now-_last[id]<config.MinimumInterval)return;
            // 轮换挑选音效变体，连续射击时避免总是重复同一段声音。
            var clip=config.Clips[_variants[id]++%config.Clips.Length];if(clip==null)return;
            // 优先选空闲声部；满额时再按优先级与预计结束时间决定是否替换。
            Voice slot=null;
            foreach(var v in _voices)if(v.Player==null||v.Player.IsRecycled){slot=v;break;}
            if(slot==null)
            {
                foreach(var v in _voices)if(slot==null||v.Priority<slot.Priority||(v.Priority==slot.Priority&&v.Until<slot.Until))slot=v;
                if(slot.Priority>config.Priority)return;
                slot.Player.Stop();
            }
            _last[id]=now;float pitch=1+UnityEngine.Random.Range(-config.PitchVariation,config.PitchVariation);
            slot.Priority=config.Priority;slot.Combat=IsCombat(cue);slot.Until=now+clip.length/pitch;
            // 闭包捕获本次声部，结束回调必须匹配播放对象，避免清空后来占用者。
            var selectedSlot=slot;
            slot.Player=AudioKit.PlaySound(clip,callBack:p=>{if(ReferenceEquals(selectedSlot.Player,p))selectedSlot.Player=null;},
                volume:Mathf.Clamp01(_bank.SoundVolume*config.Volume),pitch:pitch,playSoundMode:AudioKit.PlaySoundModes.EveryOne);
            PlayedCount++;
            if(cue==AudioCue.SkillSwing||cue==AudioCue.SkillStamp)_duckUntil=now+.65f;
        }
        /// <summary>停止并归还符合条件的短音声部，可选择仅停止战斗音效。</summary>
        /// <param name="combatOnly">是否仅停止战斗声部，保留界面交互音效。</param>
        private void StopVoices(bool combatOnly=false)
        {if(_voices!=null)foreach(var v in _voices)if(!combatOnly||v.Combat){if(v.Player!=null&&!v.Player.IsRecycled)v.Player.Stop();v.Player=null;}}
        /// <summary>使用真实时间处理手势解锁、音乐淡变、技能压低和结算延迟切曲。</summary>
        private void Update()
        {
            // UI 选卡时战斗时间为零，音乐淡变仍按真实时间推进；后台暂停则整段冻结。
            if(_shut||_bank==null)return;
            if(!_unlocked&&(Input.GetMouseButtonDown(0)||Input.touchCount>0))_unlock?.Invoke();
            if(_suspended)return;
            float now=Time.unscaledTime;
            if(_resultAt>=0&&now>=_resultAt){_resultAt=-1;ChangeMusic(GameMusic.Menu);}
            // 切曲先淡出再淡入，各占配置总时长一半；使用真实时间兼容选卡暂停。
            float step=Time.unscaledDeltaTime/Mathf.Max(.05f,_bank.CrossfadeSeconds*.5f);
            if(_playing!=_wanted)
            {
                _gain=Mathf.MoveTowards(_gain,0,step);
                if(_gain<=0)
                {
                    AudioKit.StopMusic();_playing=_wanted;
                    if(_playing!=null)
                    {
                        AudioKit.PlayMusic(_playing,volume:0);
                        if(!_unlocked||!_musicOn)AudioKit.PauseMusic();
                    }
                }
            }
            else _gain=Mathf.MoveTowards(_gain,1,step);
            // 选卡压低优先于短暂技能压低，最终再乘总音量和淡变系数。
            float duck=_choosing?_bank.ChoosingMusicRatio:now<_duckUntil?_bank.SkillMusicRatio:1;
            if(_playing!=null)AudioKit.MusicPlayer.VolumeScale(_musicOn&&_unlocked?_bank.MusicVolume*_gain*duck:0);
        }
        /// <summary>幂等关闭音效与音乐，防止资源销毁后继续访问 AudioKit。</summary>
        public void Shutdown()
        {if(_shut)return;_shut=true;StopVoices();AudioKit.StopMusic();_bank=null;}
        // 退出播放时 AudioManager 可能先销毁，此时调用静态接口会重建单例。
        /// <summary>退出时标记关闭，避免随后 OnDestroy 重建已销毁的 AudioManager。</summary>
        private void OnApplicationQuit(){_shut=true;}
        /// <summary>组件销毁时执行统一关闭流程。</summary>
        private void OnDestroy(){Shutdown();}
    }
}
