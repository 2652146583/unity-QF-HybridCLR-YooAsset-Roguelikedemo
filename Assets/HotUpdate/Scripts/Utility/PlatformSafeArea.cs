using System;
using UnityEngine;

namespace HotUpdate.Utility
{
    /// <summary>统一计算游戏内容安全区；背景使用全画布，交互内容避让刘海、底部手势条和微信胶囊。</summary>
    public static class PlatformSafeArea
    {
        /// <summary>内容与胶囊下边缘之间的空隙，单位为微信逻辑像素，不随设备像素比重复放大。</summary>
        private const float CapsuleGap = 8f;
#if (WEIXINMINIGAME || UNITY_WECHATMINIGAME) && !UNITY_EDITOR
        /// <summary>微信窗口信息的缓存刷新间隔，避免各面板每帧跨 C#/JS 调用。</summary>
        private const float RefreshInterval = .5f;
        /// <summary>上次采样的 Unity 画布尺寸，窗口变化时立即重采样。</summary>
        private static Vector2 _sampledSize;
        /// <summary>下次允许读取平台窗口信息的真实时间。</summary>
        private static float _nextSample;
        /// <summary>已换算成左下角原点的归一化微信安全区。</summary>
        private static Rect _platformArea = new Rect(0, 0, 1, 1);
        /// <summary>是否已经输出过平台读取失败提示，避免持续刷日志。</summary>
        private static bool _reportedFailure;

        /// <summary>新一次运行清除平台缓存，避免编辑器关闭域重载时沿用旧采样时间。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            _sampledSize = Vector2.zero;
            _nextSample = 0;
            _platformArea = new Rect(0, 0, 1, 1);
            _reportedFailure = false;
        }
#endif

#if UNITY_EDITOR
        /// <summary>仅供编辑器预览与布局验证；归一化矩形采用左下角原点，空值恢复实际安全区。</summary>
        public static Rect? PreviewArea { get; set; }
#endif

        /// <summary>获取所有游戏面板共用的归一化安全区，兼容画布缩放及高像素密度设备。</summary>
        public static Rect Normalized
        {
            get
            {
#if UNITY_EDITOR
                if (PreviewArea.HasValue) return Clip(PreviewArea.Value);
#endif
                if (!Application.isPlaying) return new Rect(0, 0, 1, 1);
                var size = new Vector2(Screen.width, Screen.height);
                var unityArea = Normalize(Screen.safeArea, size);
#if (WEIXINMINIGAME || UNITY_WECHATMINIGAME) && !UNITY_EDITOR
                if (_sampledSize != size || Time.realtimeSinceStartup >= _nextSample)
                {
                    _sampledSize = size;
                    _nextSample = Time.realtimeSinceStartup + RefreshInterval;
                    try
                    {
                        var window = WeChatWASM.WX.GetWindowInfo();
                        var menu = WeChatWASM.WX.GetMenuButtonBoundingClientRect();
                        var device = window.safeArea;
                        var safe = device == null ? default(Rect) : Rect.MinMaxRect(
                            (float)device.left, (float)device.top, (float)device.right, (float)device.bottom);
                        var capsule = menu == null ? default(Rect) : Rect.MinMaxRect(
                            (float)menu.left, (float)menu.top, (float)menu.right, (float)menu.bottom);
                        _platformArea = Resolve(new Rect(0, 0, 1, 1),
                            new Vector2((float)window.windowWidth, (float)window.windowHeight),
                            safe, capsule, (float)window.screenTop, CapsuleGap);
                    }
                    catch (Exception error)
                    {
                        if (!_reportedFailure)
                        {
                            _reportedFailure = true;
                            Debug.LogWarning("[UI适配] 微信安全区读取失败，暂用 Unity 安全区：" + error.Message);
                        }
                    }
                }
                return Intersect(unityArea, _platformArea);
#else
                return unityArea;
#endif
            }
        }

