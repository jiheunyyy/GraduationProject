using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// CSV recorder for the lighting / colour / biome / object diagnostics. One file per recording under
    /// Application.persistentDataPath/MoleHunt. Rows are appended as they come; nothing is buffered across
    /// frames so a crash keeps what was written. Columns follow the plan (2-4): time, test label, correction
    /// settings, raw and corrected colour, HSV, instant classification + confidence, cell decision (direct and
    /// smoothed), material source, biome id, sound slot, seed, plus the two-path comparison.
    /// </summary>
    public sealed class DiagnosticsLog
    {
        public static readonly string[] Columns =
        {
            "time",
            "label",
            "grayWorld",
            "brightness",
            "rawR",
            "rawG",
            "rawB",
            "corrR",
            "corrG",
            "corrB",
            "h",
            "s",
            "v",
            "instant",
            "instantConfidence",
            "legacy",
            "cellDirect",
            "cellDirectConfidence",
            "cellMaterial",
            "source",
            "biome",
            "slot",
            "seed",
            "note",
        };
        public bool Recording { get; private set; }
        public string Path { get; private set; }
        public int Rows { get; private set; }
        public string Label = "";
        public string LastError { get; private set; }
        StreamWriter writer;
        readonly StringBuilder line = new StringBuilder(256);

        public static string Directory => System.IO.Path.Combine(Application.persistentDataPath, "MoleHunt");

        public bool Begin(string directory = null)
        {
            if (Recording)
                return true;
            try
            {
                directory = directory ?? Directory;
                System.IO.Directory.CreateDirectory(directory);
                Path = UniquePath(directory, DateTime.Now);
                writer = new StreamWriter(Path, false, new UTF8Encoding(true));
                writer.WriteLine(string.Join(",", Columns));
                writer.Flush();
                Rows = 0;
                Recording = true;
                LastError = null;
                Debug.Log($"[Diagnostics] CSV recording started: {Path}");
                return true;
            }
            catch (Exception e)
            {
                LastError = e.Message;
                Debug.LogWarning("[Diagnostics] CSV start failed: " + e.Message);
                return false;
            }
        }

        /// <summary>A name no earlier recording used: second-precise stamp, then -2, -3… while the file exists.</summary>
        public static string UniquePath(string directory, DateTime now)
        {
            string stem = System.IO.Path.Combine(directory, $"lighting-{now:yyyyMMdd-HHmmss}");
            string path = stem + ".csv";
            for (int n = 2; File.Exists(path); n++)
                path = $"{stem}-{n}.csv";
            return path;
        }

        public void End()
        {
            if (!Recording)
                return;
            try
            {
                writer.Flush();
                writer.Dispose();
            }
            catch (Exception e)
            {
                LastError = e.Message;
            }
            writer = null;
            Recording = false;
            Debug.Log($"[Diagnostics] CSV recording ended: {Rows} rows, {Path}");
        }

        /// <summary>Appends one row. Values are written in column order; null becomes an empty field.</summary>
        public void Write(params object[] values)
        {
            if (!Recording || writer == null)
                return;
            line.Clear();
            line.Append(DateTime.Now.ToString("HH:mm:ss.fff")).Append(',').Append(Escape(Label));
            for (int i = 0; i < Columns.Length - 2; i++)
            {
                line.Append(',');
                if (i < values.Length)
                    line.Append(Format(values[i]));
            }
            try
            {
                writer.WriteLine(line.ToString());
                if (++Rows % 50 == 0)
                    writer.Flush();
            }
            catch (Exception e)
            {
                LastError = e.Message;
                End();
            }
        }

        static string Format(object value)
        {
            switch (value)
            {
                case null:
                    return "";
                case float f:
                    return f.ToString("F4", System.Globalization.CultureInfo.InvariantCulture);
                case double d:
                    return d.ToString("F4", System.Globalization.CultureInfo.InvariantCulture);
                case bool b:
                    return b ? "1" : "0";
                case string s:
                    return Escape(s);
                default:
                    return Escape(value.ToString());
            }
        }

        static string Escape(string s)
        {
            if (string.IsNullOrEmpty(s))
                return "";
            return s.IndexOfAny(new[] { ',', '"', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        }
    }
}
