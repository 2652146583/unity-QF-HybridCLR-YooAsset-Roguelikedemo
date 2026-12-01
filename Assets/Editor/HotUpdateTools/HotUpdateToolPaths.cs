using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Launcher.EditorTool
{
    /// <summary>
    /// 热更工具使用的固定路径与标签。
    /// </summary>
    public static class HotUpdateToolPaths
    {
        public const string DefaultPackageName = "DefaultPackage";

        /// <summary>
        /// 标签分隔符。YooAsset 两侧都用分号切分：
        /// BundleCollector.GetAssetTags() 用 SplitToList(AssetTags, ';')，
        /// TaskCopyBundledFiles 用 BundledCopyParams.Split(';')。写逗号会被当成一个整标签。
        /// </summary>
        public const string TagSeparator = ";";

        /// <summary>
        /// 首包标签：拷贝进包体的判据（构建端 BundledCopyParams 用的就是它）。
        /// 仅用于本地首包复制；平台包体大小仍以实际小游戏构建结果为准。
        /// </summary>
        public const string BootTag = "boot";

        /// <summary>UI 组：全部面板与 HUD，首屏必需</summary>
        public const string UiTag = "ui";

        /// <summary>BGM 与音效；音频库为入口，音频文件作为其依赖收集。</summary>
        public const string AudioTag = "audio";

        public const string LauncherDir = "Assets/Launcher";
        public const string LauncherConfigDir = "Assets/Launcher/Config";
        public const string LaunchConfigPath = "Assets/Launcher/Config/LaunchConfig.asset";

        public const string HotUpdateDir = "Assets/HotUpdate";

        /// <summary>
        /// asmdef 实际在 Scripts 下。常量曾写成 Assets/HotUpdate/HotUpdate.asmdef，
        /// HybridCLRConfigurator 的 TryLoadAsmdef 因此静默失败，热更程序集没进 HybridCLR 设置。
        /// </summary>
        public const string HotUpdateAsmdefPath = "Assets/HotUpdate/Scripts/HotUpdate.asmdef";

        public const string YooAssetKitDir = "Assets/QFramework/Toolkits/YooAssetKit/Scripts";
        public const string YooAssetKitAsmdefPath = "Assets/QFramework/Toolkits/YooAssetKit/Scripts/YooAssetKit.asmdef";

        public const string ScenesDir = "Assets/Scenes";
        // 当前游戏启动、战斗和结算共用 Main.scene，不再生成额外 Launch/Main 占位场景。
        public const string MainScenePath = "Assets/Scenes/Main.scene";
        public const string AudioConfigDir = "Assets/HotUpdate/Configs/Audio";
        public const string LoadingBackgroundPath = "Assets/Art/Loading/loading_background.jpg";
        public const string SkillAsmdefPath = "Assets/HotUpdate/Scripts/VFX/CardboardSkill.Runtime.asmdef";

        // 数组顺序就是运行时 DLL 加载顺序；HotUpdate 同时依赖前两个程序集。
        public static readonly string[] HotAssemblyPaths = { YooAssetKitAsmdefPath, SkillAsmdefPath, HotUpdateAsmdefPath };
        public static readonly string[] HotAssemblyNames = { "YooAssetKit", "CardboardSkill.Runtime", "HotUpdate" };

        public const string HotUpdatePrefabUIDir = "Assets/HotUpdate/Prefabs/UI";
        public const string HotUpdateDllDir = "Assets/HotUpdate/Dlls";
        public const string AOTMetaDllDir = "Assets/HotUpdate/AOTMeta";

        /// <summary>构建输出根目录</summary>
        public static string BundlesRoot => $"{Directory.GetParent(Application.dataPath).FullName}/Bundles";

        /// <summary>
        /// bucket 根对应的本地目录：{Bundles}/{平台}/{包裹}，它下面的结构与 CDN 上的目录结构一一对应。
        /// </summary>
        public static string CdnContentRoot(string platformFolder, string packageName)
        {
            return $"{BundlesRoot}/{platformFolder}/{packageName}";
        }

        /// <summary>
        /// 当前配置对应的补丁输出目录（也就是 CDN 上那次版本所在的目录）。
        /// </summary>
        public static string PatchOutputDirectory(LaunchConfig config, string buildTargetFolder, string cdnFolder)
        {
            return $"{CdnContentRoot(buildTargetFolder, config.PackageName)}/{cdnFolder}";
        }

        [MenuItem("热更工具/0. 创建热更目录结构", false, 90)]
        public static void CreateFolders()
        {
            EnsureFolder(LauncherDir);
            EnsureFolder(LauncherConfigDir);
            EnsureFolder(ScenesDir);
            EnsureFolder(HotUpdateDir);
            EnsureFolder(HotUpdatePrefabUIDir);
            EnsureFolder(AudioConfigDir);
            EnsureFolder(HotUpdateDllDir);
            EnsureFolder(AOTMetaDllDir);
            AssetDatabase.Refresh();
            Debug.Log("[热更工具] 目录结构已就绪");
        }

        /// <summary>
        /// 逐级创建资产文件夹，已存在则跳过。
        /// </summary>
        public static void EnsureFolder(string assetFolderPath)
        {
            string[] segments = assetFolderPath.Split('/');
            string current = segments[0];

            for (int i = 1; i < segments.Length; i++)
            {
                string next = $"{current}/{segments[i]}";
                if (AssetDatabase.IsValidFolder(next))
                {
                    current = next;
                    continue;
                }

                var guid = AssetDatabase.CreateFolder(current, segments[i]);
                if (string.IsNullOrEmpty(guid))
                    throw new IOException($"Failed to create folder: '{next}'.");

                current = next;
            }
        }

        public static LaunchConfig LoadLaunchConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<LaunchConfig>(LaunchConfigPath);
            if (config == null)
                throw new InvalidOperationException($"未找到启动配置：{LaunchConfigPath}，请先执行【热更工具/3. 配置单场景启动入口】。");
            return config;
        }
    }
}
