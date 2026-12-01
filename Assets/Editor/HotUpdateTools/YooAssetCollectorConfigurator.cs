using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using YooAsset.Editor;

namespace Launcher.EditorTool
{
    /// <summary>
    /// 当前守点游戏的资源入口：QF 面板、音频库、热更 DLL、AOT 元数据及启动背景。
    /// 战斗配置、字体、贴图、材质通过 prefab / ScriptableObject 依赖进入包，不递归收集整个 Art。
    /// 编辑器模拟允许 DLL 未生成；真实构建由 ValidateForBuild 严格检查。
    /// </summary>
    public static class YooAssetCollectorConfigurator
    {
        private struct CollectorRule
        {
            public readonly string Group;
            public readonly string CollectPath;
            public readonly string Tags;
            public readonly string PackRule;

            public CollectorRule(string group, string collectPath, string tags, string packRule)
            {
                Group = group;
                CollectPath = collectPath;
                Tags = tags;
                PackRule = packRule;
            }
        }

        private static readonly CollectorRule[] Rules = BuildRules();

        private static CollectorRule[] BuildRules()
        {
            const string Sep = HotUpdateToolPaths.TagSeparator;
            const string boot = HotUpdateToolPaths.BootTag;
            const string ui = HotUpdateToolPaths.UiTag;

            return new[]
            {
                new CollectorRule("UI", HotUpdateToolPaths.HotUpdatePrefabUIDir, boot + Sep + ui, nameof(PackDirectory)),
                new CollectorRule("Audio", HotUpdateToolPaths.AudioConfigDir, HotUpdateToolPaths.AudioTag, nameof(PackDirectory)),
                new CollectorRule("Boot", HotUpdateToolPaths.HotUpdateDllDir, boot, nameof(PackDirectory)),
                new CollectorRule("Boot", HotUpdateToolPaths.AOTMetaDllDir, boot, nameof(PackDirectory)),
                new CollectorRule("Loading", HotUpdateToolPaths.LoadingBackgroundPath, boot, nameof(PackSeparately)),
            };
        }

        [MenuItem("热更工具/1. 初始化 YooAsset 收集器配置", false, 110)]
        public static void InitializeCollectorSettings()
        {
            HotUpdateToolPaths.CreateFolders();

            var setting = BundleCollectorSettingData.Setting;
            setting.UniqueBundleName = true;

            var config=AssetDatabase.LoadAssetAtPath<LaunchConfig>(HotUpdateToolPaths.LaunchConfigPath);
            var package = GetOrCreatePackage(setting, config!=null?config.PackageName:HotUpdateToolPaths.DefaultPackageName);
            package.EnableAddressable = true;
            package.IncludeAssetGUID = false;
            package.LocationToLower = false;
            package.SupportExtensionless = true;
            package.AutoCollectShaders = true;
            package.IgnoreRuleName = nameof(NormalIgnoreRule);

            PruneMissingPaths(package);
            PruneParentCollectors(package);

            int created = 0;
            int updated = 0;
            foreach (var rule in Rules)
            {
                if (!File.Exists(rule.CollectPath))
                {
                    if(Path.HasExtension(rule.CollectPath))throw new FileNotFoundException("缺少收集入口文件："+rule.CollectPath);
                    HotUpdateToolPaths.EnsureFolder(rule.CollectPath);
                }
                if (ApplyCollector(package, rule))
                    created++;
                else
                    updated++;
            }

            ReportUndeclared(package);

            BundleCollectorSettingData.ModifyPackage(package);
            BundleCollectorSettingData.SaveFile();
            AssetDatabase.Refresh();

            Debug.Log($"[热更工具] 收集器配置已写入：新建 {created} 个、更新 {updated} 个（规则表共 {Rules.Length} 条）");

            Validate(package);
        }

        /// <summary>
        /// 三条校验，全部是"跑一次就能确认链路通不通"，不是装饰：
        /// 空清单就是 YooAsset ErrorCode202 的直接成因，面板地址对不上就是主界面打不开的直接成因。
        /// </summary>
        public static List<string> ValidateForBuild(bool requireDlls=false)
        { return CollectProblems(GetOrCreatePackage(BundleCollectorSettingData.Setting,HotUpdateToolPaths.LoadLaunchConfig().PackageName),requireDlls); }

