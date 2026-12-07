using UnityEngine;

namespace ArHunt
{
    /// <summary>Keeps the soil surface intact and adds dust when the mole emerges.</summary>
    public sealed class BurrowSoilMotion : MonoBehaviour
    {
        public Transform[] soilPieces;
        public ParticleSystem dust;
        bool emitted;
        public float Opening => 0;

        public void Present(float emergence, BurrowPassage passage)
        {
            // The mole passes through the opaque dirt surface; no opening or moving panels.
            if (passage == BurrowPassage.Rising && emergence > .08f && !emitted)
            {
                if (dust)
                    dust.Emit(12);
                emitted = true;
            }
            if (emergence <= 0)
                emitted = false;
        }

        public void ResetSoil()
        {
            emitted = false;
            if (dust)
                dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
