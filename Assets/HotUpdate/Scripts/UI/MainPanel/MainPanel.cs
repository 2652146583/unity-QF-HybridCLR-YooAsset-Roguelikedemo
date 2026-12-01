using System;
using DG.Tweening;
using QFramework;
using UnityEngine;

namespace QFramework.Game
{
    /// <summary>主界面打开数据，向根控制器回传开始意图。</summary>
    public class MainPanelData : UIPanelData
    {
        /// <summary>玩家点击开始后的回调，交由根控制器启动单局。</summary>
        public Action StartRequested;
    }

    /// <summary>主界面只派发开始请求和音频偏好操作；战斗创建与状态切换由 GameRoot 编排。</summary>
    [ExecuteAlways]
    public partial class MainPanel : UIPanel
    {
        /// <summary>
        /// _titleTween：标题上下浮动动画句柄，隐藏时终止并复位。
        /// _buttonTween：开始按钮点击回弹动画句柄。
        /// </summary>
        private Tween _titleTween, _buttonTween;
        /// <summary>标题初始锚点位置，供循环动画及复位使用。</summary>
        private Vector2 _titleOrigin;
        /// <summary>只在主界面显示期间监听音频偏好，隐藏后注销，重显时重新读取初值。</summary>
        private IUnRegister _musicBinding, _soundBinding;

        /// <summary>校验 QF Bind 引用，绑定开始与音频开关按钮，记录标题初始位置。</summary>
        /// <param name="uiData">QF 打开面板时传入的业务数据。</param>
        protected override void OnInit(IUIData uiData = null)
        {
            mData = uiData as MainPanelData ?? new MainPanelData();
            if (StartButton == null || Background == null || Content == null || TitleLogo == null || SafeArea == null)
                throw new InvalidOperationException("MainPanel 的 QF Bind 引用未完成。");
            _titleOrigin = TitleLogo.anchoredPosition;
            StartButton.onClick.AddListener(RequestStart);
            if (MusicToggle != null) MusicToggle.onClick.AddListener(ToggleMusic);
            if (SoundToggle != null) SoundToggle.onClick.AddListener(ToggleSound);
            FitLayout();
        }

        /// <summary>接收本次开始回调，复用同一主界面实例。</summary>
        /// <param name="uiData">QF 打开面板时传入的业务数据。</param>
        protected override void OnOpen(IUIData uiData = null)
        {
            if (uiData is MainPanelData data) mData = data;
        }

        /// <summary>刷新布局和音频标签，使用真实时间播放标题浮动动画。</summary>
        protected override void OnShow()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            HotUpdate.Performance.DevicePerformanceMenu.Ensure(this);
#endif
            FitLayout();
            Content.alpha = 1;
            BindAudioLabels();
            _titleTween?.Kill();
            TitleLogo.anchoredPosition = _titleOrigin;
            _titleTween = TitleLogo.DOAnchorPosY(_titleOrigin.y + 6, 1.6f)
                .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
        }

        /// <summary>用 QF 初始化监听同步中文标签，偏好在其他入口改变时也会自动更新。</summary>
        private void BindAudioLabels()
        {
            UnbindAudioLabels();
            if(!Application.isPlaying||MusicLabel==null||SoundLabel==null)return;
            var model=HotUpdate.GameArchitecture.Interface.GetModel<HotUpdate.Audio.IGameAudioModel>();
            _musicBinding = model.MusicEnabled.RegisterWithInitValue(enabled => MusicLabel.text = enabled ? "音乐：开" : "音乐：关");
            _soundBinding = model.SoundEnabled.RegisterWithInitValue(enabled => SoundLabel.text = enabled ? "音效：开" : "音效：关");
        }

        /// <summary>清理模型监听句柄，重复隐藏和销毁不会重复注销同一份句柄。</summary>
        private void UnbindAudioLabels()
        {
            _musicBinding?.UnRegister(); _musicBinding = null;
            _soundBinding?.UnRegister(); _soundBinding = null;
        }

