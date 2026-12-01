using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Launcher.EditorTool
{
    /// <summary>校验当前面板与动态强化文案实际使用的字体，不再依赖旧项目关卡目录。</summary>
    public static class GameTextCoverageValidator
    {
        [MenuItem("热更工具/9. 校验游戏 UI 文字覆盖",false,190)]
        public static void ValidateFromMenu()
        {
            var issues=Check();
            if(issues.Count==0)Debug.Log("[文字覆盖] 当前UI和动态强化文案字库检查通过。");
            else Debug.LogError("[文字覆盖] "+string.Join("\n",issues));
        }
        public static List<string> Check()
        {
            var result=new List<string>();
            foreach(var path in AssetDatabase.FindAssets("t:Prefab",new[]{HotUpdateToolPaths.HotUpdatePrefabUIDir})
                .Select(AssetDatabase.GUIDToAssetPath).Concat(new[]{"Assets/Launcher/Prefabs/LaunchPanel.prefab"}))
            {
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(prefab==null){result.Add("缺少面板："+path);continue;}
                foreach(var text in prefab.GetComponentsInChildren<TMP_Text>(true))CheckText(text,text.text,path,result);
                if(prefab.name=="UpgradePanel")CheckUpgrades(prefab,path,result);
                if(prefab.name=="GameHUD")
                {
                    var toast=prefab.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t=>t.name=="UpgradeToast");
                    CheckText(toast,"敌军增强！第 0123456789 波 已获得：",path,result);
                }
            }
            return result;
        }
        private static void CheckUpgrades(GameObject prefab,string path,List<string> issues)
        {
            var config=AssetDatabase.LoadMainAssetAtPath("Assets/HotUpdate/Configs/BattleConfig.asset");
            if(config==null){issues.Add("缺少 BattleConfig，无法检查动态强化文字");return;}
            var so=new SerializedObject(config);var upgrades=so.FindProperty("Settings.Growth.Upgrades");
            var labels=prefab.GetComponentsInChildren<TMP_Text>(true);
            var name=labels.FirstOrDefault(t=>t.name=="Name0");var body=labels.FirstOrDefault(t=>t.name=="Description0");
            for(int i=0;upgrades!=null&&i<upgrades.arraySize;i++)
            {
                var item=upgrades.GetArrayElementAtIndex(i);CheckText(name,item.FindPropertyRelative("Name").stringValue,path,issues);
                string description=item.FindPropertyRelative("Description").stringValue;
                description=description.Replace("{percent}","0123456789").Replace("{amount}","0123456789").Replace("{radius}","0123456789.");
                CheckText(body,description,path,issues);
            }
        }
        private static void CheckText(TMP_Text text,string value,string path,List<string> issues)
        {
            if(text==null){issues.Add("未找到需要校验的文字组件："+path);return;}
            if(string.IsNullOrEmpty(value))return;
            if(text.font==null){issues.Add(path+"/"+text.name+" 未绑定字体");return;}
            string plain=Regex.Replace(value,"<[^>]*>",string.Empty);
            var missing=plain.Where(c=>!char.IsWhiteSpace(c)&&!text.font.HasCharacter(c)).Distinct().ToArray();
            if(missing.Length>0)issues.Add(path+"/"+text.name+" 字体 "+text.font.name+" 缺字："+new string(missing));
        }
    }
}
