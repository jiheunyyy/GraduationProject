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

        // The numbers below are tuning values chosen during development; none comes from a recorded measurement.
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

        public string Summary()
        {
            var b = new List<float>();
            var r = new List<float>();
            var g = new List<float>();
            var bl = new List<float>();
            double bf = 0,
                bt = 0,
                cf = 0,
                ct = 0;
            foreach (var s in samples)
            {
                if (s.brightness.HasValue)
                {
                    if (b.Count == 0)
                        bf = s.time;
                    bt = s.time;
                    b.Add(s.brightness.Value);
                }
                if (s.color.HasValue)
                {
                    if (r.Count == 0)
                        cf = s.time;
                    ct = s.time;
                    r.Add(s.color.Value.r);
                    g.Add(s.color.Value.g);
                    bl.Add(s.color.Value.b);
                }
            }
            float median = b.Count > 0 ? Quantile(b, .5f) : float.NaN;
            float iqr = b.Count > 0 ? Quantile(b, .75f) - Quantile(b, .25f) : float.NaN;
            string br =
                b.Count < MinimumSamples || bt - bf < MinimumSpan ? "insufficient"
                : median <= SmallestMedian ? "zero-median"
                : iqr / median > MaximumSpread ? "high-spread"
                : "usable";
            float cr = r.Count > 0 ? Quantile(r, .5f) : float.NaN,
                cg = g.Count > 0 ? Quantile(g, .5f) : float.NaN,
                cb = bl.Count > 0 ? Quantile(bl, .5f) : float.NaN;
            string co =
                r.Count < MinimumSamples || ct - cf < MinimumSpan ? "insufficient"
                : Mathf.Max(Mathf.Abs(cr - 1), Mathf.Max(Mathf.Abs(cg - 1), Mathf.Abs(cb - 1))) > NeutralRange
                    ? "out-of-neutral-range"
                : (Quantile(r, .75f) - Quantile(r, .25f)) / cr > MaximumSpread
                || (Quantile(g, .75f) - Quantile(g, .25f)) / cg > MaximumSpread
                || (Quantile(bl, .75f) - Quantile(bl, .25f)) / cb > MaximumSpread
                    ? "high-spread"
                : "usable";
            return FormattableString.Invariant(
                $"samples={Count} interval={interval:F2}s brightness[n={b.Count},span={bt - bf:F1}s,median={median:F3},iqr={iqr:F3},{br}] color[n={r.Count},span={ct - cf:F1}s,median={cr:F3}/{cg:F3}/{cb:F3},{co}] scale={BrightnessScale:F3} tint={Tint.r:F3}/{Tint.g:F3}/{Tint.b:F3} calibration={Calibration}"
            );
        }

        public void Lock()
        {
            if (Locked)
                return;
            var brightness = new List<float>();
            var red = new List<float>();
            var green = new List<float>();
            var blue = new List<float>();
            double firstB = 0,
                lastB = 0,
                firstC = 0,
                lastC = 0;
            foreach (var s in samples)
            {
                if (s.brightness.HasValue)
                {
                    if (brightness.Count == 0)
                        firstB = s.time;
                    lastB = s.time;
                    brightness.Add(s.brightness.Value);
                }
                if (s.color.HasValue)
                {
                    if (red.Count == 0)
                        firstC = s.time;
                    lastC = s.time;
                    red.Add(s.color.Value.r);
                    green.Add(s.color.Value.g);
                    blue.Add(s.color.Value.b);
                }
            }
            bool Stable(List<float> values, double span)
            {
                if (values.Count < MinimumSamples || span < MinimumSpan)
                    return false;
                float median = Quantile(values, .5f);
                return median > SmallestMedian
                    && (Quantile(values, .75f) - Quantile(values, .25f)) / median <= MaximumSpread;
            }
            bool usableB = Stable(brightness, lastB - firstB);
            bool usableC = Stable(red, lastC - firstC) && Stable(green, lastC - firstC) && Stable(blue, lastC - firstC);
            BrightnessScale = usableB ? Mathf.Lerp(DimmestScale, BrightestScale, Quantile(brightness, .5f)) : 1;
            Tint = Color.white;
            if (usableC)
            {
                float r = Quantile(red, .5f),
                    g = Quantile(green, .5f),
                    b = Quantile(blue, .5f);
                // Reject extreme casts, then normalize away brightness and apply only a small tint.
                usableC =
                    Mathf.Min(r, Mathf.Min(g, b)) >= 1 - NeutralRange
                    && Mathf.Max(r, Mathf.Max(g, b)) <= 1 + NeutralRange;
                if (usableC)
                {
                    float peak = Mathf.Max(r, Mathf.Max(g, b));
                    Tint = new Color(
                        Mathf.Clamp(Mathf.Lerp(1, r / peak, TintShare), MinimumTint, 1),
                        Mathf.Clamp(Mathf.Lerp(1, g / peak, TintShare), MinimumTint, 1),
                        Mathf.Clamp(Mathf.Lerp(1, b / peak, TintShare), MinimumTint, 1)
                    );
                }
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
