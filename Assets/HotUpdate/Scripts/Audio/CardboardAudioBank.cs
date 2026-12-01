using System;
using UnityEngine;

namespace HotUpdate.Audio
{
    /// <summary>音效业务类型；播放器据此查找剪辑、限频及优先级。</summary>
    public enum AudioCue
    { 
        /// <summary>界面点击。</summary>
        Click, 
        /// <summary>开局。</summary>
        Start, 
        /// <summary>炮塔开火。</summary>
        Shot, 
        /// <summary>普通命中。</summary>
        Hit, 
        /// <summary>敌人消灭。</summary>
        EnemyPop, 
        /// <summary>坦克射击。</summary>
        TankShot, 
        /// <summary>基地受击。</summary>
        BaseHit, 
        /// <summary>范围圈蓄力。</summary>
        SkillDraw, 
        /// <summary>印章释放。</summary>
        SkillSwing, 
        /// <summary>技能主落印。</summary>
        SkillStamp, 
        /// <summary>溅射颜料。</summary>
        Splash, 
        /// <summary>升级候选就绪。</summary>
        LevelUp, 
        /// <summary>卡牌发放。</summary>
        CardDeal, 
        /// <summary>选中强化。</summary>
        CardPick, 
        /// <summary>阶段增强警报。</summary>
        Wave, 
        /// <summary>暂停。</summary>
        Pause, 
        /// <summary>继续。</summary>
        Resume, 
        /// <summary>胜利。</summary>
        Win, 
        /// <summary>失败。</summary>
        Lose
    }
    /// <summary>菜单、战斗、高压和结算音乐模式。</summary>
    public enum GameMusic
    { 
        /// <summary>菜单循环。</summary>
        Menu, 
        /// <summary>常规战斗循环。</summary>
        Battle, 
        /// <summary>后段高压循环。</summary>
        Danger, 
        /// <summary>结算提示后延迟回到菜单音乐。</summary>
        Result
    }
    /// <summary>单种业务音效的变体剪辑和播放控制参数。</summary>
    [Serializable] public sealed class SoundCue
    {
        /// <summary>该组音效对应的业务反馈类型。</summary>
        public AudioCue Cue;
        /// <summary>轮换播放的音效变体，降低连续射击时的重复感。</summary>
        public AudioClip[] Clips;
        /// <summary>该反馈的局部音量，最终乘以音效总音量。</summary>
        [Range(0,1)] public float Volume=.6f;
        /// <summary>随机音高偏移幅度，以一为中心上下浮动。</summary>
        [Range(0,.3f)] public float PitchVariation=.04f;
        /// <summary>同类音效两次播放的最小真实时间间隔，单位为秒。</summary>
        [Min(0)] public float MinimumInterval=.04f;
        /// <summary>并发满额时的抢占优先级；高优先反馈可替换低优先声部。</summary>
        [Range(0,100)] public int Priority=30;
    }
    /// <summary>YooAsset 按 CardboardAudioBank 寻址的声音库；剪辑是依赖资源，参数控制音量、压低与并发。</summary>
    [CreateAssetMenu(menuName="纸箱堡垒/音频配置",fileName="CardboardAudioBank")]
    public sealed class CardboardAudioBank : ScriptableObject
    {
        /// <summary>
        /// MenuMusic：菜单界面的循环音乐剪辑。
        /// BattleMusic：常规战斗的循环音乐剪辑。
        /// DangerMusic：后段高压波次的循环音乐剪辑。
        /// </summary>
        public AudioClip MenuMusic,BattleMusic,DangerMusic;
        /// <summary>音乐总音量，范围为 0～1。</summary>
        [Range(0,1)] public float MusicVolume=.32f;
        /// <summary>音效总音量，范围为 0～1。</summary>
        [Range(0,1)] public float SoundVolume=.65f;
        /// <summary>选卡时音乐音量保留比例。</summary>
        [Range(0,1)] public float ChoosingMusicRatio=.36f;
        /// <summary>技能重击期间音乐音量保留比例，突出技能反馈。</summary>
        [Range(0,1)] public float SkillMusicRatio=.58f;
        /// <summary>音乐切换总淡变时长，单位为秒；当前先淡出再淡入，不重叠播放。</summary>
        [Min(.05f)] public float CrossfadeSeconds=.65f;
        /// <summary>短音效最大并发声部数，初始化限制在四至十个。</summary>
        [Range(4,10)] public int VoiceCount=10;
        /// <summary>切换紧张音乐的零基波次索引。</summary>
        [Min(0)] public int DangerPhaseIndex=3;
        /// <summary>各业务音效的剪辑变体、限频、优先级和音量配置。</summary>
        public SoundCue[] Cues;
        /// <summary>按业务类型查找音效定义，未配置时返回空。</summary>
        /// <param name="cue">需要查找或播放的业务音效类型。</param>
        public SoundCue Find(AudioCue cue)
        {if(Cues!=null)foreach(var item in Cues)if(item!=null&&item.Cue==cue)return item;return null;}
    }
}
