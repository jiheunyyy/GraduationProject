using ArHunt.Core;
using UnityEngine;

namespace ArHunt.Editor
{
    /// <summary>
    /// What more than one rule verification sets up the same way. A verification whose rules or floor differ
    /// (BehaviourVerification, StimulusVerification) keeps its own: there the difference is what is checked.
    /// </summary>
    static class HuntFixtures
    {
        /// <summary>The hunt rules the event and installation checks run on.</summary>
        public static HuntRules Rules() =>
            new HuntRules
            {
                HoleRadius = .4f,
                ObstacleRadius = .3f,
                DirectionOverlap = 45,
                EscapeSampleLength = .5f,
                EscapeConeDegrees = 90,
                EscapeTieDegrees = 30,
                Speed = .15f,
                ExhaustedMultiplier = 2,
                BreathSeconds = 40,
                ScareLoss = .2f,
                Threshold = .25f,
                PauseSeconds = 2.5f,
                RetrySeconds = 1,
                RecoverySeconds = 3,
                StompRange = 1.2f,
                ObstacleLimit = 3,
                MinimumEscapeDistance = 1.5f,
                TrapCaptureBreath = .5f,
                ObstacleBlockDegrees = 30,
                HolePlacementExclusionRadius = .5f,
            };

        /// <summary>A square stone floor of 10 cm cells around the origin, <paramref name="half"/> cells to each side.</summary>
        public static FloorGrid Floor(int half = 25)
        {
            var b = new FloorGridBuilder(.1f);
            for (int z = -half; z < half; z++)
            for (int x = -half; x < half; x++)
            for (int v = 0; v < 3; v++)
                b.Observe(new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f), Color.white, 1, 1, FloorMaterial.Stone, 1);
            return b.Freeze(1);
        }
    }
}
