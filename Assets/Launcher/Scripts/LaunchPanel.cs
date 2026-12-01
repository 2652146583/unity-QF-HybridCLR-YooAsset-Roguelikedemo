using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using QFramework;
using UnityEngine;
using UnityEngine.UI;

namespace Launcher
{
    /// <summary>AOT 加载视图。组件引用由 QF Bind 生成的 Designer 文件维护。</summary>
    [DisallowMultipleComponent]
    public partial class LaunchPanel : ViewController
    {
        [Tooltip("仅编辑器预览，正式启动场景与预制体关闭此项。")]
        [SerializeField] private bool _previewInEditor;

        public event Action RetryRequested;
        public float DisplayedProgress => _displayedProgress;
        public bool IsPreview => _previewInEditor;
        private float _displayedProgress;
        private Tween _progressTween, _introTween, _emberTween, _titleTween;
        private Sprite _ownedBackground;
        private Vector2 _titleOrigin;
#if UNITY_EDITOR
        private CancellationTokenSource _previewCts;
#endif
        private static readonly Color Ink = new Color32(25, 43, 85, 255);
        private static readonly Color MutedInk = new Color32(82, 92, 112, 255);

        private void Awake()
        {
            if (Background == null || StatusText == null || DetailText == null ||
                PercentText == null || BarFill == null || RetryButton == null ||
                ProgressInterior == null || ProgressClip == null)
            {
                Debug.LogError("[LaunchPanel] QF Bind 引用不完整，请重新构建加载面板。", this);
                enabled = false;
                return;
            }
            RetryButton.onClick.AddListener(OnRetry);
            ApplyProgress(0);
        }

        private void OnEnable()
        {
            if (Content != null)
            {
                Content.alpha = 0;
                _introTween = Content.DOFade(1, .45f).SetUpdate(true);
            }
            if (Ember != null)
                _emberTween = Ember.DOFade(.35f, .8f).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
            if (TitleLogo != null)
            {
                _titleOrigin = TitleLogo.anchoredPosition;
                _titleTween = TitleLogo.DOAnchorPosY(_titleOrigin.y + 6, 1.6f)
                    .SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetUpdate(true);
            }
        }

        private void Start()
        {
#if UNITY_EDITOR
            if (_previewInEditor) StartPreview();
#endif
        }

        public void SetStatus(string status)
        {
            if (StatusText != null) { StatusText.text = status; StatusText.color = Ink; }
            if (DetailText != null) DetailText.color = MutedInk;
            if (RetryButton != null) RetryButton.gameObject.SetActive(false);
            if (BarFill != null) BarFill.color = Color.white;
        }

        public void SetDetail(string stage)
        {
            if (DetailText == null) return;
            if (!string.IsNullOrEmpty(stage) && stage.Contains("下载"))
            {
                SetStatus("正在补齐堡垒物资");
                DetailText.text = "首次准备可能需要一点时间。";
            }
            else if (!string.IsNullOrEmpty(stage) && (stage.Contains("版本") || stage.Contains("清单")))
            {
                SetStatus("正在检查堡垒物资");
                DetailText.text = "马上就能出发啦！";
            }
            else
                DetailText.text = "小小纸箱，也能守住大阵仗。";
        }

        public void SetProgress(float value)
        {
            value = Mathf.Clamp01(value);
            _progressTween?.Kill();
            if (!Application.isPlaying || !isActiveAndEnabled) { ApplyProgress(value); return; }
            _progressTween = DOTween.To(() => _displayedProgress, ApplyProgress, value, .3f)
                .SetEase(Ease.OutCubic).SetUpdate(true);
        }

        private void ApplyProgress(float value)
        {
            _displayedProgress = value;
            if (ProgressClip != null)
                ProgressClip.anchorMax = new Vector2(value, 1);
            if (BarFill != null && ProgressInterior != null)
                BarFill.rectTransform.sizeDelta = new Vector2(ProgressInterior.rect.width, 0);
            if (PercentText != null) PercentText.text = Mathf.RoundToInt(value * 100) + "%";
            if (Ember != null)
            {
                var rect = (RectTransform)Ember.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(value, .5f);
                rect.anchoredPosition = Vector2.zero;
                Ember.gameObject.SetActive(value > .01f);
            }
        }

        public void ShowError(string error)
        {
#if UNITY_EDITOR
            CancelPreview();
#endif
            _progressTween?.Kill();
            if (StatusText != null) StatusText.text = "堡垒准备遇到问题";
            if (DetailText != null) DetailText.text = "连接未能完成，请检查网络后重试。";
            if (BarFill != null) BarFill.color = new Color32(255, 100, 94, 255);
            if (RetryButton != null) RetryButton.gameObject.SetActive(true);
        }

        private void OnRetry()
        {
#if UNITY_EDITOR
            if (_previewInEditor) { StartPreview(); return; }
#endif
            RetryRequested?.Invoke();
        }

        public void SetBackground(UnityEngine.Object asset)
        {
            if (Background == null || asset == null) return;
            var sprite = asset as Sprite;
            if (sprite == null && asset is Texture2D texture)
            {
                if (_ownedBackground != null) Destroy(_ownedBackground);
                _ownedBackground = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                    new Vector2(.5f, .5f));
                sprite = _ownedBackground;
            }
            if (sprite != null) { Background.sprite = sprite; Background.color = Color.white; }
        }

#if UNITY_EDITOR
        private void StartPreview()
        {
            CancelPreview();
            _previewCts = CancellationTokenSource.CreateLinkedTokenSource(this.GetCancellationTokenOnDestroy());
            PreviewAsync(_previewCts.Token).Forget();
        }

        private void CancelPreview()
        {
            if (_previewCts == null) return;
            _previewCts.Cancel();
            _previewCts.Dispose();
            _previewCts = null;
        }

        private async UniTaskVoid PreviewAsync(CancellationToken token)
        {
            try
            {
                SetStatus("正在整理小小堡垒"); SetDetail(null); SetProgress(0);
                await UniTask.Delay(650, ignoreTimeScale: true, cancellationToken: token);
                SetProgress(.18f);
                await UniTask.Delay(1000, ignoreTimeScale: true, cancellationToken: token);
                SetStatus("正在检查堡垒物资"); SetProgress(.46f);
                await UniTask.Delay(1200, ignoreTimeScale: true, cancellationToken: token);
                SetStatus("正在给蜡笔装填"); SetProgress(.78f);
                await UniTask.Delay(1200, ignoreTimeScale: true, cancellationToken: token);
                SetProgress(1); SetStatus("堡垒准备就绪");
                DetailText.text = "守住你的纸箱堡垒！";
            }
            catch (OperationCanceledException) { }
        }
#endif
        private void OnDisable()
        {
#if UNITY_EDITOR
            CancelPreview();
#endif
            _progressTween?.Kill(); _introTween?.Kill(); _emberTween?.Kill(); _titleTween?.Kill();
            if (Content != null) Content.alpha = 1;
            if (TitleLogo != null) TitleLogo.anchoredPosition = _titleOrigin;
        }

        private void OnDestroy()
        {
            if (RetryButton != null) RetryButton.onClick.RemoveListener(OnRetry);
            if (_ownedBackground != null) Destroy(_ownedBackground);
        }
    }
}
