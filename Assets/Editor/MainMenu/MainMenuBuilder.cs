using System;
using System.Linq;
using System.Reflection;
using QFramework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using YooAsset.Editor;
using Object = UnityEngine.Object;

namespace PaperShadow.EditorTool
{
    public static class MainMenuBuilder
    {
        public const string PrefabPath = "Assets/HotUpdate/Prefabs/UI/MainPanel.prefab";
        private const string FontPath = "Assets/Art/UI/Fonts/MainBody.asset";
        private static TMP_FontAsset _font;
        private static readonly Color Ink = new Color32(25, 43, 85, 255);
        private static Type PanelType => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("QFramework.Game.MainPanel")).First(t => t != null);

        [MenuItem("纸箱堡垒/构建主界面并连接加载流程")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出播放模式。");
            if (PrefabStageUtility.GetCurrentPrefabStage() != null) throw new InvalidOperationException("请先关闭 Prefab Stage。");
            ConfigureButtonBorder();
            _font = BakeFont();
            var sprites = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/UI/ui.png").OfType<Sprite>().ToDictionary(s => s.name);
            var staging = EditorSceneManager.NewPreviewScene();
            GameObject root = null;
            try
            {
                root = new GameObject("MainPanel", typeof(RectTransform));
                SceneManager.MoveGameObjectToScene(root, staging);
                Stretch((RectTransform)root.transform);
                root.layer = 5;
                var panel = root.AddComponent(PanelType);
                var background = Image(root.transform, "Background", 0, 0, 1080, 1920,
                    AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Loading/loading_background.jpg"));
                background.raycastTarget = true;
                Bind(background);
                var safe = Rect(root.transform, "SafeArea", 0, 0, 1080, 1920); Stretch(safe); Bind(safe);
                var content = Rect(safe, "Content", 0, 0, 1080, 1920);
                Bind(content.gameObject.AddComponent<CanvasGroup>());
                var title = Image(content, "TitleLogo", 92, 28, 896, 448,
                    AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Loading/title_logo.png"));
                title.preserveAspect = true; Bind(title.rectTransform);
                var actions = Rect(content, "Actions", 0, 0, 900, 300);
                actions.anchorMin = actions.anchorMax = actions.pivot = new Vector2(.5f, 0);
                actions.anchoredPosition = new Vector2(0, 78);
                Text(actions, "Rule", "守住基地，坚持90秒。", 0, 0, 900, 60, 40, Ink);
                var buttonImage = Image(actions, "StartButton", 110, 84, 680, 128, sprites["button_primary"]);
                buttonImage.type = UnityEngine.UI.Image.Type.Sliced;
                buttonImage.pixelsPerUnitMultiplier = buttonImage.sprite.rect.height / 128f;
                buttonImage.raycastTarget = true;
                var button = buttonImage.gameObject.AddComponent<Button>();
                button.targetGraphic = buttonImage;
                var colors = button.colors;
                colors.highlightedColor = Color.white;
                colors.pressedColor = new Color(.74f, .82f, 1);
                button.colors = colors; Bind(button);
                Text(button.transform, "Label", "开始游戏", 0, 0, 680, 128, 54, new Color32(255, 246, 226, 255));
                Text(actions, "Hint", "炮塔自动攻击，点击技能守住防线。", 0, 246, 900, 48, 30, Ink);
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 5;

                var info = new PanelCodeInfo { GameObjectName = "MainPanel" };
                BindSearchHelper.SearchBinds(root.transform, "", info);
                UIPanelDesignerTemplate.Write("MainPanel", "Assets/HotUpdate/Scripts/UI/MainPanel",
                    "QFramework.Game", info, UIKitSettingData.Load());
                var data = new SerializedObject(panel);
                foreach (var item in info.BindInfos)
                {
                    var t = root.transform.Find(item.PathToRoot);
                    var type = item.BindScript.TypeName;
                    var component = t.GetComponent(type) ?? t.GetComponent(type.Split('.').Last());
                    var field = data.FindProperty(item.TypeName);
                    if (component == null || field == null) throw new InvalidOperationException("MainPanel Bind 无效：" + item.TypeName);
                    field.objectReferenceValue = component;
                }
                data.ApplyModifiedPropertiesWithoutUndo();
                PanelType.GetMethod("FitLayout").Invoke(panel, null);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { if (root != null) Object.DestroyImmediate(root); EditorSceneManager.ClosePreviewScene(staging); }
            EnsureCollector();
            AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("PaperShadow.EditorTool.CardboardAudioBuilder")).FirstOrDefault(t=>t!=null)
                ?.GetMethod("ExtendMainPanel")?.Invoke(null,null);
            var current = SceneManager.GetActiveScene();
            WireScene(current);
            const string entryScene = "Assets/Scenes/Main.scene";
            if (current.path != entryScene && AssetDatabase.LoadAssetAtPath<SceneAsset>(entryScene) != null)
            {
                var existing = SceneManager.GetSceneByPath(entryScene);
                var wasLoaded = existing.IsValid() && existing.isLoaded;
                var scene = wasLoaded ? existing : EditorSceneManager.OpenScene(entryScene, OpenSceneMode.Additive);
                WireScene(scene);
                if (!wasLoaded) EditorSceneManager.CloseScene(scene, true);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Debug.Log("[MainPanel] 主界面和单场景启动流程已连接。");
        }

        public static void WireScene(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            var ui = roots.SelectMany(r => r.GetComponentsInChildren<UIRoot>(true)).FirstOrDefault();
            if (ui == null)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/QFramework/Toolkits/UIKit/Scripts/Resources/UIRoot.prefab"));
                SceneManager.MoveGameObjectToScene(go, scene);
                ui = go.GetComponent<UIRoot>();
            }
            foreach (var root in roots)
            {
                foreach (var legacy in root.GetComponentsInChildren<ResKitUIPanelTester>(true))
                    legacy.gameObject.SetActive(false);
            }
            ui.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = ui.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .5f;
            foreach (var cam in ui.GetComponentsInChildren<Camera>(true)) cam.enabled = false;
            var launch = ui.GetComponentsInChildren<Launcher.LaunchPanel>(true).FirstOrDefault();
            if (launch == null)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Launcher/Prefabs/LaunchPanel.prefab"));
                go.transform.SetParent(ui.Bg, false);
                launch = go.GetComponent<Launcher.LaunchPanel>();
            }
            launch.transform.SetParent(ui.Bg, false);
            var panelData = new SerializedObject(launch);
            panelData.FindProperty("_previewInEditor").boolValue = false;
            panelData.ApplyModifiedPropertiesWithoutUndo();
            var launcher = roots.SelectMany(r => r.GetComponentsInChildren<Launcher.GameLauncher>(true)).FirstOrDefault();
            if (launcher == null)
            {
                var go = new GameObject("GameLauncher"); SceneManager.MoveGameObjectToScene(go, scene);
                launcher = go.AddComponent<Launcher.GameLauncher>();
            }
            var data = new SerializedObject(launcher);
            data.FindProperty("_panel").objectReferenceValue = launch;
            data.FindProperty("_config").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Launcher.LaunchConfig>(
                "Assets/Launcher/Config/LaunchConfig.asset");
            data.ApplyModifiedPropertiesWithoutUndo();
            launch.GetComponent<Launcher.LaunchViewportScale>().Fit();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void EnsureCollector()
        {
            var setting = BundleCollectorSettingData.Setting;
            var config = AssetDatabase.LoadAssetAtPath<Launcher.LaunchConfig>("Assets/Launcher/Config/LaunchConfig.asset");
            var name = config != null ? config.PackageName : "DefaultPackage";
            var package = setting.Packages.FirstOrDefault(p => p.PackageName == name) ??
                BundleCollectorSettingData.CreatePackage(name);
            package.EnableAddressable = true; package.IncludeAssetGUID = false;
            package.SupportExtensionless = true;
            foreach (var group in package.Groups)
                if (group.Collectors.Any(c => c.CollectPath == "Assets/HotUpdate/Prefabs/UI")) return;
            var ui = package.Groups.FirstOrDefault(g => g.GroupName == "UI") ?? BundleCollectorSettingData.CreateGroup(package, "UI");
            BundleCollectorSettingData.CreateCollector(ui, new BundleCollector {
                CollectPath = "Assets/HotUpdate/Prefabs/UI", CollectorType = ECollectorType.MainAssetCollector,
                AddressRuleName = nameof(AddressByFileName), PackRuleName = nameof(PackDirectory),
                FilterRuleName = nameof(CollectAll), AssetTags = "boot;ui", UserData = string.Empty });
            BundleCollectorSettingData.ModifyPackage(package);
            BundleCollectorSettingData.SaveFile();
        }

        private static void ConfigureButtonBorder()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath("Assets/Art/UI/ui.png");
            var factories = new SpriteDataProviderFactories(); factories.Init();
            var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            var rects = provider.GetSpriteRects();
            var primary = rects.First(r => r.name == "button_primary");
            var border = new Vector4(28, 14, 28, 14);
            if (primary.border == border) return;
            primary.border = border; provider.SetSpriteRects(rects); provider.Apply(); importer.SaveAndReimport();
        }

        private static TMP_FontAsset BakeFont()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Art/UI/Fonts")) AssetDatabase.CreateFolder("Assets/Art/UI", "Fonts");
            const string chars = "0123456789%_ 开始游戏守住基地，坚持秒。炮塔自动攻击点击技能防线";
            var old = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (old != null && old.HasCharacters(chars)) return old;
            var source = AssetDatabase.LoadAssetAtPath<Font>("Assets/Editor/LaunchUI/Fonts/MaShanZheng-Regular.ttf");
            var font = TMP_FontAsset.CreateFontAsset(source, 40, 4, GlyphRenderMode.SDFAA, 512, 512, AtlasPopulationMode.Dynamic, false);
            if (!font.TryAddCharacters(chars, out var missing)) throw new InvalidOperationException("主界面字体缺字：" + missing);
            font.name = "MainBody"; font.atlasPopulationMode = AtlasPopulationMode.Static;
            AssetDatabase.CreateAsset(font, FontPath);
            font.material.name = "MainBody Material"; AssetDatabase.AddObjectToAsset(font.material, font);
            foreach (var texture in font.atlasTextures) { texture.name = "MainBody Atlas"; AssetDatabase.AddObjectToAsset(texture, font); }
            var so = new SerializedObject(font);
            foreach (var key in new[] { "m_SourceFontFile", "m_SourceFontFile_EditorRef" })
            { var field = so.FindProperty(key); if (field != null) field.objectReferenceValue = null; }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(font);
            return font;
        }

        private static void Bind(Component component)
        {
            var mark = component.gameObject.AddComponent<QFramework.Bind>();
            mark.MarkType = BindType.DefaultUnityElement;
            var so = new SerializedObject(mark); so.FindProperty("mComponentName").stringValue = component.GetType().FullName;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        private static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false); go.layer = 5;
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h); return r;
        }
        private static Image Image(Transform parent, string name, float x, float y, float w, float h, Sprite sprite)
        {
            var r = Rect(parent, name, x, y, w, h); var image = r.gameObject.AddComponent<Image>();
            image.sprite = sprite; image.color = Color.white; image.raycastTarget = false; return image;
        }
        private static TextMeshProUGUI Text(Transform parent, string name, string value, float x, float y, float w, float h, float size, Color color)
        {
            var r = Rect(parent, name, x, y, w, h); var label = r.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = _font; label.text = value; label.fontSize = size; label.color = color;
            label.fontStyle = FontStyles.Bold; label.alignment = TextAlignmentOptions.Center;
            label.enableWordWrapping = false; label.raycastTarget = false; return label;
        }
        private static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
    }
}
