using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoleHunt.Prototype.Core
{
    public enum FloorMaterial { Water, Brick, Grass, Earth, Sand, Stone }

    public readonly struct FloorCell
    {
        public readonly bool Observed;
        public readonly bool Walkable;
        public readonly Color Color;
        public readonly float Height;
        public readonly float ObservationConfidence;
        public readonly float ColorConfidence;
        public readonly FloorMaterial Material;

        public FloorCell(bool observed, bool walkable, Color color, float height,
            float observationConfidence, float colorConfidence, FloorMaterial material)
        {
            Observed = observed;
            Walkable = walkable;
            Color = color;
            Height = height;
            ObservationConfidence = observationConfidence;
            ColorConfidence = colorConfidence;
            Material = observed ? material : FloorMaterial.Earth;
        }

        public FloorCell WithWalkable() => new FloorCell(Observed, true, Color, Height,
            ObservationConfidence, ColorConfidence, Material);
    }

    /// <summary>Mutable only while gathering observations; Freeze returns an independent immutable board.</summary>
    public sealed class FloorGridBuilder
    {
        readonly Dictionary<Vector2Int, FloorCell> observations = new Dictionary<Vector2Int, FloorCell>();
        readonly float cellSize, minimumObservationConfidence, minimumColorConfidence, heightTolerance;
        public int ObservedCount => observations.Count;
        public float ObservedArea => ObservedCount * cellSize * cellSize;

        public FloorGridBuilder(float cellSize, float minimumObservationConfidence = 0.7f,
            float minimumColorConfidence = 0.6f, float heightTolerance = 0.05f)
        {
            if (!Finite(cellSize) || cellSize <= 0 || !Finite(heightTolerance) || heightTolerance < 0)
                throw new ArgumentOutOfRangeException(nameof(cellSize));
            this.cellSize = cellSize;
            this.minimumObservationConfidence = minimumObservationConfidence;
            this.minimumColorConfidence = minimumColorConfidence;
            this.heightTolerance = heightTolerance;
        }

        // The caller must supply evidence of visible floor. A plane polygon alone is never an observation.
        public bool Observe(Vector3 boardPoint, Color color, float observationConfidence,
            float colorConfidence, FloorMaterial material = FloorMaterial.Earth)
        {
            if (!Finite(boardPoint.x) || !Finite(boardPoint.y) || !Finite(boardPoint.z)
                || !Finite(observationConfidence) || !Finite(colorConfidence)
                || observationConfidence < minimumObservationConfidence || colorConfidence < minimumColorConfidence
                || Mathf.Abs(boardPoint.y) > heightTolerance) return false;
            var key = new Vector2Int(Mathf.FloorToInt(boardPoint.x / cellSize), Mathf.FloorToInt(boardPoint.z / cellSize));
            if (observations.TryGetValue(key, out var existing)
                && Mathf.Min(existing.ObservationConfidence, existing.ColorConfidence) > Mathf.Min(observationConfidence, colorConfidence))
                return false;
            observations[key] = new FloorCell(true, true, color, boardPoint.y,
                Mathf.Clamp01(observationConfidence), Mathf.Clamp01(colorConfidence), material);
            return true;
        }

        public FloorGrid Freeze(float walkableDistance, float extraBoundsMargin = 0.1f)
        {
            if (observations.Count == 0) throw new InvalidOperationException("At least one reliable floor observation is required.");
            if (!Finite(walkableDistance) || walkableDistance < 0 || !Finite(extraBoundsMargin) || extraBoundsMargin < 0)
                throw new ArgumentOutOfRangeException(nameof(walkableDistance));
            var min = new Vector2Int(int.MaxValue, int.MaxValue);
            var max = new Vector2Int(int.MinValue, int.MinValue);
            foreach (var key in observations.Keys) { min = Vector2Int.Min(min, key); max = Vector2Int.Max(max, key); }
            int padding = Mathf.CeilToInt((walkableDistance + extraBoundsMargin) / cellSize);
            min -= Vector2Int.one * padding; max += Vector2Int.one * padding;
            int width = checked(max.x - min.x + 1), depth = checked(max.y - min.y + 1);
            var cells = new FloorCell[checked(width * depth)];
            for (int i = 0; i < cells.Length; i++)
                cells[i] = new FloorCell(false, false, Color.clear, 0, 0, 0, FloorMaterial.Earth);
            foreach (var pair in observations) cells[(pair.Key.y - min.y) * width + pair.Key.x - min.x] = pair.Value;
            int reach = Mathf.CeilToInt(walkableDistance / cellSize);
            float distanceSquared = walkableDistance * walkableDistance + 0.000001f;
            foreach (var key in observations.Keys)
            for (int z = -reach; z <= reach; z++)
            for (int x = -reach; x <= reach; x++)
            {
                // True horizontal distance between cell centres, not a square or a count of grid steps.
                if ((x * x + z * z) * cellSize * cellSize > distanceSquared) continue;
                int index = (key.y + z - min.y) * width + key.x + x - min.x;
                var cell = cells[index];
                cells[index] = cell.Observed ? cell.WithWalkable() : new FloorCell(false, true,
                    Color.clear, 0, 0, 0, FloorMaterial.Earth);
            }
            return new FloorGrid(cellSize, min, width, depth, cells, observations.Count);
        }

        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }

    public sealed class FloorGrid
    {
        readonly FloorCell[] cells;
        public float CellSize { get; }
        public Vector2Int Minimum { get; }
        public int Width { get; }
        public int Depth { get; }
        public int Count => cells.Length;
        public int ObservedCount { get; }
        public int WalkableCount { get; }
        public float ObservedArea => ObservedCount * CellSize * CellSize;
        public float WalkableArea => WalkableCount * CellSize * CellSize;

        internal FloorGrid(float size, Vector2Int minimum, int width, int depth, FloorCell[] cells, int observed)
        {
            CellSize = size; Minimum = minimum; Width = width; Depth = depth;
            this.cells = cells; ObservedCount = observed;
            int count = 0;
            foreach (var cell in cells) if (cell.Walkable) count++;
            WalkableCount = count;
        }

        public FloorCell this[int index] => cells[index];
        public Vector2 Centre(int index) => new Vector2((Minimum.x + index % Width + 0.5f) * CellSize,
            (Minimum.y + index / Width + 0.5f) * CellSize);
        public int Index(Vector2 point)
        {
            int x = Mathf.FloorToInt(point.x / CellSize) - Minimum.x;
            int z = Mathf.FloorToInt(point.y / CellSize) - Minimum.y;
            return x < 0 || z < 0 || x >= Width || z >= Depth ? -1 : z * Width + x;
        }
        public bool IsWalkable(Vector2 point) { int index = Index(point); return index >= 0 && cells[index].Walkable; }
        public FloorMaterial MaterialAt(Vector2 point)
        {
            int index = Index(point);
            return index >= 0 && cells[index].Observed ? cells[index].Material : FloorMaterial.Earth;
        }

        public FloorGrid WithVirtualMaterials()
        {
            var copy = (FloorCell[])cells.Clone();
            for (int i = 0; i < copy.Length; i++)
            {
                var c = copy[i]; var m = FloorMaterials.Virtual(Centre(i));
                copy[i] = new FloorCell(c.Observed, c.Walkable, c.Color, c.Height,
                    c.ObservationConfidence, c.ColorConfidence, m);
            }
            return new FloorGrid(CellSize, Minimum, Width, Depth, copy, ObservedCount);
        }
    }
}
