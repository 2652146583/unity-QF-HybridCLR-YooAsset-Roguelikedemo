using System;
using System.IO;
using System.Linq;
using HybridCLR.Commands;
using UnityEditor;
using UnityEngine;
using YooAsset;
using YooAsset.Editor;

namespace Launcher.EditorTool
{
    /// <summary>
    /// 资源包构建工具：编译热更 DLL -> 拷贝到资源目录 -> 构建 YooAsset 资源包。
    /// </summary>
    public static class BundleBuildRunner
    {
        [MenuItem("热更工具/4. 编译并拷贝热更 DLL", false, 140)]
        public static void CompileAndCopyDlls()
        {
            HybridCLRConfigurator.ApplySettings();
            var target = EditorUserBuildSettings.activeBuildTarget;
            CompileDllCommand.CompileDllActiveBuildTarget();
            int copied=HotUpdateDllCopier.CopyHotUpdateDlls(target);
            if(copied!=HotUpdateToolPaths.HotAssemblyNames.Length)throw new InvalidOperationException("热更 DLL 拷贝不完整，已中止。");

            var config = TryLoadConfig();
            if (config != null && HotUpdateBuildState.Check(target).Count==0)
                HotUpdateDllCopier.CopyAOTMetaDlls(target, config.AOTMetaDllLocations);
            else Debug.Log("[热更工具] 仅更新热更 DLL；正式构建前请执行 4a 生成当前平台 AOT/桥接产物。");
        }

        [MenuItem("热更工具/4a. 生成目标平台 AOT 与桥接并同步",false,145)]
        public static void GenerateAotAndCopy()
        {
            HybridCLRConfigurator.ApplySettings();
            // 必须使用 HybridCLR 正式生成链路，不能拿其它项目的引用表或编辑器 DLL 当裁剪产物。
            PrebuildCommand.GenerateAll();
            var target=EditorUserBuildSettings.activeBuildTarget;
            HotUpdateBuildState.RecordPrepared(target);
            HotUpdateDllCopier.CopyHotUpdateDlls(target);
            HotUpdateDllCopier.CopyAOTMetaDlls(target,HotUpdateToolPaths.LoadLaunchConfig().AOTMetaDllLocations);
        }

        [MenuItem("热更工具/5. 构建资源包并更新首包", false, 150)]
        public static void BuildPackageMenu()
        {
            BuildPackage(true);
        }

        [MenuItem("热更工具/6. 一键：编译 DLL 并构建资源包", false, 160)]
        public static void CompileAndBuild()
        {
            BuildPackage(true);
        }

        [MenuItem("热更工具/8. 只构建补丁包（不更新首包）", false, 180)]
        public static void BuildPatchMenu()
        {
            BuildPackage(false);
        }

        /// <summary>
        /// 构建资源包，输出目录直接镜像 CDN 路径：
        /// {项目}/Bundles/{平台}/{包裹}/{CDN相对路径}，例如 Bundles/StandaloneWindows64/DefaultPackage/UOCCDN/PC/1.0.0。
        /// </summary>
        /// <param name="updateBuiltin">true=同步更新包体内首包（出 app 包前用）；false=只出补丁，上传 CDN 即可</param>
        public static void BuildPackage(bool updateBuiltin)
        {
            var config = HotUpdateToolPaths.LoadLaunchConfig();
            var target = EditorUserBuildSettings.activeBuildTarget;
            var preparation=HotUpdateBuildState.Check(target);
            if(preparation.Count>0)throw new InvalidOperationException(string.Join("\n",preparation));
            CompileAndCopyDlls(); // 资源包永远带上当前源码编译的 DLL，而不是复制工程里的旧字节。
            YooAssetCollectorConfigurator.InitializeCollectorSettings();
            var problems=YooAssetCollectorConfigurator.ValidateForBuild(true);
            if(problems.Count>0)throw new InvalidOperationException("构建前检查未通过：\n"+string.Join("\n",problems));

            // TaskPrepare 不允许存在未保存的场景，先落盘再构建
            if (UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes())
                Debug.Log("[热更工具] 打开的场景已保存。");

            var parameters = CreateBuildParameters(config, target, updateBuiltin);

            ClearSameOutputDirectory(parameters.GetPackageOutputDirectory());

            var pipeline = new ScriptableBuildPipeline();
            var result = pipeline.Run(parameters, true);

            if (result.Success)
            {
                var platformFolder = PatchTools.GetCdnPlatformFolderName();
                var cdnFolder = config.GetCdnFolder(platformFolder);
                var bucketRoot = HotUpdateToolPaths.CdnContentRoot(PatchTools.GetPlatformFolderName(), config.PackageName);

                Debug.Log($"[热更工具] 构建完成，资源版本：{parameters.PackageVersion}，{(updateBuiltin ? "已更新首包" : "未改动包体首包")}");
                Debug.Log($"[热更工具] 上传 UOS：bucket 根 = {bucketRoot} ，把它下面的 {cdnFolder}/ 保持目录结构传上去即可（本次产物 {result.OutputPackageDirectory}）");
                Debug.Log($"[热更工具] 客户端访问：{config.GetHostServerUrl(platformFolder)}/");
                EditorUtility.RevealInFinder(result.OutputPackageDirectory);
            }
            else
            {
                Debug.LogError($"[热更工具] 资源包构建失败：{result.FailedTask}\n{result.ErrorInfo}\n{result.ErrorStack}");
            }
        }

