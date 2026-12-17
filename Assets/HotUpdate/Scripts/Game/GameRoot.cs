using System;
using System.Threading;
using System.Linq;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using QFramework;
using QFramework.Game;
using UnityEngine;
using HotUpdate.Battle;
using HotUpdate.Audio;
using HotUpdate.Utility;

namespace HotUpdate
{
    /// <summary>QF Controller：单场景面板编排、帧驱动与生命周期，规则在 BattleSystem 中。</summary>
    public class GameRoot : MonoBehaviour, IController
    {
        /// <summary>唯一业务控制器引用，防止重复创建根对象。</summary>
        private static GameRoot _instance;
        /// <summary>由 QF 异步打开并缓存的主界面实例。</summary>
        private MainPanel _main;
        /// <summary>当前战斗 HUD 实例。</summary>
        private GameHUD _hud;
        /// <summary>缓存的结算面板实例，重开复用。</summary>
        private GameEndPanel _end;
        /// <summary>战场表现面板，位于 HUD 下方。</summary>
        private BattleView _battleView;
        /// <summary>纯逻辑战斗系统，接受每帧时间驱动。</summary>
        private IBattleSystem _battle;
        /// <summary>QF 音频系统，统一切换模式和同步生命周期。</summary>
        private IGameAudioSystem _audio;
        /// <summary>战斗状态只读接口，用于刷新 HUD。</summary>
        private IBattleModel _battleModel;
        /// <summary>成长状态只读接口，用于经验条与强化候选。</summary>
        private IRunProgressModel _progress;
        /// <summary>缓存的横排三选一卡牌面板。</summary>
        private UpgradePanel _upgrade;
        /// <summary>升级候选事件订阅句柄，销毁时注销。</summary>
        private IUnRegister _upgradeSubscription;
        /// <summary>难度阶段变化订阅句柄，驱动波次提示。</summary>
        private IUnRegister _waveSubscription;
        /// <summary>
        /// _choosing：当前是否处于选卡流程；此期间时间倍率为零。
        /// _openingUpgrade：选卡面板是否正在异步打开，防止重复加载。
        /// </summary>
        private bool _choosing,_openingUpgrade;
        /// <summary>当前战斗 HUD 的 QF 属性监听；重开、返回菜单或销毁时统一注销。</summary>
        private readonly List<IUnRegister> _hudBindings = new List<IUnRegister>(6);
        /// <summary>监听只标记待刷新的区域，一帧内多次命中或经验变动合并为一次显示更新。</summary>
        private bool _healthDirty, _scoreDirty, _timeDirty, _growthDirty;
        /// <summary>是否有尚未完成的选卡流程。</summary>
        public bool IsChoosingUpgrade=>_choosing;
        /// <summary>战斗结算事件订阅句柄，销毁时注销。</summary>
        private IUnRegister _endSubscription;
        /// <summary>
        /// _switching：面板切换锁，阻止重复开始或重开。
        /// _paused：是否处于需要玩家确认继续的暂停状态。
        /// _ending：是否正在提交结算，防止重复打开结算面板。
        /// </summary>
        private bool _switching, _paused, _ending;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>诊断演示局不记录真实最高分。</summary>
        private bool _performancePreview;
#endif
        /// <summary>首次进入暂停或连续选卡前的时间倍率，恢复时使用。</summary>
        private float _timeScaleBeforePause = 1;
        /// <summary>主界面是否已异步加载且显示。</summary>
        public bool IsMainPanelReady { get; private set; }
        /// <summary>是否处于战斗界面流程，用于过滤菜单/结算时的输入。</summary>
        public bool IsInGameUI { get; private set; }
        /// <summary>是否已显示结算，可接受重开请求。</summary>
        public bool IsResultVisible { get; private set; }
        /// <summary>通过 Utility 读取的持久化最高分。</summary>
        public int BestScore => this.GetUtility<IBestScoreStore>().Load();
        /// <summary>是否等待玩家确认继续。</summary>
        public bool IsBattlePaused => _paused;
        /// <summary>已接受的开始请求次数，用于诊断流程及验证重复点击。</summary>
        public int StartRequestCount { get; private set; }
        /// <summary>已成功释放技能的请求次数。</summary>
        public int SkillRequestCount { get; private set; }
        /// <summary>新一局初始化并显示完毕后的通知。</summary>
        public event Action StartGameRequested;
        /// <summary>技能成功提交后的通知，不包含被冷却或暂停拒绝的请求。</summary>
        public event Action SkillRequested;
        /// <summary>提交结算时通知胜负和分数。</summary>
        public event Action<bool, int> GameEnded;
        /// <summary>结束当前局并返回主界面后的通知。</summary>
        public event Action MenuRequested;

