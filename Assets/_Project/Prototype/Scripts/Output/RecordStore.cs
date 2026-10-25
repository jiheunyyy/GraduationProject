using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MoleHunt.Prototype.Core;
using UnityEngine;

namespace MoleHunt.Prototype
{
    /// <summary>
    /// The device's record file (expansion plan decision 14): JSON under the persistent data path. Saving writes a
    /// temporary file, copies the current (valid) file to .bak and swaps the temporary in atomically, so there is
    /// never a moment without a main file; loading falls back to the backup when the main file is missing or
    /// unreadable (the unreadable one is kept aside as .corrupt-<stamp>, and is never copied over a good backup).
    /// Older formats are converted on load; rounds are de-duplicated by id. A record that could not be written
    /// stays "unsaved" and Add/Retry really writes it again; being in memory never counts as saved.
    /// </summary>
    public sealed class RecordStore
    {
        public const string FileName = "records.json";
        public string Directory { get; }
        public string Path => System.IO.Path.Combine(Directory, FileName);
        public string BackupPath => Path + ".bak";
        public string LastError { get; private set; }
        public bool Loaded { get; private set; }
        public int Migrations { get; private set; }
        /// <summary>The main file read fine (so it may become the next backup).</summary>
        bool mainValid;
        readonly List<RoundRecord> records = new List<RoundRecord>();
        readonly HashSet<string> unsaved = new HashSet<string>();
        public IReadOnlyList<RoundRecord> Records => records;
        public bool HasUnsaved => unsaved.Count > 0;
        public static string DefaultDirectory => System.IO.Path.Combine(Application.persistentDataPath, "MoleHunt");

        public RecordStore(string directory = null) { Directory = directory ?? DefaultDirectory; }

        public bool Load()
        {
            records.Clear(); unsaved.Clear(); LastError = null; Loaded = false; mainValid = false;
            try
            {
                if (File.Exists(Path))
                {
                    var file = Parse(File.ReadAllText(Path, Encoding.UTF8));
                    if (file != null) { Adopt(file); mainValid = true; Loaded = true; return true; }
                    string aside = Path + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff");
                    File.Copy(Path, aside, true);
                    LastError = "기록 파일을 읽을 수 없어 " + System.IO.Path.GetFileName(aside) + "로 보관했습니다";
                }
                // No main file (a save was interrupted between the swap steps, or the file is gone) or an unreadable one: the backup counts.
                if (File.Exists(BackupPath) && Parse(File.ReadAllText(BackupPath, Encoding.UTF8)) is RecordFile backup)
                {
                    Adopt(backup);
                    if (LastError != null) LastError += " · 백업에서 복구";
                    else LastError = "기록 파일이 없어 백업에서 복구했습니다";
                    // Make the recovered records the main file again right away (the backup stays as it is).
                    if (!WriteMain()) LastError += " · 다시 쓰기 실패: " + LastError;
                    else { mainValid = true; LastError = LastError.Replace(" · 다시 쓰기 실패", ""); }
                    Loaded = true; return File.Exists(Path);
                }
                Loaded = true; return LastError == null;
            }
            catch (Exception e) { LastError = e.Message; Loaded = true; return false; }
        }
        void Adopt(RecordFile file)
        {
            if (file.formatVersion < RoundRecord.FormatVersion) { Migrate(file); Migrations++; }
            foreach (var r in file.records) if (r != null && !string.IsNullOrEmpty(r.roundId) && Find(r.roundId) == null) records.Add(r);
        }
        /// <summary>Format conversions, oldest first. Version 0 files (no version field) carry the same fields; nothing to change yet.</summary>
        public static void Migrate(RecordFile file)
        {
            if (file.formatVersion < 1)
            {
                foreach (var r in file.records) if (r != null) { if (r.quests == null) r.quests = Array.Empty<QuestRecord>(); if (r.scoreRuleVersion <= 0) r.scoreRuleVersion = QuestCatalog.ScoreRuleVersion; r.formatVersion = 1; }
            }
            file.formatVersion = RoundRecord.FormatVersion;
        }
        static RecordFile Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try { var file = JsonUtility.FromJson<RecordFile>(json); return file?.records == null ? null : file; }
            catch { return null; }
        }
        public RoundRecord Find(string roundId) { foreach (var r in records) if (r.roundId == roundId) return r; return null; }
        public bool IsSaved(string roundId) => Find(roundId) != null && !unsaved.Contains(roundId);

        /// <summary>Adds the record (unless already present) and writes the file. True only when the record is on disk; a later call retries an unsaved one.</summary>
        public bool Add(RoundRecord record)
        {
            if (record == null || string.IsNullOrEmpty(record.roundId)) { LastError = "라운드 ID 없음"; return false; }
            if (!Loaded) Load();
            if (Find(record.roundId) == null) { records.Add(record); unsaved.Add(record.roundId); }
            else if (!unsaved.Contains(record.roundId)) { LastError = null; return true; }
            return Save();
        }
        /// <summary>Writes whatever is unsaved; true when nothing is left unsaved.</summary>
        public bool Retry() => !HasUnsaved || Save();
        public bool Save()
        {
            if (!WriteMain()) return false;
            unsaved.Clear(); mainValid = true; LastError = null; return true;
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
                    if (mainValid) File.Copy(Path, BackupPath, true);
                    File.Replace(temp, Path, null);
                }
                else File.Move(temp, Path);
                return true;
            }
            catch (Exception e) { LastError = "기록 저장 실패: " + e.Message; return false; }
        }
    }
}
