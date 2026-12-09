using UnityEditor;

namespace ArHunt.Editor
{
    [CustomEditor(typeof(AttackSpellDefinition))]
    public sealed class AttackSpellDefinitionEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            foreach (var error in ((AttackSpellDefinition)target).ValidationErrors())
                EditorGUILayout.HelpBox(error, MessageType.Error);
        }
    }

    [CustomEditor(typeof(AttackSpellDatabase))]
    public sealed class AttackSpellDatabaseEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var errors = ((AttackSpellDatabase)target).ValidationErrors();
            foreach (var error in errors)
                EditorGUILayout.HelpBox(error, MessageType.Error);
            if (errors.Count == 0)
                EditorGUILayout.HelpBox("등록된 기술은 다음 보스전 시작 또는 재도전부터 적용됩니다.", MessageType.Info);
        }
    }
}