        /// <summary>
        /// YooAsset 不允许重复构建到同一个输出目录，开发期反复出包时先清掉旧产物。
        /// 正式发版请递增资源版本号，覆盖已下发过的同版本会让客户端缓存与内容不一致。
        /// </summary>
        private static void ClearSameOutputDirectory(string packageOutputDirectory)
        {
            if (Directory.Exists(packageOutputDirectory) == false)
                return;
            // 只允许清理本工程 Bundles 下的具体版本产物，拒绝模板或路径配置越界。
            var root=Path.GetFullPath(HotUpdateToolPaths.BundlesRoot).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
            var resolved=Path.GetFullPath(packageOutputDirectory);
            if(!resolved.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("构建目录超出 Bundles："+resolved);
            Directory.Delete(packageOutputDirectory, true);
            Debug.LogWarning($"[热更工具] 已清空旧产物：{packageOutputDirectory}");
        }

        private static PatchBuildParameters CreateBuildParameters(LaunchConfig config, BuildTarget target, bool updateBuiltin)
        {
            var parameters = new PatchBuildParameters();
            parameters.BuildOutputRoot = HotUpdateToolPaths.BundlesRoot;
            parameters.BundledFileRoot = BundleBuilderHelper.GetStreamingAssetsRoot();
            parameters.BuildPipeline = EBuildPipeline.ScriptableBuildPipeline.ToString();
            parameters.BuildBundleType = (int)EBundleType.AssetBundle;
            parameters.BuildTarget = target;
            parameters.PackageName = config.PackageName;
            parameters.CdnRelativeFolder = config.GetCdnFolder(PatchTools.GetCdnPlatformFolderName());
            parameters.PackageVersion = ResolveResourceVersion(config);
            parameters.PackageNote = $"built at {DateTime.Now:yyyy-MM-dd HH:mm:ss}";
            parameters.EnableSharePackRule = true;
            parameters.VerifyBuildingResult = true;
            parameters.FileNameStyle = EFileNameStyle.HashName;
            parameters.CompressOption = ECompressOption.LZ4;
            parameters.BundledCopyOption = updateBuiltin ? EBundledCopyOption.ClearAndCopyByTags : EBundledCopyOption.None;
            parameters.BundledCopyParams = HotUpdateToolPaths.BootTag;
            parameters.UseAssetDependencyDB = true;
            parameters.BuiltinShadersBundleName = GetBuiltinShaderBundleName(config.PackageName);
            return parameters;
        }

        /// <summary>
        /// 资源版本：配置里填了就用填的，留空则按本次构建时间生成到秒，不改写用户配置。
        /// </summary>
        private static string ResolveResourceVersion(LaunchConfig config)
        {
            if (string.IsNullOrEmpty(config.ResourceVersion))
                return DateTime.Now.ToString("yyyyMMdd.HHmmss");

            return config.ResourceVersion;
        }

        /// <summary>
        /// 着色器资源包名称，必须和收集器自动收集的着色器包名一致。
        /// </summary>
        private static string GetBuiltinShaderBundleName(string packageName)
        {
            var uniqueBundleName = BundleCollectorSettingData.Setting.UniqueBundleName;
            var packRuleResult = DefaultBundlePackRule.CreateShadersPackRuleResult();
            return packRuleResult.GetBundleName(packageName, uniqueBundleName);
        }

        private static LaunchConfig TryLoadConfig()
        {
            return AssetDatabase.LoadAssetAtPath<LaunchConfig>(HotUpdateToolPaths.LaunchConfigPath);
        }
    }
}
