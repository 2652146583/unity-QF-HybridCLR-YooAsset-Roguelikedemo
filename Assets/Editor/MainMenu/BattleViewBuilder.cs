using System;
using System.Linq;
using QFramework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PaperShadow.EditorTool
{
    public static class BattleViewBuilder
    {
        public const string ConfigPath = "Assets/HotUpdate/Configs/BattleConfig.asset";
        private static Type FindType(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).First(t => t != null);

        [MenuItem("纸箱堡垒/构建战斗表现与配置")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出播放模式。");
            SkillFeedbackBuilder.BuildAssets();
            if (!AssetDatabase.IsValidFolder("Assets/HotUpdate/Configs")) AssetDatabase.CreateFolder("Assets/HotUpdate", "Configs");
            var config = AssetDatabase.LoadAssetAtPath<ScriptableObject>(ConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance(FindType("HotUpdate.Battle.BattleConfig"));
                AssetDatabase.CreateAsset(config, ConfigPath);
            }
            var units = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Characters/characters.png").OfType<Sprite>().ToDictionary(s => s.name);
            var fx = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/VFX/effects.png").OfType<Sprite>().ToDictionary(s => s.name);
            var scene = EditorSceneManager.NewPreviewScene(); GameObject root = null;
            try
            {
                root = new GameObject("BattleView", typeof(RectTransform)); SceneManager.MoveGameObjectToScene(root, scene);
                Stretch((RectTransform)root.transform);
                var panel = root.AddComponent(FindType("QFramework.Game.BattleView"));
                var background = Image(root.transform, "Background", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Environment/battlefield.jpg"), 1080, 1920); Bind(background);
                var safe = Rect(root.transform, "SafeArea"); Stretch(safe); Bind(safe);
                var content = Rect(safe, "Content"); content.sizeDelta = new Vector2(1080, 1920); Bind(content);
                var actors = Rect(content, "Actors"); Stretch(actors); Bind(actors);
                Bind(Image(content, "BaseImage", units["base_intact"], 310, 310));
                Bind(Image(content, "MountImage", units["turret_mount"], 120, 120));
                var turret = Image(content, "TurretImage", units["turret_head"], 140, 140);
                turret.rectTransform.pivot = new Vector2(.5f, .35f); Bind(turret);
                var bullets = Rect(content, "Projectiles"); Stretch(bullets); Bind(bullets);
                var effects = Rect(content, "Effects"); Stretch(effects); Bind(effects);
                var feedbackPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SkillFeedbackBuilder.PrefabPath);
                var feedback = (GameObject)PrefabUtility.InstantiatePrefab(feedbackPrefab, content);
                feedback.name = "SkillFeedback";
                Bind(feedback.GetComponent("SkillFeedbackPlayer"));
                var info = new PanelCodeInfo { GameObjectName = "BattleView" };
                BindSearchHelper.SearchBinds(root.transform, "", info);
                UIPanelDesignerTemplate.Write("BattleView", "Assets/HotUpdate/Scripts/UI/BattleView", "QFramework.Game", info, UIKitSettingData.Load());
                var serialized = new SerializedObject(panel);
                foreach (var item in info.BindInfos)
                {
                    var target = root.transform.Find(item.PathToRoot);
                    serialized.FindProperty(item.TypeName).objectReferenceValue = target.GetComponent(item.BindScript.TypeName) ?? target.GetComponent(item.BindScript.TypeName.Split('.').Last());
                }
                serialized.FindProperty("ConfigAsset").objectReferenceValue = config;
                Set(serialized, "PlaneSprite", units["enemy_paper_plane"]); Set(serialized, "TankSprite", units["enemy_eraser_tank"]);
                Set(serialized, "BaseIntactSprite", units["base_intact"]); Set(serialized, "BaseDamagedSprite", units["base_damaged"]);
                Set(serialized, "BulletSprite", fx["projectile_crayon"]); Set(serialized, "MuzzleSprite", fx["muzzle_flash"]);
                Set(serialized, "HitSprite", fx["hit_spark"]); Set(serialized, "DeathSprite", fx["explosion_paper"]);
                Set(serialized, "SplatSprite", fx["aoe_paint_splat"]); Set(serialized, "RingSprite", fx["aoe_radius_ring"]);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                panel.GetType().GetMethod("FitLayout").Invoke(panel, null);
                PrefabUtility.SaveAsPrefabAsset(root, "Assets/HotUpdate/Prefabs/UI/BattleView.prefab");
            }
            finally { if (root != null) Object.DestroyImmediate(root); EditorSceneManager.ClosePreviewScene(scene); }
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh(); Selection.activeObject = config;
            Debug.Log("[Battle] 战斗面板 QF Bind、图集依赖与可编辑配置已生成。");
        }
        private static void Set(SerializedObject data, string field, Object value) => data.FindProperty(field).objectReferenceValue = value;
        private static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.layer = 5;
            var rect = (RectTransform)go.transform; rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f); return rect;
        }
        private static Image Image(Transform parent, string name, Sprite sprite, float width, float height)
        {
            var rect = Rect(parent, name); rect.sizeDelta = new Vector2(width, height);
            var image = rect.gameObject.AddComponent<Image>(); image.sprite = sprite; image.raycastTarget = false; return image;
        }
        private static void Stretch(RectTransform rect)
        { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; }
        private static void Bind(Component component)
        {
            var bind = component.gameObject.AddComponent<Bind>(); bind.MarkType = BindType.DefaultUnityElement;
            var data = new SerializedObject(bind); data.FindProperty("mComponentName").stringValue = component.GetType().FullName;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
