using System;
using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt.Core
{
    [CreateAssetMenu(menuName = "AR Hunt/Quests/Database")]
    public sealed class QuestDatabase : ScriptableObject
    {
        public QuestDefinition[] quests = Array.Empty<QuestDefinition>();

        [Min(0)]
        public int questsPerRound = 3;

        [Min(0)]
        public int capturePoints = 500,
            captureExperience;

        public void Validate()
        {
            var ids = new HashSet<string>();
            foreach (var q in quests)
            {
                if (!q)
                    throw new InvalidOperationException("빈 퀘스트입니다.");
                q.Validate();
                if (!ids.Add(q.id))
                    throw new InvalidOperationException("중복 퀘스트 ID: " + q.id);
            }
            if (questsPerRound < 0 || capturePoints < 0 || captureExperience < 0)
                throw new InvalidOperationException("퀘스트 수와 보상을 확인하세요.");
        }

        /// <summary>The quest's display name, or null when the data no longer has it (the screen says what it calls that).</summary>
        public string NameOf(string id, QuestKind fallback)
        {
            foreach (var q in quests)
                if (q && (!string.IsNullOrEmpty(id) ? q.id == id : q.condition == fallback))
                    return q.displayName;
            return null;
        }
    }
}
