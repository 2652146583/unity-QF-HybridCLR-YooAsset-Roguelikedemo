using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace CardboardBattle.Tests
{
    /// <summary>校验编辑器下的资源模式选择，避免微信目标误用桌面文件系统。</summary>
    public class LaunchConfigModeTests
    {
        [TestCase("EditorSimulateMode")]
        [TestCase("HostPlayMode")]
        [TestCase("WebPlayMode")]
        public void EditorModeUsesCompatibleFileSystem(string configuredMode)
        {
            // 启动器在默认程序集内，通过反射校验公开配置，避免测试程序集反向依赖。
            var type = AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType("Launcher.LaunchConfig"))
                .First(candidate => candidate != null);
            var config = ScriptableObject.CreateInstance(type);
            try
            {
                var field = type.GetField("EditorPlayMode");
                field.SetValue(config, Enum.Parse(field.FieldType, configuredMode));
                string expected = configuredMode;
#if UNITY_WEBGL
                if (configuredMode == "HostPlayMode") expected = "WebPlayMode";
#endif
                Assert.That(type.GetProperty("CurrentPlayMode").GetValue(config).ToString(), Is.EqualTo(expected));
                Assert.That(field.GetValue(config).ToString(), Is.EqualTo(configuredMode), "模式解析不应改写序列化配置");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }
    }
}
