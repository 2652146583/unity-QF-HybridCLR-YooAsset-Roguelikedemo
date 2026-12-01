using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HybridCLR;
using UnityEditor;
using UnityEngine;

namespace Launcher.EditorTool
{
    /// <summary>
    /// 把 HybridCLR 编译产物（热更 DLL、裁剪后的 AOT DLL）拷成 TextAsset 交给 YooAsset 打包。
    /// 注意：DLL 必须改名为 .dll.bytes，否则 Unity 会把它当作插件程序集参与编译。
    /// </summary>
    public static class HotUpdateDllCopier
    {
        /// <summary>
        /// 拷贝当前目标平台的热更程序集到 Assets/HotUpdate/Dlls。
        /// </summary>
        public static int CopyHotUpdateDlls(BuildTarget target)
        {
            string sourceDir = SettingsUtil.GetHotUpdateDllsOutputDirByTarget(target);
            var fileNames = SettingsUtil.HotUpdateAssemblyFilesIncludePreserved;

            if (Directory.Exists(sourceDir) == false)
            {
                throw new DirectoryNotFoundException($"找不到热更 DLL 输出目录：{sourceDir}");
            }

            return CopyDlls(sourceDir, fileNames, HotUpdateToolPaths.HotUpdateDllDir);
        }

        /// <summary>
        /// 拷贝当前目标平台真正裁剪后的 AOT 程序集到 Assets/HotUpdate/AOTMeta。
        /// 只有执行过 HybridCLR/Generate/StrippedAotDlls 之后才有产物。
        /// </summary>
        public static int CopyAOTMetaDlls(BuildTarget target, IEnumerable<string> fileNames)
        {
            string sourceDir = SettingsUtil.GetAssembliesPostIl2CppStripDir(target);

            if (Directory.Exists(sourceDir) == false)
            {
                throw new DirectoryNotFoundException($"AOT 裁剪产物不存在：{sourceDir}，请执行热更工具/4a。");
            }

            var configuredFiles = fileNames
                .Where(fileName => string.IsNullOrEmpty(fileName) == false)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            var missing=configuredFiles.Where(n=>!File.Exists(Path.Combine(sourceDir,n))).ToArray();
            if(missing.Length>0)throw new FileNotFoundException("AOT 元数据不完整，未改动已有产物："+string.Join(", ",missing));
            RemoveStaleDlls(HotUpdateToolPaths.AOTMetaDllDir, configuredFiles);
            return CopyDlls(sourceDir, configuredFiles, HotUpdateToolPaths.AOTMetaDllDir);
        }

        private static void RemoveStaleDlls(string destFolder, IEnumerable<string> configuredFiles)
        {
            if (Directory.Exists(destFolder) == false)
                return;

            var expectedAssetNames = new HashSet<string>(
                configuredFiles.Select(fileName => $"{fileName}.bytes"),
                StringComparer.OrdinalIgnoreCase);

            int removed = 0;
            foreach (var assetPath in Directory.GetFiles(destFolder, "*.dll.bytes", SearchOption.TopDirectoryOnly))
            {
                if (expectedAssetNames.Contains(Path.GetFileName(assetPath)))
                    continue;

                string unityAssetPath = assetPath.Replace('\\', '/');
                if (AssetDatabase.DeleteAsset(unityAssetPath))
                    removed++;
            }

            if (removed > 0)
                Debug.Log($"[热更工具] 已清理 {removed} 个不在 LaunchConfig 中的过期 AOT 元数据 DLL");
        }

        private static int CopyDlls(string sourceDir, IEnumerable<string> fileNames, string destFolder)
        {
            HotUpdateToolPaths.EnsureFolder(destFolder);
            var requested=fileNames.Where(n=>!string.IsNullOrEmpty(n)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var missing=requested.Where(n=>!File.Exists(Path.Combine(sourceDir,n))).ToArray();
            if(missing.Length>0)throw new FileNotFoundException("DLL 不完整，保留现有资源不执行部分覆盖："+string.Join(", ",missing));

            int copied = 0;
            foreach (var fileName in requested)
            {
                if (string.IsNullOrEmpty(fileName))
                    continue;

                string sourcePath = $"{sourceDir}/{fileName}";
                if (File.Exists(sourcePath) == false)
                {
                    Debug.LogWarning($"[热更工具] 缺少 DLL：{sourcePath}");
                    continue;
                }

                string destPath = $"{destFolder}/{fileName}.bytes";
                File.Copy(sourcePath, destPath, true);
                AssetDatabase.ImportAsset(destPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                copied++;
            }

            AssetDatabase.Refresh();
            Debug.Log($"[热更工具] 已拷贝 {copied} 个 DLL 到 {destFolder}");
            return copied;
        }
    }
}
