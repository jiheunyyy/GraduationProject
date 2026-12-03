using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>The six bonus quests (expansion plan §3). Three need the capture to count; three lock in the moment they happen.</summary>
    public enum QuestKind
    {
        PerfectHunt,
        CleverHunter,
        CarefulDrive,
        AllAsPlanned,
        MyWay,
        TrustedMyGut,
    }

    public static class QuestCatalog
    {
        public const int ScoreRuleVersion = 1;

        /// <summary>
        /// The area's display name. <paramref name="unknown"/> is what a screen calls an area the data no longer
        /// has; without it the name is the one the record file and the log use.
        /// </summary>
        public static string BiomeName(
            string id,
            IEnumerable<BiomeDefinition> definitions = null,
            string unknown = null
        )
        {
            if (definitions != null)
                foreach (var definition in definitions)
                    if (definition && definition.Id == id)
                        return string.IsNullOrWhiteSpace(definition.displayName)
                            ? definition.Id
                            : definition.displayName;
            return unknown ?? "알 수 없는 지역";
        }

        public static string BiomeNames(
            string[] ids,
            IEnumerable<BiomeDefinition> definitions = null,
            string unknown = null
        ) =>
            string.Join(
                ", ",
                Array.ConvertAll(ids ?? Array.Empty<string>(), id => BiomeName(id, definitions, unknown))
            );
    }

    public sealed class Quest
    {
        public readonly QuestKind Kind;

        /// <summary>AllAsPlanned: the biome ids to visit (1‥3). Empty for the other kinds.</summary>
        public readonly string[] BiomeIds;
        public readonly string Id,
            Name,
            Description;
        public readonly int Points,
            Experience,
            StimulusLimit,
            RequiredCount,
            AllowedLightUses;
        public readonly bool RequiresCapture;
        readonly IEnumerable<BiomeDefinition> definitions;

        public Quest(
            QuestKind kind,
            string[] biomeIds = null,
            IEnumerable<BiomeDefinition> definitions = null,
            QuestDefinition data = null
        )
        {
            Kind = kind;
            BiomeIds = biomeIds ?? Array.Empty<string>();
            this.definitions = definitions;
            Id = data ? data.id : kind.ToString();
            Name = data ? data.displayName : "알 수 없는 퀘스트";
            Description = data
                ? data
                    .description.Replace("{limit}", data.stimulusLimit.ToString())
                    .Replace("{count}", data.requiredCount.ToString())
                    .Replace("{lights}", data.allowedLightUses.ToString())
                : "";
            Points = data ? data.points : 0;
            Experience = data ? data.experience : 0;
            RequiredCount = data ? data.requiredCount : 1;
            AllowedLightUses = data ? data.allowedLightUses : 0;
            StimulusLimit = data ? data.stimulusLimit : 0;
            RequiresCapture = data && data.requiresCapture;
        }

        public string BiomeName(string id, string unknown = null) =>
            QuestCatalog.BiomeName(id, definitions, unknown);

        public string BiomeNames => QuestCatalog.BiomeNames(BiomeIds, definitions);

        public override string ToString() => Name + (BiomeIds.Length > 0 ? " (" + BiomeNames + ")" : "");
    }

    /// <summary>What a field makes possible, for the selection (plan §3 선정).</summary>
    public struct QuestCapabilities
    {
        public bool ObjectsUsable,
            ObstaclesAllowed,
            SensorsAllowed;

        /// <summary>Distinct biome ids actually placed on the field.</summary>
        public string[] BiomeIds;
        public IEnumerable<BiomeDefinition> BiomeDefinitions;
    }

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

    /// <summary>Pure judgement over the round's events (plan §3 확정표). Every quest pays at most once because it is a function of the log.</summary>
    public static class QuestJudge
    {
        public static QuestProgress Evaluate(Quest quest, RoundEventLog events, bool captured)
        {
            var p = QuestConditions.For(quest.Kind).Evaluate(quest, events);
            if (quest.RequiresCapture)
                p.Achieved &= captured;
            return p;
        }

        public static QuestProgress[] Evaluate(QuestSet set, RoundEventLog events, bool captured)
        {
            var result = new QuestProgress[set.Quests.Length];
            for (int i = 0; i < result.Length; i++)
                result[i] = Evaluate(set.Quests[i], events, captured);
            return result;
        }
    }

    /// <summary>The round's score (plan decision 13), computed once at the end from the log; the result screen only displays it.</summary>
    public sealed class RoundScore
    {
        public readonly bool Won;
        public readonly int Capture;
        public readonly QuestProgress[] Quests;
        public readonly int Total,
            Experience;
        public readonly int RuleVersion = QuestCatalog.ScoreRuleVersion;

        public RoundScore(bool won, QuestProgress[] quests, int capturePoints = 0, int captureExperience = 0)
        {
            Won = won;
            Capture = won ? capturePoints : 0;
            Quests = quests ?? Array.Empty<QuestProgress>();
            Total = Capture;
            Experience = won ? captureExperience : 0;
            foreach (var q in Quests)
            {
                Total += q.Points;
                Experience += q.Experience;
            }
        }

        public static RoundScore Compute(QuestSet set, RoundEventLog events, bool won, QuestDatabase database = null) =>
            new RoundScore(
                won,
                set == null ? Array.Empty<QuestProgress>() : QuestJudge.Evaluate(set, events, won),
                database ? database.capturePoints : 0,
                database ? database.captureExperience : 0
            );

        public override string ToString()
        {
            var parts = new List<string> { $"{(Won ? "포획 성공" : "실패")} +{Capture}" };
            foreach (var q in Quests)
                parts.Add($"{q.Quest.Name} {(q.Achieved ? "달성" : "미달성")} +{q.Points}");
            parts.Add($"총점 {Total}");
            return string.Join(" · ", parts);
        }
    }
}
