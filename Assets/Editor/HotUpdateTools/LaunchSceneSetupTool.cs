using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Launcher.EditorTool
{
    /// <summary>维护现有 Main 单场景入口；重复执行不会重做 UI、生成方块或覆盖启动配置。</summary>
    public static class LaunchSceneSetupTool
    {
        [MenuItem("热更工具/3. 配置单场景启动入口",false,130)]
        public static void Generate()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请先退出播放。");
            HotUpdateToolPaths.CreateFolders();
            if(AssetDatabase.LoadAssetAtPath<LaunchConfig>(HotUpdateToolPaths.LaunchConfigPath)==null)
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<LaunchConfig>(),HotUpdateToolPaths.LaunchConfigPath);
            // 已有场景只补引用，绝不 NewScene 后覆盖玩家正在使用的场景资产。
            var scene=SceneManager.GetSceneByPath(HotUpdateToolPaths.MainScenePath);
            if(!scene.IsValid()||!scene.isLoaded)
            {
                if(AssetDatabase.LoadAssetAtPath<SceneAsset>(HotUpdateToolPaths.MainScenePath)==null)
                    throw new InvalidOperationException("缺少游戏入口场景："+HotUpdateToolPaths.MainScenePath);
                scene=EditorSceneManager.OpenScene(HotUpdateToolPaths.MainScenePath,OpenSceneMode.Additive);
            }
            PaperShadow.EditorTool.MainMenuBuilder.WireScene(scene);
            // 全局启动入口只保留这一张场景；战斗、升级和结算均由 QF 面板驱动。
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(HotUpdateToolPaths.MainScenePath,true)};
            AssetDatabase.SaveAssets();
            Debug.Log("[热更工具] Main.scene 单场景入口及启动引用已配置，保留现有资源与 CDN 参数。");
        }
        [MenuItem("热更工具/7. 修复 Main 场景启动面板引用",false,165)]
        public static void AttachLaunchPanelMenu(){Generate();}
    }
}
