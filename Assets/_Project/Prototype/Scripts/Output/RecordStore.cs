using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MoleHunt.Prototype.Core;
using UnityEngine;

namespace MoleHunt.Prototype
{
    /// <summary>
    /// The device's record file (expansion plan decision 14): JSON under the persistent data path, written to a
    /// temporary file and swapped in with a .bak of the previous file, never overwritten with an empty list when it
    /// cannot be read (the unreadable file is kept aside as .corrupt-<stamp>), converted when its format version is
    /// older, and de-duplicated by round id. Every failure is reported in LastError and never blocks the game.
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
        readonly List<RoundRecord> records = new List<RoundRecord>();
        public IReadOnlyList<RoundRecord> Records => records;
        public static string DefaultDirectory => System.IO.Path.Combine(Application.persistentDataPath, "MoleHunt");

        public RecordStore(string directory = null) { Directory = directory ?? DefaultDirectory; }

        public bool Load()
        {
            records.Clear(); LastError = null; Loaded = false;
            try
            {
                if (!File.Exists(Path)) { Loaded = true; return true; }
                string json = File.ReadAllText(Path, Encoding.UTF8);
                var file = Parse(json);
                if (file == null)
                {
                    // Keep the unreadable file for recovery; the game goes on with an empty list and never saves over it unasked.
                    string aside = Path + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
                    File.Copy(Path, aside, true);
                    LastError = "기록 파일을 읽을 수 없어 " + System.IO.Path.GetFileName(aside) + "로 보관했습니다";
                    if (File.Exists(BackupPath) && Parse(File.ReadAllText(BackupPath, Encoding.UTF8)) is RecordFile backup) { Adopt(backup); LastError += " · 백업에서 복구"; }
                    Loaded = true; return false;
                }
                Adopt(file); Loaded = true; return true;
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

        /// <summary>Adds (unless that round is already saved) and writes the file. True when the record is on disk.</summary>
        public bool Add(RoundRecord record)
        {
            if (record == null || string.IsNullOrEmpty(record.roundId)) { LastError = "라운드 ID 없음"; return false; }
            if (!Loaded) Load();
            if (Find(record.roundId) != null) { LastError = null; return true; }
            records.Add(record);
            return Save();
        }
        public bool Save()
        {
            try
            {
                System.IO.Directory.CreateDirectory(Directory);
                string json = JsonUtility.ToJson(new RecordFile { records = records }, true);
                string temp = Path + ".tmp";
                File.WriteAllText(temp, json, new UTF8Encoding(false));
                if (File.Exists(Path)) { if (File.Exists(BackupPath)) File.Delete(BackupPath); File.Move(Path, BackupPath); }
                File.Move(temp, Path);
                LastError = null; return true;
            }
            catch (Exception e) { LastError = "기록 저장 실패: " + e.Message; return false; }
        }
    }
}
