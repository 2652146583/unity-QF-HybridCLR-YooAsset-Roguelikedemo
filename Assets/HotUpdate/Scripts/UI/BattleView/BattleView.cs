using System;
using DG.Tweening;
using HotUpdate;
using HotUpdate.Battle;
using UnityEngine;
using UnityEngine.UI;

namespace QFramework.Game
{
    /// <summary>战场面板的 QF 打开数据占位，当前无需额外参数。</summary>
    public class BattleViewData : UIPanelData { }

    /// <summary>战斗表现层。QF 事件触发反馈，读取 Model 摆放对象，不修改战斗规则。</summary>
    public partial class BattleView : UIPanel, IController
    {
        /// <summary>由战场面板依赖加载的战斗配置资产；开局由系统复制。</summary>
        [Header("随面板由 YooAsset 加载的配置依赖")]
        public BattleConfig ConfigAsset;
        /// <summary>
        /// PlaneSprite：纸飞机敌人图像。
        /// TankSprite：橡皮坦克敌人图像。
        /// BaseIntactSprite：基地正常状态图像。
        /// BaseDamagedSprite：基地低生命状态图像。
        /// </summary>
        [Header("共用低分辨率图集")]
        public Sprite PlaneSprite, TankSprite, BaseIntactSprite, BaseDamagedSprite;
        /// <summary>
        /// BulletSprite：双方弹丸共用图像，敌弹通过着色区分。
        /// MuzzleSprite：开火瞬间的枪口反馈图像。
        /// HitSprite：普通命中反馈图像。
        /// DeathSprite：敌人被消灭时的纸片爆散图像。
        /// SplatSprite：溅射颜料反馈图像。
        /// RingSprite：范围圈备用图像，保留预制体资源引用。
        /// </summary>
        public Sprite BulletSprite, MuzzleSprite, HitSprite, DeathSprite, SplatSprite, RingSprite;
        /// <summary>只读战斗状态，表现层不直接改写规则。</summary>
        private IBattleModel _model;
        /// <summary>战斗反馈事件订阅，销毁时注销。</summary>
        private IUnRegister _visualSubscription;
        /// <summary>预热后的敌人图像与血条槽位，跨局复用。</summary>
        private EnemySlot[] _enemies;
        /// <summary>预热后的弹丸图像池。</summary>
        private Image[] _bullets;
        /// <summary>普通射击、受击、死亡等短效果槽位池。</summary>
        private EffectSlot[] _effects;
        /// <summary>每个战场逻辑单位映射的内容像素数，由布局计算。</summary>
        private float _units = 90;
        /// <summary>
        /// _baseTween：基地受击的缩放反馈。
        /// _turretTween：炮塔开火的缩放反馈。
        /// _impactTween：技能落印时战场轻微震动反馈。
        /// </summary>
        private Tween _baseTween, _turretTween, _impactTween;
        /// <summary>
        /// _layoutWidth：上次布局时的屏幕像素宽度，用于检测尺寸变化。
        /// _layoutHeight：上次布局时的屏幕像素高度。
        /// </summary>
        private int _layoutWidth, _layoutHeight;
        /// <summary>上次布局时的屏幕安全区域。</summary>
        private Rect _safeRect;

        /// <summary>预热敌人表现槽位，复用主体与血条图像。</summary>
        private sealed class EnemySlot
        {
            /// <summary>
            /// Image：敌人主体图像。
            /// Bar：随实际生命比例改变宽度的血条。
            /// Rail：血条底板，仅受伤时显示。
            /// </summary>
            public Image Image, Bar, Rail;
            /// <summary>该槽位最近关联的逻辑敌人编号。</summary>
            public int Id;
        }
        /// <summary>短视觉反馈槽位，复用图像和动画占用状态。</summary>
        private sealed class EffectSlot
        {
            /// <summary>可复用的短反馈图像。</summary>
            public Image Image;
            /// <summary>当前槽位的缩放与淡出动画。</summary>
            public Tween Tween;
            /// <summary>槽位是否正被某个反馈占用。</summary>
            public bool Busy;
        }

