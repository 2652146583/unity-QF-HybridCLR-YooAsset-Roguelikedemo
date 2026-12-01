using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using YooAsset;
using Object = UnityEngine.Object;

namespace QFramework
{
    /// <summary>
    /// 基于 YooAsset 的资源 Kit，替代无法对接 YooAsset 的 ResKit。
    /// 静态入口对齐 UIKit 的使用习惯，全程 UniTask，无协程。
    /// </summary>
    public static class YooKit
    {
        /// <summary>常驻资源表：location -> handle，由 Kit 统一持有和释放</summary>
        private static readonly Dictionary<string, AssetHandle> sGlobalHandles = new Dictionary<string, AssetHandle>(200);

        public static ResourcePackage Package { get; private set; }

        public static bool Inited => Package != null;

        /// <summary>
        /// 绑定启动器已经初始化好的资源包裹。
        /// </summary>
        public static void Init(ResourcePackage package)
        {
            if (package == null || package.PackageValid == false)
                throw new InvalidOperationException("YooKit.Init 需要一个已完成 InitializePackage 的资源包裹");

            Package = package;
        }

        #region 资源加载
        /// <summary>
        /// 同步加载并常驻持有资源，重复地址复用同一份 handle。
        /// </summary>
        public static T LoadAsset<T>(string location) where T : Object
        {
            EnsureInited();

            if (sGlobalHandles.TryGetValue(location, out var cached))
                return cached.GetAssetObject<T>();

            var handle = Package.LoadAssetSync<T>(location);
            if (ReportFailure(handle, location))
                return null;

            sGlobalHandles.Add(location, handle);
            return handle.GetAssetObject<T>();
        }

        /// <summary>
        /// 异步加载并常驻持有资源。
        /// </summary>
        public static async UniTask<T> LoadAssetAsync<T>(string location, IProgress<float> progress = null, CancellationToken cancellationToken = default) where T : Object
        {
            EnsureInited();

            if (sGlobalHandles.TryGetValue(location, out var cached))
                return cached.GetAssetObject<T>();

            var handle = Package.LoadAssetAsync<T>(location);
            await AwaitHandle(handle, p => progress?.Report(p), cancellationToken);

            if (ReportFailure(handle, location))
                return null;

            sGlobalHandles[location] = handle;
            return handle.GetAssetObject<T>();
        }

        /// <summary>
        /// 释放常驻资源，返回是否命中。
        /// </summary>
        public static bool ReleaseAsset(string location)
        {
            if (sGlobalHandles.TryGetValue(location, out var handle) == false)
                return false;

            handle.Release();
            sGlobalHandles.Remove(location);
            return true;
        }

        /// <summary>
        /// 释放全部常驻资源。
        /// </summary>
        public static void ReleaseAllAssets()
        {
            foreach (var handle in sGlobalHandles.Values)
                handle.Release();

            sGlobalHandles.Clear();
        }
        #endregion

        #region 实例化
        public static GameObject Instantiate(string location, Transform parent = null)
        {
            var prefab = LoadAsset<GameObject>(location);
            return prefab == null ? null : Object.Instantiate(prefab, parent);
        }

        /// <summary>
        /// 异步实例化。实例由调用方销毁，对应的 prefab 需要时再 <see cref="ReleaseAsset"/>。
        /// </summary>
        public static async UniTask<GameObject> InstantiateAsync(string location, Transform parent = null, IProgress<float> progress = null, CancellationToken cancellationToken = default)
        {
            var prefab = await LoadAssetAsync<GameObject>(location, progress, cancellationToken);
            return prefab == null ? null : Object.Instantiate(prefab, parent);
        }
        #endregion

        #region 场景
        /// <summary>
        /// 异步加载场景。场景 handle 只保留本次加载所需引用，卸载请走 SceneManager。
        /// </summary>
        public static async UniTask<bool> LoadSceneAsync(string location, LoadSceneMode sceneMode = LoadSceneMode.Single, IProgress<float> progress = null, CancellationToken cancellationToken = default)
        {
            EnsureInited();

            var handle = Package.LoadSceneAsync(location, sceneMode);
            await AwaitHandle(handle, p => progress?.Report(p), cancellationToken);

            if (ReportFailure(handle, location))
            {
                handle.Release();
                return false;
            }

            handle.Release();
            return true;
        }

