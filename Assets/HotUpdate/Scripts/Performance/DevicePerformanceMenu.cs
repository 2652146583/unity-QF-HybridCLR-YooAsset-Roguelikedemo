#if UNITY_EDITOR || DEVELOPMENT_BUILD
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using QFramework.Game;

namespace HotUpdate.Performance
{
    /// <summary>开发版测试入口，依附主界面，使用现有 UI 系统；不进入正式发布版逻辑。</summary>
    public sealed class DevicePerformanceMenu : MonoBehaviour
    {
        private MainPanel _main;
        private GameObject _dialog;
        private TMP_FontAsset _font;
        private TextMeshProUGUI _status;
        private DevicePerformanceSession _session;

        public static void Ensure(MainPanel main)
        {
            if (main.GetComponent<DevicePerformanceMenu>() != null) return;
            main.gameObject.AddComponent<DevicePerformanceMenu>().Initialize(main);
        }

        private void Initialize(MainPanel main)
        {
            _main = main;
            _font = Resources.Load<TMP_FontAsset>("DevicePerformanceFont");
            if (_font == null) { Debug.LogWarning("[性能] 缺少开发版性能字库"); enabled = false; return; }
            _session = gameObject.AddComponent<DevicePerformanceSession>();
            var entry = MakeButton("真机性能测试", (RectTransform)main.Content.transform, new Vector2(0, -850),
                () => { _dialog.SetActive(true); });
            entry.GetComponent<RectTransform>().sizeDelta = new Vector2(430, 80);
            _dialog = new GameObject("真机性能测试", typeof(RectTransform), typeof(Image));
            var root = (RectTransform)_dialog.transform; root.SetParent(main.Content.transform, false);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, .5f);
            root.sizeDelta = new Vector2(960, 900); root.anchoredPosition = new Vector2(0, -60);
            _dialog.GetComponent<Image>().color = new Color32(255, 247, 221, 255);
            Label("真机性能测试", root, new Vector2(0, 340), new Vector2(850, 70), 48);
            _status = Label(_session.Status, root, new Vector2(0, 180), new Vector2(850, 200), 32);
            MakeButton("正常演示", root, new Vector2(-230, -20), () => Preview("Normal"));
            MakeButton("压力演示", root, new Vector2(230, -20), () => Preview("Stress"));
            var run = MakeButton("自动对比", root, new Vector2(0, -150), () => _session.Run());
            var close = MakeButton("关闭返回", root, new Vector2(0, -280), () =>
            { if (!_session.Busy) { DevicePerformanceSession.ClearPreview(); _dialog.SetActive(false); } });
            _session.Changed += () => { _status.text = _session.Status; run.interactable = !_session.Busy; close.interactable = !_session.Busy; };
            _dialog.SetActive(false);
        }

        private void Preview(string name)
        {
            if (_session.Busy) return;
            DevicePerformanceSession.SetPreview(name);
            Debug.Log("[DEVICEPERF_PREVIEW] " + name + " seed=42；只替换本局内存参数，正式资产和存档规则不改写");
            _dialog.SetActive(false);
            _main.StartButton.onClick.Invoke();
        }

        private Button MakeButton(string caption, RectTransform parent, Vector2 position, UnityEngine.Events.UnityAction action)
        {
            var go = new GameObject(caption, typeof(RectTransform), typeof(Image), typeof(Button));
            var rect = (RectTransform)go.transform; rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position; rect.sizeDelta = new Vector2(400, 100);
            go.GetComponent<Image>().color = new Color32(32, 67, 151, 255);
            var button = go.GetComponent<Button>(); button.onClick.AddListener(action);
            Label(caption, rect, Vector2.zero, new Vector2(380, 80), 36).color = new Color32(255, 247, 221, 255);
            return button;
        }

        private TextMeshProUGUI Label(string caption, RectTransform parent, Vector2 position, Vector2 size, int fontSize)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            var rect = (RectTransform)go.transform; rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position; rect.sizeDelta = size;
            var label = go.GetComponent<TextMeshProUGUI>(); label.font = _font; label.fontSize = fontSize;
            label.alignment = TextAlignmentOptions.Center; label.color = new Color32(25, 43, 85, 255);
            label.text = caption; label.raycastTarget = false; return label;
        }
    }
}
#endif
