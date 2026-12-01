using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using YooAsset;

namespace Launcher
{
    /// <summary>
    /// 资源热更流程：初始化包裹文件系统 -> 请求版本 -> 加载清单 -> 下载补丁。
    /// </summary>
    public class PatchService
    {
        private readonly LaunchConfig _config;

        public ResourcePackage Package { get; private set; }
        public string Error { get; private set; }

        /// <summary>阶段文字描述</summary>
        public event Action<string> StageChanged;

        /// <summary>进度 0~1</summary>
        public event Action<float> ProgressChanged;

        /// <summary>资源清单就绪，此时定位地址已可解析，可以加载启动页素材</summary>
        public event Action ManifestLoaded;

        public PatchService(LaunchConfig config)
        {
            _config = config;
        }

        /// <summary>
        /// 执行热更流程，失败原因见 <see cref="Error"/>。
        /// </summary>
        public async UniTask<bool> RunPatchAsync(CancellationToken cancellationToken = default)
        {
            Error = null;

            try
            {
                var playMode = _config.CurrentPlayMode;
#if UNITY_EDITOR && UNITY_WEBGL
                if (_config.EditorPlayMode == EPlayMode.HostPlayMode)
                    Debug.LogWarning("[Patch] 当前为微信/WebGL 构建目标，HostPlayMode 已自动映射为 WebPlayMode。请将 LaunchConfig.EditorPlayMode 设置为 WebPlayMode。");
#endif
                Report($"当前模式：{playMode}", 0.05f);

                if (YooAssets.IsInitialized == false)
                    YooAssets.Initialize();

                if (YooAssets.TryGetPackage(_config.PackageName, out var package) == false)
                    package = YooAssets.CreatePackage(_config.PackageName);
                Package = package;

                // 1. 初始化包裹，装配文件系统
                Report("初始化资源包裹…", 0.1f);
                // 版本/下载失败后的重试会复用已成功初始化的包裹，不能再次初始化同一个包。
                // 初始化本身失败时 YooAsset 会在下次 InitializePackageAsync 内重置失败状态。
                if(Package.InitializeStatus!=EOperationStatus.Succeeded)
                {
                    var initOperation = Package.InitializePackageAsync(CreateInitializeOptions(playMode));
                    await initOperation;
                    if (Failed(initOperation.Status, initOperation.Error)) return false;
                }
                cancellationToken.ThrowIfCancellationRequested();

                // 2. 请求资源版本
                Report("请求资源版本…", 0.3f);
                var versionOptions = new RequestPackageVersionOptions(_config.AppendTimeTicks, _config.TimeoutSeconds);
                var versionOperation = Package.RequestPackageVersionAsync(versionOptions);
                await versionOperation;
                if (Failed(versionOperation.Status, versionOperation.Error))
                    return false;
                Report($"资源版本：{versionOperation.PackageVersion}", 0.4f);
                cancellationToken.ThrowIfCancellationRequested();

                // 3. 加载资源清单
                Report("加载资源清单…", 0.5f);
                // 同一版本已就绪时不重载清单，避免重试把正在使用的资源映射再次替换。
                if(!Package.PackageValid || Package.GetPackageVersion()!=versionOperation.PackageVersion)
                {
                    var manifestOptions = new LoadPackageManifestOptions(versionOperation.PackageVersion, _config.TimeoutSeconds);
                    var manifestOperation = Package.LoadPackageManifestAsync(manifestOptions);
                    await manifestOperation;
                    if (Failed(manifestOperation.Status, manifestOperation.Error)) return false;
                }
                ManifestLoaded?.Invoke();
                cancellationToken.ThrowIfCancellationRequested();

                // 4. 下载补丁文件，只有联机模式需要
                if (playMode == EPlayMode.HostPlayMode)
                    return await DownloadFilesAsync(cancellationToken);

                Report(playMode == EPlayMode.WebPlayMode
                    ? "资源清单就绪，Web 模式将在加载时按需下载资源"
                    : "当前模式无需下载资源", 1f);
                return true;
            }
            catch (OperationCanceledException)
            {
                Error = "热更流程已取消";
                StageChanged?.Invoke(Error);
                return false;
            }
            catch (Exception e)
            {
                Error = e.Message;
                StageChanged?.Invoke($"热更异常：{Error}");
                Debug.LogError($"[Patch] {e}");
                return false;
            }
        }

        private async UniTask<bool> DownloadFilesAsync(CancellationToken cancellationToken)
        {
            var downloaderOptions = new ResourceDownloaderOptions(_config.DownloadMaxConcurrency, _config.DownloadRetryCount);
            var downloader = Package.CreateResourceDownloader(downloaderOptions);

            if (downloader.TotalDownloadCount == 0)
            {
                Report("没有需要下载的文件", 1f);
                return true;
            }

            Report($"需要下载 {downloader.TotalDownloadCount} 个文件，共 {FormatSize(downloader.TotalDownloadBytes)}", 0.6f);
            downloader.DownloadProgressChanged += args => ProgressChanged?.Invoke(Mathf.Lerp(0.6f, 0.95f, args.Progress));
            downloader.DownloadError += args => Debug.LogWarning($"[Patch] 下载失败：{args.FileName} {args.ErrorInfo}");

            using (cancellationToken.Register(() => downloader.CancelDownload()))
            {
                downloader.StartDownload();
                await downloader;
            }

            if (cancellationToken.IsCancellationRequested)
                throw new OperationCanceledException(cancellationToken);

            if (Failed(downloader.Status, downloader.Error))
                return false;

            Report("资源下载完成", 0.95f);
            return true;
        }

