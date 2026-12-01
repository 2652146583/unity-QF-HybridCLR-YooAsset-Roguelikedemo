using System;
using DG.Tweening;
using HotUpdate.Battle;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace QFramework.Game
{
    /// <summary>本轮三张强化卡的展示快照与带令牌提交函数。</summary>
    public class UpgradePanelData : UIPanelData
    {
        /// <summary>
        /// Level：生成本轮候选时已经达到的新等级。
        /// Token：本轮候选令牌，动画完成后原样传回控制器校验。
        /// </summary>
        public int Level,Token;
        /// <summary>横向显示的三个强化定义，按卡位顺序排列。</summary>
        public UpgradeDefinition[] Choices;
        /// <summary>考虑剩余效果上限后的实际强化说明，与候选一一对应。</summary>
        public string[] Descriptions;
        /// <summary>各候选已获得次数，用于卡面叠层展示。</summary>
        public int[] Stacks;
        /// <summary>动画完成后的提交函数；参数为卡位索引与候选令牌，返回是否接受。</summary>
        public Func<int,int,bool> Selected;
    }
    /// <summary>横排三选一表现；使用真实时间 Tween，选中动画结束后才通过令牌提交强化。</summary>
    public partial class UpgradePanel : UIPanel
    {
        /// <summary>按强化枚举顺序提供的卡牌图标，补给复用相应常规图标。</summary>
        [SerializeField] public Sprite[] IconPalette;
        /// <summary>从 QF Bind 组件组成的三个卡牌按钮。</summary>
        private Button[] _buttons;
        /// <summary>
        /// _names：三个卡位对应的标题文本。
        /// _descriptions：三个卡位对应的实际强化说明文本。
        /// _stacks：三个卡位对应的已获得次数文本。
        /// </summary>
        private TextMeshProUGUI[] _names,_descriptions,_stacks;
        /// <summary>三个卡位对应的图标组件。</summary>
        private Image[] _icons;
        /// <summary>入场动画完成后允许点击的真实时间点，防止误触。</summary>
        private float _unlockAt;
        /// <summary>是否已开始选中动画，阻止重复提交。</summary>
        private bool _busy;
        /// <summary>面板整体淡入动画。</summary>
        private Tween _fade;
        /// <summary>三个卡位各自的错峰入场动画。</summary>
        private Tween[] _cardTweens;
        /// <summary>三个卡牌的布局组件，供位移、缩放和旋转动画使用。</summary>
        private RectTransform[] _rects;
        /// <summary>三个卡牌的透明度组件，供未选卡淡出使用。</summary>
        private CanvasGroup[] _groups;
        /// <summary>每个卡牌在预制体中的原始锚点位置。</summary>
        private Vector2[] _homes;
        /// <summary>选中卡突出、其余卡退场及最终提交组成的动画序列。</summary>
        private Sequence _selection;
        /// <summary>可供流程验证访问的实际卡牌按钮。</summary>
        public Button[] ChoiceButtons=>_buttons;
        /// <summary>将 QF Bind 的三个卡位组件组成数组，记录原位并绑定固定索引回调。</summary>
        /// <param name="uiData">QF 打开面板时传入的业务数据。</param>
        protected override void OnInit(IUIData uiData=null)
        {
            _buttons=new[]{Option0,Option1,Option2};_names=new[]{Name0,Name1,Name2};
            _descriptions=new[]{Description0,Description1,Description2};_stacks=new[]{Stack0,Stack1,Stack2};_icons=new[]{Icon0,Icon1,Icon2};
            _cardTweens=new Tween[3];_rects=new RectTransform[3];_groups=new CanvasGroup[3];_homes=new Vector2[3];
            for(int i=0;i<3;i++){_rects[i]=(RectTransform)_buttons[i].transform;_groups[i]=_buttons[i].GetComponent<CanvasGroup>();_homes[i]=_rects[i].anchoredPosition;}
            for(int i=0;i<3;i++){
        // 为每个按钮单独捕获卡位索引，避免循环回调都指向最后一张卡。
        int index=i;_buttons[i].onClick.AddListener(()=>Choose(index));}
        }
        /// <summary>校验三张候选数据，填充实际说明、叠层和图标，先锁定点击等待入场。</summary>
        /// <param name="uiData">QF 打开面板时传入的业务数据。</param>
        protected override void OnOpen(IUIData uiData=null)
        {
            mData=uiData as UpgradePanelData??throw new InvalidOperationException("升级选项数据缺失");
            if(mData.Choices==null||mData.Choices.Length!=3)throw new InvalidOperationException("升级必须提供三个选项");
            _busy=false;_unlockAt=Time.unscaledTime+.65f;
            TitleText.text="升级！选个新玩具";SubtitleText.text="升级至第 "+mData.Level+" 级";
            HintText.text="每次选择一项，本局持续生效\n超额经验会保留，重开后重新成长";
            for(int i=0;i<3;i++)
            {
                var choice=mData.Choices[i];_buttons[i].interactable=false;_names[i].text=choice.Name;
                _descriptions[i].text=mData.Descriptions==null?choice.DisplayDescription:mData.Descriptions[i];
                _stacks[i].text=choice.MaxStacks==0?"已选 "+mData.Stacks[i]+" 次\n可重复获得":"已选 "+mData.Stacks[i]+" / "+choice.MaxStacks+" 次";
                int icon=(int)choice.Kind;
                if(icon>=9)icon=choice.Kind==UpgradeKind.SpareRepair?7:choice.Kind==UpgradeKind.SpareRecharge?6:0;
                _icons[i].sprite=IconPalette[icon];
            }
            FitLayout();
        }
        /// <summary>使用真实时间依次发牌，返回前台时也重新锁定按钮和播放入场。</summary>
        protected override void OnShow()
        {
            // 从后台返回同一轮候选也重新入场；立即关按钮，防止沿用上次已解锁的点击状态。
            KillAnimations();_busy=false;_unlockAt=Time.unscaledTime+.65f;
            foreach(var button in _buttons)button.interactable=false;
            transform.SetAsLastSibling();FitLayout();Content.alpha=0;
            Window.localScale=Vector3.one;
            _fade=Content.DOFade(1,.18f).SetUpdate(true);
            var audio=HotUpdate.GameArchitecture.Interface.GetSystem<HotUpdate.Audio.IGameAudioSystem>();
            for(int i=0;i<3;i++)
            {
                _groups[i].alpha=1;_rects[i].anchoredPosition=_homes[i]+new Vector2(0,-180);
                _rects[i].localScale=Vector3.one*.72f;_rects[i].localRotation=Quaternion.Euler(0,0,i%2==0?-7:6);
                _cardTweens[i]=DOTween.Sequence().SetUpdate(true).AppendInterval(i*.09f)
                    .AppendCallback(()=>audio.Play(HotUpdate.Audio.AudioCue.CardDeal))
                    .Append(_rects[i].DOAnchorPos(_homes[i],.36f).SetEase(Ease.OutBack))
                    .Join(_rects[i].DOScale(1,.36f).SetEase(Ease.OutBack))
                    .Join(_rects[i].DOLocalRotate(Vector3.zero,.36f).SetEase(Ease.OutBack));
            }
        }
        /// <summary>达到真实时间解锁点后启用卡牌，选中流程期间保持禁用。</summary>
        private void Update()
        {
            if(_busy||_buttons==null)return;
            bool ready=Time.unscaledTime>=_unlockAt;
            foreach(var button in _buttons)button.interactable=ready;
        }
        /// <summary>在本帧布局与状态更新后刷新显示，兼容屏幕尺寸变化。</summary>
        private void LateUpdate(){FitLayout();}
        /// <summary>锁定本轮令牌并播放选中/退场动画，动画完整结束后才请求结算强化。</summary>
        /// <param name="index">零基列表或卡位索引。</param>
        private void Choose(int index)
        {
            // 捕获本轮令牌和回调。面板隐藏会 Kill 此动画，因此切后台不会偷偷提交选项。
            if(_busy||Time.unscaledTime<_unlockAt)return;
            _busy=true;foreach(var button in _buttons)button.interactable=false;
            HotUpdate.GameArchitecture.Interface.GetSystem<HotUpdate.Audio.IGameAudioSystem>().Play(HotUpdate.Audio.AudioCue.CardPick);
            // 动画期间保存本轮提交函数与令牌；隐藏时终止动画，因此不会在后台悄悄选卡。
            var callback=mData.Selected;int ticket=mData.Token;
            _selection=DOTween.Sequence().SetUpdate(true)
                .Join(_rects[index].DOScale(1.09f,.18f).SetEase(Ease.OutBack))
                .Join(_rects[index].DOAnchorPos(_homes[index]+new Vector2(0,40),.18f));
            for(int i=0;i<3;i++)if(i!=index)
            {
                _selection.Join(_groups[i].DOFade(.08f,.22f));
                _selection.Join(_rects[i].DOScale(.84f,.22f));
                _selection.Join(_rects[i].DOAnchorPos(_homes[i]+new Vector2(0,-90),.22f));
            }
            _selection.AppendInterval(.1f).OnComplete(()=>
            {
                _selection=null;
                if(callback?.Invoke(index,ticket)!=true){_busy=false;if(gameObject.activeInHierarchy)OnShow();}
            });
        }
        /// <summary>按屏幕安全区域与 1080×1920 设计尺寸等比适配内容，背景铺满。</summary>
        public void FitLayout()
        {
            if(!(transform.parent is RectTransform parent)||SafeArea==null||Content==null)return;
            var root=(RectTransform)transform;root.anchorMin=Vector2.zero;root.anchorMax=Vector2.one;root.offsetMin=root.offsetMax=Vector2.zero;
            var safe=HotUpdate.Utility.PlatformSafeArea.Normalized;
            SafeArea.anchorMin=safe.min;
            SafeArea.anchorMax=safe.max;SafeArea.offsetMin=SafeArea.offsetMax=Vector2.zero;
            var rect=(RectTransform)Content.transform;
            float scale=Mathf.Min(parent.rect.width*(SafeArea.anchorMax.x-SafeArea.anchorMin.x)/1080,parent.rect.height*(SafeArea.anchorMax.y-SafeArea.anchorMin.y)/1920);
            rect.sizeDelta=new Vector2(1080,1920);rect.anchoredPosition=Vector2.zero;rect.localScale=new Vector3(scale,scale,1);
        }
        /// <summary>终止淡入、发牌与选中动画；被终止的选中序列不会提交强化。</summary>
        private void KillAnimations()
        {
            _fade?.Kill();_selection?.Kill();_selection=null;
            if(_cardTweens!=null)foreach(var tween in _cardTweens)tween?.Kill();
        }
        /// <summary>面板隐藏时停止当前反馈动画，避免继续写入不可见 UI。</summary>
        protected override void OnHide(){KillAnimations();_busy=false;}
        /// <summary>面板关闭时清理动画和本轮显示状态。</summary>
        protected override void OnClose(){KillAnimations();}
        /// <summary>面板销毁前清理动画与订阅，随后交回 QF 执行默认清理。</summary>
        protected override void OnBeforeDestroy(){KillAnimations();base.OnBeforeDestroy();}
    }
}
