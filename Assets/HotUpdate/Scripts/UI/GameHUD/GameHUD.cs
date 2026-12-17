using System;
using DG.Tweening;
using HotUpdate;
using HotUpdate.Battle;
using UnityEngine;
using UnityEngine.UI;

namespace QFramework.Game
{
    /// <summary>HUD 初始化值与玩家操作回调，界面通过回调表达意图。</summary>
    public class GameHUDData : UIPanelData
    {
        /// <summary>打开 HUD 时用于初始化血条的基地生命上限。</summary>
        public int MaxHealth = 1000;
        /// <summary>打开 HUD 时显示的完整单局时长，单位为秒。</summary>
        public float RoundSeconds = 90;
        /// <summary>是否显示 HUD 占位战场预览；正式战斗由独立 BattleView 显示。</summary>
        public bool ShowArenaPreview = true;
        /// <summary>是否显示等级与经验区域，与本局成长开关一致。</summary>
        public bool ShowGrowth = true;
        /// <summary>主动技能按钮请求，最终由战斗系统校验是否可释放。</summary>
        public Action SkillRequested;
        /// <summary>请求进入玩家确认式暂停的回调。</summary>
        public Action PauseRequested;
        /// <summary>玩家主动确认继续时的回调。</summary>
        public Action ResumeRequested;
        /// <summary>请求结束当前局并返回主界面的回调。</summary>
        public Action HomeRequested;
    }

    /// <summary>战斗状态的显示层；血条和经验使用裁剪宽度，避免把手绘素材横向拉伸。</summary>
    [ExecuteAlways]
    public partial class GameHUD : UIPanel
    {
        /// <summary>当前显示的生命比例，可能正由补间逐渐过渡到目标值。</summary>
        public float HealthRatio { get; private set; } = 1;
        /// <summary>当前显示的技能不可用剩余秒数。</summary>
        public float SkillCooldownRemaining { get; private set; }
        /// <summary>暂停遮罩是否已开启，也用于禁止技能按钮。</summary>
        public bool IsPaused { get; private set; }
        /// <summary>
        /// _healthTween：生命条裁剪比例的过渡动画。
        /// _skillTween：技能按钮点击回弹动画。
        /// _experienceTween：经验条裁剪比例的过渡动画。
        /// _toastTween：获得强化或波次消息的延迟淡出动画。
        /// </summary>
        private Tween _healthTween, _skillTween, _experienceTween, _toastTween;
        /// <summary>经验条当前显示比例，供补间从现值平滑过渡。</summary>
        private float _experienceRatio;
        /// <summary>仅 HUD 预览使用的范围反馈动画序列。</summary>
        private Sequence _aoeTween;

        /// <summary>校验 HUD 的 QF Bind 引用，一次性绑定技能与暂停流程按钮。</summary>
        /// <param name="uiData">QF 打开面板时传入的业务数据。</param>
        protected override void OnInit(IUIData uiData = null)
        {
            mData = uiData as GameHUDData ?? new GameHUDData();
            if (SkillButton == null || PauseButton == null || ResumeButton == null || HomeButton == null ||
                HealthFill == null || HealthClip == null || HealthRail == null)
                throw new InvalidOperationException("GameHUD 的 QF Bind 引用不完整。");
            SkillButton.onClick.AddListener(OnSkill);
            PauseButton.onClick.AddListener(OnPause);
            ResumeButton.onClick.AddListener(OnResume);
            HomeButton.onClick.AddListener(OnHome);
            
            
        }

        /// <summary>用本局数据重置血条、时间、分数、经验和技能状态，防止重开残留。</summary>
        /// <param name="uiData">QF 打开面板时传入的业务数据。</param>
        protected override void OnOpen(IUIData uiData = null)
        {
            if (uiData is GameHUDData data) mData = data;
            Content.interactable = true;
            Content.blocksRaycasts = true;
            ArenaPreview.gameObject.SetActive(mData.ShowArenaPreview);
            SetHealth(mData.MaxHealth, mData.MaxHealth, true);
            SetRemainingTime(mData.RoundSeconds);
            SetScore(0);
            if(ExperienceCard!=null)ExperienceCard.gameObject.SetActive(mData.ShowGrowth);
            SetExperience(1,0,100,false,true);
            if(UpgradeToast!=null)UpgradeToast.gameObject.SetActive(false);
            SetSkillCooldown(0, 1);
            SetPaused(false);
            AoeFeedback.gameObject.SetActive(false);
            FitLayout();
        }

        /// <summary>显示 HUD 时重新适配安全区域并恢复内容透明度。</summary>
        protected override void OnShow() { FitLayout(); Content.alpha = 1; }
        /// <summary>在本帧布局与状态更新后刷新显示，兼容屏幕尺寸变化。</summary>
        private void LateUpdate() { FitLayout(); }

