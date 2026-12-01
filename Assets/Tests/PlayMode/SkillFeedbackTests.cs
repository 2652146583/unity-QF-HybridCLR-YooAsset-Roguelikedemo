using System.Collections;
using System.IO;
using System.Linq;
using HotUpdate.VFX;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CardboardBattle.PlayTests
{
    public class SkillFeedbackTests
    {
        [UnityTest]
        public IEnumerator BothQualitiesRenderPauseAndReuseWithoutMaterialClones()
        {
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode("Assets/Scenes/SkillFeedbackDemo.unity", new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            var demo = Object.FindObjectOfType<SkillFeedbackDemo>();
            for (int i = 0; demo.Player == null && i < 20; i++) yield return null;
            Assert.That(demo.Player, Is.Not.Null); demo.AutoLoop = false;
            Assert.That(demo.DemoFont, Is.Not.Null, "演示场景没有绑定中文字体");
            Assert.That(demo.DemoFont.HasCharacters(new string(SkillFeedbackDemo.FontCharacters.Where(c => !char.IsControl(c)).Distinct().ToArray())), Is.True, "中文说明缺字");
            Assert.That(demo.GetComponentsInChildren<TMPro.TMP_Text>(true).All(t => !System.Text.RegularExpressions.Regex.IsMatch(t.text ?? string.Empty, "[A-Za-z]")), Is.True, "演示界面仍有英文文案");
            // 录制时屏蔽鼠标点击，保证采集内容与测试档位一致。
            var canvas = demo.GetComponentInChildren<Canvas>(); canvas.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            int count = demo.Player.GetComponentsInChildren<Transform>(true).Length;
            int captureRate = Time.captureFramerate;
            string folder = "Assets/Art/Documentation/Editor/SkillFeedbackFrames"; Directory.CreateDirectory(folder);
            var previousBackground = Application.runInBackground; Application.runInBackground = true;
            try
            {
                foreach (var quality in new[] { SkillEffectQuality.Normal, SkillEffectQuality.Simple })
                {
                    Time.timeScale = 1; demo.Player.SetQuality(quality); demo.Replay();
                    yield return null;
                    float progress = demo.Player.WarningProgress; Time.timeScale = 0;
                    yield return new WaitForSecondsRealtime(.1f);
                    Assert.That(demo.Player.WarningProgress, Is.EqualTo(progress), "暂停时范围提示仍在变化");
                    Assert.That(demo.Player.IsWarning, Is.True);
                    demo.Player.SetQuality(quality == SkillEffectQuality.Normal ? SkillEffectQuality.Simple : SkillEffectQuality.Normal);
                    Assert.That(demo.Player.IsWarning, Is.True, "切档丢失了正在显示的范围提示");
                    Assert.That(demo.Player.WarningProgress, Is.EqualTo(progress));
                    demo.Player.SetQuality(quality);
                    Time.timeScale = 1; Time.captureFramerate = 24; demo.Replay();
                    int peak = 0; bool sawWarning = false, sawRelease = false, sawHit = false;
                    var expected = quality == SkillEffectQuality.Normal ? demo.Config.NormalMaterial : demo.Config.SimpleMaterial;
                    for (int frame = 0; frame < 48; frame++)
                    {
                        yield return new WaitForEndOfFrame();
                        Assert.That(demo.Player.Quality, Is.EqualTo(quality));
                        peak = Mathf.Max(peak, demo.Player.VisibleGraphics);
                        sawWarning |= demo.Phase == "WARNING"; sawRelease |= demo.Phase == "RELEASE"; sawHit |= demo.Phase == "HIT";
                        if (quality == SkillEffectQuality.Normal && frame == 15)
                        {
                            var word = demo.Player.GetComponentInChildren<TMPro.TextMeshProUGUI>();
                            Assert.That(word, Is.Not.Null); Assert.That(word.textInfo.characterCount, Is.EqualTo(2), "漫画命中字没有生成字形");
                        }
                        var texture = ScreenCapture.CaptureScreenshotAsTexture();
                        try
                        {
                            var bytes = texture.EncodeToPNG();
                            File.WriteAllBytes(folder + "/" + quality + "_" + frame.ToString("000") + ".png", bytes);
                            if (frame == 5 || frame == 11 || frame == 15 || frame == 19)
                                File.WriteAllBytes("Assets/Art/Documentation/Editor/TA_" + quality + "_" + frame.ToString("00") + ".png", bytes);
                        }
                        finally { Object.Destroy(texture); }
                        yield return null;
                    }
                    Assert.That(sawWarning && sawRelease && sawHit, Is.True, "没有完整经过三个阶段");
                    Assert.That(peak, Is.LessThanOrEqualTo(quality == SkillEffectQuality.Simple ? 4 : 40));
                    Assert.That(demo.Player.GetComponentsInChildren<SkillStampGraphic>(true).All(g => g.material == expected), Is.True);
                    Assert.That(demo.Player.GetComponentsInChildren<Transform>(true).Length, Is.EqualTo(count));
                    TestContext.WriteLine(quality + ": peak visible quads " + peak + ", pooled transforms " + count + ", shared material " + expected.name);
                    demo.Player.Clear(); Assert.That(demo.Player.VisibleGraphics, Is.Zero);
                }
            }
            finally { Time.timeScale = 1; Time.captureFramerate = captureRate; Application.runInBackground = previousBackground; }
#else
            yield return null;
#endif
        }
    }
}
