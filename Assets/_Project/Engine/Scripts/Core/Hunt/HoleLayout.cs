using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    public sealed class HolePlacementResult
    {
        public Vector2[] Holes { get; }
        public int DesiredCount { get; }
        public int ActualCount => Holes?.Length ?? 0;
        public float AppliedSpacing { get; }
        public float AppliedEdgeMargin { get; }
        public bool Compact { get; }
        public bool Reduced => Compact || ActualCount < DesiredCount;
        public string Guidance => Holes != null && Reduced ? "바닥을 더 넓게 비추면 굴 간격이 넓어져요." : "";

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
        public string Summary =>
            Holes == null
                ? Diagnostic
                : $"{(Compact || ActualCount < DesiredCount ? "좁은 배치 · " : "")}굴 {ActualCount}개"
                    + (ActualCount < DesiredCount ? $" (목표 {DesiredCount}개)" : "")
                    + $" · 간격 기준 {AppliedSpacing:F1}m";

        public HolePlacementResult(
            Vector2[] holes,
            int desired,
            float spacing,
            float margin,
            bool compact,
            string diagnostic
        )
        {
            Holes = holes;
            DesiredCount = desired;
            AppliedSpacing = spacing;
            AppliedEdgeMargin = margin;
            Compact = compact;
            Diagnostic = diagnostic;
        }
    }

    public static class HoleLayout
    {
        public static HolePlacementResult PreferStandard(HolePlacementResult current, HolePlacementResult candidate) =>
            current?.Reduced == true && candidate?.Holes != null && !candidate.Reduced ? candidate : current;

        public static bool CanRetain(
            FloorGrid grid,
            HolePlacementResult placement,
            int desired,
            float holeRadius,
            float obstacleRadius
        )
        {
            if (grid == null || placement?.Holes == null || placement.DesiredCount != desired)
                return false;
            var holes = placement.Holes;
            for (int i = 0; i < holes.Length; i++)
            {
                int index = grid.Index(holes[i]);
                if (index < 0 || !grid[index].Observed || !HasMargin(grid, holes[i], placement.AppliedEdgeMargin))
                    return false;
                for (int j = 0; j < i; j++)
                    if (Vector2.Distance(holes[i], holes[j]) < placement.AppliedSpacing)
                        return false;
            }
            var nav = new HuntNavigation(grid, holes, holeRadius, obstacleRadius);
            for (int i = 0; i < holes.Length; i++)
            for (int j = 0; j < holes.Length; j++)
                if (i != j && nav.Find(holes[i], j) == null)
                    return false;
            return true;
        }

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

        // Bounded, reproducible placement for the behaviour harness; stage 3 will add the start flow.
        public static Vector2[] TryCreate(
            FloorGrid grid,
            int count,
            float edgeMargin,
            float spacing,
            float holeRadius,
            float obstacleRadius,
            int seed,
            int attempts
        ) => TryCreate(grid, count, edgeMargin, spacing, holeRadius, obstacleRadius, seed, attempts, out _);

        public static Vector2[] TryCreatePlayable(
            FloorGrid grid,
            int desiredCount,
            float edgeMargin,
            float spacing,
            float footprintRadius,
            float holeRadius,
            float obstacleRadius,
            int seed,
            int attempts,
            out string diagnostic
        )
        {
            var result = CreatePlayable(
                grid,
                desiredCount,
                edgeMargin,
                spacing,
                footprintRadius,
                holeRadius,
                obstacleRadius,
                seed,
                attempts
            );
            diagnostic = result.Diagnostic;
            return result.Holes;
        }

        public static HolePlacementResult CreatePlayable(
            FloorGrid grid,
            int desiredCount,
            float edgeMargin,
            float spacing,
            float footprintRadius,
            float holeRadius,
            float obstacleRadius,
            int seed,
            int attempts
        )
        {
            string diagnostic = "면적 부족";
            if (desiredCount < 3 || grid == null)
                return new HolePlacementResult(null, desiredCount, 0, 0, false, diagnostic);
            // Prefer the authored layout, then fit the available room. Observed footprint
            // and normal path connectivity remain required in every fallback.
            float compactSpacing = Mathf.Min(spacing, Mathf.Max(1f, holeRadius * 2 + grid.CellSize));
            for (int count = desiredCount; count >= 3; count--)
            {
                var holes = TryCreate(
                    grid,
                    count,
                    edgeMargin,
                    spacing,
                    holeRadius,
                    obstacleRadius,
                    seed,
                    attempts,
                    out diagnostic
                );
                if (holes != null)
                    return new HolePlacementResult(holes, desiredCount, spacing, edgeMargin, false, diagnostic);
                holes = TryCreate(
                    grid,
                    count,
                    Mathf.Min(edgeMargin, footprintRadius),
                    compactSpacing,
                    holeRadius,
                    obstacleRadius,
                    seed,
                    attempts,
                    out diagnostic
                );
                if (holes != null)
                    return new HolePlacementResult(
                        holes,
                        desiredCount,
                        compactSpacing,
                        Mathf.Min(edgeMargin, footprintRadius),
                        true,
                        diagnostic
                    );
            }
            return new HolePlacementResult(null, desiredCount, 0, 0, false, diagnostic);
        }

        static Vector2[] TryCreate(
            FloorGrid grid,
            int count,
            float edgeMargin,
            float spacing,
            float holeRadius,
            float obstacleRadius,
            int seed,
            int attempts,
            out string diagnostic
        )
        {
            diagnostic = "굴 개수 부족";
            if (count < 2)
                return null;
            var candidates = new List<Vector2>();
            for (int i = 0; i < grid.Count; i++)
                if (grid[i].Observed && HasMargin(grid, grid.Centre(i), edgeMargin))
                    candidates.Add(grid.Centre(i));
            diagnostic = $"굴을 놓을 바닥 부족: 후보 {candidates.Count} / 필요 {count}";
            if (candidates.Count < count)
                return null;
            int mostSelected = 0,
                disconnected = 0;
            var random = new System.Random(seed);
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                for (int i = candidates.Count - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    var swap = candidates[i];
                    candidates[i] = candidates[j];
                    candidates[j] = swap;
                }
                var selected = new List<Vector2>();
                foreach (var p in candidates)
                {
                    if (selected.Exists(h => Vector2.Distance(h, p) < spacing))
                        continue;
                    selected.Add(p);
                    if (selected.Count == count)
                        break;
                }
                mostSelected = Mathf.Max(mostSelected, selected.Count);
                if (selected.Count != count)
                    continue;
                var nav = new HuntNavigation(grid, selected, holeRadius, obstacleRadius);
                bool connected = true;
                for (int a = 0; connected && a < count; a++)
                for (int b = 0; connected && b < count; b++)
                    if (a != b && nav.Find(selected[a], b) == null)
                        connected = false;
                if (connected)
                {
                    diagnostic =
                        $"배치 성공: 굴 {count}, 후보 {candidates.Count}, 간격 {spacing:F2}m, 여유 {edgeMargin:F2}m";
                    return selected.ToArray();
                }
                disconnected++;
            }
            diagnostic =
                disconnected > 0
                    ? $"굴 사이 경로가 끊김: 후보 {candidates.Count}, 연결 실패 {disconnected}회"
                    : $"굴 간격 확보 부족: 후보 {candidates.Count}, 배치 가능 {mostSelected} / 필요 {count}, 간격 {spacing:F2}m";
            return null;
        }

        static bool HasMargin(FloorGrid grid, Vector2 p, float margin)
        {
            int reach = Mathf.CeilToInt(margin / grid.CellSize) + 1;
            int centre = grid.Index(p),
                cx = centre % grid.Width,
                cz = centre / grid.Width;
            for (int z = cz - reach; z <= cz + reach; z++)
            for (int x = cx - reach; x <= cx + reach; x++)
            {
                if (x >= 0 && z >= 0 && x < grid.Width && z < grid.Depth && grid[z * grid.Width + x].Observed)
                    continue;
                Vector2 q = new Vector2(
                    (grid.Minimum.x + x + .5f) * grid.CellSize,
                    (grid.Minimum.y + z + .5f) * grid.CellSize
                );
                Vector2 delta = Vector2.Max(
                    Vector2.zero,
                    new Vector2(Mathf.Abs(q.x - p.x), Mathf.Abs(q.y - p.y)) - Vector2.one * grid.CellSize * .5f
                );
                if (delta.magnitude < margin - .00001f)
                    return false;
            }
            return true;
        }
    }
}
