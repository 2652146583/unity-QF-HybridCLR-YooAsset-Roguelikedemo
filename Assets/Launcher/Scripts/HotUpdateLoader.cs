using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using HybridCLR;
using UnityEngine;
using YooAsset;

namespace Launcher
{
    /// <summary>
    /// 热更程序集加载器：补充 AOT 元数据 -> 加载热更 DLL -> 反射调用入口。
    /// </summary>
    public static class HotUpdateLoader
    {
        // 持有句柄，避免加载完 DLL 后资源被立即卸载
        private static readonly List<HandleBase> s_KeptHandles = new List<HandleBase>();

        /// <summary>
        /// 取得热更入口所在的程序集。
        /// </summary>
        /// <param name="config">启动配置</param>
        /// <param name="package">资源包裹</param>
        /// <param name="loadFromBundle">true=从资源包读取 DLL 字节，false=直接使用编辑器已编译的程序集</param>
        public static async UniTask<Assembly> LoadHotUpdateAssemblyAsync(
            LaunchConfig config,
            ResourcePackage package,
            bool loadFromBundle,
            CancellationToken cancellationToken = default)
        {
            if (loadFromBundle == false)
                return FindAssembly(config.EntryAssemblyName);

            await SupplementAOTMetadataAsync(config, package, cancellationToken);
            Assembly entryAssembly=null;
            foreach (var location in config.HotUpdateDllLocations)
            {
                var bytes = await LoadDllBytesAsync(package, location, cancellationToken);
                if (bytes == null)
                    throw new InvalidOperationException("热更 DLL 缺失，停止启动："+location);

                var loaded = Assembly.Load(bytes);
                if(loaded.GetName().Name==config.EntryAssemblyName)entryAssembly=loaded;
                Debug.Log($"[HotUpdate] 已加载热更程序集：{loaded.GetName().Name}，{bytes.Length / 1024f:f1} KB");
            }

            // 真实加载链路只返回刚加载的入口，不能误用编辑器/旧域里已存在的同名程序集。
            if(entryAssembly==null)throw new InvalidOperationException("热更清单未包含入口程序集："+config.EntryAssemblyName);
            return entryAssembly;
        }

        private static Assembly FindAssembly(string assemblyName)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.GetName().Name == assemblyName)
                    return assembly;
            }

            Debug.LogError($"[HotUpdate] 热更程序集不可用：{assemblyName}，请检查 LaunchConfig 的 HotUpdateDllLocations 与加载顺序");
            return null;
        }

        /// <summary>
        /// 调用热更入口方法，签名固定为 static void Xxx(string packageName)。
        /// </summary>
        public static bool InvokeEntry(LaunchConfig config, Assembly hotUpdateAssembly, string packageName)
        {
            var entryType = hotUpdateAssembly != null
                ? hotUpdateAssembly.GetType(config.EntryTypeName, false)
                : Type.GetType($"{config.EntryTypeName}, {config.EntryAssemblyName}");

            if (entryType == null)
            {
                Debug.LogError($"[HotUpdate] 找不到热更入口类型：{config.EntryTypeName}");
                return false;
            }

            var entryMethod = entryType.GetMethod(config.EntryMethodName,
                BindingFlags.Public | BindingFlags.Static | BindingFlags.IgnoreCase,
                null, new[] { typeof(string) }, null);

            if (entryMethod == null)
            {
                Debug.LogError($"[HotUpdate] 找不到热更入口方法：{config.EntryTypeName}.{config.EntryMethodName}(string)");
                return false;
            }

            try
            {
                entryMethod.Invoke(null, new object[] { packageName });
                return true;
            }
            catch (TargetInvocationException e)
            {
                var inner = e.InnerException ?? e;
                Debug.LogError($"[HotUpdate] 热更入口执行异常：{inner.GetType().Name}: {inner.Message}\n{inner.StackTrace}");
                return false;
            }
        }

        /// <summary>
        /// IL2CPP 下必须为泛型/协变成员补充 AOT 程序的裁剪后元数据，编辑器下该调用是空实现。
        /// </summary>
        private static async UniTask SupplementAOTMetadataAsync(
            LaunchConfig config,
            ResourcePackage package,
            CancellationToken cancellationToken)
        {
            foreach (var location in config.AOTMetaDllLocations)
            {
                var bytes = await LoadDllBytesAsync(package, location, cancellationToken);
                if (bytes == null)
                    throw new InvalidOperationException("AOT 元数据资源缺失，停止启动："+location);

                var errorCode = RuntimeApi.LoadMetadataForAOTAssembly(bytes, HomologousImageMode.SuperSet);
                if (errorCode != LoadImageErrorCode.OK && errorCode != LoadImageErrorCode.HOMOLOGOUS_ASSEMBLY_HAS_LOADED)
                    throw new InvalidOperationException($"补充 AOT 元数据失败：{location}，错误码：{errorCode}");
                else
                    Debug.Log($"[HotUpdate] 已补充 AOT 元数据：{location}");
            }
        }

        private static async UniTask<byte[]> LoadDllBytesAsync(
            ResourcePackage package,
            string location,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // WebGL 无法同步等待远程 AssetBundle，DLL 和 AOT 元数据必须异步加载。
            var handle = package.LoadAssetAsync<TextAsset>(location);
            await handle;

            if (cancellationToken.IsCancellationRequested)
            {
                handle.Release();
                cancellationToken.ThrowIfCancellationRequested();
            }

            if (handle.Status != EOperationStatus.Succeeded || handle.IsValid == false)
            {
                Debug.LogError($"[HotUpdate] 资源加载失败：{location}，{handle.Error}");
                handle.Release();
                return null;
            }

            s_KeptHandles.Add(handle);

            var textAsset = handle.GetAssetObject<TextAsset>();
            if (textAsset == null)
            {
                Debug.LogError($"[HotUpdate] 资源不是 TextAsset，无法作为 DLL 加载：{location}");
                return null;
            }

            return textAsset.bytes;
        }
    }
}