        /// <summary>确保根控制器唯一，取得 QF 系统与模型并订阅结算、升级和波次事件。</summary>
        private void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
            DontDestroyOnLoad(gameObject);
            _battle = this.GetSystem<IBattleSystem>();
            _audio = this.GetSystem<IGameAudioSystem>();
            _battleModel = this.GetModel<IBattleModel>();
            _endSubscription = this.RegisterEvent<BattleEndedEvent>(OnBattleEnded);
            _progress=this.GetModel<IRunProgressModel>();
            _upgradeSubscription=this.RegisterEvent<UpgradeOfferedEvent>(OnUpgradeOffered);
            _waveSubscription=this.RegisterEvent<BattleWaveChangedEvent>(wave=>
            {
                if(IsInGameUI&&!_ending)_hud.ShowBattleMessage("敌军增强！第 "+(wave.PhaseIndex+1)+" 波");
            });
        }

        /// <summary>异步初始化音频并打开主界面，等待过程中不切换场景。</summary>
        private void Start() { _audio.InitializeAsync().Forget();OpenMainPanelAsync(this.GetCancellationTokenOnDestroy()).Forget(); }

        /// <summary>用 UniTask 等待 QF 原生异步开面板；预制体由 YooAssetPanelLoader 加载，保持单实例与同场景。</summary>
        /// <param name="data">本次传给 QF 面板的业务数据。</param>
        /// <param name="token">根控制器销毁时取消等待的生命周期令牌。</param>
        /// <param name="level">QF 面板显示层级，战场使用背景层。</param>
        private async UniTask<T> OpenPanelAsync<T>(IUIData data, CancellationToken token, UILevel level = UILevel.Common) where T : UIPanel
        {
            // 向 QF 搜索键池申请单实例面板请求，回调或同步异常时归还。
            var keys = PanelSearchKeys.Allocate();
            keys.OpenType = PanelOpenType.Single; keys.Level = level;
            keys.PanelType = typeof(T); keys.GameObjName = typeof(T).Name; keys.UIData = data;
            // 把 QF 回调式打开结果转为 UniTask，外部取消只取消等待。
            var source = new UniTaskCompletionSource<T>();
            try
            {
                UIManager.Instance.OpenUIAsync(keys, panel =>
                {
                    keys.Recycle2Cache();
                    if (panel is T typed) source.TrySetResult(typed);
                    else source.TrySetException(new InvalidOperationException("面板加载结果无效：" + typeof(T).Name));
                });
            }
            catch { keys.Recycle2Cache(); throw; }
            return await source.Task.AttachExternalCancellation(token);
        }

        /// <summary>通过 QF 异步打开主界面，绑定开始回调并切换菜单音乐。</summary>
        /// <param name="token">根控制器销毁时取消等待的生命周期令牌。</param>
        private async UniTaskVoid OpenMainPanelAsync(CancellationToken token)
        {
            try
            {
                _main = await OpenPanelAsync<MainPanel>(new MainPanelData { StartRequested = OnStartRequested }, token);
                token.ThrowIfCancellationRequested();
                IsMainPanelReady = _main != null && _main.gameObject.activeInHierarchy;
                _audio.SetMode(GameMusic.Menu);
                Debug.Log("[GameRoot] MainPanel 已就绪，保持当前场景。");
            }
            catch (OperationCanceledException) { }
            catch (Exception error) { Debug.LogException(error); }
        }