        /// <summary>校验引用并一次性预热敌人、弹丸和反馈图像，绑定表现事件。</summary>
        /// <param name="uiData">QF 打开面板时传入的业务数据。</param>
        protected override void OnInit(IUIData uiData = null)
        {
            mData = uiData as BattleViewData ?? new BattleViewData();
            if (ConfigAsset == null || Actors == null || Effects == null || PlaneSprite == null || SkillFeedback == null)
                throw new InvalidOperationException("BattleView 的配置或 QF Bind 引用缺失，请重新构建战斗表现。");
            _model = this.GetModel<IBattleModel>();
            // 一次预热至配置允许的最大容量，连玩多局复用，射击与死亡不 Instantiate/Destroy。
            _enemies = new EnemySlot[100];
            for (int i = 0; i < _enemies.Length; i++)
            {
                var image = MakeImage(Actors, "Enemy_" + i, PlaneSprite);
                var rail = MakeImage(image.transform, "HealthRail", null);
                rail.color = new Color32(25, 43, 85, 210);
                rail.rectTransform.sizeDelta = new Vector2(72, 10);
                rail.rectTransform.anchoredPosition = new Vector2(0, 57);
                var bar = MakeImage(rail.transform, "Health", null);
                bar.color = new Color32(110, 219, 145, 255);
                bar.rectTransform.pivot = new Vector2(0, .5f);
                bar.rectTransform.anchoredPosition = new Vector2(-34, 0);
                bar.rectTransform.sizeDelta = new Vector2(68, 6);
                _enemies[i] = new EnemySlot { Image = image, Rail = rail, Bar = bar };
                image.gameObject.SetActive(false);
            }
            _bullets = new Image[256];
            for (int i = 0; i < _bullets.Length; i++)
            { _bullets[i] = MakeImage(Projectiles, "Projectile_" + i, BulletSprite); _bullets[i].gameObject.SetActive(false); }
            _effects = new EffectSlot[48];
            for (int i = 0; i < _effects.Length; i++)
            {
                var image = MakeImage(Effects, "Effect_" + i, HitSprite); image.gameObject.SetActive(false);
                _effects[i] = new EffectSlot { Image = image };
            }
            _visualSubscription = this.RegisterEvent<BattleVisualEvent>(OnVisual);
            SkillFeedback.Initialize();
            SkillFeedback.Impact += OnSkillImpact;
            FitLayout();
        }

        /// <summary>清空上一局残留反馈并恢复基地图像，不修改战斗模型。</summary>
        /// <param name="uiData">QF 打开面板时传入的业务数据。</param>
        protected override void OnOpen(IUIData uiData = null)
        {
            if (uiData is BattleViewData data) mData = data;
            ClearPresentation(); FitLayout(); BaseImage.sprite = BaseIntactSprite;
        }
        /// <summary>战场显示时重新适配屏幕安全区域与逻辑坐标映射。</summary>
        protected override void OnShow() { FitLayout(); }

