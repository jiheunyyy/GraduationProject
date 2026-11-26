using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    [CreateAssetMenu(menuName = "AR Hunt/Combat/Attack Spell")]
    public sealed class AttackSpellDefinition : ScriptableObject
    {
        [Tooltip("다른 기술과 중복되지 않는 고유 ID. 이름을 바꿔도 유지합니다.")]
        public SpellPresentation presentation = new SpellPresentation();
        public string id;
        public string displayName;

        [TextArea]
        public string description;
        public Sprite icon;
        public SpellAcquisition acquisitionMode;
        public int unlockLevel = 1;
        public string elementId;

        public bool Available(int level, System.Collections.Generic.ICollection<string> crafted) =>
            acquisitionMode == SpellAcquisition.Level ? level >= unlockLevel : crafted != null && crafted.Contains(id);

        [Tooltip("순서와 길이가 모두 일치해야 발동합니다. Rock=주먹, Scissors=가위, Paper=보.")]
        public HandSign[] sequence = new HandSign[0];

        [Min(1)]
        public int damage = 1;

        public List<string> ValidationErrors()
        {
            var errors = new List<string>();
            if (!System.Enum.IsDefined(typeof(SpellAcquisition), acquisitionMode))
                errors.Add("잘못된 마법 획득 방식입니다.");
            if (acquisitionMode == SpellAcquisition.Level && unlockLevel < 1)
                errors.Add("해금 레벨은 1 이상이어야 합니다.");
            if (string.IsNullOrWhiteSpace(id))
                errors.Add("ID를 입력해 주세요.");
            if (string.IsNullOrWhiteSpace(displayName))
                errors.Add("기술명을 입력해 주세요.");
            if (
                presentation == null
                || presentation.seconds < 0
                || presentation.startWidth < 0
                || presentation.endWidth < 0
            )
                errors.Add("마법 연출 값을 확인하세요.");
            if (damage < 1)
                errors.Add("피해량은 1 이상이어야 합니다.");
            if (sequence == null || sequence.Length == 0)
                errors.Add("입력 조합을 1개 이상 등록해 주세요.");
            else
                for (int i = 0; i < sequence.Length; i++)
                {
                    if (
                        sequence[i] != HandSign.Rock
                        && sequence[i] != HandSign.Scissors
                        && sequence[i] != HandSign.Paper
                    )
                        errors.Add($"{i + 1}번째 동작은 주먹·가위·보 중 하나여야 합니다.");
                    if (i > 0 && sequence[i] == sequence[i - 1])
                        errors.Add($"{i + 1}번째 동작이 직전과 같습니다.");
                }
            return errors;
        }

        public AttackSpell CreateSnapshot() =>
            new AttackSpell(
                id.Trim(),
                displayName.Trim(),
                damage,
                presentation,
                acquisitionMode,
                unlockLevel,
                elementId,
                sequence
            );
    }
}
