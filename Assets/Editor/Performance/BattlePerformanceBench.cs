using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using HotUpdate;
using HotUpdate.Battle;
using QFramework;
using QFramework.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace CardboardBattle.Performance
{
    /// <summary>独立性能架构，只注册真实战斗与成长规则；不触碰存档、音频或游戏架构实例。</summary>
    public sealed class PerformanceArchitecture : Architecture<PerformanceArchitecture>
    {
        /// <summary>仅用于隔离的配对基准，生产架构始终注册正式 BattleSystem。</summary>
        internal static bool UseBaseline;
        protected override void Init()
        {
            RegisterModel<IBattleModel>(new BattleModel());
            RegisterModel<IRunProgressModel>(new RunProgressModel());
            RegisterSystem<IRunProgressSystem>(new RunProgressSystem());
            RegisterSystem<IBattleSystem>(UseBaseline ? (IBattleSystem)new BaselineBattleSystem() : new BattleSystem());
        }
    }

    /// <summary>两档同状态配对基准与真实战场演示入口，全部为 Editor 工具，不纳入正式构建。</summary>
    public static class BattlePerformanceBench
    {
        private const string PresetFolder = "Assets/Performance/Configs";
        private const string OutputFolder = "Assets/Art/Documentation/Performance";
        private static volatile int _sink;
        private static BattleSettings _previewOriginal;
        private static BattleConfig _previewConfig;
        private static BattleSettings _previewSettings;
        private static double _previewDeadline;
        private static bool _previewScoreExisted;
        private static int _previewBestScore;

        [Serializable]
        public sealed class Sample
        {
            public string scenario;
            public float battleSecond;
            public int enemies, projectiles, friendlyProjectiles;
            public double beforeMeanMicroseconds, afterMeanMicroseconds, beforeP95Microseconds, afterP95Microseconds;
            public double[] beforeWindowsMicroseconds, afterWindowsMicroseconds;
            public long beforeRecordsVisited, afterRecordsOrIndexLookups;
            public int semanticChecks;
        }

        [Serializable]
        public sealed class Report
        {
            public string evidenceLevel = "Unity Editor / CPU query microbenchmark; not target-device or frame-rate evidence";
            public string utc, unity, operatingSystem, cpu, gpu, activeBuildTarget;
            public bool developmentBuild, deepProfiling = false, resolutionOrQualityChanged = false;
            public int processorCount, repetitionsPerWindow = 2000, windowsPerVariant = 10;
            public string sampling = "Same real battle snapshots at 10/20/30 seconds; paired ABBA blocks; 400 warm-up groups; each group selects once and resolves every live friendly projectile target once.";
            public string scope = "Measures SelectTarget + FindEnemy only. Excludes spawning, movement, rendering, QF event delivery, index maintenance and stopwatch setup. P95 is across block means, not frame P95.";
            public string workloadDisclosure = "Both presets use seed 42, 90-second rule, base HP 100000, growth disabled and no skill input for reproducibility. Normal otherwise inherits game settings. Stress changes spawn interval/batch, enemy HP, fire intervals, speeds and caps; see preset JSON. Same content/quality within each before-after pair.";
            public string normalConfigJson, stressConfigJson;
            public Sample[] samples;
            public FullRun[] fullRuleRuns;
        }

        [Serializable]
        public sealed class FullRun
        {
            public string scenario;
            public int pair;
            public double beforeMeanTickMicroseconds, afterMeanTickMicroseconds;
            public double beforeP95TickMicroseconds, afterP95TickMicroseconds;
            public int comparedSteps;
            public bool identicalStateReplay;
            public double[] beforeTickMicroseconds, afterTickMicroseconds;
        }

        private sealed class Replay
        {
            public double[] ticks;
            public ulong[] states;
        }

        [MenuItem("纸箱堡垒/性能/1. 正常档战场演示")]
        public static void PreviewNormal() => Preview("Normal");

        [MenuItem("纸箱堡垒/性能/2. 压力档战场演示")]
        public static void PreviewStress() => Preview("Stress");

        [MenuItem("纸箱堡垒/性能/3. 两档同条件 CPU 对比并导出")]
        public static void RunAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请先退出播放；基准使用独立架构，不与正在运行的战斗争用 CPU。");
            EnsurePresets();
            var report = new Report
            {
                utc = DateTime.UtcNow.ToString("O"), unity = Application.unityVersion,
                operatingSystem = SystemInfo.operatingSystem, cpu = SystemInfo.processorType,
                gpu = SystemInfo.graphicsDeviceName, processorCount = SystemInfo.processorCount,
                activeBuildTarget = EditorUserBuildSettings.activeBuildTarget.ToString(),
                developmentBuild = EditorUserBuildSettings.development,
                normalConfigJson = JsonUtility.ToJson(LoadPreset("Normal").Settings),
                stressConfigJson = JsonUtility.ToJson(LoadPreset("Stress").Settings)
            };
            var samples = new List<Sample>();
            foreach (string name in new[] { "Normal", "Stress" })
            {
                PerformanceArchitecture.UseBaseline = false;
                var architecture = PerformanceArchitecture.Interface;
                try
                {
                    var battle = architecture.GetSystem<IBattleSystem>();
                    var model = architecture.GetModel<IBattleModel>();
                    battle.StartBattle(LoadPreset(name).Settings);
                    var legacy = new LegacyTargetQueries(model);
                    Func<HashSet<int>, EnemyState> legacySelect = legacy.SelectTarget;
                    Func<int, EnemyState> legacyFind = legacy.FindEnemy;
                    var select = (Func<HashSet<int>, EnemyState>)Delegate.CreateDelegate(typeof(Func<HashSet<int>, EnemyState>),
                        battle, typeof(BattleSystem).GetMethod("SelectTarget", BindingFlags.Instance | BindingFlags.NonPublic));
                    var find = (Func<int, EnemyState>)Delegate.CreateDelegate(typeof(Func<int, EnemyState>),
                        battle, typeof(BattleSystem).GetMethod("FindEnemy", BindingFlags.Instance | BindingFlags.NonPublic));
                    for (int stamp = 1; stamp <= 3; stamp++)
                    {
                        // 固定 20ms 驱动到同一时段；仅从真实规则生成快照，不手工拼造目标与弹丸。
                        while (model.Elapsed + .00001f < stamp * 10) battle.Tick(.02f);
                        var ids = ((List<ProjectileState>)model.Projectiles).Where(b => !b.Hostile).Select(b => b.TargetId).ToArray();
                        int checks = 0;
                        foreach (var enemy in model.Enemies)
                        {
                            if (!ReferenceEquals(legacy.FindEnemy(enemy.Id), find(enemy.Id))) throw new InvalidOperationException("目标索引语义不一致");
                            checks++;
                        }
                        if (!ReferenceEquals(legacy.FindEnemy(-1), find(-1))) throw new InvalidOperationException("无效编号语义不一致");
                        var excluded = new HashSet<int>();
                        for (int selection = 0; selection < 4; selection++)
                        {
                            var previous = legacy.SelectTarget(excluded); var current = select(excluded);
                            if (!ReferenceEquals(previous, current)) throw new InvalidOperationException("自动选敌或排除目标语义不一致");
                            checks++; if (current != null) excluded.Add(current.Id);
                        }
                        Action before = () =>
                        {
                            var target = legacySelect(null); int sum = target?.Id ?? 0;
                            for (int i = 0; i < ids.Length; i++) sum ^= legacyFind(ids[i])?.Id ?? 0;
                            _sink = sum;
                        };
                        Action after = () =>
                        {
                            var target = select(null); int sum = target?.Id ?? 0;
                            for (int i = 0; i < ids.Length; i++) sum ^= find(ids[i])?.Id ?? 0;
                            _sink = sum;
                        };
                        for (int warm = 0; warm < 400; warm++) { before(); after(); }
                        var oldWindows = new double[10]; var newWindows = new double[10];
                        // 两个策略交替先测，减少温度、调度与 JIT 顺序对结果的偏置。
                        for (int window = 0; window < 10; window++)
                        {
                            if ((window & 1) == 0) { oldWindows[window] = Measure(before); newWindows[window] = Measure(after); }
                            else { newWindows[window] = Measure(after); oldWindows[window] = Measure(before); }
                        }
                        long oldVisits, newVisits;
                        CountWork(model, ids, out oldVisits, out newVisits);
                        samples.Add(new Sample
                        {
                            scenario = name, battleSecond = model.Elapsed, enemies = model.Enemies.Count,
                            projectiles = model.Projectiles.Count, friendlyProjectiles = ids.Length,
                            beforeMeanMicroseconds = oldWindows.Average(), afterMeanMicroseconds = newWindows.Average(),
                            beforeP95Microseconds = Percentile95(oldWindows), afterP95Microseconds = Percentile95(newWindows),
                            beforeWindowsMicroseconds = oldWindows, afterWindowsMicroseconds = newWindows,
                            beforeRecordsVisited = oldVisits, afterRecordsOrIndexLookups = newVisits, semanticChecks = checks + 1
                        });
                    }
                }
                finally { architecture.Deinit(); }
            }
            report.samples = samples.ToArray();
            var fullRuns = new List<FullRun>();
            foreach (string name in new[] { "Normal", "Stress" })
            {
                // 两个实现都执行同一完整规则：新增索引的维护成本也计入，而非只计查询收益。
                RunReplay(name, true); RunReplay(name, false);
                for (int pair = 0; pair < 6; pair++)
                {
                    Replay before, after;
                    if ((pair & 1) == 0) { before = RunReplay(name, true); after = RunReplay(name, false); }
                    else { after = RunReplay(name, false); before = RunReplay(name, true); }
                    if (!before.states.SequenceEqual(after.states)) throw new InvalidOperationException("完整固定步状态回放与优化前不一致");
                    fullRuns.Add(new FullRun
                    {
                        scenario = name, pair = pair,
                        beforeMeanTickMicroseconds = before.ticks.Average(), afterMeanTickMicroseconds = after.ticks.Average(),
                        beforeP95TickMicroseconds = Percentile95(before.ticks), afterP95TickMicroseconds = Percentile95(after.ticks),
                        comparedSteps = before.ticks.Length, identicalStateReplay = true,
                        beforeTickMicroseconds = before.ticks, afterTickMicroseconds = after.ticks
                    });
                }
            }
            report.fullRuleRuns = fullRuns.ToArray();
            report.scope += " Full-rule runs separately measure complete IBattleSystem.Tick including index maintenance, 20ms steps in [10,30) battle seconds, with state digests checked after each step. No rendering/UI/audio listeners in either rule architecture.";
            Directory.CreateDirectory(OutputFolder);
            string path = OutputFolder + "/UnityCpuComparison.json";
            File.WriteAllText(path, JsonUtility.ToJson(report, true));
            string csv = "scenario,battle_second,enemies,projectiles,friendly_projectiles,before_us,after_us,before_record_visits,after_record_visits_or_index_lookups\n";
            foreach (var sample in report.samples)
                csv += FormattableString.Invariant($"{sample.scenario},{sample.battleSecond:F2},{sample.enemies},{sample.projectiles},{sample.friendlyProjectiles},{sample.beforeMeanMicroseconds:F6},{sample.afterMeanMicroseconds:F6},{sample.beforeRecordsVisited},{sample.afterRecordsOrIndexLookups}\n");
            File.WriteAllText(OutputFolder + "/UnityCpuComparison.csv", csv);
            using (var writer = new StreamWriter(OutputFolder + "/UnityFullTickSamples.csv"))
            {
                writer.WriteLine("scenario,pair,step_in_window,before_tick_us,after_tick_us,state_identical");
                foreach (var run in report.fullRuleRuns)
                    for (int step = 0; step < run.comparedSteps; step++)
                        writer.WriteLine(FormattableString.Invariant($"{run.scenario},{run.pair},{step},{run.beforeTickMicroseconds[step]:F6},{run.afterTickMicroseconds[step]:F6},true"));
            }
            AssetDatabase.Refresh();
            Debug.Log("[性能] 两档配对基准已完成：" + path + "。这些是 Editor 查询 CPU 证据，不代表目标平台帧率。");
        }

        private static double Measure(Action action)
        {
            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < 2000; i++) action();
            return (Stopwatch.GetTimestamp() - start) * 1000000d / Stopwatch.Frequency / 2000;
        }

        private static Replay RunReplay(string name, bool baseline)
        {
            PerformanceArchitecture.UseBaseline = baseline;
            var architecture = PerformanceArchitecture.Interface;
            try
            {
                var battle = architecture.GetSystem<IBattleSystem>();
                var model = architecture.GetModel<IBattleModel>();
                battle.StartBattle(LoadPreset(name).Settings);
                for (int warm = 0; warm < 500; warm++) battle.Tick(.02f);
                var result = new Replay { ticks = new double[1000], states = new ulong[1000] };
                for (int step = 0; step < result.ticks.Length; step++)
                {
                    long start = Stopwatch.GetTimestamp();
                    battle.Tick(.02f);
                    result.ticks[step] = (Stopwatch.GetTimestamp() - start) * 1000000d / Stopwatch.Frequency;
                    // 哈希放在计时之外：按每步比较身份、坐标、生命、弹丸及技能状态，保证负载相同。
                    result.states[step] = StateDigest(model);
                }
                return result;
            }
            finally { architecture.Deinit(); PerformanceArchitecture.UseBaseline = false; }
        }

        private static ulong StateDigest(IBattleModel model)
        {
            unchecked
            {
                ulong hash = 1469598103934665603UL;
                hash = (hash ^ (uint)model.Health.Value) * 1099511628211UL;
                hash = (hash ^ (uint)model.Score.Value) * 1099511628211UL;
                hash = (hash ^ (uint)model.Elapsed.GetHashCode()) * 1099511628211UL;
                hash = (hash ^ (uint)model.Status) * 1099511628211UL;
                hash = (hash ^ (uint)model.Spawned) * 1099511628211UL;
                hash = (hash ^ (uint)model.Killed) * 1099511628211UL;
                hash = (hash ^ (uint)model.SkillRemaining.GetHashCode()) * 1099511628211UL;
                hash = (hash ^ (uint)model.TurretDirection.GetHashCode()) * 1099511628211UL;
                foreach (var enemy in model.Enemies)
                {
                    hash = (hash ^ (uint)enemy.Id) * 1099511628211UL;
                    hash = (hash ^ (uint)enemy.Position.GetHashCode()) * 1099511628211UL;
                    hash = (hash ^ (uint)enemy.Health) * 1099511628211UL;
                    hash = (hash ^ (uint)enemy.AttackTimer.GetHashCode()) * 1099511628211UL;
                }
                foreach (var bullet in model.Projectiles)
                {
                    hash = (hash ^ (uint)bullet.Id) * 1099511628211UL;
                    hash = (hash ^ (uint)bullet.Position.GetHashCode()) * 1099511628211UL;
                    hash = (hash ^ (uint)bullet.TargetId) * 1099511628211UL;
                    hash = (hash ^ (uint)bullet.Damage) * 1099511628211UL;
                    hash = (hash ^ (uint)bullet.Hostile.GetHashCode()) * 1099511628211UL;
                }
                return hash;
            }
        }

        private static double Percentile95(double[] values)
        {
            var sorted = (double[])values.Clone(); Array.Sort(sorted);
            return sorted[Mathf.CeilToInt(sorted.Length * .95f) - 1];
        }

        /// <summary>在计时之外按相同分支统计实际访问量，不给原版计时额外加入逐项计数成本。</summary>
        private static void CountWork(IBattleModel model, int[] ids, out long before, out long after)
        {
            before = after = 0; float nearest = float.MaxValue;
            foreach (var enemy in model.Enemies)
            {
                before++; after++;
                float distance = (enemy.Position - BattleSystem.TurretPosition).sqrMagnitude;
                if (distance > model.Config.Turret.Range * model.Config.Turret.Range || distance >= nearest) continue;
                int incoming = 0; after++;
                foreach (var bullet in (List<ProjectileState>)model.Projectiles)
                { before++; if (!bullet.Hostile && bullet.TargetId == enemy.Id) incoming += bullet.Damage; }
                if (incoming < enemy.Health) nearest = distance;
            }
            foreach (int id in ids)
            {
                after++;
                foreach (var enemy in model.Enemies) { before++; if (enemy.Id == id) break; }
            }
        }

        private static BattleConfig LoadPreset(string name) => AssetDatabase.LoadAssetAtPath<BattleConfig>(PresetFolder + "/" + name + ".asset");

        /// <summary>只创建缺失预设，保留策划对现有两档配置的调整。</summary>
        public static void EnsurePresets()
        {
            Directory.CreateDirectory(PresetFolder);
            var source = AssetDatabase.LoadAssetAtPath<BattleConfig>("Assets/HotUpdate/Configs/BattleConfig.asset").Settings;
            foreach (string name in new[] { "Normal", "Stress" })
            {
                if (LoadPreset(name) != null) continue;
                var asset = ScriptableObject.CreateInstance<BattleConfig>(); asset.Settings = source.Snapshot();
                var config = asset.Settings; config.RandomSeed = 42; config.BaseHealth = 100000; config.Growth.Enabled = false;
                if (name == "Stress")
                {
                    config.MaxEnemies = 100; config.MaxProjectiles = 256;
                    config.Plane.Health = config.Tank.Health = 100000;
                    config.Phases = new[] { new SpawnPhase { Interval = .05f, Batch = 8, TankChance = .35f } };
                    config.Plane.Speed = config.Tank.Speed = .25f;
                    config.Tank.AttackRange = 20; config.Tank.AttackInterval = .2f; config.Tank.ProjectileSpeed = .1f;
                    config.Turret.Range = 30; config.Turret.Damage = 1; config.Turret.FireInterval = .05f; config.Turret.ProjectileSpeed = .1f;
                }
                config.Validate(); AssetDatabase.CreateAsset(asset, PresetFolder + "/" + name + ".asset");
            }
            AssetDatabase.SaveAssets();
        }

        private static void Preview(string name)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请先退出播放，再选择正常或压力演示。");
            EnsurePresets();
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            SessionState.SetString("CardboardPerformance.Preview", name);
            EditorSceneManager.OpenScene("Assets/Scenes/Main.scene");
            EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod]
        private static void RegisterPreviewLifecycle()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                string name = SessionState.GetString("CardboardPerformance.Preview", "");
                SessionState.EraseString("CardboardPerformance.Preview");
                if (string.IsNullOrEmpty(name)) return;
                _previewSettings = LoadPreset(name).Settings.Snapshot();
                _previewScoreExisted = PlayerPrefs.HasKey(HotUpdate.Utility.BestScoreStore.Key);
                _previewBestScore = PlayerPrefs.GetInt(HotUpdate.Utility.BestScoreStore.Key, 0);
                _previewDeadline = EditorApplication.timeSinceStartup + 60;
                EditorApplication.update += TryStartPreview;
            }
            if (state == PlayModeStateChange.ExitingPlayMode || state == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.update -= TryStartPreview;
                RestorePreviewConfig();
            }
        }

        private static void TryStartPreview()
        {
            if (EditorApplication.timeSinceStartup > _previewDeadline)
            { EditorApplication.update -= TryStartPreview; Debug.LogError("[性能] 等待启动超时，请检查 LaunchPanel 提示。"); return; }
            var root = UnityEngine.Object.FindObjectOfType<GameRoot>();
            if (root == null || !root.IsMainPanelReady) return;
            EditorApplication.update -= TryStartPreview;
            _previewConfig = AssetDatabase.LoadAssetAtPath<BattleConfig>("Assets/HotUpdate/Configs/BattleConfig.asset");
            _previewOriginal = _previewConfig.Settings;
            _previewConfig.Settings = _previewSettings;
            // 只替换播放期间内存中的配置，停止播放时恢复；不写入正式战斗资产。
            ((MainPanel)UIKit.GetPanel("MainPanel")).StartButton.onClick.Invoke();
            Debug.Log("[性能] 已进入固定种子的战场演示。原画质和完整技能表现保持一致；停止播放恢复正式配置。");
        }

        private static void RestorePreviewConfig()
        {
            if (_previewSettings != null)
            {
                if (_previewScoreExisted) PlayerPrefs.SetInt(HotUpdate.Utility.BestScoreStore.Key, _previewBestScore);
                else PlayerPrefs.DeleteKey(HotUpdate.Utility.BestScoreStore.Key);
                PlayerPrefs.Save();
            }
            if (_previewConfig != null && _previewOriginal != null) _previewConfig.Settings = _previewOriginal;
            _previewConfig = null; _previewOriginal = _previewSettings = null;
        }
    }
}