        /// <summary>过滤重复开始请求，解锁音频并启动异步战斗界面流程。</summary>
        private void OnStartRequested()
        {
            if (_switching || _ending || IsInGameUI) return;
            _audio.Unlock();_audio.Play(AudioCue.Click);
            StartRequestCount++;
            OpenGameHUDAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }

        /// <summary>依次打开战场和 HUD，发送开局命令；加载失败时恢复主界面。</summary>
        /// <param name="token">根控制器销毁时取消等待的生命周期令牌。</param>
        private async UniTaskVoid OpenGameHUDAsync(CancellationToken token)
        {
            // 整个切换期间锁定入口，避免快速双击同时启动两局或创建多份面板。
            _switching = true;
            try
            {
                RestoreTimeScale();
                _battleView = await OpenPanelAsync<BattleView>(new BattleViewData(), token, UILevel.Bg);
                var config = _battleView.ConfigAsset.Settings;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                // 测试只取独立快照；消费后清除覆盖，回菜单再次开始即使用正式战斗配置。
                _performancePreview = HotUpdate.Performance.DevicePerformanceSession.PreviewSettings != null;
                if (_performancePreview)
                    config = HotUpdate.Performance.DevicePerformanceSession.PreviewSettings;
                HotUpdate.Performance.DevicePerformanceSession.ClearPreview();
#endif
                _hud = await OpenPanelAsync<GameHUD>(new GameHUDData {
                    MaxHealth = Mathf.Max(1, config.BaseHealth), RoundSeconds = Mathf.Max(1, config.RoundSeconds),
                    ShowArenaPreview = false,
                    ShowGrowth=config.Growth.Enabled,
                    SkillRequested = OnSkillRequested,
                    PauseRequested = () => SetBattlePaused(true),
                    ResumeRequested = () => SetBattlePaused(false),
                    HomeRequested = ReturnToMenu }, token);
                token.ThrowIfCancellationRequested();
                IsInGameUI = true;
                IsResultVisible = false;
                _main.Hide();
                if (_end != null) _end.Hide();
                BindHUD();
                this.SendCommand(new StartBattleCommand(config));
                _audio.SetMode(GameMusic.Battle);_audio.Play(AudioCue.Start);
                _battleView.FitLayout();
                RefreshHUD(true);
                _switching = false;
                StartGameRequested?.Invoke();
#if !UNITY_EDITOR
                if (!Application.isFocused) SetBattlePaused(true);
#endif
                Debug.Log("[GameRoot] GameHUD 已就绪，保持当前场景。");
            }
            catch (OperationCanceledException) { }
            catch (Exception error)
            {
                Debug.LogException(error);
                UnbindHUD();
                this.SendCommand(new StopBattleCommand());
                if (_battleView != null) _battleView.Hide();
                if (_hud != null) _hud.Hide();
                if (_main != null) _main.Show();
                IsInGameUI = false;
            }
            finally { _switching = false; }
        }

        /// <summary>过滤暂停、选卡和结算期间的输入，通过命令提交技能后刷新 HUD。</summary>
        private void OnSkillRequested()
        {
            if (!IsInGameUI || _paused || _ending || _choosing) return;
            if (!this.SendCommand(new CastSkillCommand())) return;
            SkillRequestCount++;
            SkillRequested?.Invoke();
            RefreshHUD();
        }

        /// <summary>驱动战斗后只刷新监听标记为变化的区域；技能连续遮罩单独同步。</summary>
        private void Update()
        {
            if (!IsInGameUI || _ending || _paused) return;
            _battle.Tick(Time.deltaTime);
            FlushHUDChanges();
        }

