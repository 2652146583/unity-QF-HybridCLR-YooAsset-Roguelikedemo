using System;
using TMPro;
using UnityEngine;

namespace HotUpdate.VFX
{
    /// <summary>纸板印章下砸、蜡笔爆破与漫画命中，可独立用于任意 Canvas。</summary>
    public sealed class SkillFeedbackPlayer : MonoBehaviour
    {
        /// <summary>可复用的视觉配置，逻辑伤害不在此组件中结算。</summary>
        public SkillFeedbackConfig Config;
        /// <summary>当前效果档位；切换后复用同一批图形对象。</summary>
        public SkillEffectQuality Quality { get; private set; }
        /// <summary>范围提示圈是否正在显示。</summary>
        public bool IsWarning => _warning != null && _warning.gameObject.activeSelf;
        /// <summary>范围提示进度，归一化为 0～1。</summary>
        public float WarningProgress { get; private set; }
        /// <summary>落印视觉到达命中时刻的通知，用于战场震动等表现。</summary>
        public event Action Impact;
        /// <summary>当前可见的提示圈、漫画文字与活动效果图形数量。</summary>
        public int VisibleGraphics
        {
            get
            {
                int count = IsWarning ? 1 : 0;
                if (_word != null && _word.gameObject.activeSelf) count++;
                if (_slots != null) foreach (var slot in _slots) if (slot.Busy) count++;
                return count;
            }
        }
        /// <summary>单独复用的蓄力范围图形。</summary>
        private SkillStampGraphic _warning;
        /// <summary>普通档的漫画命中文字。</summary>
        private TextMeshProUGUI _word;
        /// <summary>固定容量的效果槽位池，耗尽时跳过装饰反馈。</summary>
        private Slot[] _slots;
        /// <summary>本次释放使用的纸板印章槽位。</summary>
        private Slot _stamp;
        /// <summary>本次技能在父级 UI 中的中心坐标，单位为内容像素。</summary>
        private Vector2 _center;
        /// <summary>
        /// _radius：本次技能表现半径，单位为内容像素。
        /// _warningAge：范围提示已经播放的有效秒数。
        /// _warningDuration：本次范围提示总时长，单位为秒。
        /// _landingTime：纸板印章从释放到落地的秒数，视觉至少保留极短下砸过程。
        /// _impactAge：释放后累计的有效秒数，用于触发落印反馈。
        /// _wordAge：漫画命中文字已经播放的秒数。
        /// </summary>
        private float _radius, _warningAge, _warningDuration, _landingTime, _impactAge, _wordAge;
        /// <summary>是否尚待触发本次落印视觉事件，避免多个目标重复触发。</summary>
        private bool _pendingImpact;
        /// <summary>本次技能已尝试显示的独立命中反馈数，用于限制开销。</summary>
        private int _hitCount;
        /// <summary>技能图形对象池中的一个槽位，保存阶段与解析运动参数。</summary>
        private sealed class Slot
        {
            /// <summary>共享材质的可复用 UI 效果图形。</summary>
            public SkillStampGraphic Graphic;
            /// <summary>
            /// Origin：效果初始锚点坐标，单位为内容像素。
            /// Velocity：初速度，单位为内容像素/秒；碎纸另叠加下落位移。
            /// Aspect：基础宽高比例，供碎纸和放射线调整形状。
            /// </summary>
            public Vector2 Origin, Velocity, Aspect;
            /// <summary>
            /// Age：槽位已播放的有效秒数。
            /// Duration：槽位总存活秒数。
            /// Size：基础图形尺寸，单位为内容像素。
            /// Angle：初始旋转角度，单位为度。
            /// Spin：旋转速度，单位为度/秒。
            /// </summary>
            public float Age, Duration, Size, Angle, Spin;
            /// <summary>Shader 图形分支：1 印章、2 命中、3 冲击波、4 碎纸、5 地面落印、6 放射线。</summary>
            public int Stage;
            /// <summary>槽位是否正在播放，超时或清理后可复用。</summary>
            public bool Busy;
        }

