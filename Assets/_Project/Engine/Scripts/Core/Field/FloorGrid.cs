using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    public sealed class FloorGrid
    {
        readonly FloorCell[] cells;
        public float CellSize { get; }
        public Vector2Int Minimum { get; }
        public int Width { get; }
        public int Depth { get; }
        public int Count => cells.Length;

        /// <summary>Cells on the board: real observations plus one- and two-cell gaps filled by FillGaps. Playable area,
        /// not a count of measurements; the builder's ObservedCount is the measured one.</summary>
        public int PlayableCellCount { get; }
        public int WalkableCount { get; }

        /// <summary>Observed cells with no confirmed classification (Material is the Earth fallback or borrowed).</summary>
        public int UnknownCount { get; }
        public float PlayableArea => PlayableCellCount * CellSize * CellSize;
        public float WalkableArea => WalkableCount * CellSize * CellSize;

        internal FloorGrid(float size, Vector2Int minimum, int width, int depth, FloorCell[] cells, int observed)
        {
            CellSize = size;
            Minimum = minimum;
            Width = width;
            Depth = depth;
            this.cells = cells;
            PlayableCellCount = observed;
            int count = 0,
                unknown = 0;
            foreach (var cell in cells)
            {
                if (cell.Walkable)
                    count++;
                if (cell.Observed && !cell.DirectMaterial.HasValue)
                    unknown++;
            }
            WalkableCount = count;
            UnknownCount = unknown;
        }

        public FloorCell this[int index] => cells[index];

        public Vector2 Centre(int index) =>
            new Vector2((Minimum.x + index % Width + 0.5f) * CellSize, (Minimum.y + index / Width + 0.5f) * CellSize);

        public int Index(Vector2 point)
        {
            int x = Mathf.FloorToInt(point.x / CellSize) - Minimum.x;
            int z = Mathf.FloorToInt(point.y / CellSize) - Minimum.y;
            return x < 0 || z < 0 || x >= Width || z >= Depth ? -1 : z * Width + x;
        }

        public bool IsWalkable(Vector2 point)
        {
            int index = Index(point);
            return index >= 0 && cells[index].Walkable;
        }

        // Heights are measured at cell centres. Renormalize at the edge of observed ground so an
        // unmeasured movement-only cell cannot pull an object down to the board's reference plane.
        public float SurfaceHeight(Vector2 point)
        {
            var local = point / CellSize - new Vector2(Minimum.x + .5f, Minimum.y + .5f);
            int x = Mathf.FloorToInt(local.x),
                z = Mathf.FloorToInt(local.y);
            float fx = local.x - x,
                fz = local.y - z,
                sum = 0,
                weight = 0;
            void Sample(int col, int row, float contribution)
            {
                if (col < 0 || row < 0 || col >= Width || row >= Depth)
                    return;
                var cell = cells[row * Width + col];
                if (!cell.Observed)
                    return;
                sum += contribution * cell.Height;
                weight += contribution;
            }
            Sample(x, z, (1 - fx) * (1 - fz));
            Sample(x + 1, z, fx * (1 - fz));
            Sample(x, z + 1, (1 - fx) * fz);
            Sample(x + 1, z + 1, fx * fz);
            return weight > .0001f ? sum / weight : 0;
        }

        public FloorMaterial MaterialAt(Vector2 point)
        {
            int index = Index(point);
            return index >= 0 && (cells[index].Observed || cells[index].Source == MaterialSource.Interpolated)
                ? cells[index].Material
                : FloorMaterial.Earth;
        }

        static readonly int MaterialCount = FloorMaterials.Count;

        /// <summary>
        /// Fill only unclassified walkable cells from direct observations within the metric radius.
        /// Distance and classification confidence weight the vote. Mixed boundaries stay unknown;
        /// interpolated cells never become evidence, and direct readings always win.
        /// </summary>
        public FloorGrid WithSmoothedMaterials(float radius)
        {
            int reach = Mathf.CeilToInt(radius / CellSize);
            if (radius <= 0 || reach <= 0)
                return this;
            var copy = (FloorCell[])cells.Clone();
            var scores = new float[MaterialCount];
            var counts = new int[MaterialCount];
            for (int z = 0; z < Depth; z++)
            for (int x = 0; x < Width; x++)
            {
                int index = z * Width + x;
                var c = cells[index];
                if (c.DirectMaterial.HasValue)
                {
                    copy[index] = c.WithMaterial(c.DirectMaterial.Value, MaterialSource.Direct);
                    continue;
                }
                if (!c.Walkable)
                    continue;
                copy[index] = c.WithMaterial(FloorMaterial.Earth, MaterialSource.Unknown);
                Array.Clear(scores, 0, scores.Length);
                Array.Clear(counts, 0, counts.Length);
                float total = 0;
                for (int dz = -reach; dz <= reach; dz++)
                for (int dx = -reach; dx <= reach; dx++)
                {
                    int nx = x + dx,
                        nz = z + dz;
                    float distanceSquared = (dx * dx + dz * dz) * CellSize * CellSize;
                    if (distanceSquared > radius * radius + .000001f || nx < 0 || nz < 0 || nx >= Width || nz >= Depth)
                        continue;
                    var n = cells[nz * Width + nx];
                    if (!n.Observed || !n.DirectMaterial.HasValue || n.DirectConfidence < .3f)
                        continue;
                    int material = (int)n.DirectMaterial.Value;
                    float weight =
                        n.DirectConfidence * CellSize * CellSize / Mathf.Max(CellSize * CellSize, distanceSquared);
                    scores[material] += weight;
                    counts[material]++;
                    total += weight;
                }
                int best = 0;
                for (int m = 1; m < scores.Length; m++)
                    if (scores[m] > scores[best])
                        best = m;
                if (total > 0 && counts[best] >= 2 && scores[best] / total >= .75f)
                    copy[index] = c.WithMaterial((FloorMaterial)best, MaterialSource.Interpolated);
            }
            return new FloorGrid(CellSize, Minimum, Width, Depth, copy, PlayableCellCount);
        }

        /// <summary>PC test zones: the six materials in one-metre strips, counted as direct classifications.</summary>
        public FloorGrid WithVirtualMaterials()
        {
            var copy = (FloorCell[])cells.Clone();
            for (int i = 0; i < copy.Length; i++)
            {
                var c = copy[i];
                var m = FloorMaterials.Virtual(Centre(i));
                copy[i] = new FloorCell(
                    c.Observed,
                    c.Walkable,
                    c.Color,
                    c.Height,
                    c.ObservationConfidence,
                    c.ColorConfidence,
                    m,
                    m,
                    1,
                    MaterialSource.Direct
                );
            }
            return new FloorGrid(CellSize, Minimum, Width, Depth, copy, PlayableCellCount);
        }
    }
}
