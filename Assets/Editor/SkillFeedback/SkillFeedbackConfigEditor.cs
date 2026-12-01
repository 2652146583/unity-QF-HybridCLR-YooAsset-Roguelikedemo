using HotUpdate.VFX;
using UnityEditor;
using UnityEngine;

namespace PaperShadow.EditorTool
{
    [CustomEditor(typeof(SkillFeedbackConfig))]
    public sealed class SkillFeedbackConfigEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox("颜色、强度和表现时长在这里调整。实战范围、提示时长、释放到命中的延迟，在 BattleConfig > Skill 调整；Preview 参数只影响独立演示。", MessageType.Info);
            DrawDefaultInspector();
            EditorGUILayout.Space();
            if (!Application.isPlaying)
            {
                if (GUILayout.Button("打开技能演示场景")) SkillFeedbackBuilder.OpenDemo();
                EditorGUILayout.HelpBox("进入 Play 后可用下方按钮切档，也可以在演示场景点击 NORMAL / SIMPLE。", MessageType.None);
                return;
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("切普通档")) SetQuality(SkillEffectQuality.Normal);
                if (GUILayout.Button("切简化档")) SetQuality(SkillEffectQuality.Simple);
            }
            if (GUILayout.Button("重播独立演示"))
                foreach (var demo in Object.FindObjectsOfType<SkillFeedbackDemo>()) demo.Replay();
        }
        private static void SetQuality(SkillEffectQuality quality)
        {
            foreach (var player in Object.FindObjectsOfType<SkillFeedbackPlayer>()) player.SetQuality(quality);
            foreach (var demo in Object.FindObjectsOfType<SkillFeedbackDemo>()) demo.Replay();
        }
    }
}