        private InitializePackageOptions CreateInitializeOptions(EPlayMode playMode)
        {
            switch (playMode)
            {
                case EPlayMode.EditorSimulateMode:
                    return CreateEditorSimulateOptions();
                case EPlayMode.OfflinePlayMode:
                    return CreateOfflineOptions();
                case EPlayMode.HostPlayMode:
                    return CreateHostOptions();
                case EPlayMode.WebPlayMode:
                    return CreateWebOptions();
                default:
                    throw new NotSupportedException($"暂不支持的运行模式：{playMode}");
            }
        }

        private InitializePackageOptions CreateEditorSimulateOptions()
        {
#if UNITY_EDITOR
            // 编辑器模拟构建：不产出真实资源包，直接读取原始资源，改资源后无需重新打包
            var buildResult = EditorSimulateBuildInvoker.Build(_config.PackageName, (int)EBundleType.VirtualAssetBundle);
            var options = new EditorSimulateModeOptions();
            options.EditorFileSystemParameters = FileSystemParameters.CreateDefaultEditorFileSystemParameters(buildResult.PackageRootDirectory);
            return options;
#else
            throw new NotSupportedException("EditorSimulateMode 只能编辑器下使用");
#endif
        }

        private InitializePackageOptions CreateOfflineOptions()
        {
            var options = new OfflinePlayModeOptions();
            options.BuiltinFileSystemParameters = FileSystemParameters.CreateDefaultBuiltinFileSystemParameters();
            return options;
        }

        private InitializePackageOptions CreateHostOptions()
        {
            string platformFolder = string.IsNullOrEmpty(_config.PlatformFolderOverride)
                ? PatchTools.GetCdnPlatformFolderName()
                : _config.PlatformFolderOverride;

            var remoteService = new HostRemoteService(_config.GetHostServerUrl(platformFolder), _config.GetFallbackHostServerUrl(platformFolder));

            var options = new HostPlayModeOptions();
            options.BuiltinFileSystemParameters = FileSystemParameters.CreateDefaultBuiltinFileSystemParameters();
            options.BuiltinFileSystemParameters.AddParameter(EFileSystemParameter.CopyBuiltinPackageManifest, true);
            options.CacheFileSystemParameters = FileSystemParameters.CreateDefaultSandboxFileSystemParameters(remoteService);
            options.CacheFileSystemParameters.AddParameter(EFileSystemParameter.DownloadMaxConcurrency, _config.DownloadMaxConcurrency);
            options.CacheFileSystemParameters.AddParameter(EFileSystemParameter.DownloadWatchdogTimeout, _config.TimeoutSeconds);
            return options;
        }

        /// <summary>
        /// WebGL 不能使用 BuiltinFileSystem 或 SandboxFileSystem。
        /// 使用 WebNetworkFileSystem 直接从与 HostPlayMode 相同的 CDN 读取版本、清单和资源。
        /// 浏览器缓存由 UnityWebRequest/浏览器管理，因此这里不配置桌面端的沙盒下载目录。
        /// </summary>
        private InitializePackageOptions CreateWebOptions()
        {
            string platformFolder = string.IsNullOrEmpty(_config.PlatformFolderOverride)
                ? PatchTools.GetCdnPlatformFolderName()
                : _config.PlatformFolderOverride;

            var remoteService = new HostRemoteService(
                _config.GetHostServerUrl(platformFolder),
                _config.GetFallbackHostServerUrl(platformFolder));

            var options = new WebPlayModeOptions();
            options.WebNetworkFileSystemParameters =
                FileSystemParameters.CreateDefaultWebNetworkFileSystemParameters(remoteService);
            options.WebNetworkFileSystemParameters.AddParameter(
                EFileSystemParameter.DownloadMaxConcurrency, _config.DownloadMaxConcurrency);
            options.WebNetworkFileSystemParameters.AddParameter(
                EFileSystemParameter.DownloadMaxRequestPerFrame, _config.DownloadMaxConcurrency);
            return options;
        }

        private bool Failed(EOperationStatus status, string error)
        {
            if (status == EOperationStatus.Succeeded)
                return false;

            Error = string.IsNullOrEmpty(error) ? $"操作失败，状态：{status}" : error;
            StageChanged?.Invoke($"热更失败：{Error}");
            Debug.LogError($"[Patch] {Error}");
            return true;
        }

        private void Report(string stage, float progress)
        {
            Debug.Log($"[Patch] {stage}");
            StageChanged?.Invoke(stage);
            ProgressChanged?.Invoke(progress);
        }

        private static string FormatSize(long bytes)
        {
            if (bytes >= 1024 * 1024)
                return $"{bytes / 1024f / 1024f:f2} MB";
            if (bytes >= 1024)
                return $"{bytes / 1024f:f2} KB";
            return $"{bytes} B";
        }
    }
}
