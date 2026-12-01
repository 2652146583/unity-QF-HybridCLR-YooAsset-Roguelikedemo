using UnityEngine;
using UnityEngine.UI;

namespace Launcher
{
    /// <summary>背景 Cover 铺满窗口，前景以竖屏设计尺寸适配设备安全区。</summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class LaunchViewportScale : MonoBehaviour
    {
        [SerializeField] private RectTransform _background;
        [SerializeField] private RectTransform _safeArea;
        [SerializeField] private RectTransform _content;
        private static readonly Vector2 DesignSize = new Vector2(1080, 1920);

        private void OnEnable() { Fit(); }
        private void LateUpdate() { Fit(); }

        public void Fit()
        {
            var root = transform as RectTransform;
            var parent = transform.parent as RectTransform;
            if (root == null || parent == null || parent.rect.width <= 0 || parent.rect.height <= 0)
                return;
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            root.localScale = Vector3.one;

            var width = parent.rect.width;
            var height = parent.rect.height;
            var safe = Screen.safeArea;
            var validSafe = Application.isPlaying && Screen.width > 0 && Screen.height > 0 &&
                safe.width > 0 && safe.height > 0;
            var min = validSafe ? new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height) : Vector2.zero;
            var max = validSafe ? new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height) : Vector2.one;
            if (_safeArea != null)
            {
                _safeArea.anchorMin = min; _safeArea.anchorMax = max;
                _safeArea.offsetMin = _safeArea.offsetMax = Vector2.zero;
            }
            if (_content != null)
            {
                var scale = Mathf.Min(width * (max.x - min.x) / DesignSize.x,
                    height * (max.y - min.y) / DesignSize.y);
                _content.anchorMin = _content.anchorMax = _content.pivot = new Vector2(.5f, .5f);
                // Keep the design width while allowing taller phones to place title/footer at the edges.
                _content.sizeDelta = new Vector2(DesignSize.x, height * (max.y - min.y) / scale);
                _content.anchoredPosition = Vector2.zero;
                _content.localScale = new Vector3(scale, scale, 1);
            }
            if (_background == null) return;
            var image = _background.GetComponent<Image>();
            var size = image != null && image.sprite != null ? image.sprite.rect.size : new Vector2(512, 912);
            var cover = Mathf.Max(width / size.x, height / size.y);
            _background.anchorMin = _background.anchorMax = _background.pivot = new Vector2(.5f, .5f);
            _background.anchoredPosition = Vector2.zero;
            _background.sizeDelta = size * cover;
        }
    }
}
