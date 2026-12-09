using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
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
        public readonly int Capture, CaptureExperience;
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
            CaptureExperience = won ? captureExperience : 0;
            Experience = CaptureExperience;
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