        /// <summary>绑定模型只读属性；QF 相等值不通知，回调内不在模拟中途读取组合状态。</summary>
        private void BindHUD()
        {
            UnbindHUD();
            _hudBindings.Add(_battleModel.Health.RegisterWithInitValue(_ => _healthDirty = true));
            _hudBindings.Add(_battleModel.Score.RegisterWithInitValue(_ => _scoreDirty = true));
            _hudBindings.Add(_battleModel.RemainingSeconds.RegisterWithInitValue(_ => _timeDirty = true));
            _hudBindings.Add(_progress.Level.RegisterWithInitValue(_ => _growthDirty = true));
            _hudBindings.Add(_progress.Experience.RegisterWithInitValue(_ => _growthDirty = true));
            _hudBindings.Add(_progress.RequiredExperience.RegisterWithInitValue(_ => _growthDirty = true));
        }

        /// <summary>注销本轮监听，避免缓存面板重开后同一属性触发多份回调。</summary>
        private void UnbindHUD()
        {
            foreach (var binding in _hudBindings) binding.UnRegister();
            _hudBindings.Clear();
            _healthDirty = _scoreDirty = _timeDirty = _growthDirty = false;
        }

        /// <summary>开局与流程切换时主动同步一次完整快照，平时由属性监听驱动区域刷新。</summary>
        /// <param name="immediate">是否跳过过渡动画并立即显示目标值。</param>
        private void RefreshHUD(bool immediate = false)
        {
            _healthDirty = _scoreDirty = _timeDirty = _growthDirty = true;
            FlushHUDChanges(immediate);
        }

        /// <summary>在当前固定步全部结束后合并显示，避免升级先扣经验后改等级产生中间画面。</summary>
        /// <param name="immediate">开局时跳过血条与经验条过渡。</param>
        private void FlushHUDChanges(bool immediate = false)
        {
            if (_hud == null || _battleModel?.Config == null) return;
            if (_healthDirty) _hud.SetHealth(_battleModel.Health.Value, _battleModel.MaxHealth, immediate);
            if (_scoreDirty) _hud.SetScore(_battleModel.Score.Value);
            if (_timeDirty) _hud.SetRemainingTime(_battleModel.RemainingSeconds.Value);
            if (_growthDirty) _hud.SetExperience(_progress.Level.Value, _progress.Experience.Value,
                _progress.RequiredExperience.Value, _progress.MaxLevelReached, immediate);
            _healthDirty = _scoreDirty = _timeDirty = _growthDirty = false;
            // 连续冷却遮罩需要平滑变化；不为每个模拟步广播浮点事件。
            _hud.SetSkillCooldown(Mathf.Max(_battleModel.SkillRemaining, _battleModel.SkillWarningRemaining + _battleModel.SkillImpactRemaining), _battleModel.SkillCooldown);
        }

