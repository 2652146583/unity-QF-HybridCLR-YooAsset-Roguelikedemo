using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HotUpdate.VFX
{
    /// <summary>独立中文演示入口：对比普通/简化两档，仅驱动表现组件，不参与正式战斗伤害结算。</summary>
    public sealed class SkillFeedbackDemo : MonoBehaviour
    {
        /// <summary>演示页主标题，同时纳入字体字符覆盖集合。</summary>
        private const string Title = "纸箱涂鸦堡垒";
        /// <summary>演示页副标题。</summary>
        private const string Subtitle = "涂鸦冲击  技能演示";
        /// <summary>技能三个阶段的中文说明。</summary>
        private const string Steps = "圈定范围  释放印章  命中爆破";
        /// <summary>普通档的效果内容说明。</summary>
        private const string NormalDescription = "纸板印章砸落，蜡笔冲击波和折纸碎屑炸开。\n命中时出现漫画反馈，保留敌人的可见轮廓。";
        /// <summary>简化档的效果取舍说明。</summary>
        private const string SimpleDescription = "保留印章下砸、冲击波和命中反馈。\n减少纸屑与放射线，适合性能较低的设备。";
        /// <summary>字体构建所需的演示文字字符集合，避免小游戏缺字。</summary>
        public const string FontCharacters = Title + Subtitle + Steps + NormalDescription + SimpleDescription +
            "0123456789.：！？倍格 普通档简化档再来一次暂停演示继续铅笔蓄力纸板下砸命中爆破收招作用范围冲击强度完整反馈轻量释放轰";
        /// <summary>独立演示使用的技能表现配置。</summary>
        public SkillFeedbackConfig Config;
        /// <summary>演示按钮与说明使用的中文字体。</summary>
        public TMP_FontAsset DemoFont;
        /// <summary>
        /// BackgroundSprite：方格纸背景图像。
        /// PrimaryButtonSprite：选中状态按钮图像。
        /// SecondaryButtonSprite：未选中状态按钮图像。
        /// PanelSprite：纸板标题底图。
        /// PlaneSprite：演示纸飞机目标图像。
        /// TankSprite：演示坦克目标图像。
        /// </summary>
        public Sprite BackgroundSprite, PrimaryButtonSprite, SecondaryButtonSprite, PanelSprite, PlaneSprite, TankSprite;
        /// <summary>是否自动重复演示完整技能流程。</summary>
        public bool AutoLoop = true;
        /// <summary>演示中创建的通用技能表现播放器。</summary>
        public SkillFeedbackPlayer Player { get; private set; }
        /// <summary>当前演示阶段标识，转换为中文后显示在页面。</summary>
        public string Phase { get; private set; }
        /// <summary>
        /// _age：本轮演示已经推进的有效秒数。
        /// _hitAge：距命中反馈开始的有效秒数，用于目标回弹。
        /// _shakeAge：距落印开始的有效秒数，用于震动衰减。
        /// </summary>
        private float _age, _hitAge = 10, _shakeAge = 10;
        /// <summary>
        /// _released：本轮是否已经触发释放阶段。
        /// _hit：本轮是否已经触发命中阶段。
        /// _paused：演示是否被玩家暂停；销毁时恢复时间倍率。
        /// </summary>
        private bool _released, _hit, _paused;
        /// <summary>
        /// _content：按竖屏设计尺寸等比缩放的内容根节点。
        /// _safe：屏幕安全区域布局节点。
        /// _arena：演示目标与技能所在节点，承载落印震动。
        /// </summary>
        private RectTransform _content, _safe, _arena;
        /// <summary>
        /// _phaseTitle：当前阶段中文标题文本。
        /// _description：当前效果档位的说明文本。
        /// _status：范围和强度参数说明文本。
        /// _quality：当前普通/简化档位文本。
        /// _pauseLabel：暂停按钮文本，切换为继续时同步更新。
        /// _normalLabel：普通档切换按钮的文本。
        /// _simpleLabel：简化档切换按钮的文本。
        /// </summary>
        private TextMeshProUGUI _phaseTitle, _description, _status, _quality, _pauseLabel, _normalLabel, _simpleLabel;
        /// <summary>三个演示目标图像，不参与正式战斗逻辑。</summary>
        private Image[] _targets;
        /// <summary>演示目标原始位置，用于命中动画复位。</summary>
        private Vector2[] _positions;
        /// <summary>
        /// _screenWidth：上次适配布局时的屏幕宽度。
        /// _screenHeight：上次适配布局时的屏幕高度。
        /// </summary>
        private int _screenWidth, _screenHeight;
        /// <summary>纸箱涂鸦 UI 共用的深墨色。</summary>
        private static readonly Color Ink = new Color32(25, 43, 85, 255);

        /// <summary>创建完整中文演示 UI、目标和通用技能播放器，并绑定重播与档位按钮。</summary>
        private void Start()
        {
            var canvasGo = new GameObject("技能演示画布", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 100;
            var scaler = canvasGo.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920); scaler.matchWidthOrHeight = .5f;
            if (FindObjectOfType<EventSystem>() == null) new GameObject("事件系统", typeof(EventSystem), typeof(StandaloneInputModule));
            var background = Image(canvasGo.transform, "方格纸背景", BackgroundSprite, Vector2.zero, new Vector2(1080, 2400));
            background.rectTransform.anchorMin = Vector2.zero; background.rectTransform.anchorMax = Vector2.one;
            background.rectTransform.offsetMin = background.rectTransform.offsetMax = Vector2.zero;
            _safe = Rect(canvasGo.transform, "安全区域", Vector2.zero, Vector2.zero);
            _content = Rect(_safe, "内容", Vector2.zero, new Vector2(1080, 1920));
            var banner = Image(_content, "纸板标题", PanelSprite, new Vector2(0, 745), new Vector2(930, 210));
            banner.type = UnityEngine.UI.Image.Type.Sliced; banner.pixelsPerUnitMultiplier = .7f;
            Label(_content, Title, new Vector2(0, 788), new Vector2(900, 80), 66);
            Label(_content, Subtitle, new Vector2(0, 710), new Vector2(900, 70), 40);
            _quality = Label(_content, "", new Vector2(0, 590), new Vector2(980, 60), 36);
            Label(_content, Steps, new Vector2(0, 515), new Vector2(980, 60), 34);
            _arena = Rect(_content, "演示战场", Vector2.zero, Vector2.zero);
            _targets = new Image[3]; _positions = new[] { new Vector2(-170, 70), new Vector2(0, 215), new Vector2(170, 70) };
            for (int i = 0; i < 3; i++)
                _targets[i] = Image(_arena, "纸片敌人" + i, i == 2 ? TankSprite : PlaneSprite,
                    _positions[i], Vector2.one * (i == 2 ? 170 : 150));
            var feedback = Rect(_arena, "涂鸦冲击", Vector2.zero, Vector2.zero);
            Player = feedback.gameObject.AddComponent<SkillFeedbackPlayer>(); Player.Config = Config; Player.Initialize();
            Player.Impact += OnImpact;
            _phaseTitle = Label(_content, "", new Vector2(0, -365), new Vector2(980, 70), 46);
            _phaseTitle.color = new Color32(202, 75, 35, 255);
            _description = Label(_content, "", new Vector2(0, -450), new Vector2(960, 110), 29);
            _status = Label(_content, "", new Vector2(0, -535), new Vector2(980, 50), 27);
            _normalLabel = Button("普通档", new Vector2(-230, -650), () => SwitchQuality(SkillEffectQuality.Normal));
            _simpleLabel = Button("简化档", new Vector2(230, -650), () => SwitchQuality(SkillEffectQuality.Simple));
            Button("再来一次", new Vector2(-230, -800), Replay);
            _pauseLabel = Button("暂停演示", new Vector2(230, -800), () =>
            { _paused = !_paused; Time.timeScale = _paused ? 0 : 1; _pauseLabel.text = _paused ? "继续演示" : "暂停演示"; });
            Fit(); Replay();
        }

        /// <summary>切换效果档位并从范围提示阶段重新演示。</summary>
        /// <param name="quality">目标普通或简化效果档位。</param>
        private void SwitchQuality(SkillEffectQuality quality) { Player.SetQuality(quality); Replay(); }
        /// <summary>重置目标与阶段计时，重新播放范围提示并刷新当前档位说明。</summary>
        public void Replay()
        {
            if (Player == null) return;
            _age = 0; _released = _hit = false; _hitAge = _shakeAge = 10; Phase = "WARNING";
            _arena.anchoredPosition = Vector2.zero;
            foreach (var target in _targets) { target.color = Color.white; target.rectTransform.localRotation = Quaternion.identity; target.rectTransform.localScale = Vector3.one; }
            Player.ShowWarning(new Vector2(0, 90), Config.PreviewRadius * 90, Config.PreviewWarningSeconds);
            bool normal = Player.Quality == SkillEffectQuality.Normal;
            _quality.text = normal ? "普通档  完整反馈" : "简化档  轻量反馈";
            _description.text = normal ? NormalDescription : SimpleDescription;
            SelectButton(_normalLabel, normal); SelectButton(_simpleLabel, !normal);
        }
        /// <summary>用按钮底图与文字色标识当前选中档位。</summary>
        /// <param name="label">需要修改选中外观的按钮文本。</param>
        /// <param name="selected">是否为当前选中档位。</param>
        private void SelectButton(TextMeshProUGUI label, bool selected)
        {
            label.color = selected ? Color.white : Ink;
            var image = label.transform.parent.GetComponent<Image>();
            image.sprite = selected ? PrimaryButtonSprite : SecondaryButtonSprite;
            image.pixelsPerUnitMultiplier = image.sprite.rect.height / 124;
        }
        /// <summary>收到落印视觉事件时重置演示战场震动计时。</summary>
        private void OnImpact() { _shakeAge = 0; }
        /// <summary>按有效时间推进提示、释放、命中和收招阶段，并播放目标回弹与震动。</summary>
        private void Update()
        {
            if (Player == null) return;
            if (_screenWidth != Screen.width || _screenHeight != Screen.height) Fit();
            float dt = Mathf.Min(Time.deltaTime, .25f);
            _age += dt; _hitAge += dt; _shakeAge += dt;
            if (!_released && _age >= Config.PreviewWarningSeconds)
            {
                _released = true; Phase = "RELEASE";
                Player.Release(new Vector2(0, 90), Config.PreviewRadius * 90, Config.PreviewImpactDelay);
            }
            if (!_hit && _age >= Config.PreviewWarningSeconds + Config.PreviewImpactDelay)
            {
                _hit = true; _hitAge = 0; Phase = "HIT";
                foreach (var target in _targets) Player.Hit(target.rectTransform.anchoredPosition);
            }
            if (_age >= Config.PreviewWarningSeconds + Config.ReleaseSeconds + .15f) Phase = "RECOVER";
            if (AutoLoop && _age >= Config.PreviewWarningSeconds + Mathf.Max(Config.ReleaseSeconds, Config.PaperSeconds) + 1.1f) Replay();
            float hit = Mathf.Clamp01(_hitAge / .35f);
            for (int i = 0; i < _targets.Length; i++)
            {
                var target = _targets[i]; float kick = Mathf.Sin(hit * Mathf.PI) * (1 - hit);
                target.rectTransform.anchoredPosition = _positions[i] + new Vector2((i - 1) * 42, 24) * kick;
                target.rectTransform.localScale = new Vector3(1 + kick * .3f, 1 - kick * .2f, 1);
                target.rectTransform.localRotation = Quaternion.Euler(0, 0, (i % 2 == 0 ? 16 : -16) * kick);
                target.color = Color.Lerp(new Color(1, .5f, .3f), Color.white, Mathf.Clamp01(hit * 3));
            }
            float strength = Config.ImpactPunch * Config.Intensity * (Player.Quality == SkillEffectQuality.Simple ? .35f : 1);
            float fade = Mathf.Clamp01(1 - _shakeAge / .18f);
            _arena.anchoredPosition = new Vector2(Mathf.Sin(_shakeAge * 123), Mathf.Cos(_shakeAge * 99)) * (strength * fade);
            _phaseTitle.text = Phase == "WARNING" ? "铅笔蓄力，圈定范围" : Phase == "RELEASE" ? "纸板印章，下砸！" : Phase == "HIT" ? "命中！涂鸦爆破" : "收招，再来一次？";
            _status.text = "作用范围：" + Config.PreviewRadius.ToString("0.0") + " 格，冲击强度：" + Config.Intensity.ToString("0.0") + " 倍";
        }
        /// <summary>按竖屏设计尺寸和安全区域等比缩放演示内容。</summary>
        private void Fit()
        {
            _screenWidth = Screen.width; _screenHeight = Screen.height;
            var safe = Screen.safeArea;
            _safe.anchorMin = new Vector2(safe.xMin / Mathf.Max(1, Screen.width), safe.yMin / Mathf.Max(1, Screen.height));
            _safe.anchorMax = new Vector2(safe.xMax / Mathf.Max(1, Screen.width), safe.yMax / Mathf.Max(1, Screen.height));
            _safe.offsetMin = _safe.offsetMax = Vector2.zero;
            var size = ((RectTransform)_safe.parent).rect.size;
            float scale = Mathf.Min(size.x * (_safe.anchorMax.x - _safe.anchorMin.x) / 1080, size.y * (_safe.anchorMax.y - _safe.anchorMin.y) / 1920);
            _content.localScale = Vector3.one * scale;
        }
        /// <summary>创建居中锚点的 UI 布局节点并设置位置与尺寸。</summary>
        /// <param name="parent">新建 UI 节点的父级。</param>
        /// <param name="name">显示名称或创建节点的名称。</param>
        /// <param name="position">父级 UI 内的锚点位置，单位为内容像素。</param>
        /// <param name="size">UI 节点的宽高，单位为内容像素。</param>
        private static RectTransform Rect(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.layer = 5;
            var rect = (RectTransform)go.transform; rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position; rect.sizeDelta = size; return rect;
        }
        /// <summary>创建不拦截输入的演示图像。</summary>
        /// <param name="parent">新建 UI 节点的父级。</param>
        /// <param name="name">显示名称或创建节点的名称。</param>
        /// <param name="sprite">需要显示的图像资源。</param>
        /// <param name="position">父级 UI 内的锚点位置，单位为内容像素。</param>
        /// <param name="size">UI 节点的宽高，单位为内容像素。</param>
        private static Image Image(Transform parent, string name, Sprite sprite, Vector2 position, Vector2 size)
        {
            var image = Rect(parent, name, position, size).gameObject.AddComponent<Image>();
            image.sprite = sprite; image.raycastTarget = false; return image;
        }
        /// <summary>使用中文字体创建居中的演示说明文本。</summary>
        /// <param name="parent">新建 UI 节点的父级。</param>
        /// <param name="text">按钮或说明需要显示的中文文字。</param>
        /// <param name="position">父级 UI 内的锚点位置，单位为内容像素。</param>
        /// <param name="size">UI 节点的宽高，单位为内容像素。</param>
        /// <param name="fontSize">文字字号。</param>
        private TextMeshProUGUI Label(Transform parent, string text, Vector2 position, Vector2 size, int fontSize)
        {
            var label = Rect(parent, text.Length > 0 ? text : "说明", position, size).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = DemoFont; label.fontSize = fontSize; label.text = text; label.alignment = TextAlignmentOptions.Center;
            label.color = Ink; label.raycastTarget = false; label.enableWordWrapping = false; return label;
        }
        /// <summary>创建带手绘底图的中文按钮，并绑定点击回调。</summary>
        /// <param name="text">按钮或说明需要显示的中文文字。</param>
        /// <param name="position">父级 UI 内的锚点位置，单位为内容像素。</param>
        /// <param name="action">按钮点击时执行的回调。</param>
        private TextMeshProUGUI Button(string text, Vector2 position, UnityEngine.Events.UnityAction action)
        {
            var image = Image(_content, text, SecondaryButtonSprite, position, new Vector2(410, 124));
            image.type = UnityEngine.UI.Image.Type.Sliced; image.raycastTarget = true;
            image.pixelsPerUnitMultiplier = image.sprite.rect.height / 124;
            var button = image.gameObject.AddComponent<Button>(); button.targetGraphic = image; button.onClick.AddListener(action);
            return Label(image.transform, text, Vector2.zero, new Vector2(400, 120), 42);
        }
        /// <summary>注销落印事件，并在演示暂停时恢复正常时间倍率。</summary>
        private void OnDestroy()
        {
            if (Player != null) Player.Impact -= OnImpact;
            if (_paused) Time.timeScale = 1;
        }
    }
}