        /// <summary>音乐按钮只表达切换意图，标签由模型变化通知更新。</summary>
        private void ToggleMusic() => HotUpdate.GameArchitecture.Interface.GetSystem<HotUpdate.Audio.IGameAudioSystem>().ToggleMusic();

        /// <summary>音效按钮只表达切换意图，避免按钮与标签维护两份状态。</summary>
        private void ToggleSound() => HotUpdate.GameArchitecture.Interface.GetSystem<HotUpdate.Audio.IGameAudioSystem>().ToggleSound();

        /// <summary>播放开始按钮回弹并派发开始请求，重复请求由根控制器过滤。</summary>
        private void RequestStart()
        {
            _buttonTween?.Kill();
            StartButton.transform.localScale = Vector3.one;
            _buttonTween = StartButton.transform.DOPunchScale(new Vector3(.045f, .045f, 0), .2f, 5, .5f)
                .SetUpdate(true);
            mData.StartRequested?.Invoke();
        }

        /// <summary>在本帧布局与状态更新后刷新显示，兼容屏幕尺寸变化。</summary>
        private void LateUpdate() { FitLayout(); }

        /// <summary>按屏幕安全区域与 1080×1920 设计尺寸等比适配内容，背景铺满。</summary>
        public void FitLayout()
        {
            var root = transform as RectTransform;
            var parent = transform.parent as RectTransform;
            if (root == null || parent == null || SafeArea == null || Content == null || Background == null ||
                parent.rect.width <= 0 || parent.rect.height <= 0) return;
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero; root.localScale = Vector3.one;
            var width = parent.rect.width; var height = parent.rect.height;
            var safe = HotUpdate.Utility.PlatformSafeArea.Normalized;
            var min = safe.min;
            var max = safe.max;
            SafeArea.anchorMin = min; SafeArea.anchorMax = max;
            SafeArea.offsetMin = SafeArea.offsetMax = Vector2.zero;
            var content = (RectTransform)Content.transform;
            var scale = Mathf.Min(width * (max.x - min.x) / 1080f, height * (max.y - min.y) / 1920f);
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(.5f, .5f);
            content.sizeDelta = new Vector2(1080, height * (max.y - min.y) / scale);
            content.anchoredPosition = Vector2.zero; content.localScale = new Vector3(scale, scale, 1);
            var size = Background.sprite != null ? Background.sprite.rect.size : new Vector2(512, 912);
            var rect = Background.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = size * Mathf.Max(width / size.x, height / size.y);
        }

        /// <summary>终止本面板所有动画，并恢复需要复用的基础外观。</summary>
        private void StopAnimations()
        {
            _titleTween?.Kill(); _buttonTween?.Kill();
            if (TitleLogo != null) TitleLogo.anchoredPosition = _titleOrigin;
            if (StartButton != null) StartButton.transform.localScale = Vector3.one;
        }

        /// <summary>面板隐藏时停止当前反馈动画，避免继续写入不可见 UI。</summary>
        protected override void OnHide() { UnbindAudioLabels(); StopAnimations(); }
        /// <summary>面板关闭时清理动画和本轮显示状态。</summary>
        protected override void OnClose() { UnbindAudioLabels(); StopAnimations(); mData.StartRequested = null; }
        /// <summary>面板销毁前清理动画与订阅，随后交回 QF 执行默认清理。</summary>
        protected override void OnBeforeDestroy()
        {
            StopAnimations();
            UnbindAudioLabels();
            if (StartButton != null) StartButton.onClick.RemoveListener(RequestStart);
            if (MusicToggle != null) MusicToggle.onClick.RemoveListener(ToggleMusic);
            if (SoundToggle != null) SoundToggle.onClick.RemoveListener(ToggleSound);
            base.OnBeforeDestroy();
        }
    }
}
