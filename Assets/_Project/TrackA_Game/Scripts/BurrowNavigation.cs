using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoleHunt.TrackA
{
    /// <summary>Metre-based ground grid. AR obstacle footprints can feed the same planner later.</summary>
    public sealed class BurrowNavigation
    {
        public const float Spacing = 0.5f;
        public const float Extent = 4.5f;
        const int Size = 19;
        const int Count = Size * Size;
        readonly HashSet<int> obstacles = new HashSet<int>();
        public int Revision { get; private set; }
        public int ObstacleCount => obstacles.Count;
        public IEnumerable<int> Obstacles => obstacles;

        public static int Cell(Vector3 point)
        {
            int x = Mathf.RoundToInt((point.x + Extent) / Spacing);
            int z = Mathf.RoundToInt((point.z + Extent) / Spacing);
            return x < 0 || z < 0 || x >= Size || z >= Size ? -1 : z * Size + x;
        }

        public static Vector3 Point(int cell, float y = 0)
        {
            return new Vector3(cell % Size * Spacing - Extent, y, cell / Size * Spacing - Extent);
        }

        public bool HasObstacle(int cell) => obstacles.Contains(cell);
        public void SetObstacle(int cell, bool blocked)
        {
            if (cell < 0 || cell >= Count) throw new ArgumentOutOfRangeException(nameof(cell));
            bool changed = blocked ? obstacles.Add(cell) : obstacles.Remove(cell);
            if (changed) Revision++;
        }

        public void Clear()
        {
            if (obstacles.Count == 0) return;
            obstacles.Clear();
            Revision++;
        }

        // A 0.8 m square obstacle plus 0.15 m clearance for the underground mole.
        public bool IsClear(Vector3 position)
        {
            if (Mathf.Abs(position.x) > Extent + 0.001f || Mathf.Abs(position.z) > Extent + 0.001f) return false;
            foreach (int obstacle in obstacles)
            {
                Vector3 p = Point(obstacle);
                if (Mathf.Abs(position.x - p.x) < 0.55f && Mathf.Abs(position.z - p.z) < 0.55f) return false;
            }
            return true;
        }

        public bool SegmentClear(Vector3 from, Vector3 to)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(from, to) / 0.05f));
            for (int i = 0; i <= steps; i++)
                if (!IsClear(Vector3.Lerp(from, to, i / (float)steps))) return false;
            return true;
        }

        public List<Vector3> FindPath(Vector3 from, Vector3 to)
        {
            int start = Cell(from), goal = Cell(to);
            if (start < 0 || goal < 0 || !IsClear(from) || !IsClear(to)) return null;
            if (!SegmentClear(from, Point(start, from.y)) || !SegmentClear(Point(goal, to.y), to)) return null;
            var costs = new float[Count];
            var parents = new int[Count];
            var open = new bool[Count];
            var closed = new bool[Count];
            var clear = new bool[Count];
            for (int i = 0; i < Count; i++) { costs[i] = float.PositiveInfinity; parents[i] = -1; clear[i] = IsClear(Point(i)); }
            costs[start] = 0;
            open[start] = true;
            while (true)
            {
                int current = -1;
                float best = float.PositiveInfinity;
                for (int i = 0; i < Count; i++)
                {
                    if (!open[i]) continue;
                    float score = costs[i] + Vector3.Distance(Point(i), Point(goal));
                    if (score < best) { best = score; current = i; }
                }
                if (current < 0) return null;
                if (current == goal)
                {
                    var result = new List<Vector3> { to };
                    for (int at = goal; at >= 0; at = parents[at]) result.Add(Point(at, from.y));
                    result.Reverse();
                    return result;
                }
                open[current] = false;
                closed[current] = true;
                int cx = current % Size, cz = current / Size;
                for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dz == 0) continue;
                    int x = cx + dx, z = cz + dz;
                    if (x < 0 || z < 0 || x >= Size || z >= Size) continue;
                    int next = z * Size + x;
                    if (closed[next] || !clear[next]) continue;
                    // No diagonal corner cutting through two neighbouring blocked cells.
                    if (dx != 0 && dz != 0 && (!clear[cz * Size + x] || !clear[z * Size + cx])) continue;
                    float cost = costs[current] + Spacing * (dx != 0 && dz != 0 ? 1.41421356f : 1);
                    if (cost >= costs[next]) continue;
                    costs[next] = cost; parents[next] = current; open[next] = true;
                }
            }
        }

        public static Vector3[] RandomHoles(int count, int seed)
        {
            if (count < 2 || count > 6) throw new ArgumentOutOfRangeException(nameof(count));
            var random = new System.Random(seed);
            // Shuffled grid candidates provide a bounded placement procedure and reproducible seeds.
            var candidates = new List<Vector3>();
            for (int z = -6; z <= 6; z++)
            for (int x = -6; x <= 6; x++) candidates.Add(new Vector3(x * Spacing, 0.025f, z * Spacing));
            for (int i = candidates.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                Vector3 p = candidates[i]; candidates[i] = candidates[j]; candidates[j] = p;
            }
            var selected = new List<Vector3>();
            foreach (Vector3 candidate in candidates)
            {
                if (selected.Exists(p => Vector3.Distance(p, candidate) < 1.5f)) continue;
                selected.Add(candidate);
                if (selected.Count == count) return selected.ToArray();
            }
            throw new InvalidOperationException("Unable to place holes at the required separation.");
        }
    }
}
