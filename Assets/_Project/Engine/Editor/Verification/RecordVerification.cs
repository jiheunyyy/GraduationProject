using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ArHunt.Core;
using UnityEditor;
using UnityEngine;

namespace ArHunt.Editor
{
    /// <summary>Expansion stage 6: records from the log, ranking rules, and the store's write/read/recover/migrate behaviour.</summary>
    public static class RecordVerification
    {
        static List<string> checks;

        static void Check(bool value, string label)
        {
            if (!value)
                throw new Exception("FAILED: " + label);
            checks.Add(label);
        }

        static RoundRecord Make(
            string id,
            bool won,
            int total,
            float seconds,
            int holes,
            string ended,
            int rule = QuestCatalog.ScoreRuleVersion
        ) =>
            new RoundRecord
            {
                roundId = id,
                won = won,
                total = total,
                playSeconds = seconds,
                holeCount = holes,
                endedUtc = ended,
                scoreRuleVersion = rule,
                formatVersion = RoundRecord.FormatVersion,
                quests = Array.Empty<QuestRecord>(),
            };

        static RecordStore Reload(string dir)
        {
            var s = new RecordStore(dir);
            s.Load();
            return s;
        }

        [MenuItem("AR Hunt/Verify Records")]
        public static void FromMenu() => Debug.Log(Run());

        public static object Run()
        {
            checks = new List<string>();
            // 1. A record from a round's log and score.
            var log = new RoundEventLog("r1");
            log.Record(1, RoundEventKind.ScareAccepted, RoundEventSource.Voice);
            log.Record(
                2,
                RoundEventKind.ScareIgnored,
                RoundEventSource.Object,
                -1,
                default,
                RoundEventLog.DistanceReason
            );
            log.Record(3, RoundEventKind.LureAccepted, RoundEventSource.Object);
            log.Record(4, RoundEventKind.ObstacleRegistered, RoundEventSource.Obstacle, 0);
            log.Record(4, RoundEventKind.RouteChanged, RoundEventSource.Obstacle, 0, default, "route");
            log.Record(5, RoundEventKind.SensorPlaced, RoundEventSource.System, 100);
            log.Record(6, RoundEventKind.SensorEntered, RoundEventSource.System, 100);
            log.Record(7, RoundEventKind.FlashUsed, RoundEventSource.Light, -1, default, "hit");
            log.Record(8, RoundEventKind.Captured);
            var db = VerificationScope.Settings.questDatabase;
            var myWay = db.quests.First(q => q.condition == QuestKind.MyWay);
            // What the points are is each game's data; the record must carry the capture and the one quest achieved.
            int expectedTotal = db.capturePoints + myWay.points;
            var set = new QuestSet(
                new[]
                {
                    new Quest(QuestKind.MyWay, data: myWay),
                    new Quest(QuestKind.PerfectHunt, data: db.quests.First(q => q.condition == QuestKind.PerfectHunt)),
                },
                3
            );
            var score = RoundScore.Compute(set, log, true, database: db);
            var ended = new DateTimeOffset(2026, 10, 25, 20, 42, 7, TimeSpan.FromHours(9));
            var record = RoundRecord.From("r1", log, score, 48.4f, 5, "voice", 77, ended);
            Check(
                record.won
                    && record.total == expectedTotal
                    && record.capture == db.capturePoints
                    && record.quests.Length == 2
                    && record.quests[0].achieved
                    && !record.quests[1].achieved,
                $"record carries the score and quest outcomes ({expectedTotal}: capture + 길은 내가 정한다, light spoiled 완벽한 사냥)"
            );
            Check(
                record.voiceScares == 1
                    && record.objectScares == 0
                    && record.lures == 1
                    && record.stimuli == 3
                    && record.lights == 1
                    && record.obstaclesRegistered == 1
                    && record.routeChanges == 1
                    && record.sensorsPlaced == 1
                    && record.detections == 1,
                "record counts voice/object/lure/stimuli, lights, obstacles, route changes, sensors"
            );
            Check(
                record.endedUtc.StartsWith("2026-10-25T11:42:07")
                    && record.utcOffsetMinutes == 540
                    && record.EndedText == "2026.10.25 오후 8:42"
                    && record.EndedDetailText == "2026.10.25 오후 8:42:07",
                "ended time is stored in UTC with the offset and shown as local Korean time (minute / second)"
            );
            Check(RoundRecord.Clock(48.4f) == "00:48" && RoundRecord.Clock(61) == "01:01", "play time clock format");
            Check(
                RoundRecord.Korean(new DateTimeOffset(2026, 1, 2, 0, 5, 0, TimeSpan.Zero), false)
                    == "2026.01.02 오전 12:05"
                    && RoundRecord.Korean(new DateTimeOffset(2026, 1, 2, 12, 5, 0, TimeSpan.Zero), false)
                        == "2026.01.02 오후 12:05",
                "midnight and noon read as 오전 12 / 오후 12"
            );

