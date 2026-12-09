using System;
using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>One immutable snapshot: material determines timing, horizontal distance scales amplitude.</summary>
    public sealed class HapticPattern
    {
        readonly long[] timings;
        readonly int[] amplitudes;
        public int Count => timings.Length;
        public double Seconds { get; }
        public float Strength { get; }
        public bool Silent { get; }

        public long Duration(int i) => timings[i];

        public int Amplitude(int i) => amplitudes[i];

        public long[] Timings() => (long[])timings.Clone();

        public int[] Amplitudes(bool control)
        {
            var copy = (int[])amplitudes.Clone();
            if (!control)
                for (int i = 0; i < copy.Length; i++)
                    if (copy[i] > 0)
                        copy[i] = -1;
            return copy;
        }

        public static float DistanceStrength(float distance, float near, float far, float maximum)
        {
            if (
                !Finite(distance)
                || !Finite(near)
                || !Finite(far)
                || !Finite(maximum)
                || near < 0
                || far <= near
                || maximum < 0
                || maximum > 1
            )
                throw new ArgumentException("Invalid haptic distance settings");
            return Mathf.Clamp01((far - Mathf.Max(0, distance)) / (far - near)) * maximum;
        }

        public HapticPattern(int[] milliseconds, float[] levels, float strength)
        {
            if (
                milliseconds == null
                || levels == null
                || milliseconds.Length == 0
                || milliseconds.Length != levels.Length
                || milliseconds.Length > 128
                || !Finite(strength)
                || strength < 0
                || strength > 1
            )
                throw new ArgumentException("Invalid haptic pattern");
            timings = new long[milliseconds.Length];
            amplitudes = new int[levels.Length];
            Strength = strength;
            long total = 0;
            bool audible = false;
            for (int i = 0; i < timings.Length; i++)
            {
                if (milliseconds[i] < 0 || !Finite(levels[i]) || levels[i] < 0 || levels[i] > 1)
                    throw new ArgumentException("Invalid haptic segment");
                timings[i] = milliseconds[i];
                total += timings[i];
                amplitudes[i] = Mathf.RoundToInt(levels[i] * strength * 255);
                if (timings[i] > 0 && amplitudes[i] > 0)
                    audible = true;
            }
            if (total <= 0 || total > 10000)
                throw new ArgumentException("Haptic cycle must be 1..10000ms");
            Seconds = total / 1000.0;
            Silent = !audible;
        }

        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    }
}
