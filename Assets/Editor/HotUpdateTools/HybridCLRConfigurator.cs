using System;
using System.Linq;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using HybridCLR.Settings;

namespace Launcher.EditorTool
{
    /// <summary>
    /// 一键写入 HybridCLR 工程设置，按依赖顺序登记资源适配、技能表现及业务程序集。
    /// </summary>
    public static class HybridCLRConfigurator
    {
        [MenuItem("热更工具/2. 配置 HybridCLR 热更程序集", false, 120)]
        public static void ApplySettings()
        {
            // 与 LaunchConfig、DLL 拷贝规则共用同一清单，防止新增模块只在编辑器可用。
            var definitions=HotUpdateToolPaths.HotAssemblyPaths.Select(path=>
            {
                AssemblyDefinitionAsset value;
                if(!TryLoadAsmdef(path,out value))throw new InvalidOperationException("缺少热更程序集："+path);
                return value;
            }).ToArray();
            var settings = HybridCLRSettings.instance;
            settings.enable = true;
            settings.hotUpdateAssemblyDefinitions = definitions;
            settings.hotUpdateAssemblies = new string[0];
            settings.preserveHotUpdateAssemblies = new string[0];
            settings.externalHotUpdateAssembliyDirs = new string[0];
            HybridCLRSettings.Save();
            var config=AssetDatabase.LoadAssetAtPath<LaunchConfig>(HotUpdateToolPaths.LaunchConfigPath);
            if(config!=null)
            {
                config.HotUpdateDllLocations=HotUpdateToolPaths.HotAssemblyNames.Select(n=>n+".dll").ToList();
                EditorUtility.SetDirty(config);AssetDatabase.SaveAssetIfDirty(config);
            }

            Debug.Log($"[热更工具] HybridCLR 配置完成，热更程序集：{string.Join(", ", definitions.Select(d=>d.name))}");
            Debug.Log($"[热更工具] link.xml 输出：{settings.outputLinkFile}，AOTGenericReferences 输出：{settings.outputAOTGenericReferenceFile}");
            Debug.Log("[热更工具] 打 IL2CPP 包前请执行 HybridCLR/Installer 与 HybridCLR/Generate/All。");
        }

        private static bool TryLoadAsmdef(string assetPath, out AssemblyDefinitionAsset asmdef)
        {
            asmdef = AssetDatabase.LoadAssetAtPath<AssemblyDefinitionAsset>(assetPath);
            if (asmdef == null)
                Debug.LogError($"[热更工具] 找不到程序集定义：{assetPath}");

            return asmdef != null;
        }
    }
}
