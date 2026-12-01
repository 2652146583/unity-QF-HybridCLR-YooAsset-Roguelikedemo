using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace CardboardBattle.Tests
{
    public class HotUpdateEditorTests
    {
        // Editor 工具处于预定义程序集，用反射测试真实入口，避免测试程序集反向依赖 Assembly-CSharp-Editor。
        private static Type Tool(string name)=>AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("Launcher.EditorTool."+name)).First(t=>t!=null);
        private static object Call(string type,string method,params object[] args)=>Tool(type).GetMethod(method,BindingFlags.Public|BindingFlags.Static).Invoke(null,args);
        [Test] public void CollectorIsIdempotentAndMissingAudioCollectorIsDetected()
        {
            Call("YooAssetCollectorConfigurator","InitializeCollectorSettings");
            var asset=AssetDatabase.LoadMainAssetAtPath("Assets/BundleCollectorSetting.asset");string original=JsonUtility.ToJson(asset);
            try
            {
                Call("YooAssetCollectorConfigurator","InitializeCollectorSettings");Assert.That(JsonUtility.ToJson(asset),Is.EqualTo(original));
                var so=new SerializedObject(asset);var groups=so.FindProperty("Packages").GetArrayElementAtIndex(0).FindPropertyRelative("Groups");
                for(int g=0;g<groups.arraySize;g++)
                {
                    var group=groups.GetArrayElementAtIndex(g);if(group.FindPropertyRelative("GroupName").stringValue!="Audio")continue;
                    group.FindPropertyRelative("Collectors").ClearArray();
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                var problems=(List<string>)Call("YooAssetCollectorConfigurator","ValidateForBuild",false);
                Assert.That(problems.Any(x=>x.Contains("Configs/Audio")),Is.True,"文件存在时误把缺失收集器判断为通过");
            }
            finally{JsonUtility.FromJsonOverwrite(original,asset);EditorUtility.SetDirty(asset);AssetDatabase.SaveAssetIfDirty(asset);}
        }
        [Test] public void SceneSetupCanRepeatWithoutCreatingLegacyScenesOrPlaceholderObjects()
        {
            var config=AssetDatabase.LoadMainAssetAtPath("Assets/Launcher/Config/LaunchConfig.asset");string original=JsonUtility.ToJson(config);
            Call("LaunchSceneSetupTool","Generate");var scene=SceneManager.GetSceneByPath("Assets/Scenes/Main.scene");
            var ids=scene.GetRootGameObjects().Select(g=>g.GetInstanceID()).OrderBy(i=>i).ToArray();
            Call("LaunchSceneSetupTool","Generate");
            Assert.That(scene.GetRootGameObjects().Select(g=>g.GetInstanceID()).OrderBy(i=>i).ToArray(),Is.EqualTo(ids));
            Assert.That(scene.GetRootGameObjects().Any(g=>g.name=="HotUpdateMark"),Is.False);
            Assert.That(EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),Is.EqualTo(new[]{"Assets/Scenes/Main.scene"}));
            Assert.That(JsonUtility.ToJson(config),Is.EqualTo(original),"入口修复覆盖了用户 CDN 或下载配置");
        }
        [Test] public void CdnPlatformOverrideIsSharedByBuildFolderAndRuntimeUrl()
        {
            var original=AssetDatabase.LoadMainAssetAtPath("Assets/Launcher/Config/LaunchConfig.asset");var copy=Object.Instantiate(original);
            try
            {
                var so=new SerializedObject(copy);so.FindProperty("PlatformFolderOverride").stringValue="MiniGame";
                so.FindProperty("CdnPathTemplate").stringValue="game/{platform}/{package}/{version}";so.ApplyModifiedPropertiesWithoutUndo();
                string folder=(string)copy.GetType().GetMethod("GetCdnFolder").Invoke(copy,new object[]{"PC"});
                string url=(string)copy.GetType().GetMethod("GetHostServerUrl").Invoke(copy,new object[]{"WebGL"});
                Assert.That(folder,Does.StartWith("game/MiniGame/"));Assert.That(url,Does.EndWith(folder));
            }
            finally{Object.DestroyImmediate(copy);}
        }
    }
}
