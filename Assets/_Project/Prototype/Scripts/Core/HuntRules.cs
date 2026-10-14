using System;

namespace MoleHunt.Prototype.Core
{
    // Value snapshot: Core never reads a ScriptableObject or a platform API.
    public sealed class HuntRules
    {
        public float HoleRadius, ObstacleRadius, DirectionOverlap, EscapeSampleLength;
        public float EscapeTieDegrees = 5;
        public float MinimumEscapeDistance;
        // Scared escape: among holes whose route starts within this angle of "away from the sound", flee to the farthest.
        public float EscapeConeDegrees = 60;
        // Narrower cone for the trap: only a stomp lined up with the trap sends the mole into it.
        public float TrapConeDegrees = 30;
        public float HolePlacementExclusionRadius = .1f;
        // A hole farther than an object and within this angle of it (seen from the mole) is not chosen while other choices exist.
        public float ObstacleBlockDegrees = 30;
        // Fleeing into the trap radius captures the mole only at or below this breath; above it the mole passes through.
        public float TrapCaptureBreath = .5f;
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
                || !(EscapeConeDegrees >= 0 && EscapeConeDegrees <= 180) || !(TrapConeDegrees >= 0 && TrapConeDegrees <= 180)
                || !(ObstacleBlockDegrees >= 0 && ObstacleBlockDegrees <= 180) || !(TrapCaptureBreath > 0 && TrapCaptureBreath <= 1)
                || !(MinimumEscapeDistance >= 0) || float.IsInfinity(MinimumEscapeDistance) || ObstacleLimit < 0)
                throw new ArgumentException("Invalid breath, direction or obstacle settings.");
        }
    }
}