        /// <summary>显示当前/上限生命，并立即或平滑更新裁剪宽度。</summary>
        /// <param name="health">当前基地生命。</param>
        /// <param name="maximum">基地生命上限。</param>
        /// <param name="immediate">是否跳过过渡动画并立即显示目标值。</param>
        public void SetHealth(int health, int maximum, bool immediate = false)
        {
            maximum = Mathf.Max(1, maximum);
            health = Mathf.Clamp(health, 0, maximum);
            HealthText.text = health + "/" + maximum;
            // 当前生命的目标显示比例；裁剪填充区域，不横向拉伸手绘纹理。
            var target = health / (float)maximum;
            _healthTween?.Kill();
            if (immediate || !Application.isPlaying || !gameObject.activeInHierarchy) ApplyHealth(target);
            else _healthTween = DOTween.To(() => HealthRatio, ApplyHealth, target, .25f).SetUpdate(true);
        }

        /// <summary>按生命比例裁剪手绘填充图，低生命时改为警示色。</summary>
        /// <param name="ratio">归一化显示比例，范围为 0～1。</param>
        private void ApplyHealth(float ratio)
        {
            HealthRatio = ratio;
            HealthClip.anchorMax = new Vector2(ratio, 1);
            HealthFill.rectTransform.sizeDelta = new Vector2(HealthRail.rect.width, 0);
            HealthFill.color = ratio <= .25f ? new Color32(255, 110, 90, 255) : Color.white;
        }