        /// <summary>读取模型更新敌人、弹丸、血条及炮塔朝向，敌人摆动跟随有效战斗时间。</summary>
        private void LateUpdate()
        {
            if (_model == null) return;
            if (_layoutWidth != Screen.width || _layoutHeight != Screen.height || _safeRect != HotUpdate.Utility.PlatformSafeArea.Normalized) FitLayout();
            var c = _model.Config;
            if (c == null) return;
            // 使用模型有效时间驱动敌人摆动，暂停与选卡时外观同步冻结。
            var time = _model.Elapsed;
            for (int i = 0; i < _enemies.Length; i++)
            {
                var slot = _enemies[i]; bool active = i < _model.Enemies.Count;
                if (slot.Image.gameObject.activeSelf != active) slot.Image.gameObject.SetActive(active);
                if (!active) continue;
                var enemy = _model.Enemies[i]; slot.Id = enemy.Id;
                slot.Image.sprite = enemy.IsTank ? TankSprite : PlaneSprite;
                var rect = slot.Image.rectTransform;
                // 按敌人编号错开摆动相位，并让坦克与飞机具有不同节奏。
                float phase = time * (enemy.IsTank ? 8 : 13) + enemy.Id * 2.37f;
                rect.anchoredPosition = Map(enemy.Position) + new Vector2(Mathf.Sin(phase) * (enemy.IsTank ? 2 : 5), 0);
                rect.sizeDelta = Vector2.one * (enemy.IsTank ? 156 : 132);
                rect.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(phase) * (enemy.IsTank ? 3 : 9));
                rect.localScale = new Vector3(1 + Mathf.Sin(phase) * .035f, 1 - Mathf.Sin(phase) * .035f, 1);
                // 后半局纸片颜色加深，血条使用出生时的生命上限。
                slot.Image.color=Color.Lerp(Color.white,new Color(1,.67f,.5f,1),Mathf.Clamp01((enemy.MaxHealth/(float)enemy.Definition.Health-1)/2));
                // 血条仅在受伤后显示，比例使用出生时的实际生命上限。
                bool damaged = enemy.Health < enemy.MaxHealth;
                slot.Rail.gameObject.SetActive(damaged);
                if (damaged) slot.Bar.rectTransform.sizeDelta = new Vector2(68f * enemy.Health / enemy.MaxHealth, 6);
            }
            for (int i = 0; i < _bullets.Length; i++)
            {
                var image = _bullets[i]; bool active = i < _model.Projectiles.Count;
                if (image.gameObject.activeSelf != active) image.gameObject.SetActive(active);
                if (!active) continue;
                var bullet = _model.Projectiles[i]; var rect = image.rectTransform;
                rect.anchoredPosition = Map(bullet.Position);
                rect.sizeDelta = bullet.Hostile ? new Vector2(40, 68) : new Vector2(28, 58);
                rect.localRotation = Quaternion.Euler(0, 0, Angle(bullet.Direction));
                image.color = bullet.Hostile ? new Color32(255, 122, 110, 255) : Color.white;
            }
            TurretImage.rectTransform.localRotation = Quaternion.Euler(0, 0, Angle(_model.TurretDirection));
            BaseImage.sprite = _model.Health.Value <= _model.MaxHealth * .35f ? BaseDamagedSprite : BaseIntactSprite;
        }

        /// <summary>将方向向量换算为朝上图像需要的平面旋转角度，单位为度。</summary>
        /// <param name="direction">图像需要朝向的二维方向向量。</param>
        private static float Angle(Vector2 direction) => Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90;
        /// <summary>将战场逻辑点换算为内容区像素坐标，基地位于内容底部上方。</summary>
        /// <param name="point">待映射的战场逻辑坐标。</param>
        private Vector2 Map(Vector2 point) => new Vector2(point.x * _units, -Content.rect.height * .5f + 350 + point.y * _units);

