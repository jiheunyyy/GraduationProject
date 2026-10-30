using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoleHunt.Prototype.Core
{
    /// <summary>
    /// Keyword spotting without speech recognition (decision 2026-10-31, after the Android recogniser's chime and
    /// Vosk's vocabulary limits): the player registers a shout by saying it a few times, the sound is kept as MFCC
    /// templates, and during the hunt every utterance from the microphone is compared to them with dynamic time
    /// warping. Any shout works ("야!", "워이!", a whistle), nothing is transcribed, nothing leaves the device.
    /// Pure code: the microphone lives in MicrophoneShoutInput.
    /// </summary>
    public static class ShoutFeatures
    {
        public const int SampleRate = 16000, FrameLength = 400, Hop = 160, FftSize = 512, MelFilters = 26, Coefficients = 13;
        const float PreEmphasis = .97f, MelLow = 100, MelHigh = 7600;
        static float[] window, melWeights; static int[] melStart, melEnd; static float[] dct;

        static void Prepare()
        {
            if (window != null) return;
            window = new float[FrameLength];
            for (int i = 0; i < FrameLength; i++) window[i] = .54f - .46f * Mathf.Cos(2 * Mathf.PI * i / (FrameLength - 1));
            // Triangular mel filters over the 257 magnitude bins.
            int bins = FftSize / 2 + 1;
            float Mel(float hz) => 2595f * Mathf.Log10(1 + hz / 700f);
            float Hz(float mel) => 700f * (Mathf.Pow(10, mel / 2595f) - 1);
            var centres = new int[MelFilters + 2];
            for (int m = 0; m < centres.Length; m++)
            {
                float hz = Hz(Mel(MelLow) + (Mel(MelHigh) - Mel(MelLow)) * m / (MelFilters + 1));
                centres[m] = Mathf.Clamp(Mathf.RoundToInt(hz * FftSize / SampleRate), 0, bins - 1);
            }
            melStart = new int[MelFilters]; melEnd = new int[MelFilters]; melWeights = new float[MelFilters * bins];
            for (int m = 0; m < MelFilters; m++)
            {
                int a = centres[m], b = centres[m + 1], c = Mathf.Max(centres[m + 2], centres[m + 1] + 1);
                melStart[m] = a; melEnd[m] = c;
                for (int k = a; k < c; k++)
                    melWeights[m * bins + k] = k < b ? (k - a) / Mathf.Max(1f, b - a) : (c - k) / Mathf.Max(1f, c - b);
            }
            dct = new float[Coefficients * MelFilters];
            for (int i = 0; i < Coefficients; i++) for (int m = 0; m < MelFilters; m++)
                dct[i * MelFilters + m] = Mathf.Cos(Mathf.PI * i * (m + .5f) / MelFilters);
        }

        /// <summary>
        /// MFCC frames (13 per 10 ms: log energy + 12 cepstra) of a mono 16 kHz utterance, each coefficient
        /// mean-normalised over the utterance so microphone gain and room colour cancel out.
        /// </summary>
        public static float[][] Extract(float[] samples, int count = -1)
        {
            Prepare();
            if (count < 0) count = samples.Length;
            int frames = Mathf.Max(0, (count - FrameLength) / Hop + 1);
            var result = new float[frames][];
            var re = new float[FftSize]; var im = new float[FftSize]; var mel = new float[MelFilters];
            int bins = FftSize / 2 + 1;
            for (int f = 0; f < frames; f++)
            {
                int offset = f * Hop; float energy = 0;
                Array.Clear(re, 0, FftSize); Array.Clear(im, 0, FftSize);
                for (int i = 0; i < FrameLength; i++)
                {
                    float x = samples[offset + i] - (i > 0 ? PreEmphasis * samples[offset + i - 1] : 0);
                    re[i] = x * window[i]; energy += re[i] * re[i];
                }
                Fft(re, im);
                for (int m = 0; m < MelFilters; m++)
                {
                    float sum = 0;
                    for (int k = melStart[m]; k < melEnd[m]; k++) sum += melWeights[m * bins + k] * (re[k] * re[k] + im[k] * im[k]);
                    mel[m] = Mathf.Log(sum + 1e-8f);
                }
                var c = new float[Coefficients];
                c[0] = Mathf.Log(energy / FrameLength + 1e-8f);
                for (int i = 1; i < Coefficients; i++) { float s = 0; for (int m = 0; m < MelFilters; m++) s += dct[i * MelFilters + m] * mel[m]; c[i] = s; }
                result[f] = c;
            }
            // Cepstral mean normalisation: what is left is how the sound changes, not how loud or where it was recorded.
            if (frames > 0)
                for (int i = 0; i < Coefficients; i++)
                {
                    float mean = 0; for (int f = 0; f < frames; f++) mean += result[f][i]; mean /= frames;
                    for (int f = 0; f < frames; f++) result[f][i] -= mean;
                }
            return result;
        }

        /// <summary>In-place radix-2 FFT (re/im of length FftSize).</summary>
        static void Fft(float[] re, float[] im)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i < j) { (re[i], re[j]) = (re[j], re[i]); (im[i], im[j]) = (im[j], im[i]); }
            }
            for (int len = 2; len <= n; len <<= 1)
            {
                float ang = -2 * Mathf.PI / len; float wr = Mathf.Cos(ang), wi = Mathf.Sin(ang);
                for (int i = 0; i < n; i += len)
                {
                    float cr = 1, ci = 0;
                    for (int k = 0; k < len / 2; k++)
                    {
                        int a = i + k, b = i + k + len / 2;
                        float tr = re[b] * cr - im[b] * ci, ti = re[b] * ci + im[b] * cr;
                        re[b] = re[a] - tr; im[b] = im[a] - ti; re[a] += tr; im[a] += ti;
                        float ncr = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = ncr;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Energy end-pointing on 10 ms frames: an utterance starts after a few loud frames over the adaptive noise floor
    /// and ends after a pause. Utterances shorter than MinimumSeconds are ignored, longer ones are cut at MaximumSeconds.
    /// </summary>
    public sealed class UtteranceDetector
    {
        public float StartRatio = 4f, EndRatio = 2f, AbsoluteStart = .012f, AbsoluteEnd = .006f;
        public int StartFrames = 3, EndFrames = 20, PreRollFrames = 8;
        public float MinimumSeconds = .12f, MaximumSeconds = 1.5f;
        public float NoiseFloor { get; private set; } = .003f;
        public bool InUtterance { get; private set; }
        public float LastLevel { get; private set; }
        readonly List<float> buffer = new List<float>();
        readonly float[] frame = new float[ShoutFeatures.Hop];
        int filled, loud, quiet;
        bool waitingForSilence;
        readonly Queue<float[]> preRoll = new Queue<float[]>();
        /// <summary>A finished utterance (16 kHz mono samples).</summary>
        public event Action<float[]> Utterance;

        public void Reset() { buffer.Clear(); filled = loud = quiet = 0; InUtterance = waitingForSilence = false; preRoll.Clear(); }

        public void Feed(float[] samples, int count)
        {
            for (int i = 0; i < count; i++)
            {
                frame[filled++] = samples[i];
                if (filled < frame.Length) continue;
                filled = 0; Frame();
            }
        }

        void Frame()
        {
            float sum = 0; for (int i = 0; i < frame.Length; i++) sum += frame[i] * frame[i];
            float rms = Mathf.Sqrt(sum / frame.Length); LastLevel = rms;
            float start = Mathf.Max(AbsoluteStart, NoiseFloor * StartRatio), end = Mathf.Max(AbsoluteEnd, NoiseFloor * EndRatio);
            // A capped utterance is still the same sound until a real pause. Do not learn it as background noise.
            if (waitingForSilence)
            {
                quiet = rms < end ? quiet + 1 : 0;
                if (quiet >= EndFrames) { waitingForSilence = false; quiet = loud = 0; }
                return;
            }
            if (!InUtterance)
            {
                // The noise floor follows quiet frames only (fast down, slow up), so a long shout never becomes "noise".
                NoiseFloor = rms < NoiseFloor ? Mathf.Lerp(NoiseFloor, rms, .2f) : Mathf.Lerp(NoiseFloor, rms, .02f);
                var copy = (float[])frame.Clone();
                preRoll.Enqueue(copy); while (preRoll.Count > PreRollFrames) preRoll.Dequeue();
                loud = rms > start ? loud + 1 : 0;
                if (loud < StartFrames) return;
                InUtterance = true; quiet = 0; buffer.Clear();
                foreach (var p in preRoll) buffer.AddRange(p);
                preRoll.Clear(); loud = 0;
                return;
            }
            buffer.AddRange(frame);
            quiet = rms < end ? quiet + 1 : 0;
            bool tooLong = buffer.Count >= MaximumSeconds * ShoutFeatures.SampleRate;
            if (quiet < EndFrames && !tooLong) return;
            InUtterance = false;
            waitingForSilence = tooLong && quiet < EndFrames;
            int length = tooLong ? buffer.Count : buffer.Count - quiet * frame.Length + EndFrames * frame.Length / 2;
            if (length >= MinimumSeconds * ShoutFeatures.SampleRate) Utterance?.Invoke(buffer.GetRange(0, Mathf.Min(length, buffer.Count)).ToArray());
            buffer.Clear();
        }
    }

    /// <summary>One registered shout: a few MFCC templates and the distance under which a new utterance counts as it.</summary>
    [Serializable]
    public sealed class ShoutTemplate
    {
        [Serializable] public sealed class Sequence { public int frames; public float[] values; }
        public List<Sequence> templates = new List<Sequence>();
        public float threshold;
        public string label = "";
        public int Count => templates.Count;

        public static float[][] ToFrames(Sequence s)
        {
            var frames = new float[s.frames][];
            for (int f = 0; f < s.frames; f++) { frames[f] = new float[ShoutFeatures.Coefficients]; Array.Copy(s.values, f * ShoutFeatures.Coefficients, frames[f], 0, ShoutFeatures.Coefficients); }
            return frames;
        }
        public static Sequence FromFrames(float[][] frames)
        {
            var s = new Sequence { frames = frames.Length, values = new float[frames.Length * ShoutFeatures.Coefficients] };
            for (int f = 0; f < frames.Length; f++) Array.Copy(frames[f], 0, s.values, f * ShoutFeatures.Coefficients, ShoutFeatures.Coefficients);
            return s;
        }
    }

    /// <summary>
    /// Dynamic time warping between MFCC sequences and the matching rule. The threshold comes from the templates
    /// themselves (how far the player's own repetitions are from each other), bounded by fixed limits.
    /// </summary>
    public static class ShoutMatcher
    {
        /// <summary>Fallback threshold with a single template, and the bounds of the self-calibrated one.</summary>
        // Scale (synthetic shouts, 2026-10-31): repetitions of one shout sit 4–5 apart, a different shout 12–23.
        public static float DefaultThreshold = 6f, MinimumThreshold = 4f, MaximumThreshold = 9f, SelfScale = 1.4f;
        /// <summary>Utterances this much shorter/longer than every template are not even compared.</summary>
        public const float LengthRatio = 2.2f;

        /// <summary>Path-normalised DTW distance (Sakoe-Chiba band of 35 %), in MFCC units; smaller = more alike.</summary>
        public static float Distance(float[][] a, float[][] b)
        {
            int n = a.Length, m = b.Length;
            if (n == 0 || m == 0) return float.PositiveInfinity;
            int band = Mathf.Max(Mathf.Abs(n - m), Mathf.CeilToInt(Mathf.Max(n, m) * .35f));
            var prev = new float[m + 1]; var cur = new float[m + 1];
            for (int j = 0; j <= m; j++) prev[j] = float.PositiveInfinity;
            prev[0] = 0;
            for (int i = 1; i <= n; i++)
            {
                for (int j = 0; j <= m; j++) cur[j] = float.PositiveInfinity;
                int lo = Mathf.Max(1, i - band), hi = Mathf.Min(m, i + band);
                for (int j = lo; j <= hi; j++)
                {
                    float best = Mathf.Min(prev[j], Mathf.Min(cur[j - 1], prev[j - 1]));
                    if (float.IsPositiveInfinity(best)) continue;
                    cur[j] = best + Frame(a[i - 1], b[j - 1]);
                }
                (prev, cur) = (cur, prev);
            }
            return prev[m] / (n + m);
        }
        static float Frame(float[] x, float[] y)
        {
            float s = 0;
            // The energy coefficient counts less: a shout's loudness varies more than its shape.
            float d0 = x[0] - y[0]; s += .25f * d0 * d0;
            for (int i = 1; i < x.Length; i++) { float d = x[i] - y[i]; s += d * d; }
            return Mathf.Sqrt(s);
        }

        /// <summary>Threshold from the repetitions' mutual distances; the default with fewer than two templates.</summary>
        public static float Calibrate(IReadOnlyList<float[][]> templates)
        {
            if (templates.Count < 2) return DefaultThreshold;
            float sum = 0; int pairs = 0; float worst = 0;
            for (int i = 0; i < templates.Count; i++) for (int j = i + 1; j < templates.Count; j++)
            { float d = Distance(templates[i], templates[j]); sum += d; pairs++; worst = Mathf.Max(worst, d); }
            float mean = sum / pairs;
            return Mathf.Clamp(Mathf.Max(mean * SelfScale, worst * 1.15f), MinimumThreshold, MaximumThreshold);
        }

        /// <summary>Smallest distance to any template; NaN when the utterance length rules it out.</summary>
        public static float Score(ShoutTemplate shout, float[][] utterance)
        {
            float best = float.PositiveInfinity; bool comparable = false;
            foreach (var t in shout.templates)
            {
                float ratio = (float)utterance.Length / Mathf.Max(1, t.frames);
                if (ratio > LengthRatio || ratio < 1 / LengthRatio) continue;
                comparable = true;
                best = Mathf.Min(best, Distance(ShoutTemplate.ToFrames(t), utterance));
            }
            return comparable ? best : float.NaN;
        }
        public static bool Matches(ShoutTemplate shout, float[][] utterance, out float score)
        {
            score = Score(shout, utterance);
            return !float.IsNaN(score) && score <= shout.threshold;
        }
    }

    /// <summary>
    /// The whole spotter: samples in, matched shouts out. Enrolling collects utterances as templates (EnrollmentTarget
    /// of them); afterwards every utterance is scored against the registered shout.
    /// </summary>
    public sealed class ShoutSpotter
    {
        public readonly UtteranceDetector Detector = new UtteranceDetector();
        public ShoutTemplate Shout { get; private set; } = new ShoutTemplate();
        public bool Registered => Shout.Count > 0;
        public bool Enrolling { get; private set; }
        public int EnrollmentTarget = 3;
        readonly List<float[][]> enrolled = new List<float[][]>();
        public int EnrolledCount => enrolled.Count;
        public float LastScore { get; private set; } = float.NaN;
        public double LastUtteranceAt { get; private set; } = double.NegativeInfinity;
        public double LastMatchAt { get; private set; } = double.NegativeInfinity;
        public int Matches { get; private set; }
        public int Utterances { get; private set; }
        /// <summary>An utterance was heard and compared (score, matched). During enrollment: (NaN, false) per sample taken.</summary>
        public event Action<float, bool> Heard;
        public event Action<string> Logged;
        double now;

        public ShoutSpotter() { Detector.Utterance += OnUtterance; }

        public void BeginEnrollment() { Enrolling = true; enrolled.Clear(); Detector.Reset(); }
        public void CancelEnrollment() { Enrolling = false; enrolled.Clear(); }
        /// <summary>Makes the collected utterances the registered shout (at least one). Returns false when none was collected.</summary>
        public bool ConfirmEnrollment(string label = "")
        {
            if (enrolled.Count == 0) return false;
            var shout = new ShoutTemplate { label = label, threshold = ShoutMatcher.Calibrate(enrolled) };
            foreach (var e in enrolled) shout.templates.Add(ShoutTemplate.FromFrames(e));
            Shout = shout; Enrolling = false; enrolled.Clear();
            Logged?.Invoke($"shout registered: {shout.Count} templates, threshold {shout.threshold:F2}");
            return true;
        }
        public void Load(ShoutTemplate shout) { Shout = shout ?? new ShoutTemplate(); }
        public void Clear() { Shout = new ShoutTemplate(); }

        public void Feed(float[] samples, int count, double time) { now = time; Detector.Feed(samples, count); }

        /// <summary>Test hook: an utterance's samples without the microphone.</summary>
        public void Hear(float[] samples, double time) { now = time; OnUtterance(samples); }

        void OnUtterance(float[] samples)
        {
            Utterances++; LastUtteranceAt = now;
            var features = ShoutFeatures.Extract(samples);
            if (features.Length < 4) return;
            if (Enrolling)
            {
                enrolled.Add(features); LastScore = float.NaN;
                Logged?.Invoke($"enrollment sample {enrolled.Count}/{EnrollmentTarget} · {features.Length * 10} ms");
                Heard?.Invoke(float.NaN, false);
                return;
            }
            if (!Registered) return;
            bool matched = ShoutMatcher.Matches(Shout, features, out float score);
            LastScore = score;
            if (matched) { Matches++; LastMatchAt = now; }
            Logged?.Invoke($"utterance {features.Length * 10} ms · score {(float.IsNaN(score) ? "n/a (length)" : score.ToString("F2"))} / {Shout.threshold:F2} → {(matched ? "MATCH" : "no")}");
            Heard?.Invoke(score, matched);
        }
    }
}
