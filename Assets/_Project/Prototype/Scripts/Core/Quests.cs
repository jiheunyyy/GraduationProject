using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoleHunt.Prototype.Core
{
    /// <summary>The six bonus quests (expansion plan §3). Three need the capture to count; three lock in the moment they happen.</summary>
    public enum QuestKind { PerfectHunt, CleverHunter, CarefulDrive, AllAsPlanned, MyWay, TrustedMyGut }

    public static class QuestCatalog
    {
        public const int QuestPoints = 100, CapturePoints = 500, ScoreRuleVersion = 1;
        public static string BiomeName(string id) => id switch
        {
            "snow" => "눈밭", "flower" => "꽃밭", "swamp" => "늪", "leaves" => "낙엽",
            _ => "알 수 없는 지역"
        };
        public static string BiomeNames(string[] ids) => string.Join(", ", Array.ConvertAll(ids, BiomeName));
        public static string Name(QuestKind k) => k switch
        {
            QuestKind.PerfectHunt => "완벽한 사냥", QuestKind.CleverHunter => "똑똑한 사냥꾼", QuestKind.CarefulDrive => "신중한 몰이",
            QuestKind.AllAsPlanned => "모든 건 계획대로", QuestKind.MyWay => "길은 내가 정한다", _ => "내 감을 믿었지"
        };
        public static string Description(QuestKind k, int stimulusLimit = 3) => k switch
        {
            QuestKind.PerfectHunt => "손전등 없이 포획하세요",
            QuestKind.CleverHunter => "터치 물건의 효과를 한 번 이상 쓰고 포획하세요",
            QuestKind.CarefulDrive => $"놀래키기·끌기를 {stimulusLimit}번 이하로 쓰고 포획하세요",
            QuestKind.AllAsPlanned => "두더지가 지정된 지역을 모두 지나가게 하세요",
            QuestKind.MyWay => "등록한 물건으로 두더지의 길을 바꾸세요",
            _ => "감지 센서를 설치하고 두더지의 접근을 감지하세요"
        };
        /// <summary>Capture required (판정 at the capture) or locked in the moment it happens.</summary>
        public static bool RequiresCapture(QuestKind k) => k == QuestKind.PerfectHunt || k == QuestKind.CleverHunter || k == QuestKind.CarefulDrive;
    }

    public sealed class Quest
    {
        public readonly QuestKind Kind;
        /// <summary>AllAsPlanned: the biome ids to visit (1‥3). Empty for the other kinds.</summary>
        public readonly string[] BiomeIds;
        public Quest(QuestKind kind, string[] biomeIds = null) { Kind = kind; BiomeIds = biomeIds ?? Array.Empty<string>(); }
        public override string ToString() => QuestCatalog.Name(Kind) + (BiomeIds.Length > 0 ? " (" + QuestCatalog.BiomeNames(BiomeIds) + ")" : "");
    }

    /// <summary>What a field makes possible, for the selection (plan §3 선정).</summary>
    public struct QuestCapabilities
    {
        public bool ObjectsUsable, ObstaclesAllowed, SensorsAllowed;
        /// <summary>Distinct biome ids actually placed on the field.</summary>
        public string[] BiomeIds;
    }

    /// <summary>The round's two quests, chosen once per prepared field; kept on a retry, re-chosen on a re-placement.</summary>
    public sealed class QuestSet
    {
        public readonly Quest[] Quests;
        public readonly int Seed;
        public QuestSet(Quest[] quests, int seed) { Quests = quests ?? Array.Empty<Quest>(); Seed = seed; }
        public static QuestSet Select(QuestCapabilities c, int seed, int count = 2)
        {
            var random = new System.Random(seed);
            var pool = new List<Quest> { new Quest(QuestKind.PerfectHunt), new Quest(QuestKind.CarefulDrive) };
            if (c.ObjectsUsable) pool.Add(new Quest(QuestKind.CleverHunter));
            if (c.ObstaclesAllowed) pool.Add(new Quest(QuestKind.MyWay));
            if (c.SensorsAllowed) pool.Add(new Quest(QuestKind.TrustedMyGut));
            if (c.BiomeIds != null && c.BiomeIds.Length > 0)
            {
                var ids = new List<string>(new HashSet<string>(c.BiomeIds)); ids.Sort(StringComparer.Ordinal);
                int take = Mathf.Min(ids.Count, 1 + random.Next(3));
                for (int i = ids.Count - 1; i > 0; i--) { int j = random.Next(i + 1); var t = ids[i]; ids[i] = ids[j]; ids[j] = t; }
                var chosen = ids.GetRange(0, take); chosen.Sort(StringComparer.Ordinal);
                pool.Add(new Quest(QuestKind.AllAsPlanned, chosen.ToArray()));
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
        public int Points => Achieved ? QuestCatalog.QuestPoints : 0;
    }

    /// <summary>Pure judgement over the round's events (plan §3 확정표). Every quest pays at most once because it is a function of the log.</summary>
    public static class QuestJudge
    {
        public static QuestProgress Evaluate(Quest quest, RoundEventLog events, bool captured, int stimulusLimit = 3)
        {
            var p = new QuestProgress { Quest = quest };
            switch (quest.Kind)
            {
                case QuestKind.PerfectHunt:
                {
                    int lights = events.CountOf(RoundEventKind.FlashUsed);
                    p.ConditionMet = lights == 0; p.Failed = lights > 0; p.Detail = lights == 0 ? "손전등 0회" : $"손전등 {lights}회 사용";
                    p.Achieved = p.ConditionMet && captured; break;
                }
                case QuestKind.CleverHunter:
                {
                    int effects = events.CountOf(RoundEventKind.ScareAccepted, RoundEventSource.Object) + events.CountOf(RoundEventKind.LureAccepted);
                    p.ConditionMet = effects > 0; p.Detail = $"물건 효과 {effects}회"; p.Achieved = p.ConditionMet && captured; break;
                }
                case QuestKind.CarefulDrive:
                {
                    int used = events.StimulusCount();
                    p.ConditionMet = used <= stimulusLimit; p.Failed = used > stimulusLimit; p.Detail = $"자극 {used}/{stimulusLimit}회";
                    p.Achieved = p.ConditionMet && captured; break;
                }
                case QuestKind.AllAsPlanned:
                {
                    var visited = new HashSet<string>();
                    foreach (var e in events.Events) if (e.Kind == RoundEventKind.BiomeEntered) visited.Add(e.Detail);
                    int done = 0; var parts = new List<string>();
                    foreach (var id in quest.BiomeIds) { bool v = visited.Contains(id); if (v) done++; parts.Add((v ? "☑ " : "☐ ") + QuestCatalog.BiomeName(id)); }
                    p.ConditionMet = quest.BiomeIds.Length > 0 && done == quest.BiomeIds.Length; p.Achieved = p.ConditionMet; p.Detail = string.Join("  ", parts); break;
                }
                case QuestKind.MyWay:
                {
                    int changes = 0; foreach (var e in events.Events) if (e.Kind == RoundEventKind.RouteChanged && e.Source == RoundEventSource.Obstacle && e.InstallationId >= 0) changes++;
                    p.ConditionMet = changes > 0; p.Achieved = p.ConditionMet; p.Detail = changes > 0 ? $"길 변경 {changes}회" : "아직 길을 바꾸지 못함"; break;
                }
                default:
                {
                    int detections = events.CountOf(RoundEventKind.SensorEntered);
                    p.ConditionMet = detections > 0; p.Achieved = p.ConditionMet; p.Detail = detections > 0 ? $"감지 {detections}회" : "아직 감지 없음"; break;
                }
            }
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
        public readonly int Total;
        public readonly int RuleVersion = QuestCatalog.ScoreRuleVersion;
        public RoundScore(bool won, QuestProgress[] quests)
        {
            Won = won; Capture = won ? QuestCatalog.CapturePoints : 0; Quests = quests ?? Array.Empty<QuestProgress>();
            Total = Capture; foreach (var q in Quests) Total += q.Points;
        }
        public static RoundScore Compute(QuestSet set, RoundEventLog events, bool won, int stimulusLimit = 3)
            => new RoundScore(won, set == null ? Array.Empty<QuestProgress>() : QuestJudge.Evaluate(set, events, won, stimulusLimit));
        public override string ToString()
        {
            var parts = new List<string> { $"{(Won ? "포획 성공" : "실패")} +{Capture}" };
            foreach (var q in Quests) parts.Add($"{QuestCatalog.Name(q.Quest.Kind)} {(q.Achieved ? "달성" : "미달성")} +{q.Points}");
            parts.Add($"총점 {Total}"); return string.Join(" · ", parts);
        }
    }
}
