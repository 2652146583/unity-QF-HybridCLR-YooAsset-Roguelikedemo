using System;
using DG.Tweening;
using UnityEngine;

namespace QFramework.Game
{
    /// <summary>已确定的单局结果与重开/返回回调。</summary>
    public class GameEndPanelData : UIPanelData
    {
        /// <summary>已由战斗系统判定的本局胜负。</summary>
        public bool Won;
        /// <summary>本局最终分数。</summary>
        public int Score;
        /// <summary>根控制器处理存档后传入的最高分。</summary>
        public int BestScore;
        /// <summary>本局有效生存秒数。</summary>
        public float SurvivedSeconds;
        /// <summary>是否显示打破最高分的提示。</summary>
        public bool IsNewRecord;
        /// <summary>玩家点击重开后的回调。</summary>
        public Action RetryRequested;
        /// <summary>玩家点击返回主界面后的回调。</summary>
        public Action HomeRequested;
    }

    /// <summary>展示已经确定的单局结果；重开和回主界面只调用数据中的回调，不自行保存分数或切场景。</summary>
    [ExecuteAlways]
    public partial class GameEndPanel : UIPanel
    {
        /// <summary>胜利时显示的手绘图标。</summary>
        [SerializeField] private Sprite _victoryIcon;
        /// <summary>失败时显示的手绘图标。</summary>
        [SerializeField] private Sprite _defeatIcon;
        /// <summary>
        /// _fade：结算内容淡入动画。
        /// _scale：结算卡片弹出缩放动画。
        /// _scoreTween：分数从零滚动到结果的动画。
        /// _iconTween：结果图标的轻量回弹动画。
        /// </summary>
        private Tween _fade, _scale, _scoreTween, _iconTween;
        /// <summary>纸箱涂鸦风格的深色文字颜色。</summary>
        private static readonly Color Ink = new Color32(25, 43, 85, 255);

        /// <summary>校验结算绑定引用，并一次性绑定重开与返回按钮。</summary>
        /// <param name="uiData">QF 打开面板时传入的业务数据。</param>
        protected override void OnInit(IUIData uiData = null)
        {
            mData = uiData as GameEndPanelData ?? new GameEndPanelData();
            if (RetryButton == null || HomeButton == null || ScoreText == null || TitleText == null)
                throw new InvalidOperationException("GameEndPanel 的 QF Bind 引用未完成。");
            RetryButton.onClick.AddListener(Retry);
            HomeButton.onClick.AddListener(Home);
        }

        /// <summary>根据已确定的结果设置中文文案、图标、分数和新纪录标识。</summary>
        /// <param name="uiData">QF 打开面板时传入的业务数据。</param>
        protected override void OnOpen(IUIData uiData = null)
        {
            StopAnimations();
            if (uiData is GameEndPanelData data) mData = data;
            var score = Mathf.Max(0, mData.Score);
            TitleText.text = mData.Won ? "守点成功" : "基地失守";
            TitleText.color = mData.Won ? Ink : new Color32(198, 66, 52, 255);
            SubtitleText.text = mData.Won ? "纸箱虽小，守住了大阵仗。" : "这次差一点，再来守一回。";
            ResultIcon.sprite = mData.Won ? _victoryIcon : _defeatIcon;
            ScoreText.text = score.ToString("N0");
            BestScoreText.text = "最高分 " + Mathf.Max(score, mData.BestScore).ToString("N0");
            SurvivedText.text = "坚持 " + Mathf.CeilToInt(Mathf.Max(0, mData.SurvivedSeconds)) + " 秒";
            NewRecord.gameObject.SetActive(mData.IsNewRecord);
            RetryLabel.text = mData.Won ? "再守一局" : "重新开始";
            Content.alpha = 1;
            ResultCard.localScale = Vector3.one;
            FitLayout();
        }

        /// <summary>在战斗时间冻结时使用真实时间播放卡片、图标和分数入场动画。</summary>
        protected override void OnShow()
        {
            FitLayout();
            Content.alpha = 0;
            _fade = Content.DOFade(1, .2f).SetUpdate(true);
            ResultCard.localScale = Vector3.one * .94f;
            _scale = ResultCard.DOScale(1, .3f).SetEase(Ease.OutBack).SetUpdate(true);
            ResultIcon.transform.localScale = Vector3.one;
            _iconTween = ResultIcon.transform.DOPunchScale(new Vector3(.1f, .1f, 0), .45f, 5, .5f).SetUpdate(true);
            var displayed = 0;
            _scoreTween = DOTween.To(() => displayed, value =>
            {
                displayed = value;
                ScoreText.text = value.ToString("N0");
            }, Mathf.Max(0, mData.Score), .55f).SetEase(Ease.OutCubic).SetUpdate(true)
                .OnComplete(() => { if (ScoreText != null) ScoreText.text = Mathf.Max(0, mData.Score).ToString("N0"); });
        }

        /// <summary>派发重开请求，由根控制器重建本局状态。</summary>
        private void Retry() { mData.RetryRequested?.Invoke(); }
        /// <summary>派发返回主界面请求。</summary>
        private void Home() { mData.HomeRequested?.Invoke(); }
        /// <summary>在本帧布局与状态更新后刷新显示，兼容屏幕尺寸变化。</summary>
        private void LateUpdate() { FitLayout(); }

        /// <summary>按屏幕安全区域与 1080×1920 设计尺寸等比适配内容，背景铺满。</summary>
        public void FitLayout()
        {
            var root = transform as RectTransform;
            var parent = transform.parent as RectTransform;
            if (parent == null || SafeArea == null || Content == null || Backdrop == null ||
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
            var scale = Mathf.Min(width * (max.x - min.x) / 1080, height * (max.y - min.y) / 1920);
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(.5f, .5f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(1080, height * (max.y - min.y) / scale);
            content.localScale = new Vector3(scale, scale, 1);
            var size = Backdrop.sprite != null ? Backdrop.sprite.rect.size : new Vector2(512, 912);
            var rect = Backdrop.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = size * Mathf.Max(width / size.x, height / size.y);
        }

        /// <summary>终止本面板所有动画，并恢复需要复用的基础外观。</summary>
        private void StopAnimations()
        {
            _fade?.Kill(); _scale?.Kill(); _scoreTween?.Kill(); _iconTween?.Kill();
            if (Content != null) Content.alpha = 1;
            if (ResultCard != null) ResultCard.localScale = Vector3.one;
            if (ResultIcon != null) ResultIcon.transform.localScale = Vector3.one;
        }

        /// <summary>面板隐藏时停止当前反馈动画，避免继续写入不可见 UI。</summary>
        protected override void OnHide() { StopAnimations(); }
        /// <summary>面板关闭时清理动画和本轮显示状态。</summary>
        protected override void OnClose() { StopAnimations(); }
        /// <summary>面板销毁前清理动画与订阅，随后交回 QF 执行默认清理。</summary>
        protected override void OnBeforeDestroy()
        {
            StopAnimations();
            if (RetryButton != null) RetryButton.onClick.RemoveListener(Retry);
            if (HomeButton != null) HomeButton.onClick.RemoveListener(Home);
            base.OnBeforeDestroy();
        }
    }
}
