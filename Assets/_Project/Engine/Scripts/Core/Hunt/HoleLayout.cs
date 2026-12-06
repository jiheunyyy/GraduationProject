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
        // The observed share is a ratio of cell counts: one that is the required share to within this still passes.
        const float CoverageTolerance = .0001f;

        /// <summary>Whether an observed share is enough. The burrow search and the scan screen both ask here.</summary>
        public static bool CoverageMet(float coverage, float required) => coverage + CoverageTolerance >= required;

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
            var nav = new HuntNavigation(grid, holes, holeRadius, obstacleRadius);
            var routes = new List<HuntPath>();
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
                routes.Add(route);
            }
            return RouteCoverage(grid, holes, routes, footprintRadius, out missing);
        }

        /// <summary>Observed share of the burrow footprints and all connecting routes (the routes are given, so no second A*).</summary>
        public static float RouteCoverage(
            FloorGrid grid,
            IReadOnlyList<Vector2> holes,
            IReadOnlyList<HuntPath> routes,
            float footprintRadius,
            out Vector2 missing
        )
        {
            missing = Vector2.zero;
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
                    var o = new Vector2(x, z) * grid.CellSize;
                    if (o.magnitude <= footprintRadius)
                        Include(hole + o);
                }
            }
            foreach (var route in routes)
                for (int i = 1; i < route.Points.Count; i++)
                {
                    Vector2 s = route.Points[i - 1],
                        e = route.Points[i];
                    int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(s, e) / (grid.CellSize * .5f)));
                    for (int k = 0; k <= steps; k++)
                        Include(Vector2.Lerp(s, e, k / (float)steps));
                }
            int seen = 0;
            bool found = false;
            foreach (var key in required)
            {
                Vector2 centre = (new Vector2(key.x, key.y) + Vector2.one * .5f) * grid.CellSize;
                int index = grid.Index(centre);
                if (index >= 0 && grid[index].Observed)
                    seen++;
                else if (!found)
                {
                    missing = centre;
                    found = true;
                }
            }
            return required.Count == 0 ? 0 : seen / (float)required.Count;
        }
    }
}
