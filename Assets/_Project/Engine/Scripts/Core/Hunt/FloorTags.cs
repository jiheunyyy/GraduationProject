using System;

namespace ArHunt.Core
{
    /// <summary>
    /// How the floor under a touch object is written as one string: a virtual biome ("biome:snow") or the real
    /// floor's material ("real:Wood"). An object's asset lists the floors it may stand on in this form, and a placed
    /// object remembers the one it got.
    /// </summary>
    public static class FloorTags
    {
        const string BiomePrefix = "biome:",
            RealPrefix = "real:";

        public static string Biome(string id) => BiomePrefix + id;

        public static string Real(FloorMaterial material) => RealPrefix + material;

        public static bool IsBiome(string tag) => tag != null && tag.StartsWith(BiomePrefix, StringComparison.Ordinal);

        public static bool IsReal(string tag) => tag != null && tag.StartsWith(RealPrefix, StringComparison.Ordinal);
    }
}
