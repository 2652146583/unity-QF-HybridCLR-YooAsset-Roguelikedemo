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
using Object = UnityEngine.Object;

namespace CardboardBattle.PlayTests
{
    public class BattleFlowTests
    {
#if UNITY_EDITOR
        private string _backupJson;
        [SetUp] public void BackupConfiguration()
        { _backupJson=JsonUtility.ToJson(UnityEditor.AssetDatabase.LoadAssetAtPath<BattleConfig>("Assets/HotUpdate/Configs/BattleConfig.asset").Settings); }
        [TearDown] public void RestoreConfiguration()
        {
            var config=UnityEditor.AssetDatabase.LoadAssetAtPath<BattleConfig>("Assets/HotUpdate/Configs/BattleConfig.asset");
            if(!string.IsNullOrEmpty(_backupJson))config.Settings=JsonUtility.FromJson<BattleSettings>(_backupJson);
            UnityEditor.EditorUtility.SetDirty(config);UnityEditor.AssetDatabase.SaveAssetIfDirty(config);Time.timeScale=1;
        }
#endif
        private static IEnumerator Until(Func<bool> condition, string message, float timeout = 45)
        {
            float deadline = Time.realtimeSinceStartup + timeout;
            while (!condition())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), message);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator ThreeRoundsThroughRealButtonsAndBackgroundPause()
        {
            bool existed = PlayerPrefs.HasKey(BestScoreStore.Key);
            int previous = PlayerPrefs.GetInt(BestScoreStore.Key, 0);
            BattleConfig config = null; BattleSettings original = null;
            bool background = Application.runInBackground;
            try
            {
                Application.runInBackground = true;
                var existing=Object.FindObjectOfType<GameRoot>();
                if(existing==null||!existing.IsMainPanelReady)SceneManager.LoadScene(0);
                yield return Until(() => Object.FindObjectOfType<GameRoot>()?.IsMainPanelReady == true, "启动或 YooAsset 面板加载超时");
#if UNITY_EDITOR
                config=UnityEditor.AssetDatabase.LoadAssetAtPath<BattleConfig>("Assets/HotUpdate/Configs/BattleConfig.asset");
                original=config.Settings;config.Settings=original.Snapshot();config.Settings.RandomSeed=101;
#endif
                var root = Object.FindObjectOfType<GameRoot>();
                int requestsBefore=root.StartRequestCount;
                var sceneHandle = SceneManager.GetActiveScene().handle;
                ((MainPanel)UIKit.GetPanel("MainPanel")).StartButton.onClick.Invoke();
                yield return Until(() => root.IsInGameUI, "开始按钮没有进入战斗");
                var model = GameArchitecture.Interface.GetModel<IBattleModel>();
                var view = (BattleView)UIKit.GetPanel("BattleView");
                var hud = (GameHUD)UIKit.GetPanel("GameHUD");
                int viewId = view.GetInstanceID(), pooledObjects = view.GetComponentsInChildren<Transform>(true).Length;
                if(config==null){config=view.ConfigAsset;original=config.Settings;}
                bool testedPause = false, shot = false, skillShot = false;int upgrades=0;
                for (int round = 0; round < 3; round++)
                {
                    Time.timeScale = 8;
                    float deadline = Time.realtimeSinceStartup + 150;
                    while (!root.IsResultVisible)
                    {
                        Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), "战斗/结算超时");
                        if(root.IsChoosingUpgrade&&!root.IsBattlePaused)
                        {
                            var panel=UIKit.GetPanel("UpgradePanel") as UpgradePanel;
                            if(panel!=null&&panel.gameObject.activeInHierarchy&&panel.ChoiceButtons[0].interactable)
                            {
                                var priority=new[]{UpgradeKind.Multishot,UpgradeKind.Damage,UpgradeKind.FireRate,UpgradeKind.Splash,UpgradeKind.SkillDamage,UpgradeKind.SkillCooldown,UpgradeKind.SkillRadius,UpgradeKind.Reinforce,UpgradeKind.Repair};
                                int choice=Enumerable.Range(0,3).OrderBy(i=>{int rank=Array.IndexOf(priority,panel.Data.Choices[i].Kind);return rank<0?99:rank;}).First();
                                panel.ChoiceButtons[choice].onClick.Invoke();upgrades++;
                            }
                        }
                        if (round == 0 && model.Elapsed >= 15 && !testedPause)
                        {
                            root.SendMessage("OnApplicationPause", true);
                            float elapsed = model.Elapsed, cooldown = model.SkillRemaining; int spawned = model.Spawned;
                            Assert.That(model.Status, Is.EqualTo(BattleStatus.Paused));
                            root.SendMessage("OnApplicationPause", false); // 返回前台不能自动继续。
                            yield return new WaitForSecondsRealtime(.2f);
                            Assert.That(model.Elapsed, Is.EqualTo(elapsed)); Assert.That(model.Spawned, Is.EqualTo(spawned));
                            Assert.That(model.SkillRemaining, Is.EqualTo(cooldown)); Assert.That(hud.PauseOverlay.gameObject.activeSelf, Is.True);
                            ScreenCapture.CaptureScreenshot("Assets/Art/Documentation/Editor/Battle_Pause.png");
                            yield return new WaitForEndOfFrame();
                            hud.ResumeButton.onClick.Invoke(); Assert.That(model.Status, Is.EqualTo(root.IsChoosingUpgrade?BattleStatus.ChoosingUpgrade:BattleStatus.Running));
                            testedPause = true;
                        }
                        if (round != 1 && !root.IsChoosingUpgrade && !root.IsBattlePaused && model.SkillRemaining <= 0 && model.Enemies.Count >= 4)
                        {
                            hud.SkillButton.onClick.Invoke();
                            Assert.That(model.SkillRemaining, Is.GreaterThan(0));
                            if (!skillShot && model.Elapsed > 30)
                            {
                                ScreenCapture.CaptureScreenshot("Assets/Art/Documentation/Editor/Battle_Skill.png");
                                yield return new WaitForEndOfFrame(); skillShot = true;
                            }
                        }
                        if (!shot && model.Elapsed > 50)
                        {
                            ScreenCapture.CaptureScreenshot("Assets/Art/Documentation/Editor/Battle_Combat.png");
                            yield return new WaitForEndOfFrame(); shot = true;
                        }
                        yield return null;
                    }
                    Assert.That(model.Status, Is.EqualTo(round == 1 ? BattleStatus.Lost : BattleStatus.Won));
                    var end = (GameEndPanel)UIKit.GetPanel("GameEndPanel");
                    Assert.That(end.Data.Won, Is.EqualTo(round != 1));
                    Assert.That(end.Data.Score, Is.EqualTo(model.Score.Value));
                    Assert.That(GameArchitecture.Interface.GetUtility<IBestScoreStore>().Load(), Is.GreaterThanOrEqualTo(model.Score.Value));
                    Assert.That(view.GetInstanceID(), Is.EqualTo(viewId));
                    Assert.That(view.GetComponentsInChildren<Transform>(true).Length, Is.EqualTo(pooledObjects));
                    Assert.That(SceneManager.GetActiveScene().handle, Is.EqualTo(sceneHandle), "游戏流程发生场景切换");
                    TestContext.WriteLine($"UI round {round + 1}: {model.Status}, {model.Elapsed:F2}s, HP {model.Health.Value}, score {model.Score.Value}, pooled transforms {pooledObjects}");
                    if (round == 2)
                    {
                        yield return new WaitForSecondsRealtime(.8f);
                        ScreenCapture.CaptureScreenshot("Assets/Art/Documentation/Editor/Battle_Victory.png");
                        yield return new WaitForEndOfFrame();
                        end.HomeButton.onClick.Invoke();
                        Assert.That(model.Status, Is.EqualTo(BattleStatus.Idle));
                        Assert.That(UIKit.GetPanel("MainPanel").gameObject.activeInHierarchy, Is.True);
                        Assert.That(view.gameObject.activeInHierarchy, Is.False);
                        Assert.That(model.Enemies.Count + model.Projectiles.Count, Is.Zero);
                        break;
                    }
                    // 第二局用运行时配置制造可重复失败，不修改配置资产文件。
                    config.Settings = original.Snapshot();
                    config.Settings.RandomSeed=101;
                    if (round == 0)
                    {
                        config.Settings.BaseHealth = 1; config.Settings.SpawnY = 3;
                        config.Settings.Plane.Speed = 4; config.Settings.Turret.Range = .1f;
                    }
                    end.RetryButton.onClick.Invoke();
                    yield return Until(() => root.IsInGameUI && !root.IsResultVisible, "重开没有重新进入战斗");
                    Assert.That(model.SkillCasts, Is.Zero); Assert.That(model.Elapsed, Is.LessThan(1));
                }
                Assert.That(root.StartRequestCount-requestsBefore, Is.EqualTo(3)); Assert.That(testedPause, Is.True);
                Assert.That(upgrades,Is.GreaterThan(0));
                Assert.That(skillShot && shot, Is.True);
            }
            finally
            {
                Time.timeScale = 1; Application.runInBackground = background;
                if (config != null && original != null) config.Settings = original;
                if (existed) PlayerPrefs.SetInt(BestScoreStore.Key, previous); else PlayerPrefs.DeleteKey(BestScoreStore.Key);
                PlayerPrefs.Save();
            }
        }
    }
}
