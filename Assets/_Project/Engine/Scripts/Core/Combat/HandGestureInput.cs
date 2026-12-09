using System;

namespace ArHunt.Core
{
    public enum HandSign
    {
        None,
        Rock,
        Paper,
        Scissors,
    }

    /// <summary>
    /// One stable hand pose produces one combo token; holding a pose cannot spam spells.
    /// A reading is the model's answer when it is surely one of the three signs, and otherwise what the hand's
    /// joints say (the model was trained on palms shown to a camera and is often wrong or silent about a hand seen
    /// from behind). A held sign is let go only after the release time has passed over at least two readings
    /// without it, so that one lost frame on a slow phone does not start the hold over.
    /// </summary>
    public sealed class HandGestureInput
    {
        public float MinimumConfidence { get; }
        readonly double HoldSeconds,
            ReleaseSeconds,
            MaximumSampleGap;
        readonly bool confirmByFrame;
        public string Decision { get; private set; } = "입력 대기";
        public bool UsedLandmarks { get; private set; }
        public HandSign SampleSign { get; private set; }

        public HandGestureInput(float confidence, double hold, double release, double gap, bool confirmByFrame = false)
        {
            MinimumConfidence = confidence;
            HoldSeconds = hold;
            ReleaseSeconds = release;
            MaximumSampleGap = gap;
            this.confirmByFrame = confirmByFrame;
        }

        HandSign candidate,
            emitted;
        double since,
            last = double.NaN,
            missingSince = double.NaN;
        int missing;

        public static HandSign Map(string category) =>
            category switch
            {
                "Closed_Fist" => HandSign.Rock,
                "Open_Palm" => HandSign.Paper,
                "Victory" => HandSign.Scissors,
                _ => HandSign.None,
            };

        public HandSign Observe(
            string category,
            float confidence,
            double seconds,
            HandSign landmarks = HandSign.None,
            bool allFingersKnown = false
        )
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds <= last)
            {
                Decision = "이전 프레임";
                return HandSign.None;
            }
            bool gap = seconds - last > MaximumSampleGap;
            if (gap)
                Reset();
            bool confident = confidence >= MinimumConfidence && float.IsFinite(confidence);
            bool unclassified = string.IsNullOrEmpty(category) || category == "None";
            var model = confident ? Map(category) : HandSign.None;
            UsedLandmarks = landmarks != HandSign.None && model == HandSign.None;
            SampleSign = UsedLandmarks ? landmarks : model;
            last = seconds;
            if (SampleSign == HandSign.None)
            {
                if (double.IsNaN(missingSince))
                    missingSince = seconds;
                missing++;
                if (missing >= 2 && seconds - missingSince >= ReleaseSeconds)
                    candidate = emitted = HandSign.None;
                Decision =
                    unclassified ? "동작 미분류"
                    : confident ? "다른 동작"
                    : "신뢰도 부족";
                return HandSign.None;
            }
            missingSince = double.NaN;
            missing = 0;
            bool repeated = candidate == SampleSign;
            if (!repeated)
            {
                candidate = SampleSign;
                since = seconds;
            }
            if (candidate == emitted)
            {
                Decision = "이미 입력한 동작";
                return HandSign.None;
            }
            if (confirmByFrame)
            {
                bool clear =
                    landmarks != HandSign.None && (model == landmarks || model == HandSign.None && allFingersKnown);
                if (!clear && !repeated)
                {
                    Decision =
                        model != HandSign.None && landmarks != HandSign.None
                            ? "판정 불일치 · 재확인"
                            : "다음 프레임 확인";
                    return HandSign.None;
                }
                Decision = clear ? "즉시 입력" : "재확인 입력";
            }
            else
            {
                if (seconds - since < HoldSeconds)
                {
                    Decision = gap ? "프레임 간격 초과" : "유지 중";
                    return HandSign.None;
                }
                Decision = "입력";
            }
            emitted = candidate;
            return candidate;
        }

        public void Reset()
        {
            candidate = emitted = SampleSign = HandSign.None;
            last = missingSince = double.NaN;
            since = 0;
            missing = 0;
            Decision = "입력 대기";
            UsedLandmarks = false;
        }
    }
}