        /// <summary>把规则事件映射为普通反馈、炮塔/基地回弹或通用技能表现。</summary>
        /// <param name="e">由战斗系统广播的表现事件。</param>
        private void OnVisual(BattleVisualEvent e)
        {
            if (!gameObject.activeInHierarchy) return;
            switch (e.Kind)
            {
                case BattleEffect.TurretShot:
                    PlayEffect(MuzzleSprite, e.Position + _model.TurretDirection * .65f, 76, .12f, Angle(_model.TurretDirection));
                    _turretTween?.Kill(); TurretImage.transform.localScale = Vector3.one;
                    _turretTween = TurretImage.transform.DOPunchScale(new Vector3(.08f, -.08f, 0), .13f, 3);
                    break;
                case BattleEffect.EnemyShot: PlayEffect(MuzzleSprite, e.Position, 60, .16f); break;
                case BattleEffect.Hit: PlayEffect(HitSprite, e.Position, 84, .2f); break;
                case BattleEffect.Death: PlayEffect(DeathSprite, e.Position, 136 * e.Size, .42f, e.Position.x * 17); break;
                case BattleEffect.BaseHit:
                    PlayEffect(HitSprite, Vector2.zero, 145, .22f);
                    _baseTween?.Kill(); BaseImage.transform.localScale = Vector3.one;
                    _baseTween = BaseImage.transform.DOPunchScale(new Vector3(.035f, -.035f, 0), .2f, 4);
                    break;
                case BattleEffect.SkillWarning: SkillFeedback.ShowWarning(Map(e.Position), e.Size * _units, e.Duration); break;
                case BattleEffect.Skill: SkillFeedback.Release(Map(e.Position), e.Size * _units, e.Duration); break;
                case BattleEffect.SkillHit: SkillFeedback.Hit(Map(e.Position)); break;
                case BattleEffect.Splash: PlayEffect(SplatSprite,e.Position,e.Size*2*_units,.26f,0,.55f);break;
            }
        }

        /// <summary>从有限槽位池播放一次缩放淡出反馈；没有空槽位时跳过。</summary>
        /// <param name="sprite">需要显示的图像资源。</param>
        /// <param name="position">父级 UI 内的锚点位置，单位为内容像素。</param>
        /// <param name="size">图形基础尺寸，单位为内容像素。</param>
        /// <param name="duration">本阶段持续时间，单位为秒。</param>
        /// <param name="angle">初始平面旋转角度，单位为度。</param>
        /// <param name="startScale">反馈开始时的缩放倍率。</param>
        private void PlayEffect(Sprite sprite, Vector2 position, float size, float duration, float angle = 0, float startScale = .8f)
        {
            // 从有限图像池选择空闲槽位，池满时跳过装饰反馈以控制开销。
            EffectSlot slot = null;
            foreach (var item in _effects) if (!item.Busy) { slot = item; break; }
            if (slot == null) return;
            slot.Busy = true;
            var image = slot.Image; image.sprite = sprite; image.color = Color.white; image.gameObject.SetActive(true);
            var rect = image.rectTransform; rect.anchoredPosition = Map(position); rect.sizeDelta = Vector2.one * size;
            rect.localRotation = Quaternion.Euler(0, 0, angle); rect.localScale = Vector3.one * startScale;
            slot.Tween = DOTween.Sequence().Join(rect.DOScale(1.08f, duration).SetEase(Ease.OutQuad))
                .Join(image.DOFade(0, duration)).OnComplete(() => { slot.Busy = false; image.gameObject.SetActive(false); });
        }

        /// <summary>等比适配安全区域并计算逻辑单位像素比例，保持基地与出生线可见。</summary>
        public void FitLayout()
        {
            if (!(transform.parent is RectTransform parent) || SafeArea == null || Content == null) return;
            var root = (RectTransform)transform; root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero; root.localScale = Vector3.one;
            var safe = HotUpdate.Utility.PlatformSafeArea.Normalized;
            SafeArea.anchorMin = safe.min;
            SafeArea.anchorMax = safe.max;
            SafeArea.offsetMin = SafeArea.offsetMax = Vector2.zero;
            float width = parent.rect.width * (SafeArea.anchorMax.x - SafeArea.anchorMin.x);
            float height = parent.rect.height * (SafeArea.anchorMax.y - SafeArea.anchorMin.y);
            if (width <= 0 || height <= 0) return;
            // 统一缩放内容，保留竖屏设计比例；更高屏幕增加逻辑内容高度。
            float scale = Mathf.Min(width / 1080, height / 1920);
            Content.anchorMin = Content.anchorMax = Content.pivot = new Vector2(.5f, .5f);
            Content.anchoredPosition = Vector2.zero; Content.sizeDelta = new Vector2(1080, height / scale);
            Content.localScale = new Vector3(scale, scale, 1);
            var c = _model?.Config ?? ConfigAsset?.Settings;
            _units = Mathf.Min(990 / (2 * (c?.HalfWidth ?? 4.4f) + 1), (Content.rect.height - 620) / (c?.SpawnY ?? 14));
            BaseImage.rectTransform.anchoredPosition = Map(Vector2.zero) + new Vector2(0, -45);
            MountImage.rectTransform.anchoredPosition = TurretImage.rectTransform.anchoredPosition = Map(BattleSystem.TurretPosition);
            var size = Background.sprite.rect.size;
            Background.rectTransform.sizeDelta = size * Mathf.Max(parent.rect.width / size.x, parent.rect.height / size.y);
            _layoutWidth = Screen.width; _layoutHeight = Screen.height; _safeRect = safe;
        }

