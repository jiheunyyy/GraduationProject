using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    public sealed class HolePlacementResult
    {
        public Vector2[] Holes { get; }
        public int ActualCount => Holes?.Length ?? 0;
        public float AppliedSpacing { get; }
        public float AppliedEdgeMargin { get; }

        // Ordered positions matter: their indices also participate in gameplay decisions.
        public bool SameLayoutAs(HolePlacementResult other)
        {
            if (
                Holes == null
                || other?.Holes == null
                || ActualCount != other.ActualCount
                || AppliedSpacing != other.AppliedSpacing
                || AppliedEdgeMargin != other.AppliedEdgeMargin
            )
                return false;
            for (int i = 0; i < Holes.Length; i++)
                if ((Holes[i] - other.Holes[i]).sqrMagnitude > .00000001f)
                    return false;
            return true;
        }

        public string Diagnostic { get; }

        public HolePlacementResult(Vector2[] holes, float spacing, float margin, string diagnostic)
        {
            Holes = holes;
            AppliedSpacing = spacing;
            AppliedEdgeMargin = margin;
            Diagnostic = diagnostic;
        }
    }

    /// <summary>What a set of burrows needs from the scanned floor. The burrows themselves are placed by HoleCandidateSearch.</summary>
    public static class HoleLayout
    {
        /// <summary>Observed coverage of hole footprints and all normal connecting routes, not the movement halo.</summary>
        public static float PlayCoverage(
            FloorGrid grid,
            IReadOnlyList<Vector2> holes,
            float footprintRadius,
            float holeRadius,
            float obstacleRadius,
            out Vector2 missing
        )
        {
            missing = Vector2.zero;
            if (grid == null || holes == null || holes.Count < 2)
                return 0;
            var required = new HashSet<Vector2Int>();
            void Include(Vector2 p)
            {
                required.Add(
                    new Vector2Int(Mathf.FloorToInt(p.x / grid.CellSize), Mathf.FloorToInt(p.y / grid.CellSize))
                );
            }
            foreach (var hole in holes)
            {
                Include(hole);
                int reach = Mathf.CeilToInt(footprintRadius / grid.CellSize);
                for (int x = -reach; x <= reach; x++)
                for (int z = -reach; z <= reach; z++)
                {
                    var offset = new Vector2(x, z) * grid.CellSize;
                    if (offset.magnitude <= footprintRadius)
                        Include(hole + offset);
                }
            }
            var nav = new HuntNavigation(grid, holes, holeRadius, obstacleRadius);
            for (int a = 0; a < holes.Count; a++)
            for (int b = 0; b < holes.Count; b++)
            {
                if (a == b)
                    continue;
                var route = nav.Find(holes[a], b);
                if (route == null)
                {
                    missing = (holes[a] + holes[b]) * .5f;
                    return 0;
                }
                for (int i = 1; i < route.Points.Count; i++)
                {
                    Vector2 start = route.Points[i - 1],
                        end = route.Points[i];
                    int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(start, end) / (grid.CellSize * .5f)));
                    for (int s = 0; s <= steps; s++)
                        Include(Vector2.Lerp(start, end, s / (float)steps));
                }
            }
            int seen = 0;
            bool foundMissing = false;
            foreach (var key in required)
            {
                Vector2 centre = (new Vector2(key.x, key.y) + Vector2.one * .5f) * grid.CellSize;
                int index = grid.Index(centre);
                if (index >= 0 && grid[index].Observed)
                    seen++;
                else if (!foundMissing)
                {
                    missing = centre;
                    foundMissing = true;
                }
            }
            return required.Count == 0 ? 0 : seen / (float)required.Count;
        }
    }
}
