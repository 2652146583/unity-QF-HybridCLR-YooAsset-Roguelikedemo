using System;

namespace QFramework
{
    public static class CodeGenUtil
    {
        
        public static string GetLastDirName(string absOrAssetsPath)
        {
            var name = absOrAssetsPath.Replace("\\", "/");
            var dirs = name.Split('/');

            return dirs[dirs.Length - 2];
        }

        public static string GenSourceFilePathFromPrefabPath(string uiPrefabPath,string prefabName)
        {
            // 已挂载的面板跟随 MonoScript 的实际路径，支持 UI/面板名 子目录，避免重建时重复生成类。
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(uiPrefabPath);
            var panel = prefab != null ? prefab.GetComponent<UIPanel>() : null;
            if (panel != null && panel.GetType().Name == prefabName)
            {
                var script = UnityEditor.MonoScript.FromMonoBehaviour(panel);
                var existingPath = UnityEditor.AssetDatabase.GetAssetPath(script);
                if (!string.IsNullOrEmpty(existingPath) && System.IO.File.Exists(existingPath)) return existingPath;
            }
            var strFilePath = String.Empty;
            
            var prefabDirPattern = UIKitSettingData.Load().UIPrefabDir;

            if (uiPrefabPath.Contains(prefabDirPattern))
            {
                strFilePath = uiPrefabPath.Replace(prefabDirPattern, UIKitSettingData.Load().UIScriptDir);

            }
            else if (uiPrefabPath.Contains("/Resources"))
            {
                strFilePath = uiPrefabPath.Replace("/Resources", UIKitSettingData.Load().UIScriptDir);
            }
            else
            {
                strFilePath = uiPrefabPath.Replace("/" + CodeGenUtil.GetLastDirName(uiPrefabPath), UIKitSettingData.Load().UIScriptDir);
            }

            strFilePath.Replace(prefabName + ".prefab", string.Empty).CreateDirIfNotExists();

            strFilePath = strFilePath.Replace(".prefab", ".cs");

            return strFilePath;
        }
    }
}
