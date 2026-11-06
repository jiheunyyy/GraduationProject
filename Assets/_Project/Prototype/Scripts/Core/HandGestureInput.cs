using System;

namespace MoleHunt.Prototype.Core
{
    public enum HandSign { None, Rock, Paper, Scissors }

    /// <summary>One stable hand pose produces one combo token; holding a pose cannot spam spells.</summary>
    public sealed class HandGestureInput
    {
        readonly float MinimumConfidence;
        readonly double HoldSeconds, ReleaseSeconds, MaximumSampleGap;
        public HandGestureInput(float confidence, double hold, double release, double gap)
        { MinimumConfidence=confidence; HoldSeconds=hold; ReleaseSeconds=release; MaximumSampleGap=gap; }
        HandSign candidate, emitted;
        double since, last = double.NaN;

        public static HandSign Map(string category) => category switch
        {
            "Closed_Fist" => HandSign.Rock,
            "Open_Palm" => HandSign.Paper,
            "Victory" => HandSign.Scissors,
            _ => HandSign.None
        };

        public HandSign Observe(string category, float confidence, double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds)) return HandSign.None;
            if (!double.IsNaN(last) && seconds <= last) return HandSign.None;
            if (!double.IsNaN(last) && seconds - last > MaximumSampleGap) Reset();
            var sign = confidence >= MinimumConfidence && !float.IsInfinity(confidence) ? Map(category) : HandSign.None;
            if (double.IsNaN(last) || candidate != sign) { candidate = sign; since = seconds; }
            last = seconds;
            if (candidate == HandSign.None)
            {
                if (seconds - since >= ReleaseSeconds) emitted = HandSign.None;
                return HandSign.None;
            }
            if (candidate == emitted || seconds - since < HoldSeconds) return HandSign.None;
            emitted = candidate; return candidate;
        }

        public void Reset() { candidate = emitted = HandSign.None; last = double.NaN; since = 0; }
    }
}
