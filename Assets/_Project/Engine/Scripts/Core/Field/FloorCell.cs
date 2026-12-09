using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    public enum FloorMaterial
    {
        Water,
        Wood,
        Grass,
        Earth,
        Sand,
        Stone,
    }

    /// <summary>Where a cell's gameplay material (FloorCell.Material) came from.</summary>
    public enum MaterialSource
    {
        /// <summary>No direct classification and nothing to borrow from: Material is the Earth fallback.</summary>
        Unknown,

        /// <summary>Material equals the cell's own confirmed classification.</summary>
        Direct,

        /// <summary>Material was filled from nearby direct classifications.</summary>
        Interpolated,
    }

    public readonly struct FloorCell
    {
        public readonly bool Observed;
        public readonly bool Walkable;
        public readonly Color Color;
        public readonly float Height;
        public readonly float ObservationConfidence;

        /// <summary>Colour-patch uniformity of the recorded sample (1 = flat colour). Not a classification confidence.</summary>
        public readonly float ColorConfidence;

        /// <summary>Gameplay material (sound, display). Always has a value; Earth when nothing is known.</summary>
        public readonly FloorMaterial Material;

        /// <summary>The cell's own confirmed classification from the vote window, or null when none was confirmed.</summary>
        public readonly FloorMaterial? DirectMaterial;
        public readonly float DirectConfidence;
        public readonly MaterialSource Source;

        public FloorCell(
            bool observed,
            bool walkable,
            Color color,
            float height,
            float observationConfidence,
            float colorConfidence,
            FloorMaterial material
        )
            : this(
                observed,
                walkable,
                color,
                height,
                observationConfidence,
                colorConfidence,
                observed ? material : FloorMaterial.Earth,
                observed ? material : (FloorMaterial?)null,
                observed ? 1 : 0,
                observed ? MaterialSource.Direct : MaterialSource.Unknown
            ) { }

        public FloorCell(
            bool observed,
            bool walkable,
            Color color,
            float height,
            float observationConfidence,
            float colorConfidence,
            FloorMaterial material,
            FloorMaterial? directMaterial,
            float directConfidence,
            MaterialSource source
        )
        {
            Observed = observed;
            Walkable = walkable;
            Color = color;
            Height = height;
            ObservationConfidence = observationConfidence;
            ColorConfidence = colorConfidence;
            Material = material;
            DirectMaterial = observed ? directMaterial : null;
            DirectConfidence = observed && directMaterial.HasValue ? directConfidence : 0;
            Source =
                !observed && !(walkable && source == MaterialSource.Interpolated) ? MaterialSource.Unknown : source;
        }

        public FloorCell WithWalkable() =>
            new FloorCell(
                Observed,
                true,
                Color,
                Height,
                ObservationConfidence,
                ColorConfidence,
                Material,
                DirectMaterial,
                DirectConfidence,
                Source
            );

        /// <summary>Same observation with a different gameplay material (smoothing); the direct classification is kept.</summary>
        public FloorCell WithMaterial(FloorMaterial material, MaterialSource source) =>
            new FloorCell(
                Observed,
                Walkable,
                Color,
                Height,
                ObservationConfidence,
                ColorConfidence,
                material,
                DirectMaterial,
                DirectConfidence,
                source
            );

        public FloorCell WithDirect(FloorMaterial? direct, float confidence) =>
            new FloorCell(
                Observed,
                Walkable,
                Color,
                Height,
                ObservationConfidence,
                ColorConfidence,
                direct ?? FloorMaterial.Earth,
                direct,
                confidence,
                direct.HasValue ? MaterialSource.Direct : MaterialSource.Unknown
            );
    }
}
