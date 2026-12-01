using System;
using System.Linq;
using HotUpdate.Battle;
using QFramework;
using QFramework.Game;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace PaperShadow.EditorTool
{
    public static class RoguelikeUIBuilder
    {
        private const string HUDPath="Assets/HotUpdate/Prefabs/UI/GameHUD.prefab";
        private const string PanelPath="Assets/HotUpdate/Prefabs/UI/UpgradePanel.prefab";
        private static TMP_FontAsset _font;
        private static readonly Color Ink=new Color32(25,43,85,255);
        public const string UICharacters="0123456789+%/.：，。！_ 等级经验已满级升级选个新玩具至第每次选择一项本局持续生效超额会保留重开后重新成长已选可重复获得已获得敌军增强波";

        [MenuItem("纸箱堡垒/构建肉鸽成长界面")]
        public static void Build()
        {
            CheckEditor();PrepareCardSprite();FontAsset();BuildUpgradePanel();ExtendHUD();
            var config=AssetDatabase.LoadAssetAtPath<BattleConfig>("Assets/HotUpdate/Configs/BattleConfig.asset");
            config.Settings.Validate();EditorUtility.SetDirty(config);AssetDatabase.SaveAssets();AssetDatabase.Refresh();
            Selection.activeObject=config;Debug.Log("[Growth] 经验条、三选一面板和战斗配置已就绪。");
        }
        private static void CheckEditor()
        {if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请先退出播放。");}
        private static void PrepareCardSprite()
        {
            const string path="Assets/Art/UI/Cards/upgrade_card_kraft.png";AssetDatabase.ImportAsset(path);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;
            importer.spriteImportMode=SpriteImportMode.Single;importer.mipmapEnabled=false;importer.isReadable=false;
            importer.maxTextureSize=512;importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency=true;importer.wrapMode=TextureWrapMode.Clamp;importer.filterMode=FilterMode.Bilinear;
            importer.SaveAndReimport();
        }
        private static void FontAsset()
        {
            var c=AssetDatabase.LoadAssetAtPath<BattleConfig>("Assets/HotUpdate/Configs/BattleConfig.asset");
            var definitions=c.Settings.Growth?.Upgrades??GrowthSettings.Defaults();
            string chars=UICharacters+string.Concat(definitions.Concat(c.Settings.Growth.Supplies()).Where(d=>d!=null).Select(d=>d.Name+d.DisplayDescription));
            _font=SkillFeedbackBuilder.CreateFont("RoguelikeBody",chars,24,512);
        }
        public static void ExtendHUD()
        {
            CheckEditor();if(_font==null)FontAsset();
            var root=PrefabUtility.LoadPrefabContents(HUDPath);
            try
            {
                var hud=root.GetComponent<GameHUD>();var content=hud.Content.transform;
                var header=content.Find("Header");
                if(header.Find("ExperienceCard")!=null)Object.DestroyImmediate(header.Find("ExperienceCard").gameObject);
                if(content.Find("UpgradeToast")!=null)Object.DestroyImmediate(content.Find("UpgradeToast").gameObject);
                var sprites=AssetDatabase.LoadAllAssetsAtPath("Assets/Art/UI/ui.png").OfType<Sprite>().ToDictionary(s=>s.name);
                var card=Image(header,"ExperienceCard",330,130,638,66,sprites["button_secondary"]);card.type=UnityEngine.UI.Image.Type.Sliced;Bind(card.rectTransform);
                Bind(Text(card.transform,"LevelText","等级 1",16,9,165,48,30));
                var track=Image(card.transform,"ExperienceTrack",185,20,430,28,sprites["progress_track"]);track.type=UnityEngine.UI.Image.Type.Sliced;
                var rail=Rect(track.transform,"ExperienceRail",0,0,0,0);Stretch(rail);rail.offsetMin=new Vector2(8,6);rail.offsetMax=new Vector2(-8,-6);Bind(rail);
                var clip=Rect(rail,"ExperienceClip",0,0,0,0);Stretch(clip);clip.gameObject.AddComponent<RectMask2D>();Bind(clip);
                var fill=Image(clip,"ExperienceFill",0,0,414,0,null);fill.color=new Color32(65,172,232,255);
                fill.rectTransform.anchorMin=Vector2.zero;fill.rectTransform.anchorMax=new Vector2(0,1);fill.rectTransform.pivot=new Vector2(0,.5f);fill.rectTransform.anchoredPosition=Vector2.zero;
                fill.rectTransform.sizeDelta=new Vector2(414,0);Bind(fill);
                var xp=Text(card.transform,"ExperienceText","0/100",185,10,430,48,24);xp.alignment=TextAlignmentOptions.Center;Bind(xp);
                var toast=Text(content,"UpgradeToast","",0,0,980,56,34);var tr=toast.rectTransform;
                tr.anchorMin=tr.anchorMax=tr.pivot=new Vector2(.5f,1);tr.anchoredPosition=new Vector2(0,-265);Bind(toast);toast.gameObject.SetActive(false);
                Wire(root,hud,"GameHUD");hud.FitLayout();PrefabUtility.SaveAsPrefabAsset(root,HUDPath);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();
        }
        private static void BuildUpgradePanel()
        {
            var sprites=AssetDatabase.LoadAllAssetsAtPath("Assets/Art/UI/ui.png").OfType<Sprite>().ToDictionary(s=>s.name);
            var fx=AssetDatabase.LoadAllAssetsAtPath("Assets/Art/VFX/effects.png").OfType<Sprite>().ToDictionary(s=>s.name);
            var stage=EditorSceneManager.NewPreviewScene();GameObject root=null;
            try
            {
                root=new GameObject("UpgradePanel",typeof(RectTransform));SceneManager.MoveGameObjectToScene(root,stage);Stretch((RectTransform)root.transform);
                var panel=root.AddComponent<UpgradePanel>();
                var safe=Rect(root.transform,"SafeArea",0,0,1080,1920);Stretch(safe);Bind(safe);
                var content=Rect(safe,"Content",0,0,1080,1920);Center(content,Vector2.zero);Bind(content.gameObject.AddComponent<CanvasGroup>());
                var shade=Image(content,"Dimmer",0,0,1080,2600,null);Center(shade.rectTransform,Vector2.zero);shade.color=new Color32(16,27,48,190);shade.raycastTarget=true;
                var window=Image(content,"Window",0,0,1040,1180,sprites["panel_kraft"]);Center(window.rectTransform,Vector2.zero);window.type=UnityEngine.UI.Image.Type.Sliced;Bind(window.rectTransform);
                var title=Text(window.transform,"TitleText","升级！选个新玩具",50,38,940,100,64);title.alignment=TextAlignmentOptions.Center;Bind(title);
                var sub=Text(window.transform,"SubtitleText","升级至第 2 级",50,144,940,64,36);sub.alignment=TextAlignmentOptions.Center;Bind(sub);
                var cardSprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/Cards/upgrade_card_kraft.png");
                for(int i=0;i<3;i++)
                {
                    var image=Image(window.transform,"Option"+i,42+i*328,230,300,660,cardSprite);
                    image.preserveAspect=true;image.raycastTarget=true;
                    image.rectTransform.pivot=new Vector2(.5f,.5f);image.rectTransform.anchoredPosition=new Vector2(192+i*328,-560);
                    image.gameObject.AddComponent<CanvasGroup>();
                    var button=image.gameObject.AddComponent<Button>();button.targetGraphic=image;
                    var colors=button.colors;colors.disabledColor=Color.white;button.colors=colors;Bind(button);
                    Bind(Image(image.transform,"Icon"+i,102,178,96,96,sprites["icon_star"]));
                    var name=Text(image.transform,"Name"+i,"蜡笔加粗",24,284,252,65,46);name.alignment=TextAlignmentOptions.Center;Bind(name);
                    var body=Text(image.transform,"Description"+i,"炮塔伤害增加25%",28,360,244,120,30);body.enableWordWrapping=true;body.alignment=TextAlignmentOptions.Center;Bind(body);
                    var stack=Text(image.transform,"Stack"+i,"已选 0 次\n可重复获得",26,490,248,46,20);stack.enableWordWrapping=true;stack.alignment=TextAlignmentOptions.Center;stack.color=new Color32(84,95,117,255);Bind(stack);
                }
                var hint=Text(window.transform,"HintText","每次选择一项，本局持续生效\n超额经验会保留，重开后重新成长",50,980,940,130,32);hint.alignment=TextAlignmentOptions.Center;Bind(hint);
                panel.IconPalette=new[]{sprites["icon_star"],sprites["icon_timer"],sprites["icon_flag"],fx["aoe_paint_splat"],sprites["button_skill"],fx["aoe_radius_ring"],sprites["icon_restart"],sprites["icon_health"],sprites["icon_health"]};
                Wire(root,panel,"UpgradePanel");PrefabUtility.SaveAsPrefabAsset(root,PanelPath);
            }
            finally{if(root!=null)Object.DestroyImmediate(root);EditorSceneManager.ClosePreviewScene(stage);}
        }
        private static void Wire(GameObject root,Component panel,string name)
        {
            var info=new PanelCodeInfo{GameObjectName=name};BindSearchHelper.SearchBinds(root.transform,"",info);
            UIPanelDesignerTemplate.Write(name,"Assets/HotUpdate/Scripts/UI/"+name,"QFramework.Game",info,UIKitSettingData.Load());
            var data=new SerializedObject(panel);
            foreach(var item in info.BindInfos)
            {
                var t=root.transform.Find(item.PathToRoot);var type=item.BindScript.TypeName;
                data.FindProperty(item.TypeName).objectReferenceValue=t.GetComponent(type)??t.GetComponent(type.Split('.').Last());
            }
            data.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(panel);
        }
        private static void Bind(Component c)
        {
            var bind=c.gameObject.AddComponent<Bind>();bind.MarkType=BindType.DefaultUnityElement;
            var data=new SerializedObject(bind);data.FindProperty("mComponentName").stringValue=c.GetType().FullName;data.ApplyModifiedPropertiesWithoutUndo();
        }
        private static RectTransform Rect(Transform parent,string name,float x,float y,float width,float height)
        {
            var go=new GameObject(name,typeof(RectTransform));go.layer=5;var r=(RectTransform)go.transform;r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(width,height);return r;
        }
        private static Image Image(Transform parent,string name,float x,float y,float width,float height,Sprite sprite)
        {var r=Rect(parent,name,x,y,width,height);var image=r.gameObject.AddComponent<Image>();image.sprite=sprite;image.raycastTarget=false;return image;}
        private static TextMeshProUGUI Text(Transform parent,string name,string text,float x,float y,float width,float height,int size)
        {
            var t=Rect(parent,name,x,y,width,height).gameObject.AddComponent<TextMeshProUGUI>();t.font=_font;t.fontSize=size;t.text=text;t.color=Ink;
            t.alignment=TextAlignmentOptions.MidlineLeft;t.raycastTarget=false;t.enableWordWrapping=false;return t;
        }
        private static void Stretch(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
        private static void Center(RectTransform r,Vector2 p){r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=p;}
    }
}
