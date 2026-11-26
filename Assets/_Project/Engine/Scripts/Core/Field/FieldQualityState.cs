using System;

namespace ArHunt.Core
{
    /// <summary>Visual workload only. Durations are seconds, independent of rendering or simulation frame rate.</summary>
    public sealed class FieldQualityState
    {
        public int Level { get; private set; }
        double pressure,
            recovery;

        public void ResetEvidence()
        {
            pressure = recovery = 0;
        }

        public bool Sample(int thermalStatus, float headroom, float frameMs, double seconds)
        {
            seconds = Math.Max(0, Math.Min(10, seconds));
            int before = Level;
            bool severe = thermalStatus >= 3 || (!float.IsNaN(headroom) && headroom >= 1);
            bool warm = thermalStatus >= 2 || (!float.IsNaN(headroom) && headroom >= .8f);
            bool slow = frameMs > 40;
            if (severe)
            {
                Level = 2;
                ResetEvidence();
            }
            else if (warm || slow)
            {
                recovery = 0;
                pressure += seconds;
                if (pressure >= 10)
                {
                    Level = Math.Min(2, Level + 1);
                    pressure = 0;
                }
            }
            else
            {
                pressure = 0;
                bool cool = thermalStatus <= 0 && (float.IsNaN(headroom) || headroom < .6f) && frameMs < 36;
                recovery = cool ? recovery + seconds : 0;
                if (recovery >= 45)
                {
                    Level = Math.Max(0, Level - 1);
                    recovery = 0;
                }
            }
            return Level != before;
        }
    }
}
