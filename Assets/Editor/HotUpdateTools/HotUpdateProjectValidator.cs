using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Launcher.EditorTool
{
    /// <summary>不创建/上传资源的工程体检：先检查可运行配置，再单独报告目标平台 AOT 准备状态。</summary>
    public static class HotUpdateProjectValidator
    {
        [MenuItem("热更工具/检查当前守点工程",false,100)]
        public static void ValidateMenu()
        {
            var problems=Check();
            if(problems.Count>0){Debug.LogError("[热更体检] "+string.Join("\n",problems));return;}
            Debug.Log("[热更体检] 入口、程序集顺序、收集器和 UI 字库通过。当前目标："+EditorUserBuildSettings.activeBuildTarget);
            var aot=HotUpdateBuildState.Check(EditorUserBuildSettings.activeBuildTarget);
            if(aot.Count>0)Debug.LogWarning("[热更体检] 编辑器模拟可运行，正式构建尚需准备：\n"+string.Join("\n",aot));
        }
        public static List<string> Check()
        {
            var problems=YooAssetCollectorConfigurator.ValidateForBuild(false);
            var config=HotUpdateToolPaths.LoadLaunchConfig();
            if(!config.HotUpdateDllLocations.SequenceEqual(HotUpdateToolPaths.HotAssemblyNames.Select(n=>n+".dll")))
                problems.Add("热更 DLL 清单/依赖顺序不一致，请执行工具2。");
            var definitions=HybridCLR.Settings.HybridCLRSettings.instance.hotUpdateAssemblyDefinitions;
            if(definitions==null||!definitions.Select(a=>a==null?string.Empty:a.name).SequenceEqual(HotUpdateToolPaths.HotAssemblyNames))
                problems.Add("HybridCLR 程序集未按当前模块登记，请执行工具2。");
            var scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).ToArray();
            if(scenes.Length!=1||scenes[0].path!=HotUpdateToolPaths.MainScenePath)problems.Add("构建入口应只有 Main.scene，请执行工具3。");
            return problems;
        }
    }
}