        /// <summary>接收新候选通知，保存原时间倍率并冻结战斗，异步显示三选一。</summary>
        /// <param name="offer">新候选已就绪的事件数据。</param>
        private void OnUpgradeOffered(UpgradeOfferedEvent offer)
        {
            // 只在第一次选卡时保存倍率；连续升级时不能把已经为 0 的倍率覆盖回去。
            if(!IsInGameUI||_ending)return;
            if(!_paused&&!_choosing)_timeScaleBeforePause=Time.timeScale;
            _choosing=true;Time.timeScale=0;RefreshHUD();
            _audio.SetChoosing(true);
            _hud.Content.interactable=_paused;
            if(!_openingUpgrade)OpenUpgradeAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }
        /// <summary>复制当前候选给面板，加载后再次校验令牌与暂停状态。</summary>
        /// <param name="token">根控制器销毁时取消等待的生命周期令牌。</param>
        private async UniTaskVoid OpenUpgradeAsync(CancellationToken token)
        {
            // 加载途中可能又产生下一次候选，用令牌确认显示的是当前一轮数据。
            _openingUpgrade=true;
            try
            {
                while(_choosing&&IsInGameUI&&_progress.ChoicePending)
                {
                    // 在异步加载前锁定令牌并复制候选，加载完成后再次校验是否仍是同一轮。
                    int ticket=_progress.OfferToken;var choices=_progress.Choices.ToArray();
                    // 展示快照包含实际收益说明与叠层，面板只负责表现和提交意图。
                    var data=new UpgradePanelData{Level=_progress.Level.Value,
                        Token=ticket,
                        Choices=choices,
                        Descriptions=choices.Select(UpgradeDescription).ToArray(),
                        Stacks=choices.Select(c=>_progress.StackCount(c.Kind)).ToArray(),
                        Selected=OnUpgradeSelected
                        
                    };
                    _upgrade=await OpenPanelAsync<UpgradePanel>(data,token);
                    token.ThrowIfCancellationRequested();
                    if(!_choosing||!IsInGameUI||!_progress.ChoicePending){_upgrade.Hide();break;}
                    if(ticket!=_progress.OfferToken)continue;
                    if(_paused)_upgrade.Hide();
                    break;
                }
            }
            catch(OperationCanceledException){}
            catch(Exception error){Debug.LogException(error);SetBattlePaused(true);}
            finally{_openingUpgrade=false;}
        }
        /// <summary>在选中动画完成后提交强化；拒绝后台、旧令牌与重复回调。</summary>
        /// <param name="index">零基列表或卡位索引。</param>
        /// <param name="ticket">点击时捕获的候选令牌，提交前再次校验。</param>
        private bool OnUpgradeSelected(int index,int ticket)
        {
            // 动画完成后再提交；后台暂停或过期令牌不得把同一份强化结算两次。
            if(_paused||!_choosing||_ending||!IsInGameUI||ticket!=_progress.OfferToken||index<0||index>=_progress.Choices.Count)return false;
            string name=_progress.Choices[index].Name;
            if(!this.SendCommand(new ChooseUpgradeCommand(index,ticket)))return false;
            RefreshHUD();_hud.ShowUpgradeToast(name);
            if(!_progress.ChoicePending)
            {
                _choosing=false;_upgrade?.Hide();_hud.Content.interactable=true;
                _audio.SetChoosing(false);
                Time.timeScale=_timeScaleBeforePause;
            }
            return true;
        }
        /// <summary>按剩余强化空间裁剪本次收益，生成符合实际结算的卡面说明。</summary>
        /// <param name="choice">需要生成显示说明的强化定义。</param>
        private string UpgradeDescription(UpgradeDefinition choice)
        {
            // 先按剩余硬上限裁剪说明值，使卡面收益与最终结算一致。
            float amount=choice.Amount;var c=_progress.Config;var m=_progress.Modifiers;
            if(choice.Kind==UpgradeKind.Multishot)amount=Mathf.Min(amount,c.MaxExtraShots-m.ExtraShots);
            if(choice.Kind==UpgradeKind.SkillCooldown)amount=Mathf.Min(amount,c.MaxCooldownReduction-m.CooldownReduction);
            if(choice.Kind==UpgradeKind.Splash)amount=Mathf.Min(amount,c.MaxSplashRatio-m.SplashRatio);
            return choice.FormatDescription(amount);
        }

        /// <summary>接收战斗系统的最终结果，先刷新 HUD 再进入结算流程。</summary>
        /// <param name="result">战斗系统发出的最终结果。</param>
        private void OnBattleEnded(BattleEndedEvent result)
        { RefreshHUD(); EndGame(result.Won, result.Score, result.Seconds); }

