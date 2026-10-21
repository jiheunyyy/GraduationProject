using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoleHunt.Prototype.Core
{
    public enum FloorMaterial { Water, Wood, Grass, Earth, Sand, Stone }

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
        public float CellSize => cellSize;
        /// <summary>Every collected cell, before any play-area clipping (scan feedback only).</summary>
        public IEnumerable<Vector2Int> ObservedKeys => observations.Keys;
        public Vector2? PlayAreaCentre { get; private set; }
        HashSet<Vector2Int> lockedArea;
        /// <summary>True once the maximum area was reached: only the locked region is play area from then on.</summary>
        public bool AreaLocked => lockedArea != null;
        public string LastFreezeIssue { get; private set; }
        // Only for selecting the play region: one missing cell may bridge evidence, but is never marked observed.
        public HashSet<Vector2Int> MainObservedRegion()
        {
            var keys = new List<Vector2Int>(observations.Keys);
            keys.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            var unseen = new HashSet<Vector2Int>(keys);
            var best = new HashSet<Vector2Int>(); var queue = new Queue<Vector2Int>();
            foreach (var key in keys)
            {
                if (!unseen.Remove(key)) continue;
                var component = new HashSet<Vector2Int> { key }; queue.Enqueue(key);
                while (queue.Count > 0)
                {
                    var p = queue.Dequeue();
                    for (int z = -2; z <= 2; z++) for (int x = -2; x <= 2; x++)
                    {
                        if (x * x + z * z > 4) continue;
                        var q = p + new Vector2Int(x, z);
                        if (unseen.Remove(q)) { component.Add(q); queue.Enqueue(q); }
                    }
                }
                if (component.Count > best.Count) best = component;
            }
            return best;
        }

        /// <summary>
        /// Maximum-area rule: freeze the main observed region, widened by <paramref name="margin"/>
        /// so gaps inside it and along its edge can still be filled. Cells observed later outside it stay out of play.
        /// </summary>
        public void LockArea(float margin, HashSet<Vector2Int> region = null)
        {
            if (lockedArea != null || observations.Count == 0) return;
            if (!Finite(margin) || margin < 0) throw new ArgumentOutOfRangeException(nameof(margin));
            region = region ?? MainObservedRegion();
            if (region.Count == 0) return;
            int reach = Mathf.CeilToInt(margin / cellSize);
            lockedArea = new HashSet<Vector2Int>();
            foreach (var key in region)
                for (int z = -reach; z <= reach; z++)
                for (int x = -reach; x <= reach; x++)
                    if (x * x + z * z <= reach * reach) lockedArea.Add(new Vector2Int(key.x + x, key.y + z));
            // Fill enclosed holes in the admission mask only. They still need real observations before counting as floor.
            var min = new Vector2Int(int.MaxValue, int.MaxValue); var max = new Vector2Int(int.MinValue, int.MinValue);
            foreach (var p in lockedArea) { min = Vector2Int.Min(min, p); max = Vector2Int.Max(max, p); }
            min -= Vector2Int.one; max += Vector2Int.one;
            if ((long)(max.x - min.x + 1) * (max.y - min.y + 1) > 65536) return;
            var outside = new HashSet<Vector2Int> { min }; var queue = new Queue<Vector2Int>(); queue.Enqueue(min);
            var directions = new[] { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down };
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                foreach (var d in directions)
                {
                    var q = p + d;
                    if (q.x < min.x || q.y < min.y || q.x > max.x || q.y > max.y || lockedArea.Contains(q) || !outside.Add(q)) continue;
                    queue.Enqueue(q);
                }
            }
            for (int z = min.y; z <= max.y; z++) for (int x = min.x; x <= max.x; x++)
                if (!outside.Contains(new Vector2Int(x, z))) lockedArea.Add(new Vector2Int(x, z));
        }

        /// <summary>Whether a collected cell belongs to the play area (locked region and/or circle).</summary>
        public bool InPlay(Vector2Int key, Vector2? centre = null, float radius = 0)
        {
            if (lockedArea != null && !lockedArea.Contains(key)) return false;
            return !centre.HasValue || CellInsideCircle(((Vector2)key + Vector2.one * .5f) * cellSize, cellSize, centre.Value, radius);
        }
        int centreCheckedCount = -1;

        public void SetPlayAreaCentre(Vector2 centre)
        {
            if (!Finite(centre.x) || !Finite(centre.y)) throw new ArgumentOutOfRangeException(nameof(centre));
            PlayAreaCentre = centre;
        }

        // Four-neighbour components; stable ordering also resolves equal-size components and nearest-cell ties.
        public bool TrySetAutomaticCentre(float minimumArea)
        {
            if (PlayAreaCentre.HasValue) return true;
            if (centreCheckedCount == observations.Count) return false;
            centreCheckedCount = observations.Count;
            if (ObservedArea + .0001f < minimumArea) return false;
            var keys = new List<Vector2Int>(observations.Keys);
            keys.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            var remaining = new HashSet<Vector2Int>(keys);
            var largest = new List<Vector2Int>();
            var queue = new Queue<Vector2Int>();
            var directions = new[] { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down };
            foreach (var key in keys)
            {
                if (!remaining.Remove(key)) continue;
                var component = new List<Vector2Int>();
                queue.Enqueue(key);
                while (queue.Count > 0)
                {
                    var current = queue.Dequeue(); component.Add(current);
                    foreach (var direction in directions)
                        if (remaining.Remove(current + direction)) queue.Enqueue(current + direction);
                }
                if (component.Count > largest.Count) largest = component;
            }
            if (largest.Count * cellSize * cellSize + .0001f < minimumArea) return false;
            Vector2 mean = Vector2.zero;
            foreach (var key in largest) mean += ((Vector2)key + Vector2.one * .5f) * cellSize;
            mean /= largest.Count;
            var meanKey = new Vector2Int(Mathf.FloorToInt(mean.x / cellSize), Mathf.FloorToInt(mean.y / cellSize));
            if (!largest.Contains(meanKey))
            {
                float nearest = float.PositiveInfinity;
                Vector2 best = mean;
                largest.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
                foreach (var key in largest)
                {
                    Vector2 point = ((Vector2)key + Vector2.one * .5f) * cellSize;
                    float distance = (point - mean).sqrMagnitude;
                    if (distance < nearest) { nearest = distance; best = point; }
                }
                mean = best;
            }
            SetPlayAreaCentre(mean);
            return true;
        }

        // Keep the whole square cell inside the circle, so movement within a boundary cell cannot escape it.
        public static bool CellInsideCircle(Vector2 point, float size, Vector2 centre, float radius)
        {
            Vector2 farthest = new Vector2(Mathf.Abs(point.x - centre.x), Mathf.Abs(point.y - centre.y))
                + Vector2.one * (size * .5f);
            return farthest.sqrMagnitude <= radius * radius + .000001f;
        }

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
            // Camera values jitter every frame; differences below sensor noise are not changes.
            if (existing.Observed && existing.Material == material
                && Mathf.Abs(existing.Color.r - color.r) < .01f && Mathf.Abs(existing.Color.g - color.g) < .01f
                && Mathf.Abs(existing.Color.b - color.b) < .01f && Mathf.Abs(existing.Height - boardPoint.y) < .005f
                && Mathf.Abs(existing.ObservationConfidence - Mathf.Clamp01(observationConfidence)) < .01f
                && Mathf.Abs(existing.ColorConfidence - Mathf.Clamp01(colorConfidence)) < .01f) return false;
            observations[key] = new FloorCell(true, true, color, boardPoint.y,
                Mathf.Clamp01(observationConfidence), Mathf.Clamp01(colorConfidence), material);
            return true;
        }

        static readonly Vector2Int[] EightNeighbours = {
            new Vector2Int(-1, -1), new Vector2Int(0, -1), new Vector2Int(1, -1), new Vector2Int(-1, 0),
            new Vector2Int(1, 0), new Vector2Int(-1, 1), new Vector2Int(0, 1), new Vector2Int(1, 1) };
        /// <summary>
        /// The depth samples are a sparse grid, so a scanned floor shows one- and two-cell gaps. A gap cell with at
        /// least 5 of its 8 neighbours scanned is floor too: it takes their average colour, height and confidence
        /// and their most common material. Two passes close two-cell gaps; open edges are not extended.
        /// The raw observations are untouched.
        /// </summary>
        void FillGaps(Dictionary<Vector2Int, FloorCell> cells, Vector2? centre, float radius, int passes = 2)
        {
            var counts = new int[Enum.GetValues(typeof(FloorMaterial)).Length];
            for (int pass = 0; pass < passes; pass++)
            {
                var added = new Dictionary<Vector2Int, FloorCell>();
                foreach (var key in cells.Keys)
                foreach (var offset in EightNeighbours)
                {
                    var gap = key + offset;
                    if (cells.ContainsKey(gap) || added.ContainsKey(gap) || !InPlay(gap, centre, radius)) continue;
                    int around = 0; Color color = Color.clear; float height = 0, observation = 0, colour = 0;
                    Array.Clear(counts, 0, counts.Length);
                    foreach (var o in EightNeighbours)
                    {
                        if (!cells.TryGetValue(gap + o, out var n)) continue;
                        around++; color += n.Color; height += n.Height;
                        observation += n.ObservationConfidence; colour += n.ColorConfidence; counts[(int)n.Material]++;
                    }
                    if (around < 5) continue;
                    int material = 0;
                    for (int m = 1; m < counts.Length; m++) if (counts[m] > counts[material]) material = m;
                    added[gap] = new FloorCell(true, true, color / around, height / around,
                        observation / around, colour / around, (FloorMaterial)material);
                }
                if (added.Count == 0) break;
                foreach (var pair in added) cells[pair.Key] = pair.Value;
            }
        }

        public FloorGrid Freeze(float walkableDistance, float extraBoundsMargin = 0.1f,
            Vector2? playAreaCentre = null, float playAreaRadius = 2.5f)
        {
            LastFreezeIssue = null;
            if (observations.Count == 0) throw new InvalidOperationException("At least one reliable floor observation is required.");
            if (!Finite(walkableDistance) || walkableDistance < 0 || !Finite(extraBoundsMargin) || extraBoundsMargin < 0)
                throw new ArgumentOutOfRangeException(nameof(walkableDistance));
            if (playAreaCentre.HasValue && (!Finite(playAreaRadius) || playAreaRadius <= 0
                || !Finite(playAreaCentre.Value.x) || !Finite(playAreaCentre.Value.y)))
                throw new ArgumentOutOfRangeException(nameof(playAreaRadius));
            var accepted = new Dictionary<Vector2Int, FloorCell>();
            foreach (var pair in observations)
                if (InPlay(pair.Key, playAreaCentre, playAreaRadius)) accepted.Add(pair.Key, pair.Value);
            if (accepted.Count == 0) return null;
            FillGaps(accepted, playAreaCentre, playAreaRadius);
            var min = new Vector2Int(int.MaxValue, int.MaxValue);
            var max = new Vector2Int(int.MinValue, int.MinValue);
            foreach (var key in accepted.Keys) { min = Vector2Int.Min(min, key); max = Vector2Int.Max(max, key); }
            int padding = Mathf.CeilToInt((walkableDistance + extraBoundsMargin) / cellSize);
            min -= Vector2Int.one * padding; max += Vector2Int.one * padding;
            int width = checked(max.x - min.x + 1), depth = checked(max.y - min.y + 1);
            if (width > 256 || depth > 256 || (long)width * depth > 65536)
            { LastFreezeIssue = "바닥이 너무 넓게 흩어져 있습니다. 한 구역에서 다시 스캔하십시오."; return null; }
            var cells = new FloorCell[checked(width * depth)];
            for (int i = 0; i < cells.Length; i++)
                cells[i] = new FloorCell(false, false, Color.clear, 0, 0, 0, FloorMaterial.Earth);
            foreach (var pair in accepted) cells[(pair.Key.y - min.y) * width + pair.Key.x - min.x] = pair.Value;
            int reach = Mathf.CeilToInt(walkableDistance / cellSize);
            float distanceSquared = walkableDistance * walkableDistance + 0.000001f;
            foreach (var key in accepted.Keys)
            for (int z = -reach; z <= reach; z++)
            for (int x = -reach; x <= reach; x++)
            {
                // True horizontal distance between cell centres, not a square or a count of grid steps.
                if ((x * x + z * z) * cellSize * cellSize > distanceSquared) continue;
                // The movement halo stays inside the play area too, so the mole never leaves it.
                if ((playAreaCentre.HasValue || lockedArea != null)
                    && !InPlay(new Vector2Int(key.x + x, key.y + z), playAreaCentre, playAreaRadius)) continue;
                int index = (key.y + z - min.y) * width + key.x + x - min.x;
                var cell = cells[index];
                cells[index] = cell.Observed ? cell.WithWalkable() : new FloorCell(false, true,
                    Color.clear, 0, 0, 0, FloorMaterial.Earth);
            }
            return new FloorGrid(cellSize, min, width, depth, cells, accepted.Count);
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

        static readonly int MaterialCount = Enum.GetValues(typeof(FloorMaterial)).Length;
        /// <summary>
        /// Each observed cell takes the most common material among observed cells within <paramref name="radius"/>.
        /// Small spots (polka dots, specks) merge into their surrounding floor; large regions such as a rug stay.
        /// A cell keeps its own material when it ties for the most common one.
        /// </summary>
        public FloorGrid WithSmoothedMaterials(float radius)
        {
            int reach = Mathf.FloorToInt(radius / CellSize + .0001f);
            if (reach <= 0) return this;
            var copy = (FloorCell[])cells.Clone();
            var counts = new int[MaterialCount];
            for (int z = 0; z < Depth; z++)
            for (int x = 0; x < Width; x++)
            {
                var c = cells[z * Width + x];
                if (!c.Observed) continue;
                Array.Clear(counts, 0, counts.Length);
                for (int dz = -reach; dz <= reach; dz++)
                for (int dx = -reach; dx <= reach; dx++)
                {
                    int nx = x + dx, nz = z + dz;
                    if (dx * dx + dz * dz > reach * reach || nx < 0 || nz < 0 || nx >= Width || nz >= Depth) continue;
                    var n = cells[nz * Width + nx];
                    if (n.Observed) counts[(int)n.Material]++;
                }
                int best = (int)c.Material;
                for (int m = 0; m < counts.Length; m++) if (counts[m] > counts[best]) best = m;
                if (best != (int)c.Material)
                    copy[z * Width + x] = new FloorCell(true, c.Walkable, c.Color, c.Height, c.ObservationConfidence, c.ColorConfidence, (FloorMaterial)best);
            }
            return new FloorGrid(CellSize, Minimum, Width, Depth, copy, ObservedCount);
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
