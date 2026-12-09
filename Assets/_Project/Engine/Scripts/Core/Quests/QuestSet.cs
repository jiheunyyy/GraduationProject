using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>Up to three distinct quests, chosen for the displayed field and re-selected on retry.</summary>
    public sealed class QuestSet
    {
        public readonly Quest[] Quests;
        public readonly int Seed;

        public QuestSet(Quest[] quests, int seed)
        {
            Quests = quests ?? Array.Empty<Quest>();
            Seed = seed;
        }

        public static QuestSet Select(QuestCapabilities c, int seed, int count = -1, QuestDatabase database = null)
        {
            var random = new System.Random(seed);
            var pool = new List<Quest>();
            if (!database)
                throw new InvalidOperationException("Assign a Quest Database.");
            database.Validate();
            if (count < 0)
                count = database.questsPerRound;
            foreach (var data in database.quests)
            {
                if (!data.enabledForSelection)
                    continue;
                if (!QuestConditions.For(data.condition).TrySelect(data, c, random, out var selected))
                    continue;
                pool.Add(new Quest(data.condition, selected, c.BiomeDefinitions, data));
            }
            var picked = new List<Quest>();
            while (picked.Count < count && pool.Count > 0)
            {
                int i = random.Next(pool.Count);
                picked.Add(pool[i]);
                pool.RemoveAt(i);
            }
            return new QuestSet(picked.ToArray(), seed);
        }

        public bool Has(QuestKind kind)
        {
            foreach (var q in Quests)
                if (q.Kind == kind)
                    return true;
            return false;
        }
    }

    public struct QuestProgress
    {
        public Quest Quest;

        /// <summary>The condition holds right now (for capture quests: so far).</summary>
        public bool ConditionMet;

        /// <summary>Points are earned: immediate quests once the condition holds, capture quests only with the capture.</summary>
        public bool Achieved;

        /// <summary>Can no longer be achieved this round (e.g. a light was used).</summary>
        public bool Failed;

        /// <summary>AllAsPlanned: whether each of the quest's areas (Quest.BiomeIds, in that order) was entered. Null for the other kinds.</summary>
        public bool[] Visited;

        /// <summary>
        /// The progress as the record file keeps it and the log prints it. No screen shows it: a screen words
        /// Visited from its own text.
        /// </summary>
        public string Detail;
        public int Experience => Achieved ? Quest.Experience : 0;
        public int Points => Achieved ? Quest.Points : 0;
    }
}
