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
                errors.Add("The way the spell is obtained is not valid.");
            if (acquisitionMode == SpellAcquisition.Level && unlockLevel < 1)
                errors.Add("The unlock level must be 1 or more.");
            if (string.IsNullOrWhiteSpace(id))
                errors.Add("Enter an ID.");
            if (string.IsNullOrWhiteSpace(displayName))
                errors.Add("Enter the spell's name.");
            if (
                presentation == null
                || presentation.seconds < 0
                || presentation.startWidth < 0
                || presentation.endWidth < 0
            )
                errors.Add("Check the values of the spell's effect.");
            if (damage < 1)
                errors.Add("The damage must be 1 or more.");
            if (sequence == null || sequence.Length == 0)
                errors.Add("Register at least one pose in the input sequence.");
            else
                for (int i = 0; i < sequence.Length; i++)
                {
                    if (
                        sequence[i] != HandSign.Rock
                        && sequence[i] != HandSign.Scissors
                        && sequence[i] != HandSign.Paper
                    )
                        errors.Add($"Pose {i + 1} must be rock, scissors or paper.");
                    if (i > 0 && sequence[i] == sequence[i - 1])
                        errors.Add($"Pose {i + 1} repeats the one before it.");
                }
            return errors;
        }

        public PresentedSpell CreateSnapshot() =>
            new PresentedSpell(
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
