using UnityEngine;

namespace MoleHunt.Prototype.Core
{
    /// <summary>
    /// Which movement-sound slot the mole's cell asks for: a biome slot when the cell is in a patch, otherwise the
    /// real material's slot (Unknown cells still sound like Earth). Slots 0~5 are the six FloorMaterials; biome i is
    /// slot MaterialSlots + i. Haptics keep following the real material and never use this.
    /// </summary>
    public static class MoleSoundResolver
    {
        public const int MaterialSlots = 6;
        public static int Slot(FloorGrid grid, BiomeLayout biomes, Vector2 position)
        {
            if (grid == null) return (int)FloorMaterial.Earth;
            int biome = biomes != null ? biomes.BiomeAt(grid, position) : -1;
            return biome >= 0 ? MaterialSlots + biome : (int)grid.MaterialAt(position);
        }
        public static bool IsBiome(int slot) => slot >= MaterialSlots;
        public static string Name(int slot, BiomeLayout biomes) => !IsBiome(slot) ? ((FloorMaterial)slot).ToString()
            : biomes?.Definitions != null && slot - MaterialSlots < biomes.Definitions.Count ? "biome:" + biomes.Definitions[slot - MaterialSlots].Id : "biome:" + (slot - MaterialSlots);
    }

    /// <summary>
    /// Keeps the played slot from flapping at cell borders: a new slot must be asked for continuously for the hold
    /// time before it replaces the current one. The very first request applies at once.
    /// </summary>
    public sealed class SoundSlotStabilizer
    {
        public int Current { get; private set; } = -1;
        int candidate = -1; double candidateSince;
        public int Update(int requested, double now, double holdSeconds)
        {
            if (Current < 0) { Current = candidate = requested; candidateSince = now; return Current; }
            if (requested == Current) { candidate = Current; return Current; }
            if (requested != candidate) { candidate = requested; candidateSince = now; return Current; }
            if (now - candidateSince >= holdSeconds) Current = requested;
            return Current;
        }
        public void Reset() { Current = candidate = -1; }
    }
}