            // 2. Ranking: total, then unrounded time, then earlier; won only; per burrow count; rule version apart.
            var all = new List<RoundRecord>
            {
                Make("a", true, 700, 48.4f, 5, "2026-10-25T11:42:00Z"),
                Make("b", true, 700, 61.2f, 5, "2026-10-25T10:15:00Z"),
                Make("c", true, 600, 42.0f, 5, "2026-10-24T12:03:00Z"),
                Make("d", true, 700, 48.4f, 5, "2026-10-23T09:00:00Z"),
                Make("e", false, 100, 20, 5, "2026-10-25T12:00:00Z"),
                Make("f", true, 700, 30, 4, "2026-10-25T12:00:00Z"),
                Make("g", true, 700, 10, 5, "2026-10-25T12:30:00Z", rule: 99),
                Make("h", true, 700, 48.45f, 5, "2026-10-20T09:00:00Z"),
            };
            var ranking = RecordRanking.Ranking(all, 5);
            Check(
                ranking.Count == 5
                    && ranking[0].roundId == "d"
                    && ranking[1].roundId == "a"
                    && ranking[2].roundId == "h"
                    && ranking[3].roundId == "b"
                    && ranking[4].roundId == "c",
                "ranking: 700s before 600, faster first, same unrounded time → earlier first; 48.45 s sorts after 48.4 s though both show 00:48"
            );
            Check(
                RecordRanking.Rank(all, all[4]) == 0
                    && RecordRanking.Rank(all, all[5]) == 1
                    && RecordRanking.Rank(all, all[6]) == 1,
                "a lost round is unranked; other burrow counts and other rule versions rank apart"
            );
            Check(
                RecordRanking.IsPersonalBest(all, all[3]) && !RecordRanking.IsPersonalBest(all, all[0]),
                "personal best is the first of its ranking"
            );
            var many = new List<RoundRecord>();
            for (int i = 0; i < 12; i++)
                many.Add(Make("m" + i, true, 100 + i * 10, 30, 3, $"2026-10-{(10 + i):D2}T00:00:00Z"));
            Check(
                RecordRanking.Rank(many, many[0]) == 0
                    && RecordRanking.Rank(many, many[11]) == 1
                    && RecordRanking.Rank(many, many[2]) == 10,
                "outside the top 10 → 0; the 10th is 10"
            );
            var recent = RecordRanking.Recent(all);
            Check(
                recent[0].roundId == "g" && recent[recent.Count - 1].roundId == "h" && recent.Count == all.Count,
                "recent list: newest first, won and lost alike"
            );

