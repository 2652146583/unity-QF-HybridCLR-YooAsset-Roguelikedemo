using System;
using System.Linq;
using HotUpdate.Audio;
using QFramework;
using QFramework.Game;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using YooAsset.Editor;
using Object=UnityEngine.Object;

namespace PaperShadow.EditorTool
{
    public static class CardboardAudioBuilder
    {
        private const string BankPath="Assets/HotUpdate/Configs/Audio/CardboardAudioBank.asset";
        [MenuItem("纸箱堡垒/构建音频配置与开关")]
        public static void Build()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请先退出播放。");
            foreach(var guid in AssetDatabase.FindAssets("t:AudioClip",new[]{"Assets/Art/Audio"}))
            {
                string path=AssetDatabase.GUIDToAssetPath(guid);var importer=(AudioImporter)AssetImporter.GetAtPath(path);
                bool music=path.Contains("/Music/");var options=importer.defaultSampleSettings;
                options.loadType=music?AudioClipLoadType.CompressedInMemory:AudioClipLoadType.DecompressOnLoad;
                options.compressionFormat=music?AudioCompressionFormat.Vorbis:AudioCompressionFormat.ADPCM;
                options.quality=.5f;options.sampleRateSetting=AudioSampleRateSetting.OverrideSampleRate;options.sampleRateOverride=22050;
                options.preloadAudioData=true;importer.defaultSampleSettings=options;importer.forceToMono=true;importer.loadInBackground=false;
                importer.SaveAndReimport();
            }
            if(!AssetDatabase.IsValidFolder("Assets/HotUpdate/Configs/Audio"))AssetDatabase.CreateFolder("Assets/HotUpdate/Configs","Audio");
            var bank=AssetDatabase.LoadAssetAtPath<CardboardAudioBank>(BankPath);
            bool fresh=bank==null;if(fresh){bank=ScriptableObject.CreateInstance<CardboardAudioBank>();AssetDatabase.CreateAsset(bank,BankPath);}
            bank.MenuMusic=Clip("CK_Music_DeskParade",true);bank.BattleMusic=Clip("CK_Music_CrayonMarch",true);bank.DangerMusic=Clip("CK_Music_LastPaperWall",true);
            if(fresh||bank.Cues==null||bank.Cues.Length==0)
            {
                bank.Cues=new[]{
                    Cue(AudioCue.Click,"CK_Click",.5f,70,.06f),Cue(AudioCue.Start,"CK_Start",.7f,80,.2f),
                    Cue(AudioCue.Shot,new[]{"CK_Shot_1","CK_Shot_2","CK_Shot_3"},.30f,10,.065f),
                    Cue(AudioCue.Hit,new[]{"CK_Hit_1","CK_Hit_2"},.19f,5,.09f),
                    Cue(AudioCue.EnemyPop,new[]{"CK_EnemyPop_1","CK_EnemyPop_2"},.35f,20,.10f),
                    Cue(AudioCue.TankShot,"CK_TankShot",.45f,25,.12f),Cue(AudioCue.BaseHit,"CK_BaseHit",.68f,55,.18f),
                    Cue(AudioCue.SkillDraw,"CK_SkillDraw",.65f,85,.1f),Cue(AudioCue.SkillSwing,"CK_SkillSwing",.7f,85,.1f),
                    Cue(AudioCue.SkillStamp,"CK_SkillStamp",.95f,100,.1f),Cue(AudioCue.Splash,"CK_Splash",.28f,15,.10f),
                    Cue(AudioCue.LevelUp,"CK_LevelUp",.72f,90,.15f),Cue(AudioCue.CardDeal,"CK_CardDeal",.45f,60,.04f),
                    Cue(AudioCue.CardPick,"CK_CardPick",.7f,85,.1f),Cue(AudioCue.Wave,"CK_Wave",.7f,75,.2f),
                    Cue(AudioCue.Pause,"CK_Pause",.45f,70,.1f),Cue(AudioCue.Resume,"CK_Resume",.45f,70,.1f),
                    Cue(AudioCue.Win,"CK_Win",.85f,100,.5f),Cue(AudioCue.Lose,"CK_Lose",.8f,100,.5f)
                };
            }
            EditorUtility.SetDirty(bank);EnsureCollector();ExtendMainPanel();AssetDatabase.SaveAssets();AssetDatabase.Refresh();
            Selection.activeObject=bank;Debug.Log("[Audio] AudioKit 声音库、YooAsset 收集器、主界面开关就绪。");
        }
        private static AudioClip Clip(string name,bool music=false)
        {
            var clip=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Art/Audio/"+(music?"Music/":"SFX/")+name+".wav");
            if(clip==null)throw new InvalidOperationException("缺少音频："+name);return clip;
        }
        private static SoundCue Cue(AudioCue cue,string clip,float volume,int priority,float interval)=>Cue(cue,new[]{clip},volume,priority,interval);
        private static SoundCue Cue(AudioCue cue,string[] clips,float volume,int priority,float interval)=>new SoundCue
        {Cue=cue,Clips=clips.Select(c=>Clip(c)).ToArray(),Volume=volume,Priority=priority,MinimumInterval=interval,PitchVariation=priority>=70?0:.045f};
        private static void EnsureCollector()
        {
            var setting=BundleCollectorSettingData.Setting;var package=setting.Packages.First(p=>p.PackageName=="DefaultPackage");
            var group=package.Groups.FirstOrDefault(g=>g.GroupName=="Audio");
            if(group==null){group=new BundleCollectorGroup{GroupName="Audio",ActiveRuleName="EnableGroup"};package.Groups.Add(group);}
            var c=group.Collectors.FirstOrDefault(x=>x.CollectPath=="Assets/HotUpdate/Configs/Audio");
            if(c==null){c=new BundleCollector();group.Collectors.Add(c);}
            c.CollectPath="Assets/HotUpdate/Configs/Audio";c.CollectorType=ECollectorType.MainAssetCollector;
            c.AddressRuleName="AddressByFileName";c.PackRuleName="PackDirectory";c.FilterRuleName="CollectAll";c.AssetTags="audio";
            BundleCollectorSettingData.ModifyPackage(package);BundleCollectorSettingData.SaveFile();
        }
        public static void ExtendMainPanel()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请先退出播放。");
            var font=SkillFeedbackBuilder.CreateFont("AudioLabels","音乐效：开关",28,256);
            const string path="Assets/HotUpdate/Prefabs/UI/MainPanel.prefab";var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var panel=root.GetComponent<MainPanel>();var parent=panel.Content.transform;
                var old=parent.Find("AudioControls");if(old!=null)Object.DestroyImmediate(old.gameObject);
                var group=new GameObject("AudioControls",typeof(RectTransform));group.layer=5;var r=(RectTransform)group.transform;r.SetParent(parent,false);
                r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,0);r.anchoredPosition=new Vector2(0,410);r.sizeDelta=new Vector2(620,78);
                var sprite=AssetDatabase.LoadAllAssetsAtPath("Assets/Art/UI/ui.png").OfType<Sprite>().First(s=>s.name=="button_secondary");
                for(int i=0;i<2;i++)
                {
                    var go=new GameObject(i==0?"MusicToggle":"SoundToggle",typeof(RectTransform),typeof(Image),typeof(Button));go.layer=5;
                    var rect=(RectTransform)go.transform;rect.SetParent(r,false);rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);
                    rect.anchoredPosition=new Vector2(i==0?-160:160,0);rect.sizeDelta=new Vector2(290,78);
                    var image=go.GetComponent<Image>();image.sprite=sprite;image.type=Image.Type.Sliced;image.raycastTarget=true;
                    var button=go.GetComponent<Button>();button.targetGraphic=image;Bind(button);
                    var textGO=new GameObject(i==0?"MusicLabel":"SoundLabel",typeof(RectTransform),typeof(TextMeshProUGUI));textGO.layer=5;
                    var tr=(RectTransform)textGO.transform;tr.SetParent(rect,false);tr.anchorMin=Vector2.zero;tr.anchorMax=Vector2.one;tr.offsetMin=tr.offsetMax=Vector2.zero;
                    var text=textGO.GetComponent<TextMeshProUGUI>();text.font=font;text.fontSize=34;text.text=i==0?"音乐：开":"音效：开";
                    text.alignment=TextAlignmentOptions.Center;text.color=new Color32(25,43,85,255);text.raycastTarget=false;Bind(text);
                }
                var info=new PanelCodeInfo{GameObjectName="MainPanel"};BindSearchHelper.SearchBinds(root.transform,"",info);
                UIPanelDesignerTemplate.Write("MainPanel","Assets/HotUpdate/Scripts/UI/MainPanel","QFramework.Game",info,UIKitSettingData.Load());
                var so=new SerializedObject(panel);
                foreach(var item in info.BindInfos)
                {var node=root.transform.Find(item.PathToRoot);var type=item.BindScript.TypeName;var component=node.GetComponent(type);if(component==null)component=node.GetComponent(type.Split('.').Last());so.FindProperty(item.TypeName).objectReferenceValue=component;}
                so.ApplyModifiedPropertiesWithoutUndo();PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        private static void Bind(Component c)
        {var bind=c.gameObject.AddComponent<Bind>();bind.MarkType=BindType.DefaultUnityElement;var so=new SerializedObject(bind);so.FindProperty("mComponentName").stringValue=c.GetType().FullName;so.ApplyModifiedPropertiesWithoutUndo();}
    }
}
