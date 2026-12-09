using System;
using System.Collections.Generic;
using System.Text;

namespace ArHunt.Core
{
    /// <summary>
    /// Finds the player's registered scare phrase in speech-recogniser text, loosely: Hangul is compared letter by
    /// letter (자모), so "워이" also accepts "와이"/"어이". Recogniser sessions resend growing partial text, so each
    /// session fires only when the match count rises.
    /// </summary>
    public sealed class KeywordSpotter
    {
        readonly List<string> keywords = new List<string>();
        int session = -1,
            fired;

        /// <summary>Minimum similarity (0–1) between the phrase and a stretch of heard speech.</summary>
        public float Similarity = .6f;
        public string Keyword { get; private set; } = "";
        public int Events { get; private set; }
        public string LastHeard { get; private set; } = "";
        public string LastMatch { get; private set; } = "";
        public float LastScore { get; private set; }

        /// <summary>Comma separated alternatives, e.g. "워이, 와이".</summary>
        public void SetKeyword(string text)
        {
            Keyword = (text ?? "").Trim();
            keywords.Clear();
            foreach (var part in Keyword.Split(',', '，', '/', '|'))
            {
                var k = Letters(part);
                if (k.Length > 0 && !keywords.Contains(k))
                    keywords.Add(k);
            }
            fired = 0;
        }

        public bool HasKeyword => keywords.Count > 0;

        /// <summary>Returns how many new phrase utterances this text adds to its recogniser session.</summary>
        public int Hear(string text, int sessionId)
        {
            if (sessionId != session)
            {
                session = sessionId;
                fired = 0;
            }
            LastHeard = text ?? "";
            int count = Count(LastHeard, out string match, out float score);
            if (count <= fired)
                return 0;
            int added = count - fired;
            fired = count;
            Events += added;
            LastMatch = match;
            LastScore = score;
            return added;
        }

        /// <summary>Phrase count in the best recogniser alternative ("a | b | c").</summary>
        public int Count(string text, out string match, out float score)
        {
            match = "";
            score = 0;
            int best = 0;
            foreach (var alternative in (text ?? "").Split('|'))
            {
                var heard = Letters(alternative);
                foreach (var k in keywords)
                {
                    int n = Occurrences(heard, k, out string m, out float s);
                    if (n > best || n == best && n > 0 && s > score)
                    {
                        best = n;
                        match = m;
                        score = s;
                    }
                }
            }
            return best;
        }

        // Greedy left-to-right: at each position take the most similar stretch of roughly the phrase's length.
        int Occurrences(string heard, string keyword, out string match, out float bestScore)
        {
            match = "";
            bestScore = 0;
            int count = 0,
                l = keyword.Length,
                slack = Math.Max(1, l / 3);
            for (int i = 0; i < heard.Length; )
            {
                int bestLength = 0;
                float best = 0;
                for (int length = Math.Max(1, l - slack); length <= l + slack && i + length <= heard.Length; length++)
                {
                    float s = 1 - Distance(heard, i, length, keyword) / (float)Math.Max(length, l);
                    if (s > best)
                    {
                        best = s;
                        bestLength = length;
                    }
                }
                if (bestLength > 0 && best >= Similarity)
                {
                    if (best > bestScore)
                    {
                        bestScore = best;
                        match = heard.Substring(i, bestLength);
                    }
                    count++;
                    i += bestLength;
                }
                else
                    i++;
            }
            return count;
        }

        static int Distance(string a, int start, int length, string b)
        {
            var previous = new int[b.Length + 1];
            var current = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++)
                previous[j] = j;
            for (int i = 1; i <= length; i++)
            {
                current[0] = i;
                for (int j = 1; j <= b.Length; j++)
                    current[j] = Math.Min(
                        Math.Min(current[j - 1], previous[j]) + 1,
                        previous[j - 1] + (a[start + i - 1] == b[j - 1] ? 0 : 1)
                    );
                var swap = previous;
                previous = current;
                current = swap;
            }
            return previous[b.Length];
        }

        /// <summary>Letters only, lower case, Hangul syllables split into 초성·중성·종성 jamo.</summary>
        public static string Letters(string text)
        {
            var result = new StringBuilder();
            foreach (char c in text ?? "")
            {
                if (c >= 0xAC00 && c <= 0xD7A3)
                {
                    int index = c - 0xAC00;
                    result.Append((char)(0x1100 + index / 588)).Append((char)(0x1161 + index % 588 / 28));
                    if (index % 28 > 0)
                        result.Append((char)(0x11A7 + index % 28));
                }
                else if (char.IsLetterOrDigit(c))
                    result.Append(char.ToLowerInvariant(c));
            }
            return result.ToString();
        }
    }
}
