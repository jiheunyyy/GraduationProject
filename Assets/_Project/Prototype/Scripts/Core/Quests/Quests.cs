using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoleHunt.Prototype.Core
{
    /// <summary>The six bonus quests (expansion plan §3). Three need the capture to count; three lock in the moment they happen.</summary>
    public enum QuestKind { PerfectHunt, CleverHunter, CarefulDrive, AllAsPlanned, MyWay, TrustedMyGut }

    public static class QuestCatalog
    {
        public const int ScoreRuleVersion = 1;
        public static string BiomeName(string id, IEnumerable<BiomeDefinition> definitions = null)
        {
            if(definitions!=null) foreach(var definition in definitions)
                if(definition && definition.Id==id) return string.IsNullOrWhiteSpace(definition.displayName) ? definition.Id : definition.displayName;
            return "알 수 없는 지역";
        }
        public static string BiomeNames(string[] ids, IEnumerable<BiomeDefinition> definitions = null)
            => string.Join(", ", Array.ConvertAll(ids ?? Array.Empty<string>(), id=>BiomeName(id,definitions)));

    }

    public sealed class Quest
    {
        public readonly QuestKind Kind;
        /// <summary>AllAsPlanned: the biome ids to visit (1‥3). Empty for the other kinds.</summary>
        public readonly string[] BiomeIds;
        public readonly string Id, Name, Description;
        public readonly int Points, Experience, StimulusLimit, RequiredCount, AllowedLightUses;
        public readonly bool RequiresCapture;
        readonly IEnumerable<BiomeDefinition> definitions;
        public Quest(QuestKind kind, string[] biomeIds = null, IEnumerable<BiomeDefinition> definitions = null, QuestDefinition data = null)
        {
            Kind = kind; BiomeIds = biomeIds ?? Array.Empty<string>(); this.definitions=definitions;
            Id=data ? data.id : kind.ToString(); Name=data ? data.displayName : "알 수 없는 퀘스트";
            Description=data ? data.description.Replace("{limit}",data.stimulusLimit.ToString()).Replace("{count}",data.requiredCount.ToString()).Replace("{lights}",data.allowedLightUses.ToString()) : "";
            Points=data ? data.points : 0; Experience=data ? data.experience : 0;
            RequiredCount=data ? data.requiredCount : 1; AllowedLightUses=data ? data.allowedLightUses : 0;
            StimulusLimit=data ? data.stimulusLimit : 0; RequiresCapture=data && data.requiresCapture;
        }
        public string BiomeName(string id) => QuestCatalog.BiomeName(id,definitions);
        public string BiomeNames => QuestCatalog.BiomeNames(BiomeIds,definitions);
        public override string ToString() => Name + (BiomeIds.Length > 0 ? " (" + BiomeNames + ")" : "");
    }

    /// <summary>What a field makes possible, for the selection (plan §3 선정).</summary>
    public struct QuestCapabilities
    {
        public bool ObjectsUsable, ObstaclesAllowed, SensorsAllowed;
        /// <summary>Distinct biome ids actually placed on the field.</summary>
        public string[] BiomeIds;
        public IEnumerable<BiomeDefinition> BiomeDefinitions;
    }

    /// <summary>Up to three distinct quests, chosen for the displayed field and re-selected on retry.</summary>
    public sealed class QuestSet
    {
        public readonly Quest[] Quests;
        public readonly int Seed;
        public QuestSet(Quest[] quests, int seed) { Quests = quests ?? Array.Empty<Quest>(); Seed = seed; }
        public static QuestSet Select(QuestCapabilities c, int seed, int count = -1, QuestDatabase database = null)
        {
            var random = new System.Random(seed);
            var pool = new List<Quest>();
            if(!database) throw new InvalidOperationException("Quest Database를 지정하세요.");
            database.Validate(); if(count<0) count=database.questsPerRound;
            foreach(var data in database.quests)
            {
                if(!data.enabledForSelection) continue;
                if(data.condition==QuestKind.CleverHunter && !c.ObjectsUsable || data.condition==QuestKind.MyWay && !c.ObstaclesAllowed || data.condition==QuestKind.TrustedMyGut && !c.SensorsAllowed) continue;
                string[] selected=Array.Empty<string>();
                if(data.condition==QuestKind.AllAsPlanned)
                {
                    var ids=new List<string>(new HashSet<string>(c.BiomeIds ?? Array.Empty<string>())); ids.Sort(StringComparer.Ordinal);
                    if(ids.Count<data.minimumBiomes) continue;
                    int take=random.Next(data.minimumBiomes,Math.Min(ids.Count,data.maximumBiomes)+1);
                    for(int i=ids.Count-1;i>0;i--) { int j=random.Next(i+1); var t=ids[i];ids[i]=ids[j];ids[j]=t; }
                    var chosen=ids.GetRange(0,take); chosen.Sort(StringComparer.Ordinal); selected=chosen.ToArray();
                }
                pool.Add(new Quest(data.condition,selected,c.BiomeDefinitions,data));
            }
            var picked = new List<Quest>();
            while (picked.Count < count && pool.Count > 0) { int i = random.Next(pool.Count); picked.Add(pool[i]); pool.RemoveAt(i); }
            return new QuestSet(picked.ToArray(), seed);
        }
        public bool Has(QuestKind kind) { foreach (var q in Quests) if (q.Kind == kind) return true; return false; }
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
        public string Detail;
        public int Experience => Achieved ? Quest.Experience : 0;
        public int Points => Achieved ? Quest.Points : 0;
    }

    /// <summary>Pure judgement over the round's events (plan §3 확정표). Every quest pays at most once because it is a function of the log.</summary>
    public static class QuestJudge
    {
        public static QuestProgress Evaluate(Quest quest, RoundEventLog events, bool captured, int stimulusLimit = 3)
        {
            stimulusLimit=quest.StimulusLimit;
            var p = new QuestProgress { Quest = quest };
            switch (quest.Kind)
            {
                case QuestKind.PerfectHunt:
                {
                    int lights = events.CountOf(RoundEventKind.FlashUsed);
                    p.ConditionMet = lights <= quest.AllowedLightUses; p.Failed = lights > quest.AllowedLightUses; p.Detail = lights == 0 ? "손전등 0회" : $"손전등 {lights}회 사용";
                    p.Achieved = p.ConditionMet; break;
                }
                case QuestKind.CleverHunter:
                {
                    int effects = events.CountOf(RoundEventKind.ScareAccepted, RoundEventSource.Object) + events.CountOf(RoundEventKind.LureAccepted);
                    p.ConditionMet = effects >= quest.RequiredCount; p.Detail = $"물건 효과 {effects}회"; p.Achieved = p.ConditionMet; break;
                }
                case QuestKind.CarefulDrive:
                {
                    int used = events.StimulusCount();
                    p.ConditionMet = used <= stimulusLimit; p.Failed = used > stimulusLimit; p.Detail = $"자극 {used}/{stimulusLimit}회";
                    p.Achieved = p.ConditionMet; break;
                }
                case QuestKind.AllAsPlanned:
                {
                    var visited = new HashSet<string>();
                    foreach (var e in events.Events) if (e.Kind == RoundEventKind.BiomeEntered) visited.Add(e.Detail);
                    int done = 0; var parts = new List<string>();
                    foreach (var id in quest.BiomeIds) { bool v = visited.Contains(id); if (v) done++; parts.Add((v ? "☑ " : "☐ ") + quest.BiomeName(id)); }
                    p.ConditionMet = quest.BiomeIds.Length > 0 && done == quest.BiomeIds.Length; p.Achieved = p.ConditionMet; p.Detail = string.Join("  ", parts); break;
                }
                case QuestKind.MyWay:
                {
                    int changes = 0; foreach (var e in events.Events) if (e.Kind == RoundEventKind.RouteChanged && e.Source == RoundEventSource.Obstacle && e.InstallationId >= 0) changes++;
                    p.ConditionMet = changes >= quest.RequiredCount; p.Achieved = p.ConditionMet; p.Detail = changes > 0 ? $"길 변경 {changes}회" : "아직 길을 바꾸지 못함"; break;
                }
                default:
                {
                    int detections = events.CountOf(RoundEventKind.SensorEntered);
                    p.ConditionMet = detections >= quest.RequiredCount; p.Achieved = p.ConditionMet; p.Detail = detections > 0 ? $"감지 {detections}회" : "아직 감지 없음"; break;
                }
            }
            if(quest.RequiresCapture) p.Achieved &= captured;
            return p;
        }
        public static QuestProgress[] Evaluate(QuestSet set, RoundEventLog events, bool captured, int stimulusLimit = 3)
        {
            var result = new QuestProgress[set.Quests.Length];
            for (int i = 0; i < result.Length; i++) result[i] = Evaluate(set.Quests[i], events, captured, stimulusLimit);
            return result;
        }
    }

    /// <summary>The round's score (plan decision 13), computed once at the end from the log; the result screen only displays it.</summary>
    public sealed class RoundScore
    {
        public readonly bool Won;
        public readonly int Capture;
        public readonly QuestProgress[] Quests;
        public readonly int Total, Experience;
        public readonly int RuleVersion = QuestCatalog.ScoreRuleVersion;
        public RoundScore(bool won, QuestProgress[] quests, int capturePoints=0, int captureExperience=0)
        {
            Won = won; Capture = won ? capturePoints : 0; Quests = quests ?? Array.Empty<QuestProgress>();
            Total = Capture; Experience=won ? captureExperience : 0; foreach (var q in Quests) { Total += q.Points; Experience += q.Experience; }
        }
        public static RoundScore Compute(QuestSet set, RoundEventLog events, bool won, int stimulusLimit = 3, QuestDatabase database = null)
            => new RoundScore(won, set == null ? Array.Empty<QuestProgress>() : QuestJudge.Evaluate(set, events, won, stimulusLimit), database ? database.capturePoints : 0, database ? database.captureExperience : 0);
        public override string ToString()
        {
            var parts = new List<string> { $"{(Won ? "포획 성공" : "실패")} +{Capture}" };
            foreach (var q in Quests) parts.Add($"{q.Quest.Name} {(q.Achieved ? "달성" : "미달성")} +{q.Points}");
            parts.Add($"총점 {Total}"); return string.Join(" · ", parts);
        }
    }
}
