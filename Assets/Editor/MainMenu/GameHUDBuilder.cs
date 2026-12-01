using System;
using System.Linq;
using QFramework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PaperShadow.EditorTool
{
    public static class GameHUDBuilder
    {
        public const string PrefabPath = "Assets/HotUpdate/Prefabs/UI/GameHUD.prefab";
        private static TMP_FontAsset _font;
        private static readonly Color Ink = new Color32(25, 43, 85, 255);
        private static Type HudType => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("QFramework.Game.GameHUD")).First(t => t != null);

        [MenuItem("纸箱堡垒/构建 GameHUD")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("请先退出播放和 Prefab Stage。");
            _font = FontAsset();
            ConfigureSecondaryButton();
            var ui = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/UI/ui.png").OfType<Sprite>().ToDictionary(s => s.name);
            var units = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Characters/characters.png").OfType<Sprite>().ToDictionary(s => s.name);
            var fx = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/VFX/effects.png").OfType<Sprite>().ToDictionary(s => s.name);
            var staging = EditorSceneManager.NewPreviewScene();
            GameObject root = null;
            try
            {
                root = new GameObject("GameHUD", typeof(RectTransform));
                SceneManager.MoveGameObjectToScene(root, staging);
                Stretch((RectTransform)root.transform);
                var hud = root.AddComponent(HudType);
                var safe = Rect(root.transform, "SafeArea", 0, 0, 1080, 1920); Stretch(safe); Bind(safe);
                var content = Rect(safe, "Content", 0, 0, 1080, 1920);
                Bind(content.gameObject.AddComponent<CanvasGroup>());
                var arena = Rect(content, "ArenaPreview", 0, 0, 1080, 1920); Stretch(arena); Bind(arena);
                var bg = Image(arena, "ArenaBackground", 0, 0, 1080, 1920,
                    AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Environment/battlefield.jpg")); Bind(bg);
                Bottom(Image(arena, "PreviewBase", 0, 0, 320, 320, units["base_intact"]).rectTransform, new Vector2(.5f, 0), new Vector2(0, 92));
                Bottom(Image(arena, "PreviewMount", 0, 0, 120, 120, units["turret_mount"]).rectTransform, new Vector2(.5f, .5f), new Vector2(0, 340));
                Bottom(Image(arena, "PreviewTurret", 0, 0, 136, 136, units["turret_head"]).rectTransform, new Vector2(.5f, .5f), new Vector2(0, 390));
                var blast = Image(arena, "AoeFeedback", 0, 0, 480, 480, fx["aoe_paint_splat"]);
                Center(blast.rectTransform, new Vector2(0, -40)); blast.gameObject.SetActive(false); Bind(blast);

                var header = Rect(content, "Header", 44, 40, 992, 208);
                var health = Image(header, "HealthCard", 0, 0, 640, 108, ui["button_secondary"]); health.type = UnityEngine.UI.Image.Type.Sliced;
                health.pixelsPerUnitMultiplier = health.sprite.rect.height / 108f;
                Image(health.transform, "Heart", 20, 28, 52, 52, ui["icon_health"]).preserveAspect = true;
                Text(health.transform, "HealthCaption", "基地", 88, 5, 520, 34, 28);
                var track = Image(health.transform, "HealthTrack", 88, 46, 520, 36, ui["progress_track"]);
                track.type = UnityEngine.UI.Image.Type.Sliced; track.pixelsPerUnitMultiplier = track.sprite.rect.height / 36f;
                var rail = Rect(track.transform, "HealthRail", 0, 0, 0, 0); Stretch(rail);
                rail.offsetMin = new Vector2(10, 8); rail.offsetMax = new Vector2(-10, -8); Bind(rail);
                var clip = Rect(rail, "HealthClip", 0, 0, 0, 0); Stretch(clip);
                clip.gameObject.AddComponent<RectMask2D>(); Bind(clip);
                var fill = Image(clip, "HealthFill", 0, 0, 500, 0, ui["progress_fill"]);
                fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = new Vector2(0, 1);
                fill.rectTransform.pivot = new Vector2(0, .5f); fill.rectTransform.anchoredPosition = Vector2.zero;
                fill.rectTransform.sizeDelta = new Vector2(500, 0);
                fill.type = UnityEngine.UI.Image.Type.Sliced; fill.pixelsPerUnitMultiplier = fill.sprite.rect.height / 20f; Bind(fill);
                Bind(Text(health.transform, "HealthText", "1000/1000", 88, 43, 520, 40, 30));
                var timer = Image(header, "TimerCard", 662, 0, 180, 108, ui["button_secondary"]); timer.type = UnityEngine.UI.Image.Type.Sliced;
                timer.pixelsPerUnitMultiplier = timer.sprite.rect.height / 108f;
                Image(timer.transform, "Clock", 69, 10, 42, 42, ui["icon_timer"]).preserveAspect = true;
                Bind(Text(timer.transform, "TimeText", "01:30", 6, 48, 168, 44, 36));
                var pause = IconButton(header, "PauseButton", 872, 6, 96, 96, ui["icon_pause"]); Bind(pause);
                var score = Image(header, "ScoreCard", 0, 130, 300, 66, ui["button_secondary"]); score.type = UnityEngine.UI.Image.Type.Sliced;
                score.pixelsPerUnitMultiplier = score.sprite.rect.height / 66f;
                Image(score.transform, "Star", 16, 14, 38, 38, ui["icon_star"]).preserveAspect = true;
                Text(score.transform, "ScoreCaption", "得分", 64, 10, 90, 46, 30);
                Bind(Text(score.transform, "ScoreText", "0", 154, 10, 126, 46, 34));

                var skill = IconButton(content, "SkillButton", 0, 0, 228, 228, ui["button_skill"]);
                Bottom((RectTransform)skill.transform, new Vector2(1, 0), new Vector2(-44, 78), new Vector2(1, 0)); Bind(skill);
                var mask = Image(skill.transform, "SkillCooldownMask", 0, 0, 228, 228, ui["button_skill"]);
                mask.type = UnityEngine.UI.Image.Type.Filled; mask.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
                mask.fillOrigin = 2; mask.fillClockwise = true; mask.fillAmount = 0;
                mask.color = new Color32(30, 48, 87, 205); mask.gameObject.SetActive(false); Bind(mask);
                Text(skill.transform, "SkillTitle", "涂鸦冲击", 0, -54, 228, 48, 38);
                Bind(Text(skill.transform, "SkillStateText", "就绪", 0, 228, 228, 46, 32));
                var hint = Rect(content, "Hint", 0, 0, 500, 106);
                Bottom(hint, Vector2.zero, new Vector2(44, 116), Vector2.zero);
                Text(hint, "HintTitle", "炮塔自动攻击", 0, 0, 500, 46, 34);
                Text(hint, "HintBody", "点击技能守住防线", 0, 52, 500, 42, 29);

                var overlay = Rect(content, "PauseOverlay", 0, 0, 1080, 1920); Stretch(overlay); Bind(overlay);
                var shade = Image(overlay, "Dimmer", 0, 0, 1080, 1920, null);
                Stretch(shade.rectTransform); shade.color = new Color32(15, 29, 53, 160); shade.raycastTarget = true;
                var modal = Image(overlay, "PauseCard", 0, 0, 780, 630, ui["panel_kraft"]);
                Center(modal.rectTransform, Vector2.zero); modal.type = UnityEngine.UI.Image.Type.Sliced;
                modal.pixelsPerUnitMultiplier = .6f;
                Text(modal.transform, "Title", "暂停中", 40, 48, 700, 90, 64);
                Text(modal.transform, "Subtitle", "准备好后，继续守住基地。", 40, 160, 700, 64, 34);
                Bind(TextButton(modal.transform, "ResumeButton", "继续守点", 100, 282, 580, 120, ui["button_primary"], true));
                Bind(TextButton(modal.transform, "HomeButton", "返回主界面", 100, 438, 580, 108, ui["button_secondary"], false));
                overlay.gameObject.SetActive(false);
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 5;
                var info = new PanelCodeInfo { GameObjectName = "GameHUD" };
                BindSearchHelper.SearchBinds(root.transform, "", info);
                UIPanelDesignerTemplate.Write("GameHUD", "Assets/HotUpdate/Scripts/UI/GameHUD", "QFramework.Game", info, UIKitSettingData.Load());
                var data = new SerializedObject(hud);
                foreach (var item in info.BindInfos)
                {
                    var t = root.transform.Find(item.PathToRoot); var type = item.BindScript.TypeName;
                    data.FindProperty(item.TypeName).objectReferenceValue = t.GetComponent(type) ?? t.GetComponent(type.Split('.').Last());
                }
                data.ApplyModifiedPropertiesWithoutUndo();
                HudType.GetMethod("FitLayout").Invoke(hud, null);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { if (root != null) Object.DestroyImmediate(root); EditorSceneManager.ClosePreviewScene(staging); }
            RoguelikeUIBuilder.ExtendHUD();
            MainMenuBuilder.WireScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Debug.Log("[GameHUD] HUD 与暂停界面已拼装，18 个 QF Bind 已绑定。");
        }

        private static void ConfigureSecondaryButton()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath("Assets/Art/UI/ui.png");
            var factories = new SpriteDataProviderFactories(); factories.Init();
            var provider = factories.GetSpriteEditorDataProviderFromObject(importer); provider.InitSpriteEditorDataProvider();
            var rects = provider.GetSpriteRects(); var button = rects.First(r => r.name == "button_secondary");
            if (button.border == new Vector4(28, 14, 28, 14)) return;
            button.border = new Vector4(28, 14, 28, 14); provider.SetSpriteRects(rects); provider.Apply(); importer.SaveAndReimport();
        }

        private static TMP_FontAsset FontAsset()
        {
            const string path = "Assets/Art/UI/Fonts/HUDBody.asset";
            const string chars = "0123456789:/%_s 基地得分涂鸦冲击范围攻击就绪炮塔自动点击技能守住防线暂停中准备好后，继续。返回主界面";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing != null && existing.HasCharacters(chars)) return existing;
            var source = AssetDatabase.LoadAssetAtPath<Font>("Assets/Editor/LaunchUI/Fonts/MaShanZheng-Regular.ttf");
            var font = TMP_FontAsset.CreateFontAsset(source, 40, 4, GlyphRenderMode.SDFAA, 512, 512, AtlasPopulationMode.Dynamic, false);
            if (!font.TryAddCharacters(chars, out var missing)) throw new InvalidOperationException("HUD 字体缺字：" + missing);
            font.name = "HUDBody"; font.atlasPopulationMode = AtlasPopulationMode.Static;
            AssetDatabase.CreateAsset(font, path); font.material.name = "HUDBody Material"; AssetDatabase.AddObjectToAsset(font.material, font);
            foreach (var texture in font.atlasTextures) { texture.name = "HUDBody Atlas"; AssetDatabase.AddObjectToAsset(texture, font); }
            var so = new SerializedObject(font);
            foreach (var key in new[] { "m_SourceFontFile", "m_SourceFontFile_EditorRef" })
            { var property = so.FindProperty(key); if (property != null) property.objectReferenceValue = null; }
            so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(font); return font;
        }

        private static void Bind(Component c)
        {
            var bind = c.gameObject.AddComponent<QFramework.Bind>(); bind.MarkType = BindType.DefaultUnityElement;
            var so = new SerializedObject(bind); so.FindProperty("mComponentName").stringValue = c.GetType().FullName;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        private static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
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
            text.color = Ink; text.alignment = TextAlignmentOptions.Center; text.enableWordWrapping = false; text.raycastTarget = false; return text;
        }
        private static Button IconButton(Transform p, string name, float x, float y, float w, float h, Sprite sprite)
        {
            var image = Image(p, name, x, y, w, h, sprite); image.preserveAspect = true; image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>(); button.targetGraphic = image; return button;
        }
        private static Button TextButton(Transform p, string name, string label, float x, float y, float w, float h, Sprite sprite, bool primary)
        {
            var button = IconButton(p, name, x, y, w, h, sprite);
            var image = button.GetComponent<Image>(); image.preserveAspect = false; image.type = UnityEngine.UI.Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = sprite.rect.height / h;
            Text(button.transform, "Label", label, 0, 0, w, h, 46).color = primary ? new Color32(255, 246, 226, 255) : Ink;
            return button;
        }
        private static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
        private static void Center(RectTransform r, Vector2 position) { r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f); r.anchoredPosition = position; }
        private static void Bottom(RectTransform r, Vector2 pivot, Vector2 position, Vector2? anchor = null)
        { r.anchorMin = r.anchorMax = anchor ?? new Vector2(.5f, 0); r.pivot = pivot; r.anchoredPosition = position; }
    }
}