        /// <summary>同步规则、时间倍率、音频与暂停遮罩；返回前台后必须由玩家显式继续。</summary>
        /// <param name="paused">是否进入暂停；假表示显式请求继续。</param>
        public void SetBattlePaused(bool paused)
        {
            // 手动暂停覆盖“战斗中/选卡中”两种状态；继续选卡时仍保持 timeScale=0。
            if (!IsInGameUI || _ending || _paused == paused) return;
            this.SendCommand(new PauseBattleCommand(paused));
            if (paused) { if(!_choosing)_timeScaleBeforePause = Time.timeScale; Time.timeScale = 0; }
            else Time.timeScale = _choosing?0:_timeScaleBeforePause;
            _paused = paused;
            _audio.SetPaused(paused);if(!paused)_audio.Play(AudioCue.Resume);
            if (_hud != null) _hud.SetPaused(paused);
            if(_hud!=null)_hud.Content.interactable=paused||!_choosing;
            if(_choosing&&_upgrade!=null){if(paused)_upgrade.Hide();else _upgrade.Show();}
        }

        /// <summary>由战斗逻辑提交结果；UI 层不自行推断胜负。</summary>
        /// <param name="won">是否获胜，由战斗规则决定。</param>
        /// <param name="score">本局分数，负数按零处理。</param>
        /// <param name="survivedSeconds">有效生存秒数，不包含暂停时间。</param>
        public bool EndGame(bool won, int score, float survivedSeconds)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (_performancePreview) return RequestEndGame(won, score, survivedSeconds, false);
#endif
            return RequestEndGame(won, score, survivedSeconds, true);
        }

#if UNITY_EDITOR
        /// <summary>编辑器内预览结算面板，不写入真实最高分存档。</summary>
        /// <param name="won">是否获胜，由战斗规则决定。</param>
        /// <param name="score">本局分数，负数按零处理。</param>
        /// <param name="survivedSeconds">有效生存秒数，不包含暂停时间。</param>
        public bool PreviewEndGame(bool won, int score, float survivedSeconds)
        {
            return RequestEndGame(won, score, survivedSeconds, false);
        }
