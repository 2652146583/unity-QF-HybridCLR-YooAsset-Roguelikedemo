using System.Collections.Generic;
using UnityEngine;
using YooAsset;

namespace Launcher
{
    /// <summary>
    /// 热更启动配置，随包体一同发布（AOT 资产，不可热更）。
    /// </summary>
    [CreateAssetMenu(fileName = "LaunchConfig", menuName = "热更框架/启动配置")]
    public class LaunchConfig : ScriptableObject
    {
        [Header("资源包裹")]
        public string PackageName = "DefaultPackage";

        [Tooltip("本地开发用 EditorSimulateMode；微信/WebGL 目标测试云端资源用 WebPlayMode，桌面目标用 HostPlayMode。WebGL 目标下误选 HostPlayMode 会自动改用 WebPlayMode。")]
        public EPlayMode EditorPlayMode = EPlayMode.EditorSimulateMode;

        [Tooltip("真机/打包后的运行模式")]
        public EPlayMode RuntimePlayMode = EPlayMode.HostPlayMode;

        [Header("CDN（UOS）")]
        [Tooltip("CDN 根地址。普通域名根填 https://你的cdn域名；" +
                 "UOS 官方形式填 https://a.unity.cn/client_api/v1/buckets/{bucketId}/entry_by_path/content/?path=（以 = 结尾时路径直接拼接，不再补斜杠）")]
        public string BaseUrl = "http://127.0.0.1:8080";

        [Tooltip("备用 CDN 根地址（例如另一地区的 UOS 域名），留空表示不启用")]
        public string FallbackBaseUrl = string.Empty;

        [Tooltip("CDN 上的目录模板，支持 {platform} {package} {version} 占位符。UOS 官方示例形态可写成 UOS CDN/{platform}/{version}")]
        public string CdnPathTemplate = "{platform}/{package}/{version}";

        [Tooltip("客户端包体版本号，填进模板的 {version}。发补丁时不要改它，只递增 ResourceVersion")]
        public string AppVersion = "1.0.0";

        [Tooltip("资源版本号，构建时写进目录内的 .version 文件，客户端靠它发现更新并下载差异文件。留空则由构建工具按时间自动生成")]
        public string ResourceVersion = string.Empty;

        [Tooltip("强制覆盖 CDN 平台目录名。留空时自动映射：Windows→PC、Android→Android、iOS→IPhone、WebGL→WebGL、Mac→Mac、Linux→Linux")]
        public string PlatformFolderOverride = string.Empty;

        [Tooltip("是否在版本请求的 URL 末尾追加时间戳。走 UOS/CDN 必须关闭，否则每次都绕过 CDN 缓存")]
        public bool AppendTimeTicks = false;

        [Header("下载参数")]
        public int DownloadMaxConcurrency = 10;
        public int DownloadRetryCount = 3;
        public int TimeoutSeconds = 20;

        [Header("启动页")]
        [Tooltip("启动页背景图的定位地址（收集器 AddressByFileName 规则，即不含扩展名的文件名）。留空则一直使用 prefab 内置兜底背景")]
        public string BackgroundLocation = "loading_background";

        [Header("热更程序集")]
        [Tooltip("编辑器下是否走真实的 DLL 加载链路（关闭时直接使用 Unity 编译好的 HotUpdate 程序集，便于开发）")]
        public bool LoadDllFromBundleInEditor = false;

        public string EntryAssemblyName = "HotUpdate";
        public string EntryTypeName = "HotUpdate.Entry";
        public string EntryMethodName = "Main";

        [Tooltip("热更 DLL 的资源定位地址，由收集器按 AddressByFileName 规则生成（{文件名}.dll）。顺序即加载顺序，被引用的程序集要排在前面")]
        public List<string> HotUpdateDllLocations = new List<string> { "YooAssetKit.dll", "CardboardSkill.Runtime.dll", "HotUpdate.dll" };

        [Tooltip("需要补充元数据的 AOT DLL，仅在 IL2CPP 平台生效。应与 HybridCLR 生成的 AOTGenericReferences.PatchedAOTAssemblyList 保持一致")]
        public List<string> AOTMetaDllLocations = new List<string>
        {
            "DOTween.dll",
            "QFramework.CoreKit.dll",
            "QFramework.dll",
            "UIKit.dll",
            "UniTask.dll",
            "UnityEngine.CoreModule.dll",
            "YooAsset.dll",
            "mscorlib.dll"
        };

        public EPlayMode CurrentPlayMode
        {
            get
            {
#if UNITY_EDITOR
#if UNITY_WEBGL
                // YooAsset 按 UNITY_WEBGL 编译文件系统，编辑器中也会拒绝 Builtin/Sandbox。
                // 保留本地模拟模式；仅将不兼容的联机模式映射到相应的 Web 联机模式。
                if (EditorPlayMode == EPlayMode.HostPlayMode)
                    return EPlayMode.WebPlayMode;
#endif
                return EditorPlayMode;
#elif UNITY_WEBGL
                // WebGL（包含微信小游戏导出）必须使用 YooAsset 的 WebPlayMode。
                // 小游戏运行时的 Application.platform 不可靠，不能据此选择文件系统。
                return EPlayMode.WebPlayMode;
#else
                return RuntimePlayMode;
#endif
            }
        }

        /// <summary>
        /// 是否需要在运行时从资源包加载热更 DLL。
        /// </summary>
        public bool ShouldLoadDllFromBundle
        {
            get
            {
#if UNITY_EDITOR
                return LoadDllFromBundleInEditor;
#else
                return true;
#endif
            }
        }

        /// <summary>
        /// CDN 上存放当前补丁的目录（模板填充后的结果），构建工具按它提示要上传到哪里。
        /// </summary>
        public string GetCdnFolder(string platformFolder)
        {
            // 编辑器构建、本地服务器和运行时请求共用这一步，确保覆盖平台名时三端路径一致。
            if(!string.IsNullOrEmpty(PlatformFolderOverride))platformFolder=PlatformFolderOverride;
            string template = string.IsNullOrEmpty(CdnPathTemplate) ? "{platform}/{package}/{version}" : CdnPathTemplate;

            string folder = template
                .Replace("{platform}", platformFolder)
                .Replace("{package}", PackageName)
                .Replace("{version}", AppVersion);

            return folder.Trim('/');
        }

        public string GetHostServerUrl(string platformFolder)
        {
            return CombineBaseUrlAndFolder(BaseUrl, GetCdnFolder(platformFolder));
        }

        public string GetFallbackHostServerUrl(string platformFolder)
        {
            if (string.IsNullOrEmpty(FallbackBaseUrl))
                return string.Empty;

            return CombineBaseUrlAndFolder(FallbackBaseUrl, GetCdnFolder(platformFolder));
        }

        /// <summary>
        /// UOS 的地址以 ?path= 结尾，路径要直接接上；普通域名根才需要补斜杠。
        /// 空格转成 %20，因为 bucket 里的目录名可能带空格（官方示例就有 "UOS CDN"）。
        /// </summary>
        private static string CombineBaseUrlAndFolder(string baseUrl, string folder)
        {
            if (string.IsNullOrEmpty(baseUrl))
                return folder;

            string url = baseUrl.EndsWith("=") ? $"{baseUrl}{folder}" : $"{baseUrl.TrimEnd('/')}/{folder}";
            return url.Replace(" ", "%20");
        }
    }
}
