using System;
using System.Linq;
using QFramework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Launcher.EditorTool
{
    /// <summary>从正式素材拼装 UGUI，使用 QF Bind 官方模板生成组件引用。</summary>
    public static class LaunchPanelBuilder
    {
        public const string PrefabPath = "Assets/Launcher/Prefabs/LaunchPanel.prefab";
        private const string FontPath = "Assets/Launcher/Fonts/CardboardBody.asset";
        private const string FontSource = "Assets/Editor/LaunchUI/Fonts/MaShanZheng-Regular.ttf";
        private static readonly Color Ink = new Color32(25, 43, 85, 255);
        private static TMP_FontAsset _font;

        [MenuItem("纸箱堡垒/构建竖屏加载面板")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请先退出播放模式。");
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null)
                throw new InvalidOperationException("请先关闭当前 Prefab Stage，避免覆盖未保存的编辑。");

            _font = BakeFont();
            ConfigureProgressSprites();
            var uiSprites = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/UI/ui.png").OfType<Sprite>().ToDictionary(s => s.name);
            var background = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Loading/loading_background.jpg");
            var title = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Loading/title_logo.png");
            if (background == null || title == null) throw new InvalidOperationException("加载页素材尚未导入。");

            var preview = EditorSceneManager.NewPreviewScene();
            GameObject root = null;
            try
            {
                root = new GameObject("LaunchPanel", typeof(RectTransform));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, preview);
                root.layer = 5;
                Stretch((RectTransform)root.transform);
                var panel = root.AddComponent<LaunchPanel>();
                panel.Namespace = "Launcher";
                panel.ScriptName = "LaunchPanel";
                panel.ScriptsFolder = "Assets/Launcher/Scripts";
                panel.PrefabFolder = "Assets/Launcher/Prefabs";
                panel.GeneratePrefab = true;

                var bg = Image(root.transform, "Background", 0, 0, 1080, 1920, background);
                bg.raycastTarget = true;
                Bind(bg);
                var safe = Rect(root.transform, "SafeArea", 0, 0, 1080, 1920);
                Stretch(safe);
                var content = Rect(safe, "Content", 0, 0, 1080, 1920);
                var group = content.gameObject.AddComponent<CanvasGroup>();
                Bind(group);
                var logo = Image(content, "TitleLogo", 92, 28, 896, 448, title);
                logo.preserveAspect = true;
                Bind(logo.rectTransform);

                var loading = Rect(content, "LoadingArea", 130, 1560, 820, 300);
                loading.anchorMin = loading.anchorMax = loading.pivot = new Vector2(.5f, 0);
                loading.anchoredPosition = new Vector2(0, 60);
                var status = Text(loading, "StatusText", "正在整理小小堡垒", 0, 0, 820, 64, 44, Ink);
                Bind(status);
                var track = Image(loading, "ProgressTrack", 0, 88, 820, 76, uiSprites["progress_track"]);
                track.type = UnityEngine.UI.Image.Type.Sliced;
                // Scale both axes of the rounded caps equally; only the middle may stretch.
                track.pixelsPerUnitMultiplier = track.sprite.rect.height / 76f;
                var inset = Rect(track.transform, "ProgressInterior", 0, 0, 0, 0);
                Stretch(inset);
                inset.offsetMin = new Vector2(20, 18);
                inset.offsetMax = new Vector2(-20, -18);
                Bind(inset);
                var clip = Rect(inset, "ProgressClip", 0, 0, 0, 0);
                Stretch(clip);
                clip.anchorMax = new Vector2(0, 1);
                clip.gameObject.AddComponent<RectMask2D>();
                Bind(clip);
                var fill = Image(clip, "BarFill", 0, 0, 780, 0, uiSprites["progress_fill"]);
                fill.rectTransform.anchorMin = Vector2.zero;
                fill.rectTransform.anchorMax = new Vector2(0, 1);
                fill.rectTransform.pivot = new Vector2(0, .5f);
                fill.rectTransform.anchoredPosition = Vector2.zero;
                fill.rectTransform.sizeDelta = new Vector2(780, 0);
                fill.type = UnityEngine.UI.Image.Type.Sliced;
                fill.pixelsPerUnitMultiplier = fill.sprite.rect.height / 40f;
                Bind(fill);
                var star = Image(inset, "Ember", 0, 0, 38, 38, uiSprites["icon_star"]);
                star.preserveAspect = true;
                star.rectTransform.anchorMin = star.rectTransform.anchorMax = new Vector2(0, .5f);
                star.rectTransform.pivot = new Vector2(.5f, .5f);
                star.rectTransform.anchoredPosition = Vector2.zero;
                Bind(star.gameObject.AddComponent<CanvasGroup>());
                var percent = Text(loading, "PercentText", "0%", 0, 182, 820, 48, 32, Ink);
                Bind(percent);
                var detail = Text(loading, "DetailText", "小小纸箱，也能守住大阵仗。", -50, 240, 920, 54, 29, new Color32(82, 92, 112, 255));
                Bind(detail);
                var retryImage = Image(content, "RetryButton", 350, 1408, 380, 108, uiSprites["button_primary"]);
                retryImage.rectTransform.anchorMin = retryImage.rectTransform.anchorMax = retryImage.rectTransform.pivot = new Vector2(.5f, 0);
                retryImage.rectTransform.anchoredPosition = new Vector2(0, 404);
                retryImage.type = UnityEngine.UI.Image.Type.Sliced;
                retryImage.pixelsPerUnitMultiplier = retryImage.sprite.rect.height / 108f;
                retryImage.raycastTarget = true;
                var retry = retryImage.gameObject.AddComponent<Button>();
                retry.targetGraphic = retryImage;
                var colors = retry.colors;
                colors.highlightedColor = new Color(.95f, .95f, 1);
                colors.pressedColor = new Color(.75f, .80f, .95f);
                retry.colors = colors;
                var label = Text(retry.transform, "Label", "重新准备", 0, 0, 380, 108, 38, new Color32(255, 246, 226, 255));
                label.alignment = TextAlignmentOptions.Center;
                Bind(retry);
                retry.gameObject.SetActive(false);

                GenerateBindings(panel);
                var fit = root.AddComponent<LaunchViewportScale>();
                var fitData = new SerializedObject(fit);
                fitData.FindProperty("_background").objectReferenceValue = bg.rectTransform;
                fitData.FindProperty("_safeArea").objectReferenceValue = safe;
                fitData.FindProperty("_content").objectReferenceValue = content;
                fitData.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                if (root != null) Object.DestroyImmediate(root);
                EditorSceneManager.ClosePreviewScene(preview);
            }

            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var uiRoot = Object.FindObjectOfType<UIRoot>();
            if (uiRoot == null)
                uiRoot = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/QFramework/Toolkits/UIKit/Scripts/Resources/UIRoot.prefab"))).GetComponent<UIRoot>();
            var oldPanels = Object.FindObjectsOfType<LaunchPanel>(true);
            foreach (var old in oldPanels) Undo.DestroyObjectImmediate(old.gameObject);
            uiRoot.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = uiRoot.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .5f;
            foreach (var camera in uiRoot.GetComponentsInChildren<Camera>(true)) camera.enabled = false;

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
            instance.transform.SetParent(uiRoot.Bg != null ? uiRoot.Bg : uiRoot.transform, false);
            var launchers = Object.FindObjectsOfType<GameLauncher>(true);
            var instanceData = new SerializedObject(instance.GetComponent<LaunchPanel>());
            instanceData.FindProperty("_previewInEditor").boolValue = launchers.Length == 0;
            instanceData.ApplyModifiedPropertiesWithoutUndo();
            foreach (var launcher in launchers)
            {
                var data = new SerializedObject(launcher);
                data.FindProperty("_panel").objectReferenceValue = instance.GetComponent<LaunchPanel>();
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            var config = AssetDatabase.LoadAssetAtPath<LaunchConfig>("Assets/Launcher/Config/LaunchConfig.asset");
            if (config != null) { config.BackgroundLocation = "loading_background"; EditorUtility.SetDirty(config); }
            var mainCamera = Camera.main;
            if (mainCamera != null) { mainCamera.backgroundColor = new Color32(255, 246, 226, 255); EditorUtility.SetDirty(mainCamera); }
            Canvas.ForceUpdateCanvases();
            instance.GetComponent<LaunchViewportScale>().Fit();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!string.IsNullOrEmpty(scene.path)) EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeGameObject = instance;
            Debug.Log("[LaunchUI] 竖屏 LaunchPanel 已保存，11 个组件由 QF Bind 生成并完成类型绑定。");
        }

        [MenuItem("纸箱堡垒/重新生成 LaunchPanel QF 绑定")]
        public static void RegenerateBindings()
        {
            var panel = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponent<LaunchPanel>() : null;
            if (panel == null) throw new InvalidOperationException("请选择 LaunchPanel 根节点。");
            GenerateBindings(panel);
            EditorUtility.SetDirty(panel);
            if (panel.gameObject.scene.IsValid()) EditorSceneManager.MarkSceneDirty(panel.gameObject.scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void ConfigureProgressSprites()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath("Assets/Art/UI/ui.png");
            var factories = new SpriteDataProviderFactories();
            factories.Init();
            var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            var rects = provider.GetSpriteRects();
            var changed = false;
            foreach (var rect in rects)
            {
                var border = rect.name == "progress_track" ? new Vector4(24, 10, 24, 10) :
                    rect.name == "progress_fill" ? new Vector4(18, 12, 18, 12) : rect.border;
                if (rect.border == border) continue;
                rect.border = border;
                changed = true;
            }
            if (!changed) return;
            provider.SetSpriteRects(rects);
            provider.Apply();
            importer.SaveAndReimport();
        }

        private static void GenerateBindings(LaunchPanel panel)
        {
            var task = new CodeGenTask { GameObject = panel.gameObject, ClassName = "LaunchPanel",
                Namespace = "Launcher", ScriptsFolder = "Assets/Launcher/Scripts" };
            BindSearchHelper.Search(task);
            // Use QFramework's own Designer template. Runtime never searches the hierarchy.
            ViewControllerDesignerCodeTemplate.Generate(task);
            var data = new SerializedObject(panel);
            foreach (var info in task.BindInfos)
            {
                var target = panel.transform.Find(info.PathToRoot);
                var component = target.GetComponent(info.TypeName) ?? target.GetComponent(info.TypeName.Split('.').Last());
                var field = data.FindProperty(info.MemberName);
                if (field == null || component == null)
                    throw new InvalidOperationException("QF Bind 字段或组件未找到：" + info.MemberName);
                field.objectReferenceValue = component;
            }
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Bind(Component component)
        {
            var marker = component.gameObject.AddComponent<QFramework.Bind>();
            marker.MarkType = BindType.DefaultUnityElement;
            var data = new SerializedObject(marker);
            data.FindProperty("mComponentName").stringValue = component.GetType().FullName;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static TMP_FontAsset BakeFont()
        {
            const string chars = "0123456789%_ 小小纸箱，也能守住大阵仗。正在启动重试整理堡垒检查补齐物资首次准备可能需要一点时间马上就出发啦！给蜡笔装填就绪你的遇到问题连接未完成请网络后重新进入游戏加载主界面…";
            var source = AssetDatabase.LoadAssetAtPath<Font>(FontSource);
            if (source == null) throw new InvalidOperationException("缺少已有中文字体源。");
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            var isNew = font == null;
            if (!isNew && font.HasCharacters(chars))
            {
                font.atlasPopulationMode = AtlasPopulationMode.Static;
                var cached = new SerializedObject(font);
                foreach (var key in new[] { "m_SourceFontFile", "m_SourceFontFile_EditorRef" })
                { var field = cached.FindProperty(key); if (field != null) field.objectReferenceValue = null; }
                cached.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(font);
                return font;
            }
            if (isNew)
                font = TMP_FontAsset.CreateFontAsset(source, 40, 4, GlyphRenderMode.SDFAA, 512, 512, AtlasPopulationMode.Dynamic, false);
            else
            {
                var so = new SerializedObject(font);
                so.FindProperty("m_SourceFontFile").objectReferenceValue = source;
                var editorSource = so.FindProperty("m_SourceFontFile_EditorRef");
                if (editorSource != null) editorSource.objectReferenceValue = source;
                so.ApplyModifiedPropertiesWithoutUndo();
                font.atlasPopulationMode = AtlasPopulationMode.Dynamic;
            }
            if (!font.TryAddCharacters(chars, out var missing)) throw new InvalidOperationException("加载页字体缺字：" + missing);
            font.atlasPopulationMode = AtlasPopulationMode.Static;
            if (font.fallbackFontAssetTable != null) font.fallbackFontAssetTable.Clear();
            if (isNew)
            {
                font.name = "CardboardBody";
                AssetDatabase.CreateAsset(font, FontPath);
                font.material.name = "CardboardBody Material";
                AssetDatabase.AddObjectToAsset(font.material, font);
                foreach (var atlas in font.atlasTextures) { atlas.name = "CardboardBody Atlas"; AssetDatabase.AddObjectToAsset(atlas, font); }
            }
            var serialized = new SerializedObject(font);
            foreach (var key in new[] { "m_SourceFontFile", "m_SourceFontFile_EditorRef" })
            { var field = serialized.FindProperty(key); if (field != null) field.objectReferenceValue = null; }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(font);
            return font;
        }

        private static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.layer = 5;
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h);
            return r;
        }
        private static Image Image(Transform parent, string name, float x, float y, float w, float h, Sprite sprite)
        {
            var rect = Rect(parent, name, x, y, w, h);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite; image.color = Color.white; image.raycastTarget = false;
            return image;
        }
        private static TextMeshProUGUI Text(Transform parent, string name, string text, float x, float y, float w, float h, float size, Color color)
        {
            var rect = Rect(parent, name, x, y, w, h);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = _font; label.text = text; label.fontSize = size; label.color = color;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center; label.enableWordWrapping = false;
            label.raycastTarget = false; label.overflowMode = TextOverflowModes.Ellipsis;
            return label;
        }
        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero; rect.localScale = Vector3.one;
        }
    }
}
