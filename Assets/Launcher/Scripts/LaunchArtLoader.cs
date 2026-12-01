using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using YooAsset;

namespace Launcher
{
    /// <summary>
    /// 启动页素材的热更加载入口。资源清单就绪后调用，此时定位地址已可解析；
    /// 清单里没有这个素材就静默跳过——启动页有 prefab 内置兜底，缺素材不是错误。
    /// </summary>
    public static class LaunchArtLoader
    {
        private static AssetHandle s_BackgroundHandle;

        /// <summary>
        /// 加载启动页背景，要求素材导入类型为 Sprite。
        /// </summary>
        public static async UniTask<Sprite> LoadBackgroundAsync(ResourcePackage package, string location, CancellationToken cancellationToken = default)
        {
            if (package == null || string.IsNullOrEmpty(location))
                return null;

            // 地址不在清单里：首包没收集它、或补丁还没下，都是正常状态，不打日志。
            if (package.IsLocationValid(location) == false)
                return null;

            var handle = package.LoadAssetAsync<Sprite>(location);
            await handle;

            // 地址存在却加载失败，才是真异常。
            if (handle.Status != EOperationStatus.Succeeded || handle.IsValid == false)
            {
                Debug.LogWarning($"[Launcher] 启动页背景加载失败，保留 prefab 内置兜底：{location} {handle.Error}");
                handle.Release();
                return null;
            }

            var asset = handle.GetAssetObject<Sprite>();
            if (asset == null)
            {
                Debug.LogWarning($"[Launcher] 启动页背景不是 Sprite，保留 prefab 内置兜底：{location}");
                handle.Release();
                return null;
            }

            var assetInfo = handle.GetAssetInfo();
            Debug.Log($"[Launcher] 启动页背景已加载：{assetInfo.Address} -> {assetInfo.AssetPath}");

            // 启动页可能已经销毁（本机免下载时流程很快），此时不把句柄留在静态字段里，避免资源包常驻
            if (cancellationToken.IsCancellationRequested)
            {
                handle.Release();
                return null;
            }

            s_BackgroundHandle?.Release();
            s_BackgroundHandle = handle;
            return asset;
        }

        /// <summary>
        /// 启动页不再需要背景时释放，交给 YooAsset 的引用计数决定何时真正卸载。
        /// </summary>
        public static void ReleaseBackground()
        {
            s_BackgroundHandle?.Release();
            s_BackgroundHandle = null;
        }
    }
}
