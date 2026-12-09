using UnityEngine;

namespace ArHunt
{
    /// <summary>How many decorations a field's biomes get in all, and how far apart they and other things stand.</summary>
    [System.Serializable]
    public sealed class BiomeDecorationSettings
    {
        [Min(0)]
        public int maximumTotal = 40;

        [Min(0)]
        public float minimumSpacing = .3f,
            footprintGap = .12f;

        public void Validate()
        {
            if (
                maximumTotal < 0
                || !float.IsFinite(minimumSpacing)
                || minimumSpacing < 0
                || !float.IsFinite(footprintGap)
                || footprintGap < 0
            )
                throw new System.ArgumentException("Check the biome decoration's spacing and total count.");
        }
    }
}