        /// <summary>将剩余秒数向上取整，以分秒格式显示且最低为零。</summary>
        /// <param name="seconds">需要显示的剩余秒数。</param>
        public void SetRemainingTime(float seconds)
        {
            var total = Mathf.CeilToInt(Mathf.Max(0, seconds));
            TimeText.text = (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
        }

        /// <summary>更新非负本局得分文本。</summary>
        /// <param name="score">本局分数，负数按零处理。</param>
        public void SetScore(int score) { ScoreText.text = Mathf.Max(0, score).ToString(); }

        /// <summary>更新等级和经验比例；满级显示已满级，动画按真实时间推进。</summary>
        /// <param name="level">当前等级，从一级开始。</param>
        /// <param name="experience">当前等级保留的经验值。</param>
        /// <param name="required">升到下一级所需的经验阈值。</param>
        /// <param name="maximum">是否已经满级；为真时显示满条和已满级文案。</param>
        /// <param name="immediate">是否跳过过渡动画并立即显示目标值。</param>
        public void SetExperience(int level,int experience,int required,bool maximum,bool immediate=false)
        {
            // 满级不再显示除以零的经验值；刷新会先取消上次 Tween，避免并行写同一个裁剪框。
            if(LevelText==null||ExperienceFill==null)return;
            LevelText.text="等级 "+level;
            ExperienceText.text=maximum?"已满级":Mathf.Min(experience,required)+"/"+required;
            // 满级直接显示满条；未满级将溢出经验的显示比例限制在一以内。
            float target=maximum?1:Mathf.Clamp01(experience/(float)Mathf.Max(1,required));
            _experienceTween?.Kill();
            if(immediate||!Application.isPlaying)ApplyExperience(target);
            else _experienceTween=DOTween.To(()=>_experienceRatio,ApplyExperience,target,.2f).SetUpdate(true);
        }
        /// <summary>只改变经验条裁剪区域，保留手绘填充图的原始比例。</summary>
        /// <param name="ratio">归一化显示比例，范围为 0～1。</param>
        private void ApplyExperience(float ratio)
        {
            _experienceRatio=ratio;ExperienceClip.anchorMax=new Vector2(ratio,1);
            ExperienceFill.rectTransform.sizeDelta=new Vector2(ExperienceRail.rect.width,0);
        }
        /// <summary>把获得的强化名称包装为短提示。</summary>
        /// <param name="name">显示名称或创建节点的名称。</param>
        public void ShowUpgradeToast(string name)
        { ShowBattleMessage("已获得："+name); }

        /// <summary>展示升级或波次消息，延时后使用真实时间淡出。</summary>
        /// <param name="message">需要短暂显示的中文提示消息。</param>
        public void ShowBattleMessage(string message)
        {
            if(UpgradeToast==null)return;
            _toastTween?.Kill();UpgradeToast.text=message;UpgradeToast.alpha=1;UpgradeToast.gameObject.SetActive(true);
            _toastTween=UpgradeToast.DOFade(0,.35f).SetDelay(1.6f).SetUpdate(true)
                .OnComplete(()=>{if(UpgradeToast!=null)UpgradeToast.gameObject.SetActive(false);});
        }

        /// <summary>更新技能冷却遮罩与剩余秒数，综合暂停状态控制按钮可点击性。</summary>
        /// <param name="remaining">技能当前不可用的剩余秒数。</param>
        /// <param name="duration">本阶段持续时间，单位为秒。</param>
        public void SetSkillCooldown(float remaining, float duration)
        {
            SkillCooldownRemaining = Mathf.Max(0, remaining);
            var cooling = SkillCooldownRemaining > 0;
            SkillCooldownMask.gameObject.SetActive(cooling);
            SkillCooldownMask.fillAmount = cooling ? Mathf.Clamp01(remaining / Mathf.Max(.01f, duration)) : 0;
            SkillStateText.text = cooling ? Mathf.CeilToInt(remaining) + "s" : "就绪";
            SkillButton.interactable = !IsPaused && !cooling;
        }

        /// <summary>同步暂停遮罩和技能按钮状态，不自行修改战斗规则或时间倍率。</summary>
        /// <param name="paused">是否进入暂停；假表示显式请求继续。</param>
        public void SetPaused(bool paused)
        {
            IsPaused = paused;
            PauseOverlay.gameObject.SetActive(paused);
            SkillButton.interactable = !paused && SkillCooldownRemaining <= 0;
        }

        /// <summary>在显示状态允许时播放按钮反馈并派发技能请求；预览模式附带占位范围动画。</summary>
        private void OnSkill()
        {
            if (IsPaused || SkillCooldownRemaining > 0) return;
            _skillTween?.Kill();
            SkillButton.transform.localScale = Vector3.one;
            _skillTween = SkillButton.transform.DOPunchScale(new Vector3(.06f, .06f, 0), .2f, 5, .5f).SetUpdate(true);
            if (ArenaPreview.gameObject.activeSelf)
            {
                _aoeTween?.Kill();
                AoeFeedback.gameObject.SetActive(true);
                AoeFeedback.color = Color.white;
                AoeFeedback.rectTransform.localScale = Vector3.one * .65f;
                _aoeTween = DOTween.Sequence().SetUpdate(true)
                    .Join(AoeFeedback.rectTransform.DOScale(1.05f, .35f))
                    .Join(AoeFeedback.DOFade(0, .5f))
                    .OnComplete(() => { if (AoeFeedback != null) AoeFeedback.gameObject.SetActive(false); });
            }
            mData.SkillRequested?.Invoke();
        }

        /// <summary>播放暂停提示音并将暂停意图传回控制器。</summary>
        private void OnPause() { HotUpdate.GameArchitecture.Interface.GetSystem<HotUpdate.Audio.IGameAudioSystem>().Play(HotUpdate.Audio.AudioCue.Pause);mData.PauseRequested?.Invoke(); }
        /// <summary>将玩家明确确认继续的意图传回控制器。</summary>
        private void OnResume() { mData.ResumeRequested?.Invoke(); }
        /// <summary>将返回主界面的意图传回控制器。</summary>
        private void OnHome() { mData.HomeRequested?.Invoke(); }

        /// <summary>按屏幕安全区域与 1080×1920 设计尺寸等比适配内容，背景铺满。</summary>
        public void FitLayout()
        {
            var root = transform as RectTransform;
            var parent = transform.parent as RectTransform;
            if (parent == null || SafeArea == null || Content == null || parent.rect.width <= 0 || parent.rect.height <= 0) return;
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
            if (ArenaBackground != null && ArenaBackground.sprite != null)
            {
                var size = ArenaBackground.sprite.rect.size;
                var rect = ArenaBackground.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = size * Mathf.Max(content.rect.width / size.x, content.rect.height / size.y);
            }
            if (HealthFill != null && HealthRail != null)
                HealthFill.rectTransform.sizeDelta = new Vector2(HealthRail.rect.width, 0);
            if(ExperienceFill!=null&&ExperienceRail!=null)ExperienceFill.rectTransform.sizeDelta=new Vector2(ExperienceRail.rect.width,0);
        }

        /// <summary>终止本面板所有动画，并恢复需要复用的基础外观。</summary>
        private void StopAnimations()
        {
            _healthTween?.Kill(); _skillTween?.Kill(); _aoeTween?.Kill();
            _experienceTween?.Kill();_toastTween?.Kill();
            if (SkillButton != null) SkillButton.transform.localScale = Vector3.one;
            if (AoeFeedback != null) AoeFeedback.gameObject.SetActive(false);
        }

        /// <summary>面板隐藏时停止当前反馈动画，避免继续写入不可见 UI。</summary>
        protected override void OnHide() { StopAnimations(); }
        /// <summary>面板关闭时清理动画和本轮显示状态。</summary>
        protected override void OnClose() { StopAnimations(); }
        /// <summary>面板销毁前清理动画与订阅，随后交回 QF 执行默认清理。</summary>
        protected override void OnBeforeDestroy()
        {
            StopAnimations();
            if (SkillButton != null) SkillButton.onClick.RemoveListener(OnSkill);
            if (PauseButton != null) PauseButton.onClick.RemoveListener(OnPause);
            if (ResumeButton != null) ResumeButton.onClick.RemoveListener(OnResume);
            if (HomeButton != null) HomeButton.onClick.RemoveListener(OnHome);
            base.OnBeforeDestroy();
        }

      
    }
}
