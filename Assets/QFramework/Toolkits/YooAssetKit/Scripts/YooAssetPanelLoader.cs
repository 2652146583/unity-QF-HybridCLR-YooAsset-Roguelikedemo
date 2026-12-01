using System;
using UnityEngine;

namespace QFramework
{
    /// <summary>
    /// 让 UIKit 的面板预制体走 YooAsset，替代 SupportOldQF 提供的 ResKit 版实现。
    /// 注入方式：UIKit.Config.PanelLoaderPool = new YooAssetPanelLoaderPool();
    /// </summary>
    public class YooAssetPanelLoaderPool : AbstractPanelLoaderPool
    {
        protected override IPanelLoader CreatePanelLoader()
        {
            return new YooAssetPanelLoader();
        }
    }

    public class YooAssetPanelLoader : IPanelLoader
    {
        private YooResLoader mLoader;

        public YooAssetPanelLoader()
        {
            mLoader = YooResLoader.Allocate();
        }

        public GameObject LoadPanelPrefab(PanelSearchKeys panelSearchKeys)
        {
            return mLoader.LoadSync<GameObject>(ResolveLocation(panelSearchKeys));
        }

        public void LoadPanelPrefabAsync(PanelSearchKeys panelSearchKeys, Action<GameObject> onPanelPrefabLoad)
        {
            var location = ResolveLocation(panelSearchKeys);
            Debug.Log($"[YooAssetPanelLoader] 开始异步加载面板：{location}");
            mLoader.LoadAsyncWithCallback<GameObject>(location, prefab =>
            {
                if (prefab == null)
                    Debug.LogError($"[YooAssetPanelLoader] 面板预制体加载失败：{location}");
                else
                    Debug.Log($"[YooAssetPanelLoader] 面板预制体加载完成：{location}");

                onPanelPrefabLoad?.Invoke(prefab);
            });
        }

        public void Unload()
        {
            mLoader?.ReleaseAllRes();
        }

        /// <summary>
        /// 面板地址优先取 GameObjName，其次用面板类名，和收集器的 AddressByFileName 规则对齐。
        /// </summary>
        private static string ResolveLocation(PanelSearchKeys panelSearchKeys)
        {
            if (string.IsNullOrEmpty(panelSearchKeys.GameObjName) == false)
                return panelSearchKeys.GameObjName;

            if (panelSearchKeys.PanelType != null)
                return panelSearchKeys.PanelType.Name;

            throw new InvalidOperationException("PanelSearchKeys 既没有 GameObjName 也没有 PanelType，无法定位资源");
        }
    }
}