#endif

        /// <summary>锁定唯一结算流程并暂停战斗，启动结果面板异步加载。</summary>
        /// <param name="won">是否获胜，由战斗规则决定。</param>
        /// <param name="score">本局分数，负数按零处理。</param>
        /// <param name="survivedSeconds">有效生存秒数，不包含暂停时间。</param>
        /// <param name="recordScore">是否允许写入真实最高分；编辑器预览传假。</param>
        private bool RequestEndGame(bool won, int score, float survivedSeconds, bool recordScore)
        {
            if (!IsInGameUI || _switching || _ending) return false;
            _ending = true;
            if(_choosing){_choosing=false;_paused=true;_upgrade?.Hide();}
            this.SendCommand(new PauseBattleCommand(true));
            ShowResultAsync(won, Mathf.Max(0, score), Mathf.Max(0, survivedSeconds), recordScore,
                this.GetCancellationTokenOnDestroy()).Forget();
            return true;
        }

        /// <summary>处理最高分、打开结算面板并禁用战斗输入；异常时保留可操作的暂停界面。</summary>
        /// <param name="won">是否获胜，由战斗规则决定。</param>
        /// <param name="score">本局分数，负数按零处理。</param>
        /// <param name="survivedSeconds">有效生存秒数，不包含暂停时间。</param>
        /// <param name="recordScore">是否允许写入真实最高分；编辑器预览传假。</param>
        /// <param name="token">根控制器销毁时取消等待的生命周期令牌。</param>
        private async UniTaskVoid ShowResultAsync(bool won, int score, float survivedSeconds, bool recordScore, CancellationToken token)
        {
            try
            {
                if (!_paused) { _timeScaleBeforePause = Time.timeScale; _paused = true; }
                Time.timeScale = 0;
                _hud.SetPaused(false);
                _hud.Content.interactable = false;
                _hud.Content.blocksRaycasts = false;
                // 同时记录是否新纪录及最终最高分；编辑器预览分支仅展示，不落盘。
                bool record;
                int best;
                if (recordScore) best = this.GetUtility<IBestScoreStore>().Record(score, out record);
                else
                {
                    var previous = this.GetUtility<IBestScoreStore>().Load();
                    record = score > previous;
                    best = Mathf.Max(previous, score);
                }
                GameEnded?.Invoke(won, score);
                _end = await OpenPanelAsync<GameEndPanel>(new GameEndPanelData {
                    Won = won, Score = score, BestScore = best, IsNewRecord = record,
                    SurvivedSeconds = survivedSeconds, RetryRequested = RestartFromResult,
                    HomeRequested = ReturnToMenu }, token);
                token.ThrowIfCancellationRequested();
                _hud.Hide();
                UnbindHUD();
                IsInGameUI = false;
                IsResultVisible = true;
                Debug.Log("[GameRoot] GameEndPanel 已就绪，保持当前场景。");
            }
            catch (OperationCanceledException) { }
            catch (Exception error)
            {
                Debug.LogException(error);
                if (_hud != null)
                {
                    _hud.Content.interactable = true;
                    _hud.Content.blocksRaycasts = true;
                    _hud.SetPaused(true);
                }
            }
            finally { _ending = false; }
        }

        /// <summary>仅在结果可见且无切换流程时复用开始入口，创建全新单局状态。</summary>
        private void RestartFromResult()
        {
            if (_switching || _ending || !IsResultVisible) return;
            OnStartRequested();
        }

        /// <summary>恢复首次暂停前的倍率并清除选卡/暂停状态，供重开和返回菜单使用。</summary>
        private void RestoreTimeScale()
        {
            if (_paused||_choosing) Time.timeScale = _timeScaleBeforePause;
            _paused = _choosing = false;
            _audio.SetChoosing(false);_audio.SetPaused(false);
            if (_hud != null) _hud.SetPaused(false);
            if(_hud!=null)_hud.Content.interactable=true;
        }

        /// <summary>停止本局、复位时间与音频，隐藏战斗/结算面板并显示主界面。</summary>
        private void ReturnToMenu()
        {
            if (_switching || _ending) return;
            RestoreTimeScale();
            UnbindHUD();
            this.SendCommand(new StopBattleCommand());
            _audio.SetMode(GameMusic.Menu);_audio.Play(AudioCue.Click);
            if (_battleView != null) _battleView.Hide();
            if (_hud != null) _hud.Hide();
            if (_end != null) _end.Hide();
            if(_upgrade!=null)_upgrade.Hide();
            if (_main != null) _main.Show();
            IsInGameUI = false;
            IsResultVisible = false;
            MenuRequested?.Invoke();
        }

        /// <summary>切后台时暂停战斗并挂起音频；回前台仍保留玩家确认式暂停。</summary>
        /// <param name="paused">是否进入暂停；假表示显式请求继续。</param>
        private void OnApplicationPause(bool paused)
        {
            if (paused && IsInGameUI) SetBattlePaused(true);
            _audio?.SetBackground(paused);
        }

        /// <summary>在实际运行平台失焦时暂停并同步音频，编辑器忽略窗口焦点切换。</summary>
        /// <param name="focused">应用是否已取得焦点。</param>
        private void OnApplicationFocus(bool focused)
        {
#if !UNITY_EDITOR
            if (!focused && IsInGameUI) SetBattlePaused(true);
            _audio?.SetBackground(!focused);
#endif
        }

        /// <summary>注销 QF 事件、停止本局并恢复时间倍率，清理外部事件引用。</summary>
        private void OnDestroy()
        {
            UnbindHUD();
            _endSubscription?.UnRegister();
            _upgradeSubscription?.UnRegister();
            _waveSubscription?.UnRegister();
            if (_instance == this && _battle != null) this.SendCommand(new StopBattleCommand());
            if(_instance==this)_audio?.SetBackground(true);
            if (_paused||_choosing) Time.timeScale = _timeScaleBeforePause;
            if (_instance == this) _instance = null;
            StartGameRequested = null; SkillRequested = null;
            GameEnded = null; MenuRequested = null;
        }

        /// <summary>返回游戏唯一 QF 架构，使 Controller 能访问命令、模型、系统和工具。</summary>
        public IArchitecture GetArchitecture() => GameArchitecture.Interface;
    }
}
