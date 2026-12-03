using System;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt.Core
{
    [CreateAssetMenu(menuName = "AR Hunt/Quests/Quest")]
    public sealed class QuestDefinition : ScriptableObject
    {
        public string id,
            displayName;

        [TextArea]
        public string description;
        public QuestKind condition;
        public bool requiresCapture;

        [Min(0)]
        public int points = 100,
            experience;

        [Min(0)]
        public int stimulusLimit = 3,
            allowedLightUses;

        [Min(1)]
        public int requiredCount = 1;

        [Range(1, 10)]
        public int minimumBiomes = 1,
            maximumBiomes = 3;
        public bool enabledForSelection = true;

        public void Validate()
        {
            if (
                string.IsNullOrWhiteSpace(id)
                || string.IsNullOrWhiteSpace(displayName)
                || string.IsNullOrWhiteSpace(description)
                || !QuestConditions.Supports(condition)
                || points < 0
                || experience < 0
                || stimulusLimit < 0
                || allowedLightUses < 0
                || requiredCount < 1
                || minimumBiomes < 1
                || maximumBiomes < minimumBiomes
            )
                throw new InvalidOperationException(name + ": check the quest's settings.");
        }
    }
}
