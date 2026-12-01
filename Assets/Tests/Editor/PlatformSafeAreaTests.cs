using HotUpdate.Utility;
using NUnit.Framework;
using QFramework.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CardboardBattle.Tests
{
    public class PlatformSafeAreaTests
    {
        private static readonly Rect Full = new Rect(0, 0, 1, 1);

        [Test]
        public void NotchedDeviceReservesCapsuleBottomAndHomeIndicator()
        {
            var area = PlatformSafeArea.Resolve(Full, new Vector2(390, 844),
                new Rect(0, 47, 390, 763), new Rect(284, 51, 94, 32));
            Assert.That(area.yMax, Is.EqualTo(1 - 91f / 844).Within(.00001));
            Assert.That(area.yMin, Is.EqualTo(34f / 844).Within(.00001));
            Assert.That(area.width, Is.EqualTo(1));
        }

        [Test]
        public void WindowAlreadyBelowStatusBarDoesNotSubtractThatOffsetTwice()
        {
            var area = PlatformSafeArea.Resolve(Full, new Vector2(390, 797),
                new Rect(0, 47, 390, 763), new Rect(284, 51, 94, 32), 47);
            Assert.That(area.yMax, Is.EqualTo(1 - 44f / 797).Within(.00001));
            Assert.That(area.yMin, Is.EqualTo(34f / 797).Within(.00001));
        }

        [Test]
        public void OrdinaryScreenWithoutCapsuleUsesWholeWindow()
        {
            Assert.That(PlatformSafeArea.Resolve(Full, new Vector2(360, 640),
                new Rect(0, 0, 360, 640), default(Rect)), Is.EqualTo(Full));
        }

        [Test]
        public void UnityAndWechatRestrictionsAreIntersected()
        {
            var unityArea = Rect.MinMaxRect(.03f, .07f, .97f, .95f);
            var area = PlatformSafeArea.Resolve(unityArea, new Vector2(390, 844),
                default(Rect), new Rect(284, 51, 94, 32));
            Assert.That(area.xMin, Is.EqualTo(.03f));
            Assert.That(area.xMax, Is.EqualTo(.97f));
            Assert.That(area.yMin, Is.EqualTo(.07f));
            Assert.That(area.yMax, Is.LessThan(.95f));
        }

        [Test]
        public void InvalidPlatformDataKeepsTheExistingSafeArea()
        {
            var safe = new Rect(0, .04f, 1, .9f);
            Assert.That(PlatformSafeArea.Resolve(safe, Vector2.zero, default(Rect), default(Rect)), Is.EqualTo(safe));
            Assert.That(PlatformSafeArea.Resolve(safe, new Vector2(390, 844),
                default(Rect), new Rect(float.NaN, 0, 20, 30)), Is.EqualTo(safe));
        }

        [Test]
        public void OffscreenCapsuleDoesNotPushTheGameBelowTheWindow()
        {
            Assert.That(PlatformSafeArea.Resolve(Full, new Vector2(390, 844), default(Rect),
                new Rect(0, 900, 100, 32)), Is.EqualTo(Full));
        }

        [Test]
        public void RealHudAvoidsTopOverlayWhileBattleBackgroundCoversTheCanvas()
        {
            var previous = PlatformSafeArea.PreviewArea;
            var scene = EditorSceneManager.NewPreviewScene();
            GameObject root = null;
            try
            {
                var safe = PlatformSafeArea.Resolve(Full, new Vector2(390, 844),
                    new Rect(0, 47, 390, 763), new Rect(284, 51, 94, 32));
                PlatformSafeArea.PreviewArea = safe;
                root = new GameObject("安全区验证", typeof(RectTransform));
                SceneManager.MoveGameObjectToScene(root, scene);
                var canvasRect = (RectTransform)root.transform;
                canvasRect.sizeDelta = new Vector2(1080, 2340);
                var view = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/HotUpdate/Prefabs/UI/BattleView.prefab"), root.transform).GetComponent<BattleView>();
                var hud = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/HotUpdate/Prefabs/UI/GameHUD.prefab"), root.transform).GetComponent<GameHUD>();
                view.FitLayout();
                hud.FitLayout();
                Assert.That(hud.SafeArea.anchorMax, Is.EqualTo(safe.max));
                Assert.That(view.SafeArea.anchorMax, Is.EqualTo(hud.SafeArea.anchorMax));
                float safeTop = canvasRect.rect.yMin + safe.yMax * canvasRect.rect.height;
                var corners = new Vector3[4];
                foreach (var item in new[] { (RectTransform)hud.PauseButton.transform, hud.HealthRail,
                    hud.TimeText.rectTransform, hud.SkillButton.transform as RectTransform })
                {
                    item.GetWorldCorners(corners);
                    Assert.That(canvasRect.InverseTransformPoint(corners[1]).y, Is.LessThanOrEqualTo(safeTop + .01f), item.name);
                    Assert.That(canvasRect.InverseTransformPoint(corners[0]).y,
                        Is.GreaterThanOrEqualTo(canvasRect.rect.yMin + safe.yMin * canvasRect.rect.height - .01f), item.name);
                }
                view.Background.rectTransform.GetWorldCorners(corners);
                Assert.That(canvasRect.InverseTransformPoint(corners[0]).y, Is.LessThanOrEqualTo(canvasRect.rect.yMin));
                Assert.That(canvasRect.InverseTransformPoint(corners[2]).y, Is.GreaterThanOrEqualTo(canvasRect.rect.yMax));
            }
            finally
            {
                PlatformSafeArea.PreviewArea = previous;
                if (root != null) Object.DestroyImmediate(root);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}
