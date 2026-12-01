namespace Launcher
{
    /// <summary>
    /// 热更流程使用的路径工具。
    /// </summary>
    public static class PatchTools
    {
        /// <summary>
        /// 本地构建输出目录名，和 YooAsset 的 Bundles/{这里}/{包裹}/... 保持一致。
        /// </summary>
        public static string GetPlatformFolderName()
        {
#if UNITY_EDITOR
            return UnityEditor.EditorUserBuildSettings.activeBuildTarget.ToString();
#else
            switch (UnityEngine.Application.platform)
            {
                case UnityEngine.RuntimePlatform.WindowsPlayer:
                    return "StandaloneWindows64";
                case UnityEngine.RuntimePlatform.OSXPlayer:
                    return "StandaloneOSX";
                case UnityEngine.RuntimePlatform.LinuxPlayer:
                    return "StandaloneLinux64";
                case UnityEngine.RuntimePlatform.Android:
                    return "Android";
                case UnityEngine.RuntimePlatform.IPhonePlayer:
                    return "iOS";
                case UnityEngine.RuntimePlatform.WebGLPlayer:
                    return "WebGL";
                default:
                    return UnityEngine.Application.platform.ToString();
            }
#endif
        }

        /// <summary>
        /// CDN 上的平台目录名，填进 LaunchConfig.CdnPathTemplate 的 {platform}。
        /// 按 UOS/YooAsset 官方示例风格命名，未覆盖到的平台回落到构建目录名。
        /// </summary>
        public static string GetCdnPlatformFolderName()
        {
#if UNITY_EDITOR
            // 团结引擎的微信小游戏构建目标名为 MiniGame，而运行时平台名为
            // MiniGamePlayer。CDN 目录统一使用 MiniGame，避免构建与请求路径不一致。
            string buildTargetName = UnityEditor.EditorUserBuildSettings.activeBuildTarget.ToString();
            if (buildTargetName == "MiniGame" ||
                buildTargetName == "WeixinMiniGame" ||
                buildTargetName == "WeChatMiniGame")
                return "MiniGame";

            switch (UnityEditor.EditorUserBuildSettings.activeBuildTarget)
            {
                case UnityEditor.BuildTarget.StandaloneWindows:
                case UnityEditor.BuildTarget.StandaloneWindows64:
                    return "PC";
                case UnityEditor.BuildTarget.StandaloneOSX:
                    return "Mac";
                case UnityEditor.BuildTarget.StandaloneLinux64:
                    return "Linux";
                case UnityEditor.BuildTarget.Android:
                    return "Android";
                case UnityEditor.BuildTarget.iOS:
                    return "IPhone";
                case UnityEditor.BuildTarget.WebGL:
                    return "WebGL";
                default:
                    return UnityEditor.EditorUserBuildSettings.activeBuildTarget.ToString();
            }
#else
            string runtimePlatformName = UnityEngine.Application.platform.ToString();
            if (runtimePlatformName == "MiniGamePlayer" ||
                runtimePlatformName == "WeixinMiniGamePlayer" ||
                runtimePlatformName == "WeChatMiniGamePlayer")
                return "MiniGame";

            switch (UnityEngine.Application.platform)
            {
                case UnityEngine.RuntimePlatform.WindowsPlayer:
                    return "PC";
                case UnityEngine.RuntimePlatform.OSXPlayer:
                    return "Mac";
                case UnityEngine.RuntimePlatform.LinuxPlayer:
                    return "Linux";
                case UnityEngine.RuntimePlatform.Android:
                    return "Android";
                case UnityEngine.RuntimePlatform.IPhonePlayer:
                    return "IPhone";
                case UnityEngine.RuntimePlatform.WebGLPlayer:
                    return "WebGL";
                default:
                    return UnityEngine.Application.platform.ToString();
            }
#endif
        }
    }
}
