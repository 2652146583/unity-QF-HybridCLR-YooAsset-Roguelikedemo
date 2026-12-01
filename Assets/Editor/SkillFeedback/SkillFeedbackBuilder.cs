using System;
using System.Linq;
using HotUpdate.VFX;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using TMPro;
using UnityEngine.TextCore.LowLevel;

namespace PaperShadow.EditorTool
{
    public static class SkillFeedbackBuilder
    {
        public const string ConfigPath = "Assets/HotUpdate/Configs/SkillFeedbackConfig.asset";
        public const string PrefabPath = "Assets/HotUpdate/Prefabs/VFX/SkillFeedback.prefab";
        [MenuItem("纸箱堡垒/TA/构建技能反馈资源")]
        public static void Build() { BuildAssets(); }
        public static ScriptableObject BuildAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出播放模式。");
            Folder("Assets/Art/VFX/Materials"); Folder("Assets/HotUpdate/Prefabs/VFX"); Folder("Assets/HotUpdate/Configs");
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Art/VFX/Shaders/GraffitiStamp.shader");
            if (shader == null || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("技能 Shader 未编译成功。");
            var config = AssetDatabase.LoadAssetAtPath<SkillFeedbackConfig>(ConfigPath);
            if (config == null) { config = ScriptableObject.CreateInstance<SkillFeedbackConfig>(); AssetDatabase.CreateAsset(config, ConfigPath); }
            config.NormalMaterial = Material(shader, "GraffitiStamp_Normal", false);
            config.SimpleMaterial = Material(shader, "GraffitiStamp_Simple", true);
            config.ImpactFont = CreateFont("SkillImpact", "_轰！砰", 64, 256);
            EditorUtility.SetDirty(config);
            var scene = EditorSceneManager.NewPreviewScene(); GameObject root = null;
            try
            {
                root = new GameObject("SkillFeedback", typeof(RectTransform), typeof(SkillFeedbackPlayer));
                SceneManager.MoveGameObjectToScene(root, scene); root.layer = 5;
                ((RectTransform)root.transform).sizeDelta = Vector2.zero;
                root.GetComponent<SkillFeedbackPlayer>().Config = config;
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { if (root != null) Object.DestroyImmediate(root); EditorSceneManager.ClosePreviewScene(scene); }
            AssetDatabase.SaveAssets(); return config;
        }
        private static Material Material(Shader shader, string name, bool simple)
        {
            string path = "Assets/Art/VFX/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(shader) { name = name }; AssetDatabase.CreateAsset(material, path); }
            material.shader = shader; material.SetFloat("_Simple", simple ? 1 : 0);
            if (simple) material.EnableKeyword("SKILL_SIMPLE"); else material.DisableKeyword("SKILL_SIMPLE");
            EditorUtility.SetDirty(material); return material;
        }
        private static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/'); var parent = path.Substring(0, slash);
            Folder(parent); AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }

        public const string DemoScene = "Assets/Scenes/SkillFeedbackDemo.unity";
        [MenuItem("纸箱堡垒/TA/构建独立演示场景")]
        public static void BuildDemo()
        {
            var config = (SkillFeedbackConfig)BuildAssets();
            var current = SceneManager.GetActiveScene();
            bool reopenDemo = current.path == DemoScene;
            if (reopenDemo) current = EditorSceneManager.OpenScene("Assets/Scenes/Main.scene");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                var camera = new GameObject("Main Camera", typeof(Camera)); camera.tag = "MainCamera";
                camera.transform.position = new Vector3(0, 0, -10); camera.GetComponent<Camera>().orthographic = true;
                var light = new GameObject("Directional Light", typeof(Light)); light.GetComponent<Light>().type = LightType.Directional;
                var root = new GameObject("SkillFeedbackDemo", typeof(SkillFeedbackDemo));
                SceneManager.MoveGameObjectToScene(camera, scene); SceneManager.MoveGameObjectToScene(light, scene); SceneManager.MoveGameObjectToScene(root, scene);
                var demo = root.GetComponent<SkillFeedbackDemo>(); demo.Config = config;
                demo.DemoFont = CreateFont("SkillDemoChinese", SkillFeedbackDemo.FontCharacters, 28, 512);
                demo.BackgroundSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Environment/battlefield.jpg");
                var ui = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/UI/ui.png").OfType<Sprite>().ToDictionary(s => s.name);
                var units = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Characters/characters.png").OfType<Sprite>().ToDictionary(s => s.name);
                demo.PrimaryButtonSprite = ui["button_primary"]; demo.SecondaryButtonSprite = ui["button_secondary"];
                demo.PanelSprite = ui["panel_paper"];
                demo.PlaneSprite = units["enemy_paper_plane"]; demo.TankSprite = units["enemy_eraser_tank"];
                if (!EditorSceneManager.SaveScene(scene, DemoScene)) throw new InvalidOperationException("无法保存技能演示场景。");
            }
            finally { EditorSceneManager.CloseScene(scene, true); SceneManager.SetActiveScene(current); }
            AssetDatabase.SaveAssets();
            if (reopenDemo) EditorSceneManager.OpenScene(DemoScene);
        }
        [MenuItem("纸箱堡垒/TA/打开技能演示场景")]
        public static void OpenDemo()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出播放。");
            if (!System.IO.File.Exists(DemoScene)) BuildDemo();
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(DemoScene);
        }

        public static TMP_FontAsset CreateFont(string name, string characters, int pointSize, int atlasSize)
        {
            characters = new string(("_" + characters).Where(c => !char.IsControl(c)).Distinct().ToArray());
            const string folder = "Assets/Art/UI/Fonts"; Folder(folder);
            var path = folder + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing != null && existing.HasCharacters(characters)) return existing;
            var source = AssetDatabase.LoadAssetAtPath<Font>("Assets/Editor/LaunchUI/Fonts/MaShanZheng-Regular.ttf");
            var font = existing ?? TMP_FontAsset.CreateFontAsset(source, pointSize, 4, GlyphRenderMode.SDFAA, atlasSize, atlasSize, AtlasPopulationMode.Dynamic, false);
            if (existing != null)
            {
                var editable = new SerializedObject(font);
                editable.FindProperty("m_SourceFontFile_EditorRef").objectReferenceValue = source;
                editable.ApplyModifiedPropertiesWithoutUndo(); font.atlasPopulationMode = AtlasPopulationMode.Dynamic;
            }
            if (!font.TryAddCharacters(characters, out var missing)) throw new InvalidOperationException("技能演示字体缺字：" + missing);
            font.name = name; font.atlasPopulationMode = AtlasPopulationMode.Static;
            font.material.SetColor("_OutlineColor", new Color32(25, 43, 85, 255));
            font.material.SetFloat("_OutlineWidth", name == "SkillImpact" ? .12f : 0);
            if (name == "SkillImpact") font.material.EnableKeyword("OUTLINE_ON");
            if (existing == null)
            {
                AssetDatabase.CreateAsset(font, path); font.material.name = name + " Material";
                AssetDatabase.AddObjectToAsset(font.material, font);
                foreach (var texture in font.atlasTextures) { texture.name = name + " Atlas"; AssetDatabase.AddObjectToAsset(texture, font); }
            }
            var serialized = new SerializedObject(font);
            foreach (var key in new[] { "m_SourceFontFile", "m_SourceFontFile_EditorRef" })
            { var property = serialized.FindProperty(key); if (property != null) property.objectReferenceValue = null; }
            serialized.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(font); return font;
        }
    }
}
