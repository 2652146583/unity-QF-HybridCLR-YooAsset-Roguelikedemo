using UnityEngine;
using TMPro;

namespace HotUpdate.VFX
{
    /// <summary>技能普通/简化效果档位，兼顾完整反馈与性能开销。</summary>
    public enum SkillEffectQuality
    { 
        /// <summary>完整材质与装饰反馈。</summary>
        Normal, 
        /// <summary>简化材质并减少命中、纸屑和放射线。</summary>
        Simple
    }
    /// <summary>可复用的技能表现配置；材质直接引用以保留构建变体，战斗伤害与逻辑范围仍由 BattleConfig 控制。</summary>
    [CreateAssetMenu(menuName = "纸箱堡垒/技能反馈配置", fileName = "SkillFeedbackConfig")]
    public sealed class SkillFeedbackConfig : ScriptableObject
    {
        /// <summary>播放器初始化时采用的效果档位。</summary>
        public SkillEffectQuality DefaultQuality;
        /// <summary>普通档共享材质，保留完整手绘与装饰 Shader 效果。</summary>
        [Header("两个材质均直接引用，保留小游戏中的两档 Shader 变体")]
        public Material NormalMaterial;
        /// <summary>简化档共享材质，减少着色计算；由配置直接引用以保留构建变体。</summary>
        public Material SimpleMaterial;
        /// <summary>蓄力范围圈主色。</summary>
        [Header("颜色（轮廓墨色、手绘强度、网点密度在材质中调整）")]
        public Color WarningColor = new Color(.12f, .72f, .84f, 1);
        /// <summary>冲击波及颜料落印主色。</summary>
        public Color ReleaseColor = new Color(1, .4f, .06f, 1);
        /// <summary>命中爆点与漫画文字主色。</summary>
        public Color HitColor = new Color(1, .84f, .14f, 1);
        /// <summary>纸板印章及部分碎纸主色。</summary>
        public Color PaperColor = new Color(.95f, .76f, .41f, 1);
        /// <summary>放射线与纸屑的点缀色。</summary>
        public Color SparkColor = new Color(.12f, .7f, .78f, 1);
        /// <summary>漫画落印文字使用的字体资产。</summary>
        [Header("漫画落印与爆破")]
        public TMP_FontAsset ImpactFont;
        /// <summary>技能落印时出现的漫画文字。</summary>
        public string ImpactText = "轰！";
        /// <summary>冲击波表现时长，单位为秒。</summary>
        [Min(.05f)] public float ShockwaveSeconds = .42f;
        /// <summary>普通档落印时的放射线条数量；简化档省略。</summary>
        [Range(0, 12)] public int RayCount = 8;
        /// <summary>战场震动基础幅度，单位为内容像素；简化档进一步减弱。</summary>
        [Range(0, 25)] public float ImpactPunch = 10;
        /// <summary>颜色透明度及反馈的整体强度，范围为 0～2。</summary>
        [Header("表现参数；范围和蓄力时长由战斗参数传入")]
        [Range(0, 2)] public float Intensity = 1;
        /// <summary>释放主效果表现时长，单位为秒，不决定战斗伤害时机。</summary>
        [Min(.05f)] public float ReleaseSeconds = .65f;
        /// <summary>每个命中爆点的存活秒数。</summary>
        [Min(.05f)] public float HitSeconds = .28f;
        /// <summary>碎纸飘散效果的存活秒数。</summary>
        [Min(.05f)] public float PaperSeconds = .75f;
        /// <summary>单个命中爆点尺寸倍率。</summary>
        [Range(.1f, 3)] public float HitScale = 1;
        /// <summary>普通档一次技能最多显示的独立命中爆点数。</summary>
        [Range(0, 12)] public int NormalHitLimit = 8;
        /// <summary>普通档生成的碎纸数量；简化档省略。</summary>
        [Range(0, 12)] public int PaperCount = 8;
        /// <summary>简化档一次技能最多显示的命中爆点数。</summary>
        [Range(0, 4)] public int SimpleHitLimit = 2;
        /// <summary>独立演示的逻辑半径；实战使用战斗系统传入的范围。</summary>
        [Tooltip("预览面板的范围；实战读取 BattleConfig.Skill.Radius。"), Min(.1f)] public float PreviewRadius = 3.2f;
        /// <summary>独立演示的范围提示时长，单位为秒。</summary>
        [Tooltip("预览用；实战读取 BattleConfig.Skill.WarningSeconds。"), Min(.05f)] public float PreviewWarningSeconds = .45f;
        /// <summary>独立演示的释放至命中延迟，单位为秒。</summary>
        [Tooltip("独立演示中从释放到命中的时间；实战读取 BattleConfig.Skill.ImpactDelay。"), Min(0)] public float PreviewImpactDelay = .12f;
        /// <summary>在 Inspector 编辑时约束关键时长和预览半径，避免无效表现参数。</summary>
        private void OnValidate()
        {
            ReleaseSeconds = Mathf.Max(.05f, ReleaseSeconds); HitSeconds = Mathf.Max(.05f, HitSeconds);
            PaperSeconds = Mathf.Max(.05f, PaperSeconds); PreviewRadius = Mathf.Max(.1f, PreviewRadius);
            PreviewWarningSeconds = Mathf.Max(.05f, PreviewWarningSeconds);
        }
    }
}
