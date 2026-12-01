using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using HybridCLR;
using UnityEditor;
using UnityEngine;

namespace Launcher.EditorTool
{
    /// <summary>把目标平台与当前源码绑定，防止复用复制工程留下的 AOT 元数据和桥接产物。</summary>
    public static class HotUpdateBuildState
    {
        public const string StatePath="Assets/HybridCLR/Generate/CardboardBuildState.json";
        [Serializable] private sealed class State {public string Target,Fingerprint;public string[] AotDlls;}
        public static string Fingerprint()
        {
            var files=new[]{"Assets/HotUpdate/Scripts","Assets/Launcher/Scripts","Assets/QFramework","Assets/Plugins"}
                .SelectMany(p=>Directory.GetFiles(p,"*",SearchOption.AllDirectories))
                .Where(p=>(p.EndsWith(".cs")||p.EndsWith(".asmdef")||p.EndsWith(".dll"))&&!p.Replace('\\','/').Contains("/Editor/"))
                .Concat(new[]{"Packages/manifest.json","Packages/packages-lock.json"}.Where(File.Exists))
                .OrderBy(p=>p,StringComparer.Ordinal).ToArray();
            using(var hash=SHA256.Create())
            {
                // 内容哈希而非时间戳：拷贝旧 DLL 或改系统时钟不能伪装为已准备。
                var text=new StringBuilder();foreach(var p in files)text.Append(p.Replace('\\','/')).Append('\n').Append(BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(p)))).Append('\n');
                return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(text.ToString()))).Replace("-",string.Empty);
            }
        }
        public static string[] ReadGeneratedAotNames()
        {
            var path="Assets/"+HybridCLR.Settings.HybridCLRSettings.instance.outputAOTGenericReferenceFile;
            if(!File.Exists(path))throw new InvalidOperationException("未找到生成的 AOT 引用文件："+path);
            string text=File.ReadAllText(path);int start=text.IndexOf("PatchedAOTAssemblyList",StringComparison.Ordinal);
            int end=start<0?-1:text.IndexOf("};",start,StringComparison.Ordinal);
            if(start<0||end<0)throw new InvalidOperationException("AOT 引用文件格式不完整，先生成当前平台产物。");
            var names=Regex.Matches(text.Substring(start,end-start),"\"([^\"]+\\.dll)\"").Cast<Match>().Select(m=>m.Groups[1].Value).Distinct().ToArray();
            if(names.Length==0)throw new InvalidOperationException("AOT 引用清单为空，不能沿用旧项目配置。");return names;
        }
        public static void RecordPrepared(BuildTarget target)
        {
            var names=ReadGeneratedAotNames();string stripped=SettingsUtil.GetAssembliesPostIl2CppStripDir(target);
            var missing=names.Where(n=>!File.Exists(Path.Combine(stripped,n))).ToArray();
            if(missing.Length>0)throw new InvalidOperationException("当前平台缺少裁剪后 AOT DLL："+string.Join(",",missing));
            Directory.CreateDirectory(Path.GetDirectoryName(StatePath));
            File.WriteAllText(StatePath,JsonUtility.ToJson(new State{Target=target.ToString(),Fingerprint=Fingerprint(),AotDlls=names},true));
            var config=HotUpdateToolPaths.LoadLaunchConfig();config.AOTMetaDllLocations=names.ToList();EditorUtility.SetDirty(config);AssetDatabase.SaveAssetIfDirty(config);
            AssetDatabase.ImportAsset(StatePath);
        }
        public static List<string> Check(BuildTarget target)
        {
            var issues=new List<string>();
            if(!File.Exists(StatePath)){issues.Add("当前工程尚未生成目标平台 AOT/桥接产物，请执行【热更工具/4a】。");return issues;}
            var state=JsonUtility.FromJson<State>(File.ReadAllText(StatePath));
            if(state==null||state.Target!=target.ToString())issues.Add("AOT 生成平台与当前构建目标不一致，请重新执行【热更工具/4a】。");
            if(state==null||state.Fingerprint!=Fingerprint())issues.Add("运行时代码已变化，不能继续使用旧 AOT/桥接产物，请执行【热更工具/4a】。");
            if(state?.AotDlls==null||state.AotDlls.Length==0)issues.Add("AOT 清单未就绪。");
            else
            {
                var config=HotUpdateToolPaths.LoadLaunchConfig();
                if(!state.AotDlls.SequenceEqual(config.AOTMetaDllLocations))issues.Add("LaunchConfig 的 AOT 清单与生成结果不一致。");
                string stripped=SettingsUtil.GetAssembliesPostIl2CppStripDir(target);
                foreach(var name in state.AotDlls)if(!File.Exists(Path.Combine(stripped,name)))issues.Add("缺少当前平台裁剪 DLL："+name);
            }
            return issues;
        }
    }
}
