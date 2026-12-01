using QFramework;
using UnityEngine;

namespace HotUpdate.Utility
{
    /// <summary>整数偏好持久化 Utility 接口，便于替换或验证存储实现。</summary>
    public interface IPreferenceStorage : IUtility
    {
        /// <summary>按存档键读取整数，不存在时返回调用方提供的默认值。</summary>
        /// <param name="key">持久化存档键。</param>
        /// <param name="defaultValue">键不存在时返回的默认整数。</param>
        int GetInt(string key,int defaultValue=0);
        /// <summary>写入整数偏好；需要持久化时由调用方统一调用 Save。</summary>
        /// <param name="key">持久化存档键。</param>
        /// <param name="value">需要校验或写入的数值。</param>
        void SetInt(string key,int value);
        /// <summary>提交本地偏好，确保关闭并重新进入后仍可读取。</summary>
        void Save();
    }
    /// <summary>本地持久化边界；微信使用 SDK 存储，其余环境使用 PlayerPrefs，上层 Model 无需区分平台。</summary>
    public sealed class PlayerPrefsStorage : IPreferenceStorage
    {
        /// <summary>按存档键读取整数，不存在时返回调用方提供的默认值。</summary>
        /// <param name="key">持久化存档键。</param>
        /// <param name="defaultValue">键不存在时返回的默认整数。</param>
        public int GetInt(string key,int defaultValue=0)
        {
#if (WEIXINMINIGAME || UNITY_WECHATMINIGAME) && !UNITY_EDITOR
            // 微信没有浏览器 IndexedDB，直接使用 SDK 适配的 wx 本地存储。
            return WeChatWASM.WX.StorageGetIntSync(key,defaultValue);
#else
            return PlayerPrefs.GetInt(key,defaultValue);
#endif
        }
        /// <summary>写入整数偏好；需要持久化时由调用方统一调用 Save。</summary>
        /// <param name="key">持久化存档键。</param>
        /// <param name="value">需要校验或写入的数值。</param>
        public void SetInt(string key,int value)
        {
#if (WEIXINMINIGAME || UNITY_WECHATMINIGAME) && !UNITY_EDITOR
            // SDK 更新读取缓存并顺序提交写入；沿用原键名，最高分和音量偏好共用此入口。
            WeChatWASM.WX.StorageSetIntSync(key,value);
#else
            PlayerPrefs.SetInt(key,value);
#endif
        }
        /// <summary>提交本地偏好，确保关闭并重新进入后仍可读取。</summary>
        public void Save()
        {
#if !((WEIXINMINIGAME || UNITY_WECHATMINIGAME) && !UNITY_EDITOR)
            PlayerPrefs.Save();
#endif
            // 微信 SDK 在 SetInt 时已排队落盘，无独立 Save API；不再调用依赖 IndexedDB 的保存。
        }
    }
}