        /// <summary>在指定父节点创建不拦截输入的图像，供预热表现池使用。</summary>
        /// <param name="parent">新建 UI 节点的父级。</param>
        /// <param name="objectName">新建节点名称，仅用于层级识别。</param>
        /// <param name="sprite">需要显示的图像资源。</param>
        private static Image MakeImage(Transform parent, string objectName, Sprite sprite)
        {
            var go = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.layer = 5; var rect = (RectTransform)go.transform; rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            var image = go.GetComponent<Image>(); image.sprite = sprite; image.raycastTarget = false;
            return image;
        }

        /// <summary>终止反馈并隐藏所有池中图像，供隐藏、重开和销毁共用。</summary>
        private void ClearPresentation()
        {
            if (SkillFeedback != null) SkillFeedback.Clear();
            _baseTween?.Kill(); _turretTween?.Kill(); _impactTween?.Kill();
            if (Content != null) Content.anchoredPosition = Vector2.zero;
            BaseImage.transform.localScale = TurretImage.transform.localScale = Vector3.one;
            if (_enemies != null) foreach (var slot in _enemies) slot.Image.gameObject.SetActive(false);
            if (_bullets != null) foreach (var image in _bullets) image.gameObject.SetActive(false);
            if (_effects != null) foreach (var slot in _effects)
            { slot.Tween?.Kill(); slot.Busy = false; slot.Image.gameObject.SetActive(false); }
        }
        /// <summary>面板隐藏时停止当前反馈动画，避免继续写入不可见 UI。</summary>
        protected override void OnHide() { ClearPresentation(); }
        /// <summary>面板关闭时清理动画和本轮显示状态。</summary>
        protected override void OnClose() { ClearPresentation(); }
        /// <summary>面板销毁前清理动画与订阅，随后交回 QF 执行默认清理。</summary>
        protected override void OnBeforeDestroy()
        { ClearPresentation(); if (SkillFeedback != null) SkillFeedback.Impact -= OnSkillImpact; _visualSubscription?.UnRegister(); base.OnBeforeDestroy(); }
        /// <summary>按配置强度与档位播放轻微战场震动，结束后恢复原位。</summary>
        private void OnSkillImpact()
        {
            _impactTween?.Kill(); Content.anchoredPosition = Vector2.zero;
            // 叠加美术强度和震动配置，简化档保留更轻的落印反馈。
            float strength = SkillFeedback.Config.ImpactPunch * SkillFeedback.Config.Intensity *
                (SkillFeedback.Quality == HotUpdate.VFX.SkillEffectQuality.Simple ? .35f : 1);
            _impactTween = Content.DOShakeAnchorPos(.18f, new Vector2(strength, strength * .6f), 12, 80, false, true)
                .OnComplete(() => { if (Content != null) Content.anchoredPosition = Vector2.zero; });
        }
        /// <summary>返回游戏唯一 QF 架构，使 Controller 能访问命令、模型、系统和工具。</summary>
        public IArchitecture GetArchitecture() => GameArchitecture.Interface;
    }
}