        public static Scene LoadScene(string location, LoadSceneMode sceneMode = LoadSceneMode.Single)
        {
            EnsureInited();

            var handle = Package.LoadSceneSync(location, sceneMode);
            if (ReportFailure(handle, location))
                return default;

            handle.Release();
            return SceneManager.GetActiveScene();
        }
        #endregion

        #region 资源包下载
        /// <summary>
        /// 查询待下载的补丁信息，tags 为空表示全部资源。
        /// </summary>
        public static DownloadInfo GetDownloadInfo(params string[] tags)
        {
            EnsureInited();

            var downloader = CreateDownloader(tags, 1, 1);
            return new DownloadInfo(downloader.TotalDownloadCount, downloader.TotalDownloadBytes);
        }

        /// <summary>
        /// 下载补丁资源包。tags 为空表示下载全部资源。
        /// </summary>
        public static async UniTask<DownloadResult> DownloadAsync(IProgress<DownloadInfo> progress = null, CancellationToken cancellationToken = default, params string[] tags)
        {
            EnsureInited();

            var downloader = CreateDownloader(tags, 10, 3);
            if (downloader.TotalDownloadCount == 0)
                return new DownloadResult(true, 0, 0, null);

            if (progress != null)
                downloader.DownloadProgressChanged += args => progress.Report(new DownloadInfo(args.CurrentDownloadCount, args.TotalDownloadBytes, args.Progress));

            downloader.DownloadError += args => Debug.LogWarning($"[YooKit] 下载失败：{args.FileName} {args.ErrorInfo}");

            using (cancellationToken.Register(() => downloader.CancelDownload()))
            {
                downloader.StartDownload();
                await downloader;
            }

            cancellationToken.ThrowIfCancellationRequested();

            var succeed = downloader.Status == EOperationStatus.Succeeded;
            return new DownloadResult(succeed, downloader.TotalDownloadCount, downloader.TotalDownloadBytes, succeed ? null : downloader.Error);
        }

        private static ResourceDownloaderOperation CreateDownloader(string[] tags, int maxConcurrency, int retryCount)
        {
            var options = tags == null || tags.Length == 0
                ? new ResourceDownloaderOptions(maxConcurrency, retryCount)
                : new ResourceDownloaderOptions(tags, maxConcurrency, retryCount);

            return Package.CreateResourceDownloader(options);
        }
        #endregion

        /// <summary>
        /// 卸载未被引用的资源，可回收常驻资源占用的内存。
        /// </summary>
        public static async UniTask UnloadUnusedAssetsAsync(CancellationToken cancellationToken = default)
        {
            EnsureInited();

            var operation = Package.UnloadUnusedAssetsAsync();
            await operation;
            cancellationToken.ThrowIfCancellationRequested();
        }

        /// <summary>
        /// 用 UniTask 轮询等待资源句柄完成，同时支持取消和进度回调。
        /// </summary>
        internal static async UniTask AwaitHandle(HandleBase handle, Action<float> onProgress, CancellationToken cancellationToken)
        {
            while (handle.IsDone == false)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (onProgress != null)
                    onProgress(handle.Progress);

                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
        }

        internal static bool ReportFailure(HandleBase handle, string location)
        {
            if (handle.Status == EOperationStatus.Succeeded && handle.IsValid)
                return false;

            Debug.LogError($"[YooKit] 资源加载失败：'{location}'，{handle.Error}");
            return true;
        }

        private static void EnsureInited()
        {
            if (Package == null)
                throw new InvalidOperationException("请先调用 YooKit.Init(package)，通常在热更入口 Entry.Main 里完成");
        }

        /// <summary>下载进度信息</summary>
        public readonly struct DownloadInfo
        {
            public int FileCount { get; }
            public long TotalBytes { get; }
            public float Progress { get; }

            public DownloadInfo(int fileCount, long totalBytes, float progress = 0f)
            {
                FileCount = fileCount;
                TotalBytes = totalBytes;
                Progress = progress;
            }

            public override string ToString()
            {
                return $"文件数：{FileCount}，总大小：{TotalBytes / 1024f / 1024f:f2} MB，进度：{Progress:P0}";
            }
        }

        /// <summary>下载结果</summary>
        public readonly struct DownloadResult
        {
            public bool Succeed { get; }
            public int FileCount { get; }
            public long TotalBytes { get; }
            public string Error { get; }

            public DownloadResult(bool succeed, int fileCount, long totalBytes, string error)
            {
                Succeed = succeed;
                FileCount = fileCount;
                TotalBytes = totalBytes;
                Error = error;
            }
        }
    }
}
