using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// What lies on the field besides the burrows, as the rest of the game reaches it: the switches and commands
    /// forwarded to <see cref="FieldLayers"/> and to the objects' runtime.
    /// </summary>
    public sealed partial class HuntSession
    {
        /// <summary>Runtime feature toggle: patches, biome sound and (stage 5) speed together. The layout is kept so ON shows it again.</summary>
        public bool BiomesEnabled
        {
            get => Layers != null && Layers.BiomesEnabled;
            set => Layers.BiomesEnabled = value;
        }

        public bool ObjectsEnabled
        {
            get => Layers != null && Layers.ObjectsEnabled;
            set => Layers.ObjectsEnabled = value;
        }

        /// <summary>An object placed on a biome patch is inactive while biomes are off: hidden, untouchable, not counted. Its state is kept.</summary>
        public bool ObjectActive(int index) => objectRuntime.ObjectActive(index);

        public string TouchObject(int index, Vector2 screen) => objectRuntime.TouchObject(index, screen);

        /// <summary>Speed multiplier of the biome patch at a board position; 1 outside patches or with biomes off.</summary>
        float BiomeSpeedScale(Vector2 position) => Layers.SpeedScaleAt(position);

        /// <summary>Debug: regenerate with the seed the current layout was made with (must give the same layout), or with a new one.</summary>
        public bool RegenerateBiomes(bool sameSeed)
        {
            if (Grid == null || Placement?.Holes == null)
                return false;
            Layers.Rebuild(Grid, Placement, Layers.NextSeed(sameSeed, LayoutSeed), true);
            return true;
        }
    }
}