        private static void Validate(BundleCollectorPackage package)
        {
            var problems=CollectProblems(package,false);
            if(problems.Count==0) Debug.Log("[热更工具] 收集器、面板、音频及中文字库校验通过。");
            else Debug.LogError("[热更工具] 收集器校验失败：\n"+string.Join("\n",problems));
        }

        private static List<string> CollectProblems(BundleCollectorPackage package,bool requireDlls)
        {
            var problems = new List<string>();

            // ① 可打包资源总数为 0 —— 202 的判据，必须在写完之后测，而不是写之前假设
            int total = 0;
            foreach (var rule in Rules)
            {
                BundleCollectorGroup owner;
                var collector=FindCollector(package,rule.CollectPath,out owner);
                if(collector==null)problems.Add("缺少实际收集器："+rule.CollectPath);
                else if(collector.CollectorType!=ECollectorType.MainAssetCollector||collector.AddressRuleName!=nameof(AddressByFileName)||collector.AssetTags!=rule.Tags)
                    problems.Add("收集器地址规则或标签不一致："+rule.CollectPath);
                if (Directory.Exists(rule.CollectPath) == false && File.Exists(rule.CollectPath) == false)
                {
                    problems.Add($"收集目录不存在：{rule.CollectPath}");
                    continue;
                }

                int n = CountAssets(rule.CollectPath);
                total += n;
                if (n == 0 && (requireDlls || (rule.CollectPath != HotUpdateToolPaths.HotUpdateDllDir && rule.CollectPath != HotUpdateToolPaths.AOTMetaDllDir)))
                    problems.Add($"收集目录为空（0 个可打包资源）：{rule.CollectPath}  标签={rule.Tags}");
            }

            if (total == 0)
                problems.Add("合计可打包资源 = 0 ⇒ Play 时 EditorSimulateBuildInvoker 必抛 [ErrorCode202] Pack asset list is empty");

            problems.AddRange(ValidatePanelAddresses());
            problems.AddRange(ValidateLaunchAddresses(requireDlls));

            problems.AddRange(GameTextCoverageValidator.Check());
            if(FindAssetByAddress("CardboardAudioBank")==null)problems.Add("缺少可寻址音频库 CardboardAudioBank");

            try
            {
                BundleCollectorSettingData.Setting.CheckPackageConfigError(package.PackageName);
            }
            catch (Exception e)
            {
                problems.Add($"收集器配置校验失败：{e.Message}");
            }

            return problems;
        }

        /// <summary>
        /// 每个 UIPanel 子类都必须有一个同名 prefab 落在 UI 收集目录里。
        /// YooAssetPanelLoader.ResolveLocation 取的是 PanelType.Name，
        /// 收集器用的是 AddressByFileName —— 两者只有在"文件名==类名"时才等价。
        /// </summary>
        private static IEnumerable<string> ValidatePanelAddresses()
        {
            var list = new List<string>();
            var panelBase = FindType("QFramework.UIPanel");
            if (panelBase == null)
            {
                list.Add("找不到 QFramework.UIPanel，面板寻址校验没跑成（不是通过）");
                return list;
            }

            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                // 只扫热更程序集：QFramework 自带 UIPanel 子类，扫全部会把框架的也报成缺 prefab
                if (assembly.GetName().Name != "HotUpdate")
                    continue;

                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException) { continue; }

                foreach (var type in types)
                {
                    if (type.IsAbstract || type.IsGenericTypeDefinition)
                        continue;
                    if (!type.IsSubclassOf(panelBase))
                        continue;

                    var expected = $"{HotUpdateToolPaths.HotUpdatePrefabUIDir}/{type.Name}.prefab";
                    if (File.Exists(expected) == false)
                        list.Add($"面板 {type.Name} 没有同名 prefab：缺 {expected}");
                }
            }

