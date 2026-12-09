using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>
    /// Which movement-sound slot the mole's cell asks for: a biome slot when the cell is in a patch, otherwise the
    /// real material's slot (Unknown cells still sound like Earth). The first slots are the FloorMaterials; biome i is
    /// slot MaterialSlots + i. Haptics keep following the real material and never use this.
    /// </summary>
    public static class MovementSoundResolver
    {
        /// <summary>
        /// Movement-loop pitch for a speed scale (stage 5): 0.5× → minimum, 1× → 1, 1.5× → maximum, linear between
        /// and clamped outside, so a slow swamp sounds heavier and dry leaves lighter.
        /// </summary>
        public static float PitchFor(float scale, float minimum, float maximum)
        {
            if (float.IsNaN(scale) || minimum > 1 || maximum < 1)
                return 1;
            return scale <= 1
                ? Mathf.Lerp(minimum, 1, Mathf.InverseLerp(.5f, 1, scale))
                : Mathf.Lerp(1, maximum, Mathf.InverseLerp(1, 1.5f, scale));
        }

        /// <summary>One slot per floor material; the biome slots start here.</summary>
        public static readonly int MaterialSlots = FloorMaterials.Count;

        public static int Slot(FloorGrid grid, BiomeLayout biomes, Vector2 position)
        {
            if (grid == null)
                return (int)FloorMaterial.Earth;
            int biome = biomes != null ? biomes.BiomeAt(grid, position) : -1;
            return biome >= 0 ? MaterialSlots + biome : (int)grid.MaterialAt(position);
        }

        public static bool IsBiome(int slot) => slot >= MaterialSlots;

        public static string Name(int slot, BiomeLayout biomes) =>
            !IsBiome(slot) ? ((FloorMaterial)slot).ToString()
            : biomes?.Definitions != null && slot - MaterialSlots < biomes.Definitions.Count
                ? FloorTags.Biome(biomes.Definitions[slot - MaterialSlots].Id)
            : FloorTags.Biome((slot - MaterialSlots).ToString());
    }

    /// <summary>
    /// Keeps the played slot from flapping at cell borders: a new slot must be asked for continuously for the hold
    /// time before it replaces the current one. The very first request applies at once.
    /// </summary>
    public sealed class SoundSlotStabilizer
    {
        public int Current { get; private set; } = -1;
        int candidate = -1;
        double candidateSince;

        public int Update(int requested, double now, double holdSeconds)
        {
            if (Current < 0)
            {
                Current = candidate = requested;
                candidateSince = now;
                return Current;
            }
            if (requested == Current)
            {
                candidate = Current;
                return Current;
            }
            if (requested != candidate)
            {
                candidate = requested;
                candidateSince = now;
                return Current;
            }
            if (now - candidateSince >= holdSeconds)
                Current = requested;
            return Current;
        }

        public void Reset()
        {
            Current = candidate = -1;
        }
    }
}
