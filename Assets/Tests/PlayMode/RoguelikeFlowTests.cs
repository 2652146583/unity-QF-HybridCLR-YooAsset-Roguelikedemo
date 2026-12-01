using System;
using System.Collections;
using System.Linq;
using HotUpdate;
using HotUpdate.Battle;
using HotUpdate.Utility;
using NUnit.Framework;
using QFramework;
using QFramework.Game;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace CardboardBattle.PlayTests
{
    public class RoguelikeFlowTests
    {
#if UNITY_EDITOR
        private string _backupJson;
        [SetUp]public void BackupConfiguration()
        { _backupJson=JsonUtility.ToJson(UnityEditor.AssetDatabase.LoadAssetAtPath<BattleConfig>("Assets/HotUpdate/Configs/BattleConfig.asset").Settings); }
        [TearDown]public void RestoreConfiguration()
        {
            if(string.IsNullOrEmpty(_backupJson))return;
            var c=UnityEditor.AssetDatabase.LoadAssetAtPath<BattleConfig>("Assets/HotUpdate/Configs/BattleConfig.asset");
            c.Settings=JsonUtility.FromJson<BattleSettings>(_backupJson);
            UnityEditor.EditorUtility.SetDirty(c);UnityEditor.AssetDatabase.SaveAssetIfDirty(c);
            Time.timeScale=1;
        }
#endif
        private IEnumerator Until(Func<bool> condition,string message,float seconds=30)
        {
            float until=Time.realtimeSinceStartup+seconds;
            while(!condition()){Assert.That(Time.realtimeSinceStartup,Is.LessThan(until),message);yield return null;}
        }
        [UnityTest]
        public IEnumerator HorizontalCardsHandlePauseOverflowSelectionAnimationAndRestart()
        {
#if UNITY_EDITOR
            var config=UnityEditor.AssetDatabase.LoadAssetAtPath<BattleConfig>("Assets/HotUpdate/Configs/BattleConfig.asset");
            var original=config.Settings;bool background=Application.runInBackground;
            bool existed=PlayerPrefs.HasKey(BestScoreStore.Key);int saved=PlayerPrefs.GetInt(BestScoreStore.Key,0);
            try
            {
                config.Settings=original.Snapshot();config.Settings.Growth.ExperienceCurve=new[]{1,2,10000};
                config.Settings.Growth.Upgrades=GrowthSettings.Defaults().Where(d=>d.Kind==UpgradeKind.Damage||d.Kind==UpgradeKind.FireRate||d.Kind==UpgradeKind.Reinforce).ToArray();
                config.Settings.Turret.Range=30;config.Settings.Turret.ProjectileSpeed=100;config.Settings.Plane.Health=1;
                config.Settings.Phases=new[]{new SpawnPhase{Interval=100}};
                Application.runInBackground=true;
                // 同一 PlayMode 批次上一条流程已返回菜单时，复用主场景，避免再次启动资源包。
                var existing=Object.FindObjectOfType<GameRoot>();
                if(existing==null||!existing.IsMainPanelReady)SceneManager.LoadScene(0);
                yield return Until(()=>Object.FindObjectOfType<GameRoot>()?.IsMainPanelReady==true,"主界面未就绪");
                var root=Object.FindObjectOfType<GameRoot>();int scene=SceneManager.GetActiveScene().handle;
                ((MainPanel)UIKit.GetPanel("MainPanel")).StartButton.onClick.Invoke();
                yield return Until(()=>root.IsInGameUI,"未进入战斗");Time.timeScale=4;
                var model=GameArchitecture.Interface.GetModel<IBattleModel>();
                var progress=GameArchitecture.Interface.GetModel<IRunProgressModel>();
                var hud=(GameHUD)UIKit.GetPanel("GameHUD");
                yield return Until(()=>root.IsChoosingUpgrade&&UIKit.GetPanel("UpgradePanel")!=null,"击杀未触发升级");
                var panel=(UpgradePanel)UIKit.GetPanel("UpgradePanel");
                yield return Until(()=>panel.ChoiceButtons[0].interactable,"卡牌入场后无法点击");
                int panelId=panel.GetInstanceID();float elapsed=model.Elapsed;int spawned=model.Spawned;
                Assert.That(Time.timeScale,Is.Zero);Assert.That(progress.Level.Value,Is.EqualTo(2));
                Assert.That(panel.Data.Choices.Select(u=>u.Kind).Distinct().Count(),Is.EqualTo(3));
                var positions=panel.ChoiceButtons.Select(b=>((RectTransform)b.transform).anchoredPosition).ToArray();
                Assert.That(positions[0].x,Is.LessThan(positions[1].x));Assert.That(positions[1].x,Is.LessThan(positions[2].x));
                Assert.That(positions[0].y,Is.EqualTo(positions[2].y).Within(.01));
                Assert.That(panel.Option0.image.sprite.texture.width,Is.EqualTo(256));
                root.SendMessage("OnApplicationPause",true);root.SendMessage("OnApplicationPause",false);
                yield return new WaitForSecondsRealtime(.15f);
                Assert.That(root.IsBattlePaused,Is.True);Assert.That(model.Status,Is.EqualTo(BattleStatus.Paused));
                Assert.That(panel.gameObject.activeInHierarchy,Is.False);Assert.That(hud.PauseOverlay.gameObject.activeSelf,Is.True);
                Assert.That(model.Elapsed,Is.EqualTo(elapsed));Assert.That(model.Spawned,Is.EqualTo(spawned));
                hud.ResumeButton.onClick.Invoke();Assert.That(Time.timeScale,Is.Zero);
                Assert.That(model.Status,Is.EqualTo(BattleStatus.ChoosingUpgrade));
                yield return Until(()=>panel.ChoiceButtons[0].interactable,"返回前台后卡牌没有恢复");
                ScreenCapture.CaptureScreenshot("Assets/Art/Documentation/Editor/Roguelike_Choice.png");yield return null;
                int token=progress.OfferToken;
                int damage=Array.FindIndex(panel.Data.Choices,u=>u.Kind==UpgradeKind.Damage);
                panel.ChoiceButtons[damage].onClick.Invoke();root.SendMessage("OnApplicationPause",true);
                yield return new WaitForSecondsRealtime(.15f);
                Assert.That(progress.StackCount(UpgradeKind.Damage),Is.Zero,"切后台时选中动画仍提交了强化");
                hud.ResumeButton.onClick.Invoke();
                yield return Until(()=>panel.ChoiceButtons[0].interactable,"中断选中动画后不能重新选择");
                panel.ChoiceButtons[damage].onClick.Invoke();panel.ChoiceButtons[damage].onClick.Invoke();
                Assert.That(model.Status,Is.EqualTo(BattleStatus.ChoosingUpgrade),"选中动画未结束就恢复战斗");
                yield return Until(()=>progress.OfferToken!=token&&panel.ChoiceButtons[0].interactable,"超额经验未继续升级");
                Assert.That(progress.Level.Value,Is.EqualTo(3));Assert.That(progress.Experience.Value,Is.EqualTo(7));
                Assert.That(progress.StackCount(UpgradeKind.Damage),Is.EqualTo(1),"连续点击重复结算了同一张卡");
                Assert.That(panel.GetInstanceID(),Is.EqualTo(panelId));Assert.That(Time.timeScale,Is.Zero);
                int reinforce=Array.FindIndex(panel.Data.Choices,u=>u.Kind==UpgradeKind.Reinforce);
                panel.ChoiceButtons[reinforce].onClick.Invoke();
                yield return Until(()=>!root.IsChoosingUpgrade,"选择后战斗仍冻结");
                Assert.That(Time.timeScale,Is.EqualTo(4));Assert.That(model.MaxHealth,Is.EqualTo(1200));Assert.That(model.Health.Value,Is.EqualTo(1200));
                Assert.That(hud.HealthText.text,Is.EqualTo("1200/1200"));Assert.That(model.AttackDamage,Is.EqualTo(38));
                hud.PauseButton.onClick.Invoke();hud.HomeButton.onClick.Invoke();
                Assert.That(progress.Level.Value,Is.EqualTo(1));Assert.That(progress.Experience.Value,Is.Zero);Assert.That(progress.ChoicePending,Is.False);
                ((MainPanel)UIKit.GetPanel("MainPanel")).StartButton.onClick.Invoke();
                yield return Until(()=>root.IsInGameUI,"重开未进入战斗");
                Assert.That(progress.Level.Value,Is.EqualTo(1));Assert.That(model.AttackDamage,Is.EqualTo(30));Assert.That(model.MaxHealth,Is.EqualTo(1000));
                Assert.That(SceneManager.GetActiveScene().handle,Is.EqualTo(scene));
                hud.PauseButton.onClick.Invoke();hud.HomeButton.onClick.Invoke();
                TestContext.WriteLine("横排三卡、DOTween入场和选择、超额经验连续升级、切后台确认继续、重开清空强化均通过。");
            }
            finally
            {
                config.Settings=original;Time.timeScale=1;Application.runInBackground=background;
                if(existed)PlayerPrefs.SetInt(BestScoreStore.Key,saved);else PlayerPrefs.DeleteKey(BestScoreStore.Key);PlayerPrefs.Save();
            }
#else
            yield return null;
#endif
        }
    }
}