        /// <summary>幂等创建范围圈、固定效果池和漫画文字，绑定当前档位共享材质。</summary>
        public void Initialize()
        {
            if (_slots != null) return;
            if (Config == null || Config.NormalMaterial == null || Config.SimpleMaterial == null)
                throw new InvalidOperationException("技能反馈配置或材质缺失。");
            Quality = Config.DefaultQuality;
            _warning = Make("铅笔范围圈"); _warning.gameObject.SetActive(false);
            _slots = new Slot[40];
            for (int i = 0; i < _slots.Length; i++)
            {
                var graphic = Make("纸片效果_" + i); graphic.gameObject.SetActive(false);
                _slots[i] = new Slot { Graphic = graphic };
            }
            var wordGo = new GameObject("漫画命中词", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            wordGo.layer = gameObject.layer; wordGo.transform.SetParent(transform, false);
            _word = wordGo.GetComponent<TextMeshProUGUI>(); _word.raycastTarget = false;
            _word.font = Config.ImpactFont; _word.fontSize = 150; _word.alignment = TextAlignmentOptions.Center;
            _word.text = Config.ImpactText;
            _word.rectTransform.sizeDelta = new Vector2(420, 200);
            _word.gameObject.SetActive(false);
            ApplyMaterial();
        }

        /// <summary>切换共享材质；进入简化档时移除装饰槽位并限制命中爆点。</summary>
        /// <param name="quality">目标普通或简化效果档位。</param>
        public void SetQuality(SkillEffectQuality quality)
        {
            Initialize(); if (Quality == quality) return;
            Quality = quality; ApplyMaterial();
            if (quality == SkillEffectQuality.Simple)
            {
                // 切入简化档时保留有限命中爆点，移除碎纸、落印和放射线装饰。
                int hits = 0;
                foreach (var slot in _slots)
                {
                    if (!slot.Busy) continue;
                    if (slot.Stage >= 4 || (slot.Stage == 2 && hits++ >= Config.SimpleHitLimit))
                    { slot.Busy = false; slot.Graphic.gameObject.SetActive(false); }
                }
                _word.gameObject.SetActive(false);
            }
        }
        /// <summary>让范围圈与所有槽位使用同一档共享材质，不创建材质实例。</summary>
        private void ApplyMaterial()
        {
            var material = Quality == SkillEffectQuality.Simple ? Config.SimpleMaterial : Config.NormalMaterial;
            _warning.material = material;
            foreach (var slot in _slots) slot.Graphic.material = material;
        }

        /// <summary>清理上一轮效果，按给定像素范围与持续时间显示蓄力提示圈。</summary>
        /// <param name="center">技能中心在父级 UI 中的像素坐标。</param>
        /// <param name="radiusPixels">技能表现半径，单位为父级内容像素。</param>
        /// <param name="duration">本阶段持续时间，单位为秒。</param>
        public void ShowWarning(Vector2 center, float radiusPixels, float duration)
        {
            Initialize(); Clear(); _center = center; _radius = Mathf.Max(1, radiusPixels);
            _warningDuration = Mathf.Max(.05f, duration); _warningAge = 0; WarningProgress = 0;
            _warning.rectTransform.anchoredPosition = center;
            _warning.rectTransform.sizeDelta = Vector2.one * (_radius * 2 / .84f);
            _warning.color = Config.WarningColor; _warning.SetFrame(0, 0, Config.Intensity);
            _warning.gameObject.SetActive(true);
        }

        /// <summary>隐藏提示圈并启动纸板印章下砸，安排落地视觉事件。</summary>
        /// <param name="center">技能中心在父级 UI 中的像素坐标。</param>
        /// <param name="radiusPixels">技能表现半径，单位为父级内容像素。</param>
        /// <param name="impactDelay">释放至落印反馈的延迟，单位为秒。</param>
        public void Release(Vector2 center, float radiusPixels, float impactDelay = .12f)
        {
            Initialize(); _warning.gameObject.SetActive(false); _center = center; _radius = Mathf.Max(1, radiusPixels);
            _hitCount = 0; _impactAge = 0; _landingTime = Mathf.Max(.02f, impactDelay); _pendingImpact = true;
            _stamp = Spawn(1, center, _radius * 1.5f, Mathf.Max(_landingTime + .3f, Config.ReleaseSeconds), Config.PaperColor);
        }

        /// <summary>只触发一次落印反馈：冲击波、普通档装饰及漫画字，并通知外部震动。</summary>
        private void PlayImpact()
        {
            if (!_pendingImpact) return;
            _pendingImpact = false; _impactAge = _landingTime;
            if (_stamp != null) { _stamp.Age = Mathf.Max(_stamp.Age, _landingTime); UpdateSlot(_stamp); }
            Spawn(3, _center, _radius * 2.4f, Config.ShockwaveSeconds, Config.ReleaseColor);
            if (Quality == SkillEffectQuality.Normal)
            {
                // 地面落印放到更低层级，保留印章与目标的可见轮廓。
                var ground = Spawn(5, _center, _radius * 2.2f, Config.ReleaseSeconds * 1.2f, Config.ReleaseColor);
                if (ground != null) ground.Graphic.transform.SetAsFirstSibling();
                for (int i = 0; i < Mathf.Clamp(Config.RayCount, 0, 12); i++)
                {
                    float angle = i * (Mathf.PI * 2 / Mathf.Max(1, Config.RayCount)) + .18f;
                    var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    var slot = Spawn(6, _center + dir * (_radius * .22f), 120 + i % 3 * 28,
                        Config.ShockwaveSeconds * .9f, i % 3 == 0 ? Config.SparkColor : i % 3 == 1 ? Config.ReleaseColor : Config.HitColor);
                    if (slot == null) break;
                    slot.Aspect = new Vector2(.45f, 1); slot.Angle = angle * Mathf.Rad2Deg - 90;
                    slot.Velocity = dir * (_radius * 2.4f);
                }
                for (int i = 0; i < Mathf.Clamp(Config.PaperCount, 0, 12); i++)
                {
                    float angle = i * (Mathf.PI * 2 / Mathf.Max(1, Config.PaperCount)) + .39f;
                    var slot = Spawn(4, _center, 34 + i % 3 * 12, Config.PaperSeconds,
                        i % 3 == 0 ? Config.SparkColor : i % 3 == 1 ? Config.PaperColor : Config.ReleaseColor);
                    if (slot == null) break;
                    slot.Aspect = new Vector2(1, .6f);
                    slot.Velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (_radius * (1.5f + i % 3 * .3f));
                    slot.Angle = i * 47; slot.Spin = i % 2 == 0 ? 310 : -260;
                }
                if (Config.ImpactFont != null)
                {
                    _word.text = Config.ImpactText; _wordAge = 0; _word.color = Config.HitColor;
                    _word.gameObject.SetActive(true); _word.transform.SetAsLastSibling();
                    _word.rectTransform.anchoredPosition = _center + new Vector2(_radius * .2f, _radius * .8f);
                    _word.rectTransform.localScale = Vector3.one;
                    _word.ForceMeshUpdate();
                }
            }
            Impact?.Invoke();
        }

        /// <summary>确保主落印已播放，再在档位数量限制内显示目标命中爆点。</summary>
        /// <param name="position">父级 UI 内的锚点位置，单位为内容像素。</param>
        public void Hit(Vector2 position)
        {
            Initialize(); PlayImpact();
            // 根据当前档位限制同一技能的命中爆点数量，逻辑伤害不受此限制。
            int limit = Quality == SkillEffectQuality.Simple ? Config.SimpleHitLimit : Config.NormalHitLimit;
            if (_hitCount++ >= Mathf.Clamp(limit, 0, 12)) return;
            Spawn(2, position, 150 * Mathf.Clamp(Config.HitScale, .1f, 3), Config.HitSeconds, Config.HitColor);
        }

        /// <summary>占用一个空闲表现槽位并重置运动参数；池满返回空。</summary>
        /// <param name="stage">Shader 图形分支编号：0 提示、1 印章、2 命中、3 冲击波、4 碎纸、5 落印、6 放射线。</param>
        /// <param name="position">父级 UI 内的锚点位置，单位为内容像素。</param>
        /// <param name="size">图形基础尺寸，单位为内容像素。</param>
        /// <param name="duration">本阶段持续时间，单位为秒。</param>
        /// <param name="color">图形主色，强度由共享材质与顶点参数共同控制。</param>
        private Slot Spawn(int stage, Vector2 position, float size, float duration, Color color)
        {
            Slot slot = null; foreach (var candidate in _slots) if (!candidate.Busy) { slot = candidate; break; }
            if (slot == null) return null;
            slot.Busy = true; slot.Age = 0; slot.Duration = Mathf.Max(.05f, duration); slot.Stage = stage;
            slot.Origin = position; slot.Velocity = Vector2.zero; slot.Aspect = Vector2.one;
            slot.Size = size; slot.Angle = slot.Spin = 0;
            slot.Graphic.color = color; slot.Graphic.transform.SetAsLastSibling(); slot.Graphic.gameObject.SetActive(true); UpdateSlot(slot);
            return slot;
        }

        /// <summary>随有效游戏时间推进提示、落印、图形寿命和漫画文字，暂停时冻结。</summary>
        private void Update()
        {
            if (_slots == null) return;
            // 使用游戏时间并限制单帧推进量，暂停时不推进效果寿命。
            float dt = Mathf.Min(Time.deltaTime, .25f);
            if (dt <= 0) return;
            if (IsWarning)
            {
                _warningAge += dt; WarningProgress = Mathf.Clamp01(_warningAge / _warningDuration);
                _warning.SetFrame(WarningProgress, 0, Config.Intensity);
            }
            if (_pendingImpact) { _impactAge += dt; if (_impactAge >= _landingTime) PlayImpact(); }
            foreach (var slot in _slots)
            {
                if (!slot.Busy) continue;
                slot.Age += dt;
                if (slot.Age >= slot.Duration) { slot.Busy = false; slot.Graphic.gameObject.SetActive(false); continue; }
                UpdateSlot(slot);
            }
            if (_word.gameObject.activeSelf)
            {
                _wordAge += dt; float t = Mathf.Clamp01(_wordAge / .55f);
                _word.transform.SetAsLastSibling();
                _word.rectTransform.anchoredPosition = _center + new Vector2(_radius * .2f, _radius * (.8f + t * .2f));
                _word.rectTransform.localRotation = Quaternion.Euler(0, 0, -12 + t * 7);
                _word.rectTransform.localScale = Vector3.one * (1 + Mathf.Sin(Mathf.Clamp01(t * 3) * Mathf.PI) * .28f);
                var color = Config.HitColor; color.a *= (1 - t) * Config.Intensity; _word.color = color;
                if (t >= 1) _word.gameObject.SetActive(false);
            }
        }

        /// <summary>按图形分支计算印章下砸、命中膨胀或碎纸运动，并向 Shader 传递进度。</summary>
        /// <param name="slot">需要更新的已占用效果槽位。</param>
        private void UpdateSlot(Slot slot)
        {
            // 当前槽位的归一化寿命进度，供尺寸曲线与 Shader 共同使用。
            float t = slot.Age / slot.Duration;
            var rect = slot.Graphic.rectTransform;
            rect.anchoredPosition = slot.Origin + slot.Velocity * slot.Age;
            float scaleX = 1, scaleY = 1, angle = slot.Angle + slot.Spin * slot.Age;
            if (slot.Stage == 1)
            {
                // 落地前用加速下砸曲线；bounce 记录落地后的回弹阶段。
                float flight = Mathf.Clamp01(slot.Age / _landingTime);
                float bounce = Mathf.Max(0, slot.Age - _landingTime);
                rect.anchoredPosition = slot.Origin + Vector2.up * (_radius * .85f * (1 - flight * flight));
                // 落地回弹先增大后衰减，横向拉宽同时纵向压缩，形成纸板受力感。
                float punch = Mathf.Sin(Mathf.Clamp01(bounce / .22f) * Mathf.PI) * Mathf.Exp(-bounce * 5);
                scaleX = Mathf.Lerp(1.4f, 1, flight) + punch * .24f;
                scaleY = Mathf.Lerp(1.4f, 1, flight) - punch * .16f;
                angle = Mathf.Lerp(-24, 8, flight) - Mathf.Clamp01(bounce * 4) * 14;
            }
            else if (slot.Stage == 2) scaleX = scaleY = Mathf.Lerp(.6f, 1.4f, Mathf.Sqrt(t));
            else if (slot.Stage == 4)
            {
                rect.anchoredPosition += Vector2.down * (340 * slot.Age * slot.Age);
                scaleX = .55f + Mathf.Abs(Mathf.Cos(slot.Age * 9 + slot.Angle)) * .45f;
            }
            rect.sizeDelta = new Vector2(slot.Size * slot.Aspect.x * scaleX, slot.Size * slot.Aspect.y * scaleY);
            rect.localRotation = Quaternion.Euler(0, 0, angle);
            slot.Graphic.SetFrame(t, slot.Stage, Config.Intensity);
        }

        /// <summary>隐藏所有效果并重置本次技能的待落印、进度和命中计数。</summary>
        public void Clear()
        {
            if (_warning != null) _warning.gameObject.SetActive(false);
            if (_word != null) _word.gameObject.SetActive(false);
            if (_slots != null) foreach (var slot in _slots) { slot.Busy = false; slot.Graphic.gameObject.SetActive(false); }
            _pendingImpact = false; _stamp = null; WarningProgress = 0; _hitCount = 0;
        }
        /// <summary>创建使用共享材质的 UI 图形，关闭射线检测避免挡住按钮。</summary>
        /// <param name="objectName">新建节点名称，仅用于层级识别。</param>
        private SkillStampGraphic Make(string objectName)
        {
            var go = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(SkillStampGraphic));
            go.layer = gameObject.layer; var rect = (RectTransform)go.transform; rect.SetParent(transform, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            var graphic = go.GetComponent<SkillStampGraphic>(); graphic.raycastTarget = false; return graphic;
        }
        /// <summary>组件隐藏时清理本轮效果，防止再次显示时残留。</summary>
        private void OnDisable() { Clear(); }
    }
}
