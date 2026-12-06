using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    public enum FieldLightingMode
    {
        Off,
        Collecting,
        Default,
        DefaultLocked,
        CalibratedLocked,
    }

    /// <summary>Collect robust scan estimates; only a locked snapshot may change field lighting.</summary>
    public sealed class FieldLightingState
    {
        public bool Enabled;
        public bool Collecting { get; private set; }
        public bool Locked { get; private set; }
        public FieldLightingMode Mode =>
            !Enabled ? FieldLightingMode.Off
            : Locked
                ? (calibratedFromScan ? FieldLightingMode.CalibratedLocked : FieldLightingMode.DefaultLocked)
            : Collecting ? FieldLightingMode.Collecting
            : FieldLightingMode.Default;

        struct Sample
        {
            public double time;
            public float? brightness;
            public Color? color;
        }

        // Seconds between two samples at first. At MaximumSamples every other sample is dropped and the interval
        // doubles, so the kept samples stay spread over the whole scan.
        const double FirstInterval = .2;
        const int MaximumSamples = 100;

        // Seconds without samples after a pause ends (the camera's exposure settles), and how long a pause may
        // last, in seconds, before what was collected is too old to keep.
        const double SettleAfterPause = 2,
            LongestKeptPause = 30;

        // An estimate is usable from this many samples spread over this many seconds, when its median is above
        // SmallestMedian and its interquartile range is at most this share of the median.
        const int MinimumSamples = 10;
        const double MinimumSpan = 2;
        const float SmallestMedian = .0001f,
            MaximumSpread = .35f;

        // The light of the field follows the scan's median brightness (0 to 1) between these two factors.
        const float DimmestScale = .85f,
            BrightestScale = 1.15f;

        // A colour estimate is used only when every channel's median is within this of neutral (1). Then the tint
        // moves this share of the way from white to the estimate, and no channel goes under MinimumTint.
        const float NeutralRange = .25f,
            TintShare = .35f,
            MinimumTint = .92f;

        readonly List<Sample> samples = new List<Sample>();
        double interval = FirstInterval,
            next,
            resumeAt,
            pausedAt;
        long? lastTimestamp;
        bool paused;
        public int Count => samples.Count;
        public float BrightnessScale { get; private set; } = 1;
        public Color Tint { get; private set; } = Color.white;

        /// <summary>Which of brightness and colour the lock took from the scan, for the log. Mode reads the flag below.</summary>
        public string Calibration { get; private set; } = "default";
        bool calibratedFromScan;
        public string Snapshot { get; private set; } = "not-locked";

        public void Begin()
        {
            Clear();
            Collecting = true;
        }

        public void Clear()
        {
            samples.Clear();
            interval = FirstInterval;
            next = resumeAt = 0;
            lastTimestamp = null;
            Locked = Collecting = paused = false;
            Snapshot = "not-locked";
            BrightnessScale = 1;
            Tint = Color.white;
            Calibration = "default";
            calibratedFromScan = false;
        }

        public void Unlock()
        {
            if (!Locked)
                return;
            Locked = false;
            Collecting = true;
            Snapshot = "not-locked";
            BrightnessScale = 1;
            Tint = Color.white;
            Calibration = "default";
            calibratedFromScan = false;
        }

        public void Pause(bool value, double now)
        {
            if (Locked)
            {
                // A scan may be locked while paused. Resume must release that flag even while locked.
                if (!value && paused)
                {
                    paused = false;
                    resumeAt = now + SettleAfterPause;
                    next = resumeAt;
                    lastTimestamp = null;
                }
                return;
            }
            if (value)
            {
                if (!paused)
                    pausedAt = now;
                paused = true;
                return;
            }
            if (!paused)
                return;
            bool collecting = Collecting;
            if (now - pausedAt >= LongestKeptPause)
            {
                Clear();
                Collecting = collecting;
            }
            paused = false;
            resumeAt = now + SettleAfterPause;
            next = resumeAt;
            lastTimestamp = null;
        }

        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        public bool Observe(float? brightness, Color? color, long? timestamp, double now, bool tracked)
        {
            if (!Collecting || Locked || paused || !tracked || now < resumeAt || now < next)
                return false;
            if (timestamp.HasValue && lastTimestamp.HasValue && timestamp.Value <= lastTimestamp.Value)
                return false;
            bool b = brightness.HasValue && Finite(brightness.Value) && brightness.Value >= 0 && brightness.Value <= 1;
            bool c =
                color.HasValue
                && Finite(color.Value.r)
                && Finite(color.Value.g)
                && Finite(color.Value.b)
                && color.Value.r > 0
                && color.Value.g > 0
                && color.Value.b > 0;
            if (!b && !c)
                return false;
            if (samples.Count >= MaximumSamples)
            {
                // Keep evenly spaced evidence from the full scan, rather than a moving final window.
                for (int i = samples.Count - 1; i >= 0; i--)
                    if (i % 2 == 1)
                        samples.RemoveAt(i);
                interval *= 2;
            }
            samples.Add(
                new Sample
                {
                    time = now,
                    brightness = b ? brightness : null,
                    color = c ? color : null,
                }
            );
            next = now + interval;
            lastTimestamp = timestamp;
            return true;
        }

        static float Quantile(List<float> values, float q)
        {
            values.Sort();
            float p = (values.Count - 1) * q;
            int lo = (int)p;
            return Mathf.Lerp(values[lo], values[Math.Min(lo + 1, values.Count - 1)], p - lo);
        }

        /// <summary>The samples by what they measure; each kind with the seconds from its first sample to its last.</summary>
        sealed class Reading
        {
            public readonly List<float> Brightness = new List<float>(),
                Red = new List<float>(),
                Green = new List<float>(),
                Blue = new List<float>();
            public double BrightnessSpan,
                ColorSpan;
        }

        Reading Read()
        {
            var reading = new Reading();
            double firstBrightness = 0,
                firstColor = 0;
            foreach (var s in samples)
            {
                if (s.brightness.HasValue)
                {
                    if (reading.Brightness.Count == 0)
                        firstBrightness = s.time;
                    reading.BrightnessSpan = s.time - firstBrightness;
                    reading.Brightness.Add(s.brightness.Value);
                }
                if (s.color.HasValue)
                {
                    if (reading.Red.Count == 0)
                        firstColor = s.time;
                    reading.ColorSpan = s.time - firstColor;
                    reading.Red.Add(s.color.Value.r);
                    reading.Green.Add(s.color.Value.g);
                    reading.Blue.Add(s.color.Value.b);
                }
            }
            return reading;
        }

        /// <summary>Whether an estimate may be used and, if not, what is wrong with it. The summary names it; the lock acts on it.</summary>
        enum Estimate
        {
            Insufficient,
            ZeroMedian,
            OutOfNeutralRange,
            HighSpread,
            Usable,
        }

        static string Name(Estimate estimate) =>
            estimate == Estimate.Insufficient ? "insufficient"
            : estimate == Estimate.ZeroMedian ? "zero-median"
            : estimate == Estimate.OutOfNeutralRange ? "out-of-neutral-range"
            : estimate == Estimate.HighSpread ? "high-spread"
            : "usable";

        /// <summary>The interquartile range as a share of the median.</summary>
        static float Spread(List<float> values) =>
            (Quantile(values, .75f) - Quantile(values, .25f)) / Quantile(values, .5f);

        static Estimate JudgeBrightness(Reading reading)
        {
            if (reading.Brightness.Count < MinimumSamples || reading.BrightnessSpan < MinimumSpan)
                return Estimate.Insufficient;
            if (Quantile(reading.Brightness, .5f) <= SmallestMedian)
                return Estimate.ZeroMedian;
            return Spread(reading.Brightness) > MaximumSpread ? Estimate.HighSpread : Estimate.Usable;
        }

        static Estimate JudgeColor(Reading reading)
        {
            if (reading.Red.Count < MinimumSamples || reading.ColorSpan < MinimumSpan)
                return Estimate.Insufficient;
            float r = Quantile(reading.Red, .5f),
                g = Quantile(reading.Green, .5f),
                b = Quantile(reading.Blue, .5f);
            // Extreme casts are refused; a channel this near neutral is also far above SmallestMedian.
            if (Mathf.Max(Mathf.Abs(r - 1), Mathf.Max(Mathf.Abs(g - 1), Mathf.Abs(b - 1))) > NeutralRange)
                return Estimate.OutOfNeutralRange;
            return
                Spread(reading.Red) > MaximumSpread
                || Spread(reading.Green) > MaximumSpread
                || Spread(reading.Blue) > MaximumSpread
                ? Estimate.HighSpread
                : Estimate.Usable;
        }

        public string Summary()
        {
            var reading = Read();
            bool anyBrightness = reading.Brightness.Count > 0,
                anyColor = reading.Red.Count > 0;
            float median = anyBrightness ? Quantile(reading.Brightness, .5f) : float.NaN;
            float iqr = anyBrightness
                ? Quantile(reading.Brightness, .75f) - Quantile(reading.Brightness, .25f)
                : float.NaN;
            float r = anyColor ? Quantile(reading.Red, .5f) : float.NaN,
                g = anyColor ? Quantile(reading.Green, .5f) : float.NaN,
                b = anyColor ? Quantile(reading.Blue, .5f) : float.NaN;
            return FormattableString.Invariant(
                $"samples={Count} interval={interval:F2}s brightness[n={reading.Brightness.Count},span={reading.BrightnessSpan:F1}s,median={median:F3},iqr={iqr:F3},{Name(JudgeBrightness(reading))}] color[n={reading.Red.Count},span={reading.ColorSpan:F1}s,median={r:F3}/{g:F3}/{b:F3},{Name(JudgeColor(reading))}] scale={BrightnessScale:F3} tint={Tint.r:F3}/{Tint.g:F3}/{Tint.b:F3} calibration={Calibration}"
            );
        }

        public void Lock()
        {
            if (Locked)
                return;
            var reading = Read();
            bool usableB = JudgeBrightness(reading) == Estimate.Usable,
                usableC = JudgeColor(reading) == Estimate.Usable;
            BrightnessScale = usableB
                ? Mathf.Lerp(DimmestScale, BrightestScale, Quantile(reading.Brightness, .5f))
                : 1;
            Tint = Color.white;
            if (usableC)
            {
                float r = Quantile(reading.Red, .5f),
                    g = Quantile(reading.Green, .5f),
                    b = Quantile(reading.Blue, .5f);
                // Normalize away brightness and apply only a small tint.
                float peak = Mathf.Max(r, Mathf.Max(g, b));
                Tint = new Color(
                    Mathf.Clamp(Mathf.Lerp(1, r / peak, TintShare), MinimumTint, 1),
                    Mathf.Clamp(Mathf.Lerp(1, g / peak, TintShare), MinimumTint, 1),
                    Mathf.Clamp(Mathf.Lerp(1, b / peak, TintShare), MinimumTint, 1)
                );
            }
            Calibration = $"brightness:{(usableB ? "scan" : "fallback")},color:{(usableC ? "scan" : "fallback")}";
            calibratedFromScan = usableB || usableC;
            Locked = true;
            Collecting = false;
            Snapshot = Summary();
        }

        public static int CullingMask(int portraitLayer) => ~(1 << portraitLayer);

        public static bool CastsShadow(float surfaceAmount) => surfaceAmount > 0;
    }
}