        /// <summary>将微信左上角原点的逻辑坐标换算为 Unity 左下角原点的归一化内容区。</summary>
        /// <param name="unityArea">Unity 已归一化的设备安全区。</param>
        /// <param name="windowSize">微信可使用窗口尺寸，单位为逻辑像素。</param>
        /// <param name="deviceArea">微信设备安全区，原点为屏幕左上角；无有效数据时传空矩形。</param>
        /// <param name="capsule">微信胶囊范围，原点为屏幕左上角；不存在时传空矩形。</param>
        /// <param name="screenTop">窗口相对屏幕顶部的偏移，避免窗口已经避让状态栏时重复扣除。</param>
        /// <param name="gap">胶囊下方额外留白，单位为逻辑像素。</param>
        public static Rect Resolve(Rect unityArea, Vector2 windowSize, Rect deviceArea, Rect capsule,
            float screenTop = 0, float gap = CapsuleGap)
        {
            if (!IsPositive(windowSize.x) || !IsPositive(windowSize.y)) return Clip(unityArea);
            float width = windowSize.x, height = windowSize.y;
            float left = 0, right = width, top = 0, bottom = height;
            if (IsValid(deviceArea))
            {
                left = Mathf.Clamp(deviceArea.xMin, 0, width);
                right = Mathf.Clamp(deviceArea.xMax, 0, width);
                top = Mathf.Clamp(deviceArea.yMin - screenTop, 0, height);
                bottom = Mathf.Clamp(deviceArea.yMax - screenTop, 0, height);
            }
            // 整行避让胶囊，保证血条、倒计时与暂停按钮的布局一致，无需按机型写死顶部距离。
            float capsuleBottom = capsule.yMax - screenTop;
            if (IsValid(capsule) && capsule.xMax > 0 && capsule.xMin < width &&
                capsuleBottom > 0 && capsule.yMin - screenTop < height)
                top = Mathf.Max(top, Mathf.Min(capsuleBottom + Mathf.Max(0, gap), bottom - 1));
            if (right <= left || bottom <= top) return Clip(unityArea);
            return Intersect(Clip(unityArea), Rect.MinMaxRect(left / width, 1 - bottom / height,
                right / width, 1 - top / height));
        }

        /// <summary>将 Unity 像素安全区归一化，无效尺寸或矩形回退全画布。</summary>
        private static Rect Normalize(Rect area, Vector2 size)
        {
            if (!IsPositive(size.x) || !IsPositive(size.y) || !IsValid(area)) return new Rect(0, 0, 1, 1);
            return Clip(Rect.MinMaxRect(area.xMin / size.x, area.yMin / size.y,
                area.xMax / size.x, area.yMax / size.y));
        }

        /// <summary>相交 Unity 和平台限制；异常输入不能让整个面板缩成零大小。</summary>
        private static Rect Intersect(Rect first, Rect second)
        {
            var area = Rect.MinMaxRect(Mathf.Max(first.xMin, second.xMin), Mathf.Max(first.yMin, second.yMin),
                Mathf.Min(first.xMax, second.xMax), Mathf.Min(first.yMax, second.yMax));
            return IsValid(area) ? area : first;
        }

        /// <summary>限制归一化矩形在画布内；平台异常数据回退全画布。</summary>
        private static Rect Clip(Rect area)
        {
            if (!IsValid(area)) return new Rect(0, 0, 1, 1);
            var clipped = Rect.MinMaxRect(Mathf.Clamp01(area.xMin), Mathf.Clamp01(area.yMin),
                Mathf.Clamp01(area.xMax), Mathf.Clamp01(area.yMax));
            return IsValid(clipped) ? clipped : new Rect(0, 0, 1, 1);
        }

        /// <summary>判断矩形是否具有有限坐标和正面积，拒绝 NaN、无穷值和空矩形。</summary>
        private static bool IsValid(Rect area) => IsPositive(area.width) && IsPositive(area.height) &&
            !float.IsNaN(area.x) && !float.IsNaN(area.y) && !float.IsInfinity(area.x) && !float.IsInfinity(area.y);
        /// <summary>判断尺寸是否为有限正数。</summary>
        private static bool IsPositive(float value) => value > 0 && !float.IsInfinity(value);
    }
}
