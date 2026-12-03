using System;
using System.Collections.Generic;

namespace ArHunt.Core
{
    /// <summary>Each condition owns eligibility, selection parameters and event judgement.</summary>
    public static class QuestConditions
    {
        public abstract class Condition
        {
            public virtual bool TrySelect(
                QuestDefinition data,
                QuestCapabilities capabilities,
                System.Random random,
                out string[] biomes
            )
            {
                biomes = Array.Empty<string>();
                return true;
            }

            public abstract QuestProgress Evaluate(Quest quest, RoundEventLog events);
        }

        static readonly Dictionary<QuestKind, Condition> conditions = new Dictionary<QuestKind, Condition>
        {
            { QuestKind.PerfectHunt, new PerfectHunt() },
            { QuestKind.CleverHunter, new CleverHunter() },
            { QuestKind.CarefulDrive, new CarefulDrive() },
            { QuestKind.AllAsPlanned, new AllAsPlanned() },
            { QuestKind.MyWay, new MyWay() },
            { QuestKind.TrustedMyGut, new TrustedMyGut() },
        };

        public static bool Supports(QuestKind kind) => conditions.ContainsKey(kind);

        public static Condition For(QuestKind kind) =>
            conditions.TryGetValue(kind, out var condition)
                ? condition
                : throw new ArgumentOutOfRangeException(nameof(kind), kind, "Quest condition has no implementation.");

        sealed class PerfectHunt : Condition
        {
            public override QuestProgress Evaluate(Quest quest, RoundEventLog events)
            {
                var p = new QuestProgress { Quest = quest };
                int lights = events.CountOf(RoundEventKind.FlashUsed);
                p.ConditionMet = lights <= quest.AllowedLightUses;
                p.Failed = lights > quest.AllowedLightUses;
                p.Detail = lights == 0 ? "손전등 0회" : $"손전등 {lights}회 사용";
                p.Achieved = p.ConditionMet;
                return p;
            }
        }

        sealed class CleverHunter : Condition
        {
            public override bool TrySelect(
                QuestDefinition data,
                QuestCapabilities capabilities,
                System.Random random,
                out string[] biomes
            )
            {
                biomes = Array.Empty<string>();
                return capabilities.ObjectsUsable;
            }

            public override QuestProgress Evaluate(Quest quest, RoundEventLog events)
            {
                var p = new QuestProgress { Quest = quest };
                int effects =
                    events.CountOf(RoundEventKind.ScareAccepted, RoundEventSource.Object)
                    + events.CountOf(RoundEventKind.LureAccepted, RoundEventSource.Object);
                p.ConditionMet = effects >= quest.RequiredCount;
                p.Detail = $"물건 효과 {effects}회";
                p.Achieved = p.ConditionMet;
                return p;
            }
        }

        sealed class CarefulDrive : Condition
        {
            public override QuestProgress Evaluate(Quest quest, RoundEventLog events)
            {
                var p = new QuestProgress { Quest = quest };
                int used = events.StimulusCount();
                p.ConditionMet = used <= quest.StimulusLimit;
                p.Failed = used > quest.StimulusLimit;
                p.Detail = $"자극 {used}/{quest.StimulusLimit}회";
                p.Achieved = p.ConditionMet;
                return p;
            }
        }

        sealed class AllAsPlanned : Condition
        {
            public override bool TrySelect(
                QuestDefinition data,
                QuestCapabilities capabilities,
                System.Random random,
                out string[] biomes
            )
            {
                biomes = Array.Empty<string>();
                var ids = new List<string>(new HashSet<string>(capabilities.BiomeIds ?? Array.Empty<string>()));
                ids.Sort(StringComparer.Ordinal);
                if (ids.Count < data.minimumBiomes)
                    return false;
                int take = random.Next(data.minimumBiomes, Math.Min(ids.Count, data.maximumBiomes) + 1);
                for (int i = ids.Count - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    var t = ids[i];
                    ids[i] = ids[j];
                    ids[j] = t;
                }
                var chosen = ids.GetRange(0, take);
                chosen.Sort(StringComparer.Ordinal);
                biomes = chosen.ToArray();
                return true;
            }

            public override QuestProgress Evaluate(Quest quest, RoundEventLog events)
            {
                var p = new QuestProgress { Quest = quest };
                var visited = new HashSet<string>();
                foreach (var e in events.Events)
                    if (e.Kind == RoundEventKind.BiomeEntered)
                        visited.Add(e.Detail);
                int done = 0;
                var parts = new List<string>();
                p.Visited = new bool[quest.BiomeIds.Length];
                for (int i = 0; i < quest.BiomeIds.Length; i++)
                {
                    bool v = p.Visited[i] = visited.Contains(quest.BiomeIds[i]);
                    if (v)
                        done++;
                    parts.Add((v ? "☑ " : "☐ ") + quest.BiomeName(quest.BiomeIds[i]));
                }
                p.ConditionMet = quest.BiomeIds.Length > 0 && done == quest.BiomeIds.Length;
                p.Achieved = p.ConditionMet;
                p.Detail = string.Join("  ", parts);
                return p;
            }
        }

        sealed class MyWay : Condition
        {
            public override bool TrySelect(
                QuestDefinition data,
                QuestCapabilities capabilities,
                System.Random random,
                out string[] biomes
            )
            {
                biomes = Array.Empty<string>();
                return capabilities.ObstaclesAllowed;
            }

            public override QuestProgress Evaluate(Quest quest, RoundEventLog events)
            {
                var p = new QuestProgress { Quest = quest };
                int changes = 0;
                foreach (var e in events.Events)
                    if (
                        e.Kind == RoundEventKind.RouteChanged
                        && e.Source == RoundEventSource.Obstacle
                        && e.InstallationId >= 0
                    )
                        changes++;
                p.ConditionMet = changes >= quest.RequiredCount;
                p.Achieved = p.ConditionMet;
                p.Detail = changes > 0 ? $"길 변경 {changes}회" : "아직 길을 바꾸지 못함";
                return p;
            }
        }

        sealed class TrustedMyGut : Condition
        {
            public override bool TrySelect(
                QuestDefinition data,
                QuestCapabilities capabilities,
                System.Random random,
                out string[] biomes
            )
            {
                biomes = Array.Empty<string>();
                return capabilities.SensorsAllowed;
            }

            public override QuestProgress Evaluate(Quest quest, RoundEventLog events)
            {
                var p = new QuestProgress { Quest = quest };
                int detections = events.CountOf(RoundEventKind.SensorEntered);
                p.ConditionMet = detections >= quest.RequiredCount;
                p.Achieved = p.ConditionMet;
                p.Detail = detections > 0 ? $"감지 {detections}회" : "아직 감지 없음";
                return p;
            }
        }
    }
}
