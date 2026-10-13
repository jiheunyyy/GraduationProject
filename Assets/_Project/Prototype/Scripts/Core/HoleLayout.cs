using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoleHunt.Prototype.Core
{
    public static class HoleLayout
    {
        // Bounded, reproducible placement for the behaviour harness; stage 3 will add the start flow.
        public static Vector2[] TryCreate(FloorGrid grid, int count, float edgeMargin, float spacing,
            float holeRadius, float obstacleRadius, int seed, int attempts)
        {
            if (count < 2) return null;
            var candidates = new List<Vector2>();
            for (int i = 0; i < grid.Count; i++)
                if (grid[i].Observed && HasMargin(grid, grid.Centre(i), edgeMargin)) candidates.Add(grid.Centre(i));
            var random = new System.Random(seed);
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                for (int i = candidates.Count - 1; i > 0; i--)
                { int j = random.Next(i + 1); var swap = candidates[i]; candidates[i] = candidates[j]; candidates[j] = swap; }
                var selected = new List<Vector2>();
                foreach (var p in candidates)
                {
                    if (selected.Exists(h => Vector2.Distance(h, p) < spacing)) continue;
                    selected.Add(p); if (selected.Count == count) break;
                }
                if (selected.Count != count) continue;
                var nav = new HuntNavigation(grid, selected, holeRadius, obstacleRadius);
                bool connected = true;
                for (int a = 0; connected && a < count; a++)
                for (int b = 0; connected && b < count; b++)
                    if (a != b && nav.Find(selected[a], b) == null) connected = false;
                if (connected) return selected.ToArray();
            }
            return null;
        }
        static bool HasMargin(FloorGrid grid, Vector2 p, float margin)
        {
            int reach = Mathf.CeilToInt(margin / grid.CellSize) + 1;
            int centre = grid.Index(p), cx = centre % grid.Width, cz = centre / grid.Width;
            for (int z = cz - reach; z <= cz + reach; z++)
            for (int x = cx - reach; x <= cx + reach; x++)
            {
                if (x >= 0 && z >= 0 && x < grid.Width && z < grid.Depth && grid[z * grid.Width + x].Observed) continue;
                Vector2 q = new Vector2((grid.Minimum.x + x + .5f) * grid.CellSize, (grid.Minimum.y + z + .5f) * grid.CellSize);
                Vector2 delta = Vector2.Max(Vector2.zero, new Vector2(Mathf.Abs(q.x - p.x), Mathf.Abs(q.y - p.y)) - Vector2.one * grid.CellSize * .5f);
                if (delta.magnitude < margin - .00001f) return false;
            }
            return true;
        }
    }
}
