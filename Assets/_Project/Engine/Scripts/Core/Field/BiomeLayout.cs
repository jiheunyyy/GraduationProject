using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>Generation parameters (plan stage 3), copied out of GameSettings so the provider is testable.</summary>
    public struct BiomeSettings
    {
        public float RegionMinimumArea,
            RegionMinimumShare;
        public float HoleExclusionRadius,
            ObstacleRadius,
            PatchGap;
        public int PatchesPerRegion,
            MaximumPatches,
            MinimumWidthCells;
        public float CoverageShare,
            MinimumTraverseSeconds,
            PatchTargetArea,
            PatchAreaShare,
            MaximumPatchArea;

        /// <summary>Route proximity: full score within this distance, zero at RouteBand (cells beyond are not candidates).</summary>
        public float RouteNear,
            RouteBand;
        public float MoleSpeed;
        public float StretchMinimum,
            StretchMaximum,
            NoiseWorldSize,
            NoiseStrength,
            RouteAttraction,
            SameBiomeDistance;
        public int AttemptsPerPatch;

        public void Validate()
        {
            if (
                MinimumWidthCells < 1
                || AttemptsPerPatch < 1
                || !(StretchMinimum > 0)
                || !(StretchMaximum >= StretchMinimum)
                || !(NoiseWorldSize > 0)
                || !(NoiseStrength >= 0)
                || !(RouteAttraction >= 0)
                || !(SameBiomeDistance >= 0)
            )
                throw new ArgumentException("Invalid biome shape settings.");
            foreach (
                float value in new[]
                {
                    StretchMinimum,
                    StretchMaximum,
                    NoiseWorldSize,
                    NoiseStrength,
                    RouteAttraction,
                    SameBiomeDistance,
                }
            )
                if (float.IsInfinity(value))
                    throw new ArgumentException("Biome settings must be finite.");
        }

        public static BiomeSettings Default =>
            new BiomeSettings
            {
                RegionMinimumArea = 2f,
                RegionMinimumShare = .4f,
                HoleExclusionRadius = .4f,
                ObstacleRadius = .3f,
                PatchGap = .3f,
                PatchesPerRegion = 2,
                MaximumPatches = 4,
                MinimumWidthCells = 3,
                CoverageShare = .35f,
                MinimumTraverseSeconds = 3,
                PatchTargetArea = .8f,
                PatchAreaShare = .175f,
                MaximumPatchArea = 3f,
                RouteNear = .2f,
                RouteBand = 1f,
                MoleSpeed = .1f,
                StretchMinimum = 1.15f,
                StretchMaximum = 1.45f,
                NoiseWorldSize = .4f,
                NoiseStrength = 2.5f,
                RouteAttraction = 3,
                SameBiomeDistance = .5f,
                AttemptsPerPatch = 6,
            };
    }

    public sealed class BiomePatch
    {
        public readonly int Biome;
        public readonly int Region;
        public readonly IReadOnlyList<int> Cells;
        public readonly float Area;

        /// <summary>Longest stretch of any hole-to-hole route inside the patch (m).</summary>
        public readonly float TraverseLength;

        public BiomePatch(int biome, int region, List<int> cells, float area, float traverseLength)
        {
            Biome = biome;
            Region = region;
            Cells = cells.AsReadOnly();
            Area = area;
            TraverseLength = traverseLength;
        }
    }

    /// <summary>
    /// Immutable result of biome generation: biome index per grid cell (-1 = none), the patches, and the seed that
    /// made it. It only reads FloorGrid and never touches Walkable: the mole's routes are unchanged.
    /// </summary>
    public sealed class BiomeLayout
    {
        readonly int[] biomeByCell;
        public readonly IReadOnlyList<BiomePatch> Patches;
        public readonly IReadOnlyList<BiomeDefinition> Definitions;
        public readonly int Seed,
            RegionCount,
            CandidateRegionCount;
        public int CellCount => biomeByCell.Length;
        public string Summary { get; }

        public BiomeLayout(
            int[] biomeByCell,
            List<BiomePatch> patches,
            IReadOnlyList<BiomeDefinition> definitions,
            int seed,
            int regions,
            int candidateRegions,
            string summary
        )
        {
            this.biomeByCell = biomeByCell ?? throw new ArgumentNullException(nameof(biomeByCell));
            Patches = (patches ?? new List<BiomePatch>()).AsReadOnly();
            Definitions = definitions;
            Seed = seed;
            RegionCount = regions;
            CandidateRegionCount = candidateRegions;
            Summary = summary ?? "";
        }

        /// <summary>Biome index of a cell, -1 when the cell is plain floor.</summary>
        public int BiomeAt(int cellIndex) =>
            cellIndex < 0 || cellIndex >= biomeByCell.Length ? -1 : biomeByCell[cellIndex];

        public int BiomeAt(FloorGrid grid, Vector2 point) => BiomeAt(grid.Index(point));

        public BiomeDefinition DefinitionAt(FloorGrid grid, Vector2 point)
        {
            int b = BiomeAt(grid, point);
            return b >= 0 && Definitions != null && b < Definitions.Count ? Definitions[b] : null;
        }

        public int[] CopyCells() => (int[])biomeByCell.Clone();

        public bool SameAs(BiomeLayout other)
        {
            if (other == null || other.biomeByCell.Length != biomeByCell.Length)
                return false;
            for (int i = 0; i < biomeByCell.Length; i++)
                if (biomeByCell[i] != other.biomeByCell[i])
                    return false;
            return true;
        }

        /// <summary>A hand-placed test patch (stage 3 first step and verification): the given cells get one biome.</summary>
        public static BiomeLayout Manual(
            FloorGrid grid,
            IEnumerable<int> cells,
            int biome,
            IReadOnlyList<BiomeDefinition> definitions
        )
        {
            var map = new int[grid.Count];
            for (int i = 0; i < map.Length; i++)
                map[i] = -1;
            var list = new List<int>();
            foreach (var c in cells)
                if (c >= 0 && c < map.Length && map[c] < 0)
                {
                    map[c] = biome;
                    list.Add(c);
                }
            list.Sort();
            return new BiomeLayout(
                map,
                new List<BiomePatch> { new BiomePatch(biome, 0, list, list.Count * grid.CellSize * grid.CellSize, 0) },
                definitions,
                0,
                1,
                1,
                "manual"
            );
        }
    }

    public interface IBiomeLayoutProvider
    {
        /// <summary>
        /// Deterministic for the same grid, holes, obstacles, settings and seed. Returns an empty layout (no patches)
        /// when nothing qualifies; it never relaxes the exclusion rules to force a patch.
        /// </summary>
        BiomeLayout Create(
            FloorGrid grid,
            HuntNavigation navigation,
            IReadOnlyList<BiomeDefinition> definitions,
            BiomeSettings settings,
            int seed
        );
    }
}
