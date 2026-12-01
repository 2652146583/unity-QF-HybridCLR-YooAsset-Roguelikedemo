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
    /// 局部作用域的资源加载器，用法对齐 QFramework 的 ResLoader：谁申请谁回收。
    /// 面板、模块、关卡都可以申请一个 loader，退出时 ReleaseAllRes/Recycle2Cache 统一释放。
    /// </summary>
    public class YooResLoader
    {
        private static readonly Stack<YooResLoader> sPool = new Stack<YooResLoader>(20);

        private readonly Dictionary<string, HandleBase> mHandles = new Dictionary<string, HandleBase>(20);

        /// <summary>最近一次加载的进度 0~1</summary>
        public float Progress { get; private set; }

        public static YooResLoader Allocate()
        {
            if (sPool.Count > 0)
                return sPool.Pop();

            return new YooResLoader();
        }

        public T LoadSync<T>(string location) where T : Object
        {
            if (mHandles.TryGetValue(location, out var existed))
                return (existed as AssetHandle)?.GetAssetObject<T>();

            var handle = YooKit.Package.LoadAssetSync<T>(location);
            if (YooKit.ReportFailure(handle, location))
            {
                handle.Release();
                return null;
            }

            mHandles[location] = handle;
            Progress = 1f;
            return handle.GetAssetObject<T>();
        }

        public async UniTask<T> LoadAsync<T>(string location, IProgress<float> progress = null, CancellationToken cancellationToken = default) where T : Object
        {
            if (mHandles.TryGetValue(location, out var existed))
                return (existed as AssetHandle)?.GetAssetObject<T>();

            var handle = YooKit.Package.LoadAssetAsync<T>(location);
            await YooKit.AwaitHandle(handle, p => { Progress = p; progress?.Report(p); }, cancellationToken);

            if (YooKit.ReportFailure(handle, location))
            {
                handle.Release();
                return null;
            }

            mHandles[location] = handle;
            return handle.GetAssetObject<T>();
        }

        /// <summary>
        /// 使用 YooAsset 原生完成事件异步加载资源。
        /// 适合 UIKit 这类回调式 API，也避免 WebGL/HybridCLR 下额外的 UniTask 异步状态机。
        /// </summary>
        public void LoadAsyncWithCallback<T>(string location, Action<T> onCompleted) where T : Object
        {
            if (mHandles.TryGetValue(location, out var existed))
            {
                onCompleted?.Invoke((existed as AssetHandle)?.GetAssetObject<T>());
                return;
            }

            var handle = YooKit.Package.LoadAssetAsync<T>(location);
            handle.Completed += completedHandle =>
            {
                Progress = 1f;

                if (YooKit.ReportFailure(completedHandle, location))
                {
                    completedHandle.Release();
                    onCompleted?.Invoke(null);
                    return;
                }

                mHandles[location] = completedHandle;
                onCompleted?.Invoke(completedHandle.GetAssetObject<T>());
            };
        }

        public async UniTask<GameObject> InstantiateAsync(string location, Transform parent = null, CancellationToken cancellationToken = default)
        {
            var prefab = await LoadAsync<GameObject>(location, null, cancellationToken);
            return prefab == null ? null : Object.Instantiate(prefab, parent);
        }

        /// <summary>
        /// 加载场景，handle 由 loader 持有，回收 loader 时一并释放。
        /// </summary>
        public async UniTask<bool> LoadSceneAsync(string location, LoadSceneMode sceneMode = LoadSceneMode.Single, CancellationToken cancellationToken = default)
        {
            if (mHandles.TryGetValue(location, out var existed) && existed is SceneHandle)
                return true;

            var handle = YooKit.Package.LoadSceneAsync(location, sceneMode);
            await YooKit.AwaitHandle(handle, p => Progress = p, cancellationToken);

            if (YooKit.ReportFailure(handle, location))
            {
                handle.Release();
                return false;
            }

            mHandles[location] = handle;
            return true;
        }

        /// <summary>
        /// 释放单个地址的资源。
        /// </summary>
        public void ReleaseRes(string location)
        {
            if (mHandles.TryGetValue(location, out var handle) == false)
                return;

            handle.Release();
            mHandles.Remove(location);
        }

        /// <summary>
        /// 释放本 loader 申请的全部资源。
        /// </summary>
        public void ReleaseAllRes()
        {
            foreach (var handle in mHandles.Values)
                handle.Release();

            mHandles.Clear();
            Progress = 0f;
        }

        /// <summary>
        /// 释放资源并回收到池子，之后不能再使用该实例。
        /// </summary>
        public void Recycle2Cache()
        {
            ReleaseAllRes();
            sPool.Push(this);
        }
    }
}
