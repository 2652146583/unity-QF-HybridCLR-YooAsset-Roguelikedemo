using QFramework;
using UnityEngine;
using YooAsset;

namespace HotUpdate
{
    /// <summary>
    /// 热更程序集入口，由 AOT 启动器反射调用。
    /// 业务逻辑在此程序集内更新；涉及 AOT、原生插件或底包依赖变更时仍需重新构建底包。
    /// </summary>
    public static class Entry
    {
        /// <summary>接入启动器已初始化的 YooAsset 包裹，初始化 QF 架构并创建业务根对象。</summary>
        /// <param name="packageName">启动器已经完成初始化的 YooAsset 包裹名称。</param>
        public static void Main(string packageName)
        {
            // 绑定启动器已初始化好的包裹，并让框架层接入 YooAsset
            YooKit.Init(YooAssets.GetPackage(packageName));
            GameArchitecture.InitArchitecture();

            Debug.Log($"[HotUpdate] 热更入口已执行，包裹：{packageName}，热更程序集：{typeof(Entry).Assembly.GetName().Name}");

            var root = new GameObject("[GameRoot]");
            Object.DontDestroyOnLoad(root);
            root.AddComponent<GameRoot>();
        }
    }
}
