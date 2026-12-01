using System;
using System.Collections;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using HotUpdate;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace CardboardBattle.PlayTests
{
    public class PatchRetryTests
    {
        [UnityTest] public IEnumerator InitializedPackageCanRequestPatchAgainWithoutReinitializationError()
        {
#if UNITY_EDITOR
            bool background=Application.runInBackground;Application.runInBackground=true;
            try
            {
                if(Object.FindObjectOfType<GameRoot>()?.IsMainPanelReady!=true)SceneManager.LoadScene(0);
                float end=Time.realtimeSinceStartup+30;
                while(Object.FindObjectOfType<GameRoot>()?.IsMainPanelReady!=true)
                {Assert.That(Time.realtimeSinceStartup,Is.LessThan(end));yield return null;}
                var config=UnityEditor.AssetDatabase.LoadMainAssetAtPath("Assets/Launcher/Config/LaunchConfig.asset");
                var type=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("Launcher.PatchService")).First(t=>t!=null);
                var service=Activator.CreateInstance(type,new object[]{config});
                var operation=(UniTask<bool>)type.GetMethod("RunPatchAsync").Invoke(service,new object[]{CancellationToken.None});
                bool succeeded=false;yield return operation.ToCoroutine(value=>succeeded=value);
                Assert.That(succeeded,Is.True,"已初始化包裹再次请求补丁时仍报重复初始化");
                Assert.That(Object.FindObjectOfType<GameRoot>().IsMainPanelReady,Is.True);
                TestContext.WriteLine("复用已初始化的 YooAsset 包裹再次完成版本及清单流程，未发生重复初始化错误。");
            }
            finally{Application.runInBackground=background;}
#else
            yield return null;
#endif
        }
    }
}
