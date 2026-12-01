using System;
using System.Collections;
using HotUpdate;
using HotUpdate.Audio;
using HotUpdate.Battle;
using NUnit.Framework;
using QFramework;
using QFramework.Game;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace CardboardBattle.PlayTests
{
    public class AudioFlowTests
    {
        private bool _musicKey,_soundKey,_background;
        private int _musicValue,_soundValue;
        [SetUp] public void SaveSettings()
        {
            _musicKey=PlayerPrefs.HasKey(GameAudioModel.MusicKey);_soundKey=PlayerPrefs.HasKey(GameAudioModel.SoundKey);
            _musicValue=PlayerPrefs.GetInt(GameAudioModel.MusicKey,1);_soundValue=PlayerPrefs.GetInt(GameAudioModel.SoundKey,1);
            _background=Application.runInBackground;Application.runInBackground=true;
        }
        [TearDown] public void RestoreSettings()
        {
            if(_musicKey)PlayerPrefs.SetInt(GameAudioModel.MusicKey,_musicValue);else PlayerPrefs.DeleteKey(GameAudioModel.MusicKey);
            if(_soundKey)PlayerPrefs.SetInt(GameAudioModel.SoundKey,_soundValue);else PlayerPrefs.DeleteKey(GameAudioModel.SoundKey);
            PlayerPrefs.Save();Time.timeScale=1;Application.runInBackground=_background;
        }
        private IEnumerator Until(Func<bool> ready,string failure,float timeout=30)
        {float end=Time.realtimeSinceStartup+timeout;while(!ready()){Assert.That(Time.realtimeSinceStartup,Is.LessThan(end),failure);yield return null;}}
        [UnityTest] public IEnumerator AudioKitPlaybackResumesPositionDucksAndReusesItsPool()
        {
            var root=Object.FindObjectOfType<GameRoot>();if(root==null||!root.IsMainPanelReady)SceneManager.LoadScene(0);
            yield return Until(()=>Object.FindObjectOfType<GameRoot>()?.IsMainPanelReady==true,"主界面未就绪");
            root=Object.FindObjectOfType<GameRoot>();var audio=GameArchitecture.Interface.GetSystem<IGameAudioSystem>();
            var settings=GameArchitecture.Interface.GetModel<IGameAudioModel>();
            yield return Until(()=>audio.Ready,"YooAsset音频库没有加载");
            if(!settings.MusicEnabled.Value)audio.ToggleMusic();if(!settings.SoundEnabled.Value)audio.ToggleSound();audio.Unlock();
            yield return Until(()=>audio.Player.ActiveMusic!=null&&audio.Player.ActiveMusic.isPlaying,"AudioKit音乐没有播放");
            Assert.That(audio.Player.ActiveMusic,Is.SameAs(AudioKit.MusicPlayer.AudioSource));
            Assert.That(audio.Player.GetComponentsInChildren<AudioSource>().Length,Is.Zero,"独立播放器仍创建了原生声音池");
            yield return new WaitForSecondsRealtime(.4f);var source=audio.Player.ActiveMusic;float position=source.time;
            root.SendMessage("OnApplicationPause",true);yield return new WaitForSecondsRealtime(.25f);
            Assert.That(source.time,Is.EqualTo(position).Within(.06));Assert.That(source.isPlaying,Is.False);
            root.SendMessage("OnApplicationPause",false);yield return new WaitForSecondsRealtime(.15f);
            Assert.That(source.time,Is.GreaterThan(position),"AudioKit恢复从头播放了");
            float normalVolume=source.volume;audio.SetChoosing(true);Time.timeScale=0;yield return null;
            Assert.That(source.isPlaying,Is.True);Assert.That(source.volume,Is.LessThan(normalVolume));
            int before=audio.Player.PlayedCount;audio.Play(AudioCue.Shot);Assert.That(audio.Player.PlayedCount,Is.EqualTo(before));
            audio.Play(AudioCue.CardPick);Assert.That(audio.Player.PlayedCount,Is.EqualTo(before+1));
            audio.SetChoosing(false);Time.timeScale=1;
            int sources=Object.FindObjectsOfType<AudioSource>(true).Length;
            for(int n=0;n<25;n++)
            {audio.Play(AudioCue.Shot);audio.Play(AudioCue.Hit);audio.Play(AudioCue.EnemyPop);audio.Play(AudioCue.TankShot);audio.Play(AudioCue.SkillStamp);yield return new WaitForSecondsRealtime(.045f);}
            Assert.That(audio.Player.ActiveVoiceCount,Is.LessThanOrEqualTo(audio.Player.VoiceCapacity));
            Assert.That(Object.FindObjectsOfType<AudioSource>(true).Length,Is.EqualTo(sources),"音效并发使 AudioKit 池持续增长");
            audio.ToggleSound();before=audio.Player.PlayedCount;audio.Play(AudioCue.Win);Assert.That(audio.Player.PlayedCount,Is.EqualTo(before));
            audio.ToggleSound();Assert.That(PlayerPrefs.GetInt(GameAudioModel.SoundKey),Is.EqualTo(1));
            audio.ToggleMusic();Assert.That(source.isPlaying,Is.False);audio.ToggleMusic();yield return null;Assert.That(source.isPlaying,Is.True);
            ((MainPanel)UIKit.GetPanel("MainPanel")).StartButton.onClick.Invoke();
            yield return Until(()=>root.IsInGameUI,"未开始战斗");
            yield return Until(()=>audio.Player.ActiveMusic.clip!=null&&audio.Player.ActiveMusic.clip.name=="CK_Music_CrayonMarch","未切换战斗音乐");
            root.SetBattlePaused(true);var battle=GameArchitecture.Interface.GetModel<IBattleModel>();float elapsed=battle.Elapsed;
            root.SendMessage("OnApplicationPause",false);yield return new WaitForSecondsRealtime(.15f);
            Assert.That(audio.Player.Suspended,Is.True);Assert.That(battle.Elapsed,Is.EqualTo(elapsed));
            root.SetBattlePaused(false);Assert.That(audio.Player.Suspended,Is.False);
            GameArchitecture.Interface.SendEvent(new BattleWaveChangedEvent{PhaseIndex=3});
            yield return Until(()=>audio.Player.ActiveMusic.clip!=null&&audio.Player.ActiveMusic.clip.name=="CK_Music_LastPaperWall","危急阶段未切换音乐");
            ((GameHUD)UIKit.GetPanel("GameHUD")).PauseButton.onClick.Invoke();((GameHUD)UIKit.GetPanel("GameHUD")).HomeButton.onClick.Invoke();
            yield return Until(()=>audio.Player.ActiveMusic.clip!=null&&audio.Player.ActiveMusic.clip.name=="CK_Music_DeskParade","返回菜单未恢复菜单曲");
            if(settings.MusicEnabled.Value!=(_musicValue!=0))audio.ToggleMusic();if(settings.SoundEnabled.Value!=(_soundValue!=0))audio.ToggleSound();
            TestContext.WriteLine("AudioKit实际播放、保留游标的暂停恢复、选卡压低音乐、并发池复用、音量开关保存、战斗及危急音乐切换通过。");
        }
    }
}
