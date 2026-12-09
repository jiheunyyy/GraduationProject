using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// Follows one round's obstacle decisions for the hunt screen: a new decision makes its note due for a few
    /// seconds, and a new round starts the count over.
    /// </summary>
    public sealed class ObstacleNotice
    {
        const float Seconds = 3;
        int decision;
        float until;

        /// <summary>The round last observed, which is the one the screen last drew.</summary>
        public HuntSimulation Simulation { get; private set; }

        public bool Showing => Time.unscaledTime < until;

        /// <summary>Called once a repaint. True when the round under the screen changed.</summary>
        public bool Observe(HuntSimulation sim)
        {
            bool changed = Simulation != sim;
            if (changed)
            {
                Simulation = sim;
                decision = 0;
                until = 0;
            }
            if (decision != sim.ObstacleDecisions)
            {
                decision = sim.ObstacleDecisions;
                until = Time.unscaledTime + Seconds;
            }
            return changed;
        }
    }
}
