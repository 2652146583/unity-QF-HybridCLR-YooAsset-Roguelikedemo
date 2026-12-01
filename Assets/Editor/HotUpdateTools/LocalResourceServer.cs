using System;
using System.Diagnostics;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Launcher.EditorTool
{
    /// <summary>
    /// 用 Python 挂起构建输出目录做本地 CDN，方便在编辑器里跑 HostPlayMode 完整热更流程。
    /// </summary>
    public static class LocalResourceServer
    {
        private static Process s_process;

        [MenuItem("热更工具/资源服务器/启动本地资源服务器", false, 210)]
        public static void StartServer()
        {
            if (s_process != null && s_process.HasExited == false)
            {
                Debug.Log($"[热更工具] 资源服务器已在运行，PID：{s_process.Id}");
                return;
            }

            if (System.IO.Directory.Exists(HotUpdateToolPaths.BundlesRoot) == false)
            {
                Debug.LogError($"[热更工具] 构建输出目录不存在：{HotUpdateToolPaths.BundlesRoot}，请先构建资源包。");
                return;
            }

            int port = GetPort();
            var config = TryLoadConfig();
            string bucketRoot = config == null
                ? HotUpdateToolPaths.BundlesRoot
                : HotUpdateToolPaths.CdnContentRoot(PatchTools.GetPlatformFolderName(), config.PackageName);
            string arguments = $"-m http.server {port} --directory \"{bucketRoot}\"";
            string cdnFolder = config == null ? string.Empty : config.GetCdnFolder(GetCdnPlatformFolder());

            if (TryStart("python", arguments) || TryStart("py", arguments))
            {
                Debug.Log($"[热更工具] 本地资源服务器已启动：http://127.0.0.1:{port}\nbucket 根：{bucketRoot}\n" +
                          $"补丁路径：{cdnFolder}/  →  http://127.0.0.1:{port}/{cdnFolder}/\n" +
                          "本地测试只需把 LaunchConfig.BaseUrl 换成 http://127.0.0.1:" + port +
                          " 即可，CdnPathTemplate 不用改，路径结构与线上完全一致");
                return;
            }

            Debug.LogError("[热更工具] 启动失败，未找到 python/py 命令。可手动执行：python -m http.server 8080 --directory Bundles");
        }

        [MenuItem("热更工具/资源服务器/启动本地资源服务器", true)]
        public static bool ValidateStartServer()
        {
            return s_process == null || s_process.HasExited;
        }

        [MenuItem("热更工具/资源服务器/停止本地资源服务器", false, 211)]
        public static void StopServer()
        {
            if (s_process == null || s_process.HasExited)
            {
                Debug.Log("[热更工具] 资源服务器未在运行");
                return;
            }

            s_process.Kill();
            s_process.WaitForExit(3000);
            Debug.Log($"[热更工具] 资源服务器已停止，PID：{s_process.Id}");
            s_process = null;
        }

        [MenuItem("热更工具/资源服务器/停止本地资源服务器", true)]
        public static bool ValidateStopServer()
        {
            return s_process != null && s_process.HasExited == false;
        }

        [MenuItem("热更工具/打开当前补丁目录（上传 UOS 用）", false, 170)]
        public static void OpenPatchFolder()
        {
            var config = TryLoadConfig();
            string folder = config == null
                ? HotUpdateToolPaths.BundlesRoot
                : HotUpdateToolPaths.PatchOutputDirectory(config, PatchTools.GetPlatformFolderName(),
                    config.GetCdnFolder(GetCdnPlatformFolder()));

            if (System.IO.Directory.Exists(folder) == false)
            {
                Debug.LogWarning($"[热更工具] 补丁目录还不存在：{folder}\n请先执行【热更工具/5. 构建资源包并更新首包】或【8. 只构建补丁包】。");
                folder = config == null
                    ? HotUpdateToolPaths.BundlesRoot
                    : HotUpdateToolPaths.CdnContentRoot(PatchTools.GetPlatformFolderName(), config.PackageName);
            }

            Debug.Log($"[热更工具] 要上传到 UOS 的目录：{folder}");
            EditorUtility.RevealInFinder(folder + "/");
        }

        private static bool TryStart(string fileName, string arguments)
        {
            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = false,
                    RedirectStandardError = false,
                };

                s_process = Process.Start(startInfo);
                return s_process != null && s_process.HasExited == false;
            }
            catch (Exception)
            {
                s_process = null;
                return false;
            }
        }

        private static int GetPort()
        {
            var config = TryLoadConfig();
            if (config != null && Uri.TryCreate(config.BaseUrl, UriKind.Absolute, out var uri)
                && (uri.Host == "127.0.0.1" || uri.Host == "localhost") && uri.Port > 0)
                return uri.Port;

            return 8080;
        }

        private static string GetCdnPlatformFolder()
        {
            return Launcher.PatchTools.GetCdnPlatformFolderName();
        }

        private static LaunchConfig TryLoadConfig()
        {
            return AssetDatabase.LoadAssetAtPath<LaunchConfig>(HotUpdateToolPaths.LaunchConfigPath);
        }
    }
}
