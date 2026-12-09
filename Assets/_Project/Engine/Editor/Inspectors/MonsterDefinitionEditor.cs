using UnityEditor;

namespace ArHunt.Editor
{
    [CustomEditor(typeof(MonsterDefinition))]
    public sealed class MonsterDefinitionEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            foreach (var error in ((MonsterDefinition)target).ValidationErrors())
                EditorGUILayout.HelpBox(error, MessageType.Error);
            EditorGUILayout.HelpBox(
                "기본 정보에 몰이·전투 프로필을 연결합니다. 몰이 대상 변경은 앱 재시작부터, 보스 변경은 다음 전투부터 적용됩니다. 새로운 공격 알고리즘은 MonsterAttackKind와 전투 실행 로직을 함께 구현해야 합니다.",
                MessageType.Info
            );
        }
    }
}
