using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using YooAsset;

namespace Launcher
{
    /// <summary>
    /// AOT 启动器：热更流程 -> 加载热更程序集 -> 反射进入热更代码。
    /// 挂在 Launch 场景，是包体内唯一不可热更的逻辑。
    /// </summary>
    public class GameLauncher : MonoBehaviour
    {
        [SerializeField] private LaunchConfig _config;
        [Tooltip("场景里常驻的启动面板（UIRoot/Bg 下），留空时运行时会自建一份")]
        [SerializeField] private LaunchPanel _panel;

        private PatchService _patchService;
        private CancellationTokenSource _cts;
        private bool _isFailed;

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);

            if (_panel == null)
            {
                Debug.LogError("[Launcher] GameLauncher._panel 没有连 LaunchPanel（场景 UIRoot/Bg 下的启动面板），启动流程中止");
                return;
            }

            _panel.RetryRequested += Retry;
            _panel.SetStatus("正在启动");
            _panel.SetProgress(0f);
        }

        private void Start()
        {
            if (_panel == null)
                return;

            if (_config == null)
            {
                ShowFailed("启动器没有指定 LaunchConfig");
                return;
            }

            RunFlowAsync().Forget();
        }

        private void Update()
        {
            if (_isFailed == false)
                return;

            if (Input.GetKeyUp(KeyCode.R))
            {
                Retry();
            }
        }

        private void Retry()
        {
            if (!_isFailed || _panel == null) return;
            _isFailed = false;
            _panel.SetStatus("正在重试");
            _panel.SetProgress(0);
            RunFlowAsync().Forget();
        }

        private async UniTaskVoid RunFlowAsync()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            var token = _cts.Token;

            _patchService = new PatchService(_config);
            _patchService.StageChanged += stage => _panel.SetDetail(stage);
            _patchService.ProgressChanged += progress => _panel.SetProgress(progress);
            _patchService.ManifestLoaded += () => ReplaceBackgroundAsync(_patchService.Package, token).Forget();

            var succeeded = await _patchService.RunPatchAsync(token);
            if (this == null || token.IsCancellationRequested)
                return;

            if (succeeded == false)
            {
                ShowFailed(_patchService.Error);
                return;
            }

            _panel.SetProgress(1f);
            _panel.SetStatus("启动完成");

            var hotUpdateAssembly = await HotUpdateLoader.LoadHotUpdateAssemblyAsync(
                _config, _patchService.Package, _config.ShouldLoadDllFromBundle, token);
            if (this == null || token.IsCancellationRequested)
                return;

            if (HotUpdateLoader.InvokeEntry(_config, hotUpdateAssembly, _config.PackageName) == false)
            {
                ShowFailed("热更入口调用失败，请检查入口类型与方法签名");
                return;
            }

            Finish();
        }

        /// <summary>
        /// 清单就绪即尝试用热更背景替换骨架里的纯色兜底，失败不影响热更流程。
        /// </summary>
        private async UniTaskVoid ReplaceBackgroundAsync(ResourcePackage package, CancellationToken token)
        {
            var background = await LaunchArtLoader.LoadBackgroundAsync(package, _config.BackgroundLocation, token);
            if (this == null || _panel == null)
                return;

            _panel.SetBackground(background);
        }

        /// <summary>
        /// 等主界面真的出现了再撤启动面板。
        ///
        /// UIRoot 的 Canvas 是 ScreenSpaceOverlay（m_RenderMode=0），画布上没有面板时露出来的是
        /// 相机的 Solid Color 底色（m_ClearFlags=2）——所以原先"当场销毁启动面板、
        /// GameRoot 再晚两帧才开主界面"的写法，中间那几帧就是黑一下。
        ///
        /// 重叠期间是安全的：启动面板在 Bg 层(-2)、主界面在 Common 层(0)，主界面盖在它上面。
        /// 面板实例名由 UIManager 显式设成类型名（不是 "MainPanel(Clone)"），所以按名字查找可靠。
        ///
        /// 使用真实时间而不是帧数兜底：微信开发工具启动阶段单帧可能耗时数百毫秒，
        /// 固定等待 30 帧会在远程 AssetBundle 尚未加载完成时过早撤掉启动页。
        /// </summary>
        private void Finish()
        {
            HandOffToHotUpdateAsync(_cts.Token).Forget();
        }

        private async UniTaskVoid HandOffToHotUpdateAsync(CancellationToken token)
        {
            const float timeoutSeconds = 20f;
            var deadline = Time.realtimeSinceStartup + timeoutSeconds;

            if (_panel != null)
            {
                _panel.SetStatus("正在进入游戏");
                _panel.SetDetail("正在加载主界面…");
            }

            try
            {
                while (Time.realtimeSinceStartup < deadline)
                {
                    var main = QFramework.UIKit.GetPanel("MainPanel");
                    if (main != null && main.gameObject.activeInHierarchy)
                    {
                        await UniTask.NextFrame(token);
                        Debug.Log("[Launcher] MainPanel 已就绪，启动界面完成交接");

                        if (_panel != null)
                            Destroy(_panel.gameObject);

                        Destroy(gameObject);
                        return;
                    }

                    await UniTask.NextFrame(token);
                }
            }
            catch (System.OperationCanceledException) { return; }

            if (_panel != null)
                ShowFailed("主界面加载超时，请重新启动游戏");

            Debug.LogError($"[Launcher] 等待 MainPanel 超过 {timeoutSeconds:0} 秒，" +
                           "为避免黑屏已保留启动界面。请检查 MainPanel 资源下载和 UIKit 异步加载日志。");
        }

        private void OnDestroy()
        {
            if (_panel != null) _panel.RetryRequested -= Retry;
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;
            LaunchArtLoader.ReleaseBackground();
        }

        private void ShowFailed(string error)
        {
            _isFailed = true;
            _panel.ShowError(error);
            Debug.LogError($"[Launcher] {error}");
        }
    }
}
