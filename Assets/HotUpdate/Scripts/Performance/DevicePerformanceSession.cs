#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using HotUpdate.Battle;
using QFramework;
using Unity.Profiling;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace HotUpdate.Performance
{
    /// <summary>真机隔离规则回放架构；不注册 UI、存档或音频，不污染正在游玩的架构。</summary>
    internal sealed class DevicePerformanceArchitecture : Architecture<DevicePerformanceArchitecture>
    {
        internal static bool Baseline;
        protected override void Init()
        {
            RegisterModel<IBattleModel>(new BattleModel());
            RegisterModel<IRunProgressModel>(new RunProgressModel());
            RegisterSystem<IRunProgressSystem>(new RunProgressSystem());
            RegisterSystem<IBattleSystem>(Baseline ? (IBattleSystem)new DeviceBaselineBattleSystem() : new BattleSystem());
        }
    }

    /// <summary>开发版自动配对测试。每个计时块10个20ms模拟步；计时外检查状态，不统计真实帧率。</summary>
    public sealed class DevicePerformanceSession : MonoBehaviour
    {
        public const string FontCharacters = "真机性能测试正常压力演示自动对比返回关闭开始采样完成失败轮规则计算不含渲染音频保存日志请勿切后台等待预热中手机种子敌人弹丸检查一致秒纯业务状态帧率并非结果已输出请选择1234567890/.:+-() ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
        private static readonly ProfilerMarker BeforeMarker = new ProfilerMarker("Cardboard.Device.Before.10Steps");
        private static readonly ProfilerMarker AfterMarker = new ProfilerMarker("Cardboard.Device.After.10Steps");
        /// <summary>本次真实战场演示使用的参数快照；菜单返回后不覆盖正式配置资产。</summary>
        public static BattleSettings PreviewSettings { get; private set; }
        public bool Busy { get; private set; }
        public string Status { get; private set; } = "请选择正常或压力演示；自动对比只测规则计算。";
        public event Action Changed;
        private bool _cancel;
        private string _session;
        private readonly List<PairResult> _results = new List<PairResult>();

        [Serializable] public sealed class Replay
        {
            public double[] blockMicroseconds = new double[100];
            public int[] enemies = new int[100], projectiles = new int[100];
            [NonSerialized] public ulong[] states = new ulong[100];
        }
        [Serializable] public sealed class PairResult
        {
            public string session, scenario;
            public int pair, stepsPerBlock = 10, blocks = 100;
            public bool stateIdentical;
            public Replay before, after;
        }

        /// <summary>复用现有两档资产快照；每次返回独立对象以防正式战斗回写。</summary>
        public static BattleSettings Settings(string name) => JsonUtility.FromJson<BattleSettings>(
            name == "Stress" ? DevicePerformancePresets.Stress : DevicePerformancePresets.Normal).Snapshot();

        public static void SetPreview(string name) => PreviewSettings = Settings(name);
        public static void ClearPreview() => PreviewSettings = null;

        public void Run()
        {
            if (Busy) return;
            Busy = true; _cancel = false; _results.Clear();
            _session = DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ");
            StartCoroutine(Compare());
        }

        private void ReportStatus(string status) { Status = status; Changed?.Invoke(); }

        private IEnumerator Compare()
        {
            var meta = new Dictionary<string, object>
            {
                {"session", _session}, {"utc", DateTime.UtcNow.ToString("O")},
                {"scope", "isolated full battle rules; 10 fixed steps per timed block, simulation [10,30) seconds; no rendering/UI/audio listeners"},
                {"deviceModel", SystemInfo.deviceModel}, {"os", SystemInfo.operatingSystem},
                {"gpu", SystemInfo.graphicsDeviceName}, {"unity", Application.unityVersion},
                {"screenWidth", Screen.width}, {"screenHeight", Screen.height},
                {"quality", QualitySettings.GetQualityLevel()}, {"development", Debug.isDebugBuild},
                {"clockFrequency", Stopwatch.Frequency}, {"clockResolutionTicks", ClockResolution()},
                {"normalConfig", DevicePerformancePresets.Normal}, {"stressConfig", DevicePerformancePresets.Stress}
            };
#if (WEIXINMINIGAME || UNITY_WECHATMINIGAME) && !UNITY_EDITOR
            try
            {
                var device = WeChatWASM.WX.GetDeviceInfo();
                var system = WeChatWASM.WX.GetSystemInfoSync();
                meta["wechatDevice"] = JsonUtility.ToJson(device);
                meta["wechatVersion"] = system.version;
                meta["wechatSDKVersion"] = system.SDKVersion;
                meta["wechatPlatform"] = system.platform;
            }
            catch (Exception error) { meta["metadataError"] = error.Message; }
#endif
            Debug.Log("[DEVICEPERF_META] " + Newtonsoft.Json.JsonConvert.SerializeObject(meta));
            // 首次解释执行、池预热及字典初始化不进入计时结果。两版均预热完整相同时段。
            foreach (string name in new[] { "Normal", "Stress" })
            {
                ReportStatus("预热中 " + name);
                yield return ReplayRun(name, true, result => { });
                yield return ReplayRun(name, false, result => { });
                for (int pair = 0; pair < 3 && !_cancel; pair++)
                {
                    ReportStatus("采样 " + name + " " + (pair + 1) + "/3，请勿切后台");
                    Replay before = null, after = null;
                    if ((pair & 1) == 0)
                    {
                        yield return ReplayRun(name, true, value => before = value);
                        yield return ReplayRun(name, false, value => after = value);
                    }
                    else
                    {
                        yield return ReplayRun(name, false, value => after = value);
                        yield return ReplayRun(name, true, value => before = value);
                    }
                    if (_cancel || before == null || after == null) break;
                    bool identical = true;
                    for (int block = 0; block < before.states.Length; block++)
                        identical &= before.states[block] == after.states[block] &&
                            before.enemies[block] == after.enemies[block] && before.projectiles[block] == after.projectiles[block];
                    var result = new PairResult { session = _session, scenario = name, pair = pair,
                        stateIdentical = identical, before = before, after = after };
                    _results.Add(result);
                    Debug.Log("[DEVICEPERF_PAIR] " + JsonUtility.ToJson(result));
                    if (!identical) { _cancel = true; ReportStatus("失败：前后状态检查不一致"); }
                    yield return null;
                }
            }
            Busy = false;
            bool valid = !_cancel && _results.Count == 6;
            Debug.Log("[DEVICEPERF_DONE] " + JsonUtility.ToJson(new Completion { session = _session, valid = valid, pairs = _results.Count }));
            ReportStatus(valid ? "采样完成，结果已输出日志。" : "采样失败或切后台，本轮数据不可作有效结论。");
        }

        [Serializable] private sealed class Completion { public string session; public bool valid; public int pairs; }

        private IEnumerator ReplayRun(string scenario, bool baseline, Action<Replay> completed)
        {
            DevicePerformanceArchitecture.Baseline = baseline;
            var architecture = DevicePerformanceArchitecture.Interface;
            try
            {
                var battle = architecture.GetSystem<IBattleSystem>();
                var model = architecture.GetModel<IBattleModel>();
                battle.StartBattle(Settings(scenario));
                long sliceStart = Stopwatch.GetTimestamp();
                for (int step = 0; step < 500 && !_cancel; step++)
                {
                    battle.Tick(.02f);
                    if ((step % 25) == 0 && SliceFinished(sliceStart)) { yield return null; sliceStart = Stopwatch.GetTimestamp(); }
                }
                var result = new Replay();
                var marker = baseline ? BeforeMarker : AfterMarker;
                for (int block = 0; block < 100 && !_cancel; block++)
                {
                    long start;
                    using (marker.Auto())
                    {
                        start = Stopwatch.GetTimestamp();
                        for (int step = 0; step < 10; step++) battle.Tick(.02f);
                        result.blockMicroseconds[block] = (Stopwatch.GetTimestamp() - start) * 1000000d / Stopwatch.Frequency;
                    }
                    // 哈希、负载记录、序列化与 UI 更新均在计时范围外。
                    result.states[block] = DevicePerformanceState.StateDigest(model);
                    result.enemies[block] = model.Enemies.Count;
                    result.projectiles[block] = model.Projectiles.Count;
                    if (SliceFinished(sliceStart)) { yield return null; sliceStart = Stopwatch.GetTimestamp(); }
                }
                if (!_cancel) completed(result);
            }
            finally { architecture.Deinit(); DevicePerformanceArchitecture.Baseline = false; }
        }

        private static bool SliceFinished(long start) => Stopwatch.GetTimestamp() - start > Stopwatch.Frequency / 200;
        private static long ClockResolution()
        {
            long previous = Stopwatch.GetTimestamp(), minimum = long.MaxValue;
            for (int i = 0; i < 10000; i++) { long now = Stopwatch.GetTimestamp(); if (now > previous) minimum = Math.Min(minimum, now - previous); previous = now; }
            return minimum == long.MaxValue ? 0 : minimum;
        }
        private void OnApplicationPause(bool paused) { if (paused && Busy) _cancel = true; }
        private void OnApplicationFocus(bool focused) { if (!focused && Busy) _cancel = true; }
        private void OnDestroy() { _cancel = true; }
    }
}
#endif
