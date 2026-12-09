using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>One quest's outcome inside a saved record (JsonUtility: public fields only).</summary>
    [Serializable]
    public sealed class QuestRecord
    {
        public string id;
        public int experience;
        public string kind;
        public string[] biomeIds;
        public bool achieved;
        public int points;
        public string detail;
    }

    /// <summary>
    /// A finished round as saved on the device (expansion plan stage 6, 저장 항목). Written once when the result is
    /// fixed, before any reveal; roundId stops duplicates. Times: endedUtc in ISO-8601 plus the local offset of that
    /// moment, playSeconds = the round's own elapsed (confirmation, pauses and tracking gaps excluded).
    /// </summary>
    [Serializable]
    public sealed class RoundRecord
    {
        public const int FormatVersion = 1;
        public int formatVersion = FormatVersion;
        public int scoreRuleVersion = QuestCatalog.ScoreRuleVersion;
        public string roundId;
        public string endedUtc;
        public int utcOffsetMinutes;
        public bool won;
        public int total,
            capture,
            experience;
        public QuestRecord[] quests = Array.Empty<QuestRecord>();
        public float playSeconds;
        public int holeCount;
        public string inputMethod;

        /// <summary>The values of inputMethod, as the record file spells them. Records written before voice was
        /// the only way to scare hold TouchInput.</summary>
        public const string VoiceInput = "voice",
            TouchInput = "touch";
        public int lights,
            voiceScares,
            objectScares,
            lures,
            stimuli;
        public int obstaclesRegistered,
            obstaclesRemoved,
            routeChanges;
        public int sensorsPlaced,
            sensorsRemoved,
            detections;
        public int layoutSeed;

        public DateTimeOffset Ended =>
            DateTimeOffset.TryParse(
                endedUtc,
                null,
                System.Globalization.DateTimeStyles.AssumeUniversal
                    | System.Globalization.DateTimeStyles.AdjustToUniversal,
                out var t
            )
                ? t.ToOffset(TimeSpan.FromMinutes(utcOffsetMinutes))
                : DateTimeOffset.MinValue;

        /// <summary>List line: minute precision, local time of the play ("2026.10.25 오후 8:42").</summary>
        public string EndedText => Korean(Ended, false);
        public string EndedDetailText => Korean(Ended, true);

        /// <summary>The same line for a screen, with the product's words for the two halves of the day.</summary>
        public string EndedLine(string am, string pm, bool seconds = false) => Format(Ended, seconds, am, pm);

        public static string Korean(DateTimeOffset t, bool seconds) => Format(t, seconds, "오전", "오후");

        public static string Format(DateTimeOffset t, bool seconds, string am, string pm)
        {
            int hour12 = t.Hour % 12 == 0 ? 12 : t.Hour % 12;
            return $"{t.Year}.{t.Month:D2}.{t.Day:D2} {(t.Hour < 12 ? am : pm)} {hour12}:{t.Minute:D2}{(seconds ? ":" + t.Second.ToString("D2") : "")}";
        }

        public static string Clock(float seconds) => $"{(int)(seconds / 60):D2}:{(int)(seconds % 60):D2}";

        public static RoundRecord From(
            string roundId,
            RoundEventLog events,
            RoundScore score,
            float playSeconds,
            int holeCount,
            string inputMethod,
            int layoutSeed,
            DateTimeOffset ended
        )
        {
            var r = new RoundRecord
            {
                roundId = roundId ?? "",
                endedUtc = ended.UtcDateTime.ToString("o"),
                utcOffsetMinutes = (int)ended.Offset.TotalMinutes,
                experience = score.Experience,
                won = score.Won,
                total = score.Total,
                capture = score.Capture,
                playSeconds = playSeconds,
                holeCount = holeCount,
                inputMethod = inputMethod ?? VoiceInput,
                layoutSeed = layoutSeed,
                scoreRuleVersion = score.RuleVersion,
            };
            var quests = new List<QuestRecord>();
            foreach (var q in score.Quests)
                quests.Add(
                    new QuestRecord
                    {
                        id = q.Quest.Id,
                        experience = q.Experience,
                        kind = q.Quest.Kind.ToString(),
                        biomeIds = q.Quest.BiomeIds,
                        achieved = q.Achieved,
                        points = q.Points,
                        detail = q.Detail,
                    }
                );
            r.quests = quests.ToArray();
            if (events != null)
            {
                r.lights = events.CountOf(RoundEventKind.FlashUsed);
                r.voiceScares = events.CountOf(RoundEventKind.ScareAccepted, RoundEventSource.Voice);
                r.objectScares = events.CountOf(RoundEventKind.ScareAccepted, RoundEventSource.Object);
                r.lures = events.CountOf(RoundEventKind.LureAccepted);
                r.stimuli = events.StimulusCount();
                r.obstaclesRegistered = events.CountOf(RoundEventKind.ObstacleRegistered);
                r.obstaclesRemoved = events.CountOf(RoundEventKind.ObstacleRemoved);
                r.routeChanges = events.CountOf(RoundEventKind.RouteChanged);
                r.sensorsPlaced = events.CountOf(RoundEventKind.SensorPlaced);
                r.sensorsRemoved = events.CountOf(RoundEventKind.SensorRemoved);
                r.detections = events.CountOf(RoundEventKind.SensorEntered);
            }
            return r;
        }
    }

    /// <summary>The file's shape; the version lets a later format convert an older file instead of discarding it.</summary>
    [Serializable]
    public sealed class RecordFile
    {
        public int formatVersion = RoundRecord.FormatVersion;
        public List<RoundRecord> records = new List<RoundRecord>();
    }

    /// <summary>Rankings and lists over saved records (stage 6, decision 14): pure functions.</summary>
    public static class RecordRanking
    {
        public const int TopCount = 10;

        /// <summary>Won rounds with that burrow count and score rule, best first: total ↓, play time ↑ (unrounded), ended ↑.</summary>
        public static List<RoundRecord> Ranking(
            IEnumerable<RoundRecord> records,
            int holeCount,
            int scoreRuleVersion = QuestCatalog.ScoreRuleVersion
        )
        {
            var list = new List<RoundRecord>();
            foreach (var r in records)
                if (r != null && r.won && r.holeCount == holeCount && r.scoreRuleVersion == scoreRuleVersion)
                    list.Add(r);
            list.Sort(Compare);
            return list;
        }

        public static int Compare(RoundRecord a, RoundRecord b)
        {
            if (a.total != b.total)
                return b.total.CompareTo(a.total);
            if (a.playSeconds != b.playSeconds)
                return a.playSeconds.CompareTo(b.playSeconds);
            return string.CompareOrdinal(a.endedUtc, b.endedUtc);
        }

        /// <summary>1-based rank of a record among its burrow count's won rounds; 0 when it is not ranked (lost) or outside the top.</summary>
        public static int Rank(IEnumerable<RoundRecord> records, RoundRecord record, int top = TopCount)
        {
            if (record == null || !record.won)
                return 0;
            var ranking = Ranking(records, record.holeCount, record.scoreRuleVersion);
            for (int i = 0; i < ranking.Count && i < top; i++)
                if (ranking[i].roundId == record.roundId)
                    return i + 1;
            return 0;
        }

        public static bool IsPersonalBest(IEnumerable<RoundRecord> records, RoundRecord record) =>
            Rank(records, record, 1) == 1;

        /// <summary>Every round, newest first (won and lost).</summary>
        public static List<RoundRecord> Recent(IEnumerable<RoundRecord> records)
        {
            var list = new List<RoundRecord>();
            foreach (var r in records)
                if (r != null)
                    list.Add(r);
            list.Sort((a, b) => string.CompareOrdinal(b.endedUtc, a.endedUtc));
            return list;
        }
    }
}
