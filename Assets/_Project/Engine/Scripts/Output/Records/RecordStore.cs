using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>What a screen tells about the record file (RecordStore.LastError is the trace, with the system's message).</summary>
    public enum RecordProblem
    {
        None,
        ReadFailed,

        /// <summary>The file could not be parsed; it was kept aside and the store starts over.</summary>
        SetAside,

        /// <summary>The records were taken from the backup.</summary>
        Recovered,
        SaveFailed,
    }

    /// <summary>
    /// The device's record file (expansion plan decision 14): JSON under the persistent data path. Saving writes a
    /// temporary file, copies the current (valid) file to .bak and swaps the temporary in atomically, so there is
    /// never a moment without a main file; loading falls back to the backup when the main file is missing or
    /// unreadable (the unreadable one is kept aside as .corrupt-<stamp>, and is never copied over a good backup).
    /// A read that fails outright (the file is locked, the disk is away) is not an empty store: the store refuses to
    /// write until a later read succeeds, then merges what it holds with the file by round id. Older formats are
    /// converted on load; rounds are de-duplicated by id. A record that could not be written stays "unsaved" and
    /// Add/Retry really writes it again; being in memory never counts as saved.
    /// </summary>
    public sealed class RecordStore
    {
        public const string FileName = "records.json";
        public string Directory { get; }
        public string Path => System.IO.Path.Combine(Directory, FileName);
        public string BackupPath => Path + ".bak";
        public string LastError { get; private set; }
        public RecordProblem Problem { get; private set; }
        public bool Loaded { get; private set; }

        /// <summary>The existing file could not be read at all (not parsed: not even read). Nothing is written until a read succeeds.</summary>
        public bool ReadFailed { get; private set; }
        public int Migrations { get; private set; }

        /// <summary>The main file read fine (so it may become the next backup).</summary>
        bool mainValid;
        readonly List<RoundRecord> records = new List<RoundRecord>();
        readonly HashSet<string> unsaved = new HashSet<string>();
        public IReadOnlyList<RoundRecord> Records => records;
        public bool HasUnsaved => unsaved.Count > 0;
        public static string DefaultDirectory => GameIdentity.DefaultStorageDirectory;

        public RecordStore(string directory = null)
        {
            Directory = directory ?? DefaultDirectory;
        }

        public bool Load()
        {
            records.Clear();
            unsaved.Clear();
            LastError = null;
            Problem = RecordProblem.None;
            Loaded = false;
            mainValid = false;
            ReadFailed = false;
            bool ok = ReadInto();
            Loaded = true;
            return ok;
        }

        /// <summary>Reads the main file (or the backup) into the list, merging with what is already held. False when nothing usable could be read.</summary>
        bool ReadInto()
        {
            string json = null;
            bool mainExists = File.Exists(Path);
            if (mainExists)
            {
                try
                {
                    json = File.ReadAllText(Path, Encoding.UTF8);
                }
                catch (Exception e)
                {
                    // Could not even read it: keep hands off the file until it can be read again.
                    ReadFailed = true;
                    LastError = "기록 파일을 읽지 못했어요: " + e.Message;
                    Problem = RecordProblem.ReadFailed;
                    return false;
                }
                var file = Parse(json);
                if (file != null)
                {
                    Adopt(file);
                    mainValid = true;
                    ReadFailed = false;
                    return true;
                }
                try
                {
                    string aside = Path + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff");
                    File.Copy(Path, aside, true);
                    LastError = "기록 파일을 읽을 수 없어 " + System.IO.Path.GetFileName(aside) + "로 보관했어요";
                    Problem = RecordProblem.SetAside;
                }
                catch (Exception e)
                {
                    ReadFailed = true;
                    LastError = "손상된 기록 파일을 보관하지 못했어요: " + e.Message;
                    Problem = RecordProblem.ReadFailed;
                    return false;
                }
            }
            // No main file (a save was interrupted between the swap steps, or the file is gone) or an unreadable one: the backup counts.
            if (File.Exists(BackupPath))
            {
                string backupJson = null;
                try
                {
                    backupJson = File.ReadAllText(BackupPath, Encoding.UTF8);
                }
                catch (Exception e)
                {
                    ReadFailed = true;
                    LastError = (LastError != null ? LastError + " · " : "") + "백업도 읽지 못했어요: " + e.Message;
                    Problem = RecordProblem.ReadFailed;
                    return false;
                }
                if (Parse(backupJson) is RecordFile backup)
                {
                    Adopt(backup);
                    ReadFailed = false;
                    LastError = (
                        LastError != null ? LastError + " · 백업에서 복구" : "기록 파일이 없어 백업에서 복구했어요"
                    );
                    Problem = RecordProblem.Recovered;
                    // Make the recovered records the main file again right away (the backup stays as it is).
                    if (WriteMain())
                        mainValid = true;
                    else
                    {
                        LastError += " · 다시 쓰기 실패";
                        Problem = RecordProblem.SaveFailed;
                    }
                    return true;
                }
            }
            ReadFailed = false;
            return LastError == null;
        }

        void Adopt(RecordFile file)
        {
            if (file.formatVersion < RoundRecord.FormatVersion)
            {
                Migrate(file);
                Migrations++;
            }
            foreach (var r in file.records)
                if (r != null && !string.IsNullOrEmpty(r.roundId) && Find(r.roundId) == null)
                    records.Add(r);
        }

        /// <summary>Format conversions, oldest first. Version 0 files (no version field) carry the same fields; nothing to change yet.</summary>
        public static void Migrate(RecordFile file)
        {
            if (file.formatVersion < 1)
            {
                foreach (var r in file.records)
                    if (r != null)
                    {
                        if (r.quests == null)
                            r.quests = Array.Empty<QuestRecord>();
                        if (r.scoreRuleVersion <= 0)
                            r.scoreRuleVersion = QuestCatalog.ScoreRuleVersion;
                        r.formatVersion = 1;
                    }
            }
            file.formatVersion = RoundRecord.FormatVersion;
        }

        static RecordFile Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return null;
            try
            {
                var file = JsonUtility.FromJson<RecordFile>(json);
                return file?.records == null ? null : file;
            }
            catch
            {
                return null;
            }
        }

        public RoundRecord Find(string roundId)
        {
            foreach (var r in records)
                if (r.roundId == roundId)
                    return r;
            return null;
        }

        public bool IsSaved(string roundId) => Find(roundId) != null && !unsaved.Contains(roundId);

        /// <summary>Adds the record (unless already present) and writes the file. True only when the record is on disk; a later call retries an unsaved one.</summary>
        public bool Add(RoundRecord record)
        {
            if (record == null || string.IsNullOrEmpty(record.roundId))
            {
                LastError = "라운드 ID 없음";
                Problem = RecordProblem.SaveFailed;
                return false;
            }
            if (!Loaded)
                Load();
            if (Find(record.roundId) == null)
            {
                records.Add(record);
                unsaved.Add(record.roundId);
            }
            else if (!unsaved.Contains(record.roundId))
            {
                LastError = null;
                Problem = RecordProblem.None;
                return true;
            }
            return Save();
        }

        /// <summary>Writes whatever is unsaved; true when nothing is left unsaved.</summary>
        public bool Retry() => !HasUnsaved || Save();

        public bool Save()
        {
            // After a failed read, the file on disk is the truth we have not seen: read it first and merge our unsaved records into it.
            if (ReadFailed && !ReadInto())
                return false;
            if (!WriteMain())
                return false;
            unsaved.Clear();
            mainValid = true;
            LastError = null;
            Problem = RecordProblem.None;
            return true;
        }

        bool WriteMain()
        {
            try
            {
                System.IO.Directory.CreateDirectory(Directory);
                string json = JsonUtility.ToJson(new RecordFile { records = records }, true);
                string temp = Path + ".tmp";
                File.WriteAllText(temp, json, new UTF8Encoding(false));
                if (File.Exists(Path))
                {
                    // Only a file that was read successfully may become the backup: a corrupt main file never overwrites a good one.
                    if (mainValid)
                        File.Copy(Path, BackupPath, true);
                    File.Replace(temp, Path, null);
                }
                else
                    File.Move(temp, Path);
                return true;
            }
            catch (Exception e)
            {
                LastError = "기록 저장 실패: " + e.Message;
                Problem = RecordProblem.SaveFailed;
                return false;
            }
        }
    }
}
