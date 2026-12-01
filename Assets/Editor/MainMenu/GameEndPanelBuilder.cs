using System;
using System.Linq;
using QFramework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PaperShadow.EditorTool
{
    public static class GameEndPanelBuilder
    {
        public const string PrefabPath = "Assets/HotUpdate/Prefabs/UI/GameEndPanel.prefab";
        private static TMP_FontAsset _font;
        private static readonly Color Ink = new Color32(25, 43, 85, 255);
        private static Type PanelType => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("QFramework.Game.GameEndPanel")).First(t => t != null);

        [MenuItem("纸箱堡垒/构建 GameEndPanel")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("请先退出播放和 Prefab Stage。");
            _font = FontAsset();
            var sprites = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/UI/ui.png").OfType<Sprite>().ToDictionary(s => s.name);
            var staging = EditorSceneManager.NewPreviewScene();
            GameObject root = null;
            try
            {
                root = new GameObject("GameEndPanel", typeof(RectTransform));
                SceneManager.MoveGameObjectToScene(root, staging); Stretch((RectTransform)root.transform);
                var panel = root.AddComponent(PanelType);
                var bg = Image(root.transform, "Backdrop", 0, 0, 1080, 1920,
                    AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Environment/battlefield.jpg"));
                bg.raycastTarget = true; Bind(bg);
                var shade = Image(root.transform, "BackdropShade", 0, 0, 1080, 1920, null);
                Stretch(shade.rectTransform); shade.color = new Color32(25, 43, 85, 38); shade.raycastTarget = true;
                var safe = Rect(root.transform, "SafeArea", 0, 0, 1080, 1920); Stretch(safe); Bind(safe);
                var content = Rect(safe, "Content", 0, 0, 1080, 1920);
                Bind(content.gameObject.AddComponent<CanvasGroup>());
                var card = Image(content, "ResultCard", 0, 0, 880, 1420, sprites["panel_kraft"]);
                Center(card.rectTransform);
                card.type = UnityEngine.UI.Image.Type.Sliced; card.fillCenter = false; card.pixelsPerUnitMultiplier = .7f;
                Bind(card.rectTransform);
                var paper = Image(card.transform, "PaperFill", 0, 0, 0, 0, null);
                Stretch(paper.rectTransform);
                paper.rectTransform.offsetMin = new Vector2(12, 12); paper.rectTransform.offsetMax = new Vector2(-12, -12);
                paper.color = new Color32(255, 246, 226, 255);
                Text(card.transform, "Eyebrow", "本局结算", 60, 22, 760, 42, 28);
                Bind(Text(card.transform, "TitleText", "守点成功", 60, 76, 760, 104, 76));
                var icon = Image(card.transform, "ResultIcon", 330, 222, 220, 220, sprites["icon_trophy"]);
                icon.preserveAspect = true; Bind(icon);
                Bind(Text(card.transform, "SubtitleText", "纸箱虽小，守住了大阵仗。", 60, 470, 760, 64, 34));
                Text(card.transform, "ScoreCaption", "本局得分", 60, 572, 760, 48, 32);
                Bind(Text(card.transform, "ScoreText", "0", 60, 626, 760, 136, 112));
                var record = Rect(card.transform, "NewRecord", 260, 780, 360, 62); Bind(record);
                Image(record, "Star", 8, 7, 48, 48, sprites["icon_star"]).preserveAspect = true;
                Text(record, "Label", "新纪录！", 64, 4, 288, 54, 36);
                record.gameObject.SetActive(false);
                Bind(Text(card.transform, "BestScoreText", "最高分 0", 60, 868, 760, 62, 42));
                Bind(Text(card.transform, "SurvivedText", "坚持 90 秒", 60, 946, 760, 54, 34));
                var retry = Button(card.transform, "RetryButton", 120, 1056, 640, 128, sprites["button_primary"]);
                Bind(retry);
                var retryText = Text(retry.transform, "RetryLabel", "再守一局", 0, 0, 640, 128, 48);
                retryText.color = new Color32(255, 246, 226, 255); Bind(retryText);
                var home = Button(card.transform, "HomeButton", 120, 1210, 640, 116, sprites["button_secondary"]);
                Bind(home); Text(home.transform, "Label", "返回主界面", 0, 0, 640, 116, 44);
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 5;
                var info = new PanelCodeInfo { GameObjectName = "GameEndPanel" };
                BindSearchHelper.SearchBinds(root.transform, "", info);
                UIPanelDesignerTemplate.Write("GameEndPanel", "Assets/HotUpdate/Scripts/UI/GameEndPanel",
                    "QFramework.Game", info, UIKitSettingData.Load());
                var data = new SerializedObject(panel);
                foreach (var item in info.BindInfos)
                {
                    var target = root.transform.Find(item.PathToRoot); var type = item.BindScript.TypeName;
                    var field = data.FindProperty(item.TypeName);
                    if (field == null) throw new InvalidOperationException("GameEndPanel Bind 缺失：" + item.TypeName);
                    field.objectReferenceValue = target.GetComponent(type) ?? target.GetComponent(type.Split('.').Last());
                }
                data.FindProperty("_victoryIcon").objectReferenceValue = sprites["icon_trophy"];
                data.FindProperty("_defeatIcon").objectReferenceValue = sprites["icon_defeat"];
                data.ApplyModifiedPropertiesWithoutUndo();
                PanelType.GetMethod("FitLayout").Invoke(panel, null);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { if (root != null) Object.DestroyImmediate(root); EditorSceneManager.ClosePreviewScene(staging); }
            MainMenuBuilder.WireScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Debug.Log("[GameEndPanel] 胜负结算面板与 14 个 QF Bind 已生成。");
        }

        [MenuItem("纸箱堡垒/预览结算/胜利（先进入 HUD）")]
        public static void PreviewVictory() { Preview(true, 1200, 90); }
        [MenuItem("纸箱堡垒/预览结算/失败（先进入 HUD）")]
        public static void PreviewDefeat() { Preview(false, 480, 44); }

        private static void Preview(bool won, int score, float seconds)
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("请先播放并进入 GameHUD。"); return; }
            var root = Object.FindObjectsOfType<MonoBehaviour>().FirstOrDefault(b => b.GetType().FullName == "HotUpdate.GameRoot");
            if (root == null || !(bool)root.GetType().GetMethod("PreviewEndGame").Invoke(root, new object[] { won, score, seconds }))
                Debug.LogWarning("请先进入 GameHUD，再预览结算。");
        }

        private static TMP_FontAsset FontAsset()
        {
            const string path = "Assets/Art/UI/Fonts/EndBody.asset";
            const string chars = "0123456789,%_ 本局结算守点成功基地失守纸箱虽小，守住了大阵仗。这次差一点，再来守一回。本局得分最高分坚持秒新纪录！再守一局重新开始返回主界面";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing != null && existing.HasCharacters(chars)) return existing;
            var source = AssetDatabase.LoadAssetAtPath<Font>("Assets/Editor/LaunchUI/Fonts/MaShanZheng-Regular.ttf");
            var font = TMP_FontAsset.CreateFontAsset(source, 40, 4, GlyphRenderMode.SDFAA, 512, 512, AtlasPopulationMode.Dynamic, false);
            if (!font.TryAddCharacters(chars, out var missing)) throw new InvalidOperationException("结算字体缺字：" + missing);
            font.name = "EndBody"; font.atlasPopulationMode = AtlasPopulationMode.Static;
            AssetDatabase.CreateAsset(font, path);
            font.material.name = "EndBody Material"; AssetDatabase.AddObjectToAsset(font.material, font);
            foreach (var atlas in font.atlasTextures) { atlas.name = "EndBody Atlas"; AssetDatabase.AddObjectToAsset(atlas, font); }
            var so = new SerializedObject(font);
            foreach (var key in new[] { "m_SourceFontFile", "m_SourceFontFile_EditorRef" })
            { var field = so.FindProperty(key); if (field != null) field.objectReferenceValue = null; }
            so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(font); return font;
        }

        private static void Bind(Component c)
        {
            var mark = c.gameObject.AddComponent<QFramework.Bind>(); mark.MarkType = BindType.DefaultUnityElement;
            var so = new SerializedObject(mark); so.FindProperty("mComponentName").stringValue = c.GetType().FullName;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        private static RectTransform Rect(Transform p, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(p, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h); return r;
        }
        private static Image Image(Transform p, string name, float x, float y, float w, float h, Sprite sprite)
        {
            var r = Rect(p, name, x, y, w, h); var image = r.gameObject.AddComponent<Image>();
            image.sprite = sprite; image.raycastTarget = false; return image;
        }
        private static TextMeshProUGUI Text(Transform p, string name, string value, float x, float y, float w, float h, float size)
        {
            var r = Rect(p, name, x, y, w, h); var text = r.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = _font; text.text = value; text.fontSize = size; text.fontStyle = FontStyles.Bold;
            text.color = Ink; text.alignment = TextAlignmentOptions.Center; text.enableWordWrapping = false;
            text.raycastTarget = false; return text;
        }
        private static Button Button(Transform p, string name, float x, float y, float w, float h, Sprite sprite)
        {
            var image = Image(p, name, x, y, w, h, sprite); image.raycastTarget = true;
            image.type = UnityEngine.UI.Image.Type.Sliced; image.pixelsPerUnitMultiplier = sprite.rect.height / h;
            var button = image.gameObject.AddComponent<UnityEngine.UI.Button>(); button.targetGraphic = image; return button;
        }
        private static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
        private static void Center(RectTransform r) { r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f); r.anchoredPosition = Vector2.zero; }
    }
}