            // 3. The store: write/read, duplicate id, temp + backup, corrupt file kept aside and backup recovery, migration.
            string dir = Path.Combine(Application.temporaryCachePath, "records-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new RecordStore(dir);
                Check(store.Load() && store.Records.Count == 0, "a missing file loads as an empty list");
                Check(
                    store.Add(record) && File.Exists(store.Path) && !File.Exists(store.Path + ".tmp"),
                    "the first record is written and no temp file remains"
                );
                Check(store.Add(record) && store.Records.Count == 1, "the same round id is not saved twice");
                var second = Make("r2", false, 100, 20, 5, "2026-10-25T12:00:00Z");
                Check(
                    store.Add(second) && File.Exists(store.BackupPath) && store.Records.Count == 2,
                    "a second record is appended and the previous file becomes the backup"
                );
                var reopened = new RecordStore(dir);
                reopened.Load();
                Check(
                    reopened.Records.Count == 2
                        && reopened.Find("r1").total == expectedTotal
                        && reopened.Find("r1").quests.Length == 2
                        && reopened.Find("r1").EndedText == "2026.10.25 오후 8:42",
                    "re-reading gives the same records, quests and times"
                );
                File.WriteAllText(reopened.Path, "{ this is not json");
                var broken = new RecordStore(dir);
                bool ok = broken.Load();
                string[] aside = Directory.GetFiles(dir, "records.json.corrupt-*");
                Check(
                    broken.LastError != null
                        && broken.LastError.Contains("백업")
                        && aside.Length == 1
                        && File.ReadAllText(aside[0]).StartsWith("{ this"),
                    $"an unreadable file is kept aside (the .corrupt copy holds it) and reported, the load recovers (ok={ok})"
                );
                Check(
                    broken.Records.Count == 1 && broken.Find("r1") != null && Reload(dir).Records.Count == 1,
                    "…the records come back from the backup and the main file is rewritten from it, never with an empty list"
                );
                Check(
                    broken.Add(Make("r3", true, 500, 40, 5, "2026-10-26T00:00:00Z"))
                        && new RecordStore(dir).Load()
                        && aside.Length == 1,
                    "saving after a recovery writes a fresh file; the kept-aside copy stays"
                );
                // Migration: a version-0 file (no version field, missing quests) converts on load and is saved as version 1.
                string old = Path.Combine(dir, "old");
                Directory.CreateDirectory(old);
                File.WriteAllText(
                    Path.Combine(old, RecordStore.FileName),
                    "{\"formatVersion\":0,\"records\":[{\"roundId\":\"legacy\",\"won\":true,\"total\":500,\"playSeconds\":30,\"holeCount\":3,\"endedUtc\":\"2026-10-01T00:00:00Z\",\"utcOffsetMinutes\":540}]}"
                );
                var migrated = new RecordStore(old);
                Check(
                    migrated.Load()
                        && migrated.Migrations == 1
                        && migrated.Records.Count == 1
                        && migrated.Find("legacy").quests != null
                        && migrated.Find("legacy").scoreRuleVersion == QuestCatalog.ScoreRuleVersion,
                    "a version-0 file is converted on load"
                );
                Check(
                    migrated.Save()
                        && File.ReadAllText(migrated.Path).Contains("\"formatVersion\": " + RoundRecord.FormatVersion)
                        && File.Exists(migrated.BackupPath),
                    "the converted file is saved as the current version with the original kept as backup"
                );
                // Review fix 3: a failed save is retried for real; being in memory never counts as saved.
                string blocked = Path.Combine(dir, "blocked");
                Directory.CreateDirectory(blocked);
                var failing = new RecordStore(blocked);
                failing.Load();
                Directory.CreateDirectory(failing.Path); // a directory where the file should go: the write fails
                var r9 = Make("r9", true, 500, 30, 5, "2026-10-27T00:00:00Z");
                Check(
                    !failing.Add(r9) && failing.HasUnsaved && !failing.IsSaved("r9"),
                    "a save that fails reports false and keeps the record unsaved"
                );
                Check(
                    !failing.Add(r9) && failing.Records.Count == 1,
                    "adding the same record again retries and still fails while the cause remains"
                );
                Directory.Delete(failing.Path);
                Check(
                    failing.Retry()
                        && !failing.HasUnsaved
                        && File.Exists(failing.Path)
                        && Reload(blocked).Records.Count == 1,
                    "once the cause is gone a retry writes the file"
                );
                // Review fix (2nd pass): an unreadable (locked) file is not an empty store; after access returns, the file is re-read and merged.
                string locked = Path.Combine(dir, "locked");
                Directory.CreateDirectory(locked);
                var owner = new RecordStore(locked);
                owner.Load();
                owner.Add(Make("old1", true, 500, 30, 5, "2026-10-28T00:00:00Z"));
                owner.Add(Make("old2", true, 600, 30, 5, "2026-10-28T01:00:00Z"));
                using (var hold = new FileStream(owner.Path, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    var blind = new RecordStore(locked);
                    bool loaded = blind.Load();
                    Check(
                        !loaded && blind.ReadFailed && blind.Records.Count == 0,
                        "a locked file: the load fails and the store knows it did not read"
                    );
                    var new3 = Make("new3", false, 0, 10, 5, "2026-10-28T02:00:00Z");
                    Check(
                        !blind.Add(new3) && blind.HasUnsaved && !blind.IsSaved("new3"),
                        "while unread, nothing is written and the new record stays unsaved"
                    );
                    Check(
                        Reload(locked).Records.Count == 0 && new FileInfo(owner.Path).Length > 0,
                        "…and the file on disk is untouched while locked (another reader also gets nothing)"
                    );
                    hold.Dispose();
                    Check(
                        blind.Retry() && !blind.ReadFailed && blind.Records.Count == 3,
                        "once readable again, a retry reads the file, merges and writes"
                    );
                }
                var merged = Reload(locked);
                Check(
                    merged.Records.Count == 3
                        && merged.Find("old1") != null
                        && merged.Find("old2") != null
                        && merged.Find("new3") != null,
                    "the file holds the two old records and the new one"
                );
                // Review fix 4: a backup alone (save interrupted) is recovered; a corrupt main file never overwrites a good backup.
                string only = Path.Combine(dir, "backup-only");
                Directory.CreateDirectory(only);
                var writer = new RecordStore(only);
                writer.Load();
                writer.Add(Make("b1", true, 600, 20, 4, "2026-10-27T01:00:00Z"));
                writer.Add(Make("b2", false, 0, 10, 4, "2026-10-27T02:00:00Z"));
                File.Copy(writer.Path, writer.BackupPath, true);
                File.Delete(writer.Path);
                var recovered = new RecordStore(only);
                bool loadedFromBackup = recovered.Load();
                Check(
                    loadedFromBackup
                        && recovered.Records.Count == 2
                        && File.Exists(recovered.Path)
                        && recovered.LastError.Contains("백업"),
                    "with only the backup left, the records come back and the main file is rewritten"
                );
                File.WriteAllText(recovered.Path, "{ broken");
                var corrupt = new RecordStore(only);
                corrupt.Load();
                Check(
                    corrupt.Records.Count == 2,
                    "a corrupt main file with a good backup: the records come back from the backup"
                );
                corrupt.Add(Make("b3", true, 500, 30, 4, "2026-10-27T03:00:00Z"));
                var backupNow = new RecordStore(only);
                string bakJson = File.ReadAllText(backupNow.BackupPath);
                Check(
                    bakJson.Contains("\"b1\"") && !bakJson.StartsWith("{ broken") && Reload(only).Records.Count == 3,
                    "saving after the recovery keeps the good backup (the corrupt file never became the backup) and the main file has all three"
                );
            }
            finally
            {
                if (Directory.Exists(dir))
                    Directory.Delete(dir, true);
            }
            return new { passed = checks.Count, checks = checks.ToArray() };
        }
    }
}