            return list;
        }

        /// <summary>
        /// LaunchConfig 里写死的地址必须真的能被收集器解析出来。
        /// 今天实测：BackgroundLocation=launch_bg，而 Launcher/Art 下只有
        /// launch-background-1920x1080.jpg ⇒ 地址不等价，背景永远加载失败走兜底色。
        /// </summary>
        private static IEnumerable<string> ValidateLaunchAddresses(bool requireDlls)
        {
            var list = new List<string>();
            LaunchConfig config;
            try { config = HotUpdateToolPaths.LoadLaunchConfig(); }
            catch (Exception e) { return new[] { $"读不到 LaunchConfig：{e.Message}" }; }

            if (string.IsNullOrEmpty(config.BackgroundLocation) == false &&
                FindAssetByAddress(config.BackgroundLocation) == null)
            {
                list.Add($"LaunchConfig.BackgroundLocation=\"{config.BackgroundLocation}\" 在任何收集目录里都没有同名资产。" +
                         "请把实际背景文件加入收集器，或修改 BackgroundLocation 为已收集的文件名（不含扩展名）。");
            }

            if(!requireDlls)return list; // 模拟模式直接使用编辑器程序集，不因缺少产物而误报失败。

            foreach (var location in config.HotUpdateDllLocations)
            {
                if (string.IsNullOrEmpty(location)) continue;
                if (FindAssetByAddress(location) != null) continue;
                list.Add($"热更 DLL 未就绪：{location}（缺 {HotUpdateToolPaths.HotUpdateDllDir}/{location}.bytes）" +
                         "——编辑器模拟模式不需要，真机/HostPlayMode 必须先用【热更工具/4】拷贝");
            }

            foreach (var location in config.AOTMetaDllLocations)
            {
                if (string.IsNullOrEmpty(location)) continue;
                if (FindAssetByAddress(location) != null) continue;
                list.Add($"AOT 元数据未就绪：{location}（缺 {HotUpdateToolPaths.AOTMetaDllDir}/{location}.bytes）" +
                         "——只在 IL2CPP 包体需要");
            }

            return list;
        }

        private static string FindAssetByAddress(string address)
        {
            var package=GetOrCreatePackage(BundleCollectorSettingData.Setting,HotUpdateToolPaths.LoadLaunchConfig().PackageName);
            foreach (var collector in package.Groups.SelectMany(g=>g.Collectors))
            {
                if (Directory.Exists(collector.CollectPath) == false && File.Exists(collector.CollectPath) == false) continue;
                foreach (var file in EnumerateAssets(collector.CollectPath))
                {
                    if (file.EndsWith(".meta")) continue;
                    var name = Path.GetFileNameWithoutExtension(file);
                    if (name == address)
                        return file;
                }
            }

            return null;
        }

        private static IEnumerable<string> EnumerateAssets(string path)
        {
            if(File.Exists(path))return new[]{path};
            return Directory.Exists(path)?Directory.GetFiles(path,"*",SearchOption.AllDirectories):new string[0];
        }

        private static int CountAssets(string folder)
        {
            int n = 0;
            foreach (var file in EnumerateAssets(folder))
                if (!file.EndsWith(".meta"))
                    n++;
            return n;
        }

        private static Type FindType(string fullName)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                var type = assembly.GetType(fullName);
                if (type != null) return type;
            }

            return null;
        }

        /// <summary>移除无效路径的收集器，不删除任何游戏资源；保留有效的自定义入口。</summary>
        private static void PruneMissingPaths(BundleCollectorPackage package)
        {
            for (int g = package.Groups.Count - 1; g >= 0; g--)
            {
                var group = package.Groups[g];
                for (int c = group.Collectors.Count - 1; c >= 0; c--)
                {
                    var path = group.Collectors[c].CollectPath;
                    if (AssetDatabase.IsValidFolder(path) || File.Exists(path))
                        continue;
                    Debug.LogWarning($"[热更工具] 删除指向不存在目录的收集器：[{group.GroupName}] {path}");
                    group.Collectors.RemoveAt(c);
                }

                if (group.Collectors.Count == 0)
                    BundleCollectorSettingData.RemoveGroup(package, group);
            }
        }

        /// <summary>
        /// 删掉"某个声明目录的父目录"上的收集器。这不是清理，是防重复收集：
        /// 收集器按目录递归，父+子同时收集会让同一资源进两份，撞 TaskGetBuildMap 的 "Should never get here"。
        /// </summary>
        private static void PruneParentCollectors(BundleCollectorPackage package)
        {
            for (int g = package.Groups.Count - 1; g >= 0; g--)
            {
                var group = package.Groups[g];
                for (int c = group.Collectors.Count - 1; c >= 0; c--)
                {
                    var path = group.Collectors[c].CollectPath;
                    if (IsParentOfAnyDeclared(path) == false)
                        continue;
                    Debug.Log($"[热更工具] 移除父目录收集器（会与子目录收集器重复收集）：{path}");
                    group.Collectors.RemoveAt(c);
                }

                if (group.Collectors.Count == 0)
                    BundleCollectorSettingData.RemoveGroup(package, group);
            }
        }

        private static bool IsParentOfAnyDeclared(string path)
        {
            if (string.IsNullOrEmpty(path))
                return false;

            string prefix = path.TrimEnd('/') + "/";
            foreach (var rule in Rules)
            {
                if (rule.CollectPath.StartsWith(prefix))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// 按规则表创建或覆盖收集器。返回 true 表示新建。
        /// 重跑必须覆盖标签，否则改了规则表但旧标签留在收集器里，漂移没人发现。
        /// </summary>
        private static bool ApplyCollector(BundleCollectorPackage package, CollectorRule rule)
        {
            var existing = FindCollector(package, rule.CollectPath, out var existingGroup);

            if (existing == null)
            {
                var group = FindOrCreateGroup(package, rule.Group);
                BundleCollectorSettingData.CreateCollector(group, new BundleCollector
                {
                    CollectPath = rule.CollectPath,
                    CollectorType = ECollectorType.MainAssetCollector,
                    AddressRuleName = nameof(AddressByFileName),
                    PackRuleName = rule.PackRule,
                    FilterRuleName = nameof(CollectAll),
                    AssetTags = rule.Tags,
                    UserData = string.Empty,
                });
                return true;
            }

            if (existingGroup != null && existingGroup.GroupName != rule.Group)
            {
                existingGroup.Collectors.Remove(existing);
                if (existingGroup.Collectors.Count == 0)
                    BundleCollectorSettingData.RemoveGroup(package, existingGroup);
                FindOrCreateGroup(package, rule.Group).Collectors.Add(existing);
            }

            var changed = existing.AssetTags != rule.Tags;
            existing.AssetTags = rule.Tags;
            existing.CollectorType = ECollectorType.MainAssetCollector;
            existing.AddressRuleName = nameof(AddressByFileName);
            existing.PackRuleName = rule.PackRule;
            existing.FilterRuleName = nameof(CollectAll);
            if (changed)
                Debug.Log($"[热更工具] 更新标签：{rule.CollectPath} -> {rule.Tags}");
            return false;
        }

        /// <summary>有效自定义收集器仅报告，不静默清理用户增加的资源规则。</summary>
        private static void ReportUndeclared(BundleCollectorPackage package)
        {
            var declared = new HashSet<string>();
            foreach (var rule in Rules)
                declared.Add(rule.CollectPath);

            var sb = new StringBuilder();
            foreach (var group in package.Groups)
            {
                foreach (var collector in group.Collectors)
                {
                    if (declared.Contains(collector.CollectPath))
                        continue;
                    sb.Append($"  [{group.GroupName}] {collector.CollectPath} tags={collector.AssetTags}\n");
                }
            }

            if (sb.Length > 0)
                Debug.LogWarning($"[热更工具] 以下收集器不在规则表里，请确认是保留（补进 Rules）还是删除：\n{sb}");
        }

        private static BundleCollector FindCollector(BundleCollectorPackage package, string collectPath, out BundleCollectorGroup foundGroup)
        {
            foreach (var group in package.Groups)
            {
                foreach (var collector in group.Collectors)
                {
                    if (collector.CollectPath == collectPath)
                    {
                        foundGroup = group;
                        return collector;
                    }
                }
            }

            foundGroup = null;
            return null;
        }

        private static BundleCollectorPackage GetOrCreatePackage(BundleCollectorSetting setting, string packageName)
        {
            foreach (var package in setting.Packages)
            {
                if (package.PackageName == packageName)
                    return package;
            }

            return BundleCollectorSettingData.CreatePackage(packageName);
        }

        private static BundleCollectorGroup FindOrCreateGroup(BundleCollectorPackage package, string groupName)
        {
            foreach (var group in package.Groups)
            {
                if (group.GroupName == groupName)
                    return group;
            }

            return BundleCollectorSettingData.CreateGroup(package, groupName);
        }
    }
}
