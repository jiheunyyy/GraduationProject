using System;

namespace MoleHunt.Prototype.Core
{
    // Value snapshot: Core never reads a ScriptableObject or a platform API.
    public sealed class HuntRules
    {
        public float HoleRadius, ObstacleRadius, DirectionOverlap, EscapeSampleLength;
        public float EscapeTieDegrees = 5;
        public float MinimumEscapeDistance;
        public float HolePlacementExclusionRadius = .1f;
        public float Speed, ExhaustedMultiplier, BreathSeconds, ScareLoss, Threshold;
        public float PauseSeconds, RetrySeconds, RecoverySeconds, StompRange;
        public int ObstacleLimit;

        public void Validate()
        {
            foreach (float value in new[] { HoleRadius, ObstacleRadius, HolePlacementExclusionRadius, EscapeSampleLength, Speed,
                ExhaustedMultiplier, BreathSeconds, PauseSeconds, RetrySeconds, RecoverySeconds, StompRange })
                if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0)
                    throw new ArgumentException("Hunt rules require finite positive distances, speeds and times.");
            if (!(Threshold > 0 && Threshold < 1) || !(ScareLoss >= 0 && ScareLoss <= 1)
                || !(DirectionOverlap >= 0 && DirectionOverlap <= 180)
                || !(EscapeTieDegrees >= 0 && EscapeTieDegrees <= 180)
                || !(MinimumEscapeDistance >= 0) || float.IsInfinity(MinimumEscapeDistance) || ObstacleLimit < 0)
                throw new ArgumentException("Invalid breath, direction or obstacle settings.");
        }
    }
}
