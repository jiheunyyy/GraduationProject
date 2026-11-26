using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    public enum PathSafety
    {
        Normal,
        IgnoreOtherHoles,
        IgnoreObstacles,
    }

    public sealed class HuntPath
    {
        /// <summary>Destination hole index, or -1 for a route to a free floor point (a lure spot); see Target.</summary>
        public readonly int Hole;

        /// <summary>The route's end point: the hole's centre, or the free point the route was found for.</summary>
        public readonly Vector2 Target;
        public readonly IReadOnlyList<Vector2> Points;
        public readonly float Length;
        public readonly PathSafety Safety;
        public bool ToHole => Hole >= 0;

        public HuntPath(int hole, List<Vector2> points, PathSafety safety)
        {
            Hole = hole;
            Points = points.AsReadOnly();
            Safety = safety;
            Target = points[points.Count - 1];
            for (int i = 1; i < points.Count; i++)
                Length += Vector2.Distance(points[i - 1], points[i]);
        }

        public Vector2 FirstDirection(float length)
        {
            Vector2 start = Points[0];
            for (int i = 1; i < Points.Count; i++)
            {
                float d = Vector2.Distance(Points[i - 1], Points[i]);
                if (d >= length)
                    return (Vector2.MoveTowards(Points[i - 1], Points[i], length) - start).normalized;
                length -= d;
            }
            return (Points[Points.Count - 1] - start).normalized;
        }
    }

    /// <summary>A* over the scanned floor grid with circular hole/obstacle masks and verified shortcutting.</summary>
    public sealed class HuntNavigation
    {
        public FloorGrid Grid { get; }
        public IReadOnlyList<Vector2> Holes { get; }
        public IReadOnlyList<Vector2> Obstacles => obstacles.AsReadOnly();

        /// <summary>Installation id of each obstacle, index-aligned with Obstacles (stage 1). Ids are never reused.</summary>
        public IReadOnlyList<int> ObstacleIds => obstacleIds.AsReadOnly();
        readonly List<Vector2> obstacles = new List<Vector2>();
        readonly List<int> obstacleIds = new List<int>();
        int nextObstacleId;
        readonly float holeRadius,
            obstacleRadius;
        public float ObstacleRadius => obstacleRadius;
        public int Revision { get; private set; }

        public HuntNavigation(
            FloorGrid grid,
            IReadOnlyList<Vector2> holes,
            float holeRadius,
            float obstacleRadius,
            IEnumerable<Vector2> initialObstacles = null
        )
        {
            Grid = grid ?? throw new ArgumentNullException(nameof(grid));
            var copy = new List<Vector2>();
            for (int i = 0; i < holes.Count; i++)
                copy.Add(holes[i]);
            Holes = copy.AsReadOnly();
            this.holeRadius = holeRadius;
            this.obstacleRadius = obstacleRadius;
            if (initialObstacles != null)
                foreach (var o in initialObstacles)
                {
                    obstacles.Add(o);
                    obstacleIds.Add(nextObstacleId++);
                }
        }

        public int AddObstacle(Vector2 point)
        {
            obstacles.Add(point);
            obstacleIds.Add(nextObstacleId);
            Revision++;
            return nextObstacleId++;
        }

        /// <summary>Removes the obstacle with that id; false when there is none. The revision bumps so route caches re-plan.</summary>
        public bool RemoveObstacle(int id)
        {
            int index = obstacleIds.IndexOf(id);
            if (index < 0)
                return false;
            obstacles.RemoveAt(index);
            obstacleIds.RemoveAt(index);
            Revision++;
            return true;
        }

        public int ObstacleIndex(int id) => obstacleIds.IndexOf(id);

        public Installation? ObstacleById(int id)
        {
            int i = obstacleIds.IndexOf(id);
            return i < 0 ? (Installation?)null : new Installation(id, InstallationKind.Obstacle, obstacles[i]);
        }

        internal HuntNavigation WithCandidate(Vector2 point)
        {
            var copy = new List<Vector2>(obstacles) { point };
            return new HuntNavigation(Grid, Holes, holeRadius, obstacleRadius, copy);
        }

        public HuntPath Find(Vector2 from, int target, PathSafety safety = PathSafety.Normal)
        {
            if (target < 0 || target >= Holes.Count)
                return null;
            return FindRoute(from, Holes[target], target, target, safety);
        }

        /// <summary>
        /// A route to a free floor point (stage 4 lure: the mole walks to the object). The result has Hole = -1 and
        /// Target = the point actually routed to: an unwalkable goal cell is replaced by the nearest walkable cell
        /// centre within two cells, else null. A point inside a hole's circle is reachable (that circle is not a wall
        /// for this route), so a lure right beside a hole still works.
        /// </summary>
        public HuntPath Find(Vector2 from, Vector2 point, PathSafety safety = PathSafety.Normal)
        {
            if (!Finite(point) || !SnapToWalkable(point, out Vector2 to))
                return null;
            int masked = -1;
            for (int i = 0; i < Holes.Count; i++)
                if (Vector2.Distance(to, Holes[i]) < holeRadius)
                {
                    masked = i;
                    break;
                }
            return FindRoute(from, to, -1, masked, safety);
        }

        /// <summary>The point itself when its cell is walkable, else the nearest walkable cell centre within two cells.</summary>
        bool SnapToWalkable(Vector2 point, out Vector2 snapped)
        {
            snapped = point;
            if (Grid.IsWalkable(point))
                return true;
            int cx = Mathf.FloorToInt(point.x / Grid.CellSize) - Grid.Minimum.x,
                cz = Mathf.FloorToInt(point.y / Grid.CellSize) - Grid.Minimum.y;
            float best = float.PositiveInfinity;
            for (int dz = -2; dz <= 2; dz++)
            for (int dx = -2; dx <= 2; dx++)
            {
                int x = cx + dx,
                    z = cz + dz;
                if (x < 0 || z < 0 || x >= Grid.Width || z >= Grid.Depth)
                    continue;
                int index = z * Grid.Width + x;
                if (!Grid[index].Walkable)
                    continue;
                float d = Vector2.Distance(point, Grid.Centre(index));
                if (d < best - .00001f)
                {
                    best = d;
                    snapped = Grid.Centre(index);
                }
            }
            return best < float.PositiveInfinity;
        }

        // hole: the HuntPath's destination index (-1 = free point). masked: the hole whose circle is not a wall for
        // this route (the destination hole, or the hole a free point lies inside), -1 for none.
        HuntPath FindRoute(Vector2 from, Vector2 to, int hole, int masked, PathSafety safety)
        {
            if (!Finite(from))
                return null;
            int target = masked;
            int start = Grid.Index(from),
                goal = Grid.Index(to);
            if (start < 0 || goal < 0 || !Grid[start].Walkable || !Grid[goal].Walkable)
                return null;
            int departure = -1;
            for (int i = 0; i < Holes.Count; i++)
                if (i != target && Vector2.Distance(from, Holes[i]) < holeRadius)
                {
                    departure = i;
                    break;
                }
            if (SegmentClear(from, to, target, departure, safety))
                return new HuntPath(hole, new List<Vector2> { from, to }, safety);
            var costs = new float[Grid.Count];
            var parent = new int[Grid.Count];
            var closed = new bool[Grid.Count];
            for (int i = 0; i < costs.Length; i++)
            {
                costs[i] = float.PositiveInfinity;
                parent[i] = -1;
            }
            var open = new MinHeap();
            // The first node is the exact current position, never a snapped/teleported cell centre.
            costs[start] = 0;
            open.Push(start, Vector2.Distance(from, to));
            while (open.Count > 0)
            {
                int current = open.Pop();
                if (closed[current])
                    continue;
                closed[current] = true;
                Vector2 p = current == start ? from : Grid.Centre(current);
                if (current == goal && SegmentClear(p, to, target, departure, safety))
                {
                    var raw = new List<Vector2> { to };
                    for (int at = current; at >= 0; at = parent[at])
                        raw.Add(at == start ? from : Grid.Centre(at));
                    raw.Reverse();
                    var smooth = new List<Vector2> { from };
                    int index = 0;
                    while (index < raw.Count - 1)
                    {
                        int next = raw.Count - 1;
                        while (next > index + 1 && !SegmentClear(raw[index], raw[next], target, departure, safety))
                            next--;
                        if (Vector2.Distance(smooth[smooth.Count - 1], raw[next]) > .000001f)
                            smooth.Add(raw[next]);
                        index = next;
                    }
                    return new HuntPath(hole, smooth, safety);
                }
                int cx = current % Grid.Width,
                    cz = current / Grid.Width;
                for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dz == 0)
                        continue;
                    // Eight neighbours are allowed; SegmentClear checks both cells touching a diagonal corner.
                    int x = cx + dx,
                        z = cz + dz;
                    if (x < 0 || z < 0 || x >= Grid.Width || z >= Grid.Depth)
                        continue;
                    int next = z * Grid.Width + x;
                    if (closed[next] || !Grid[next].Walkable)
                        continue;
                    Vector2 q = Grid.Centre(next);
                    if (!SegmentClear(p, q, target, departure, safety))
                        continue;
                    float cost = costs[current] + Vector2.Distance(p, q);
                    if (cost >= costs[next])
                        continue;
                    costs[next] = cost;
                    parent[next] = current;
                    open.Push(next, cost + Vector2.Distance(q, to));
                }
            }
            return null;
        }

        public bool SegmentClear(Vector2 a, Vector2 b, int target, int departure, PathSafety safety)
        {
            if (!Grid.IsWalkable(a) || !Grid.IsWalkable(b))
                return false;
            // Supercover: inspect every grid square the segment touches, including diagonal corners.
            int x0 = Mathf.FloorToInt(Mathf.Min(a.x, b.x) / Grid.CellSize) - Grid.Minimum.x;
            int x1 = Mathf.FloorToInt(Mathf.Max(a.x, b.x) / Grid.CellSize) - Grid.Minimum.x;
            int z0 = Mathf.FloorToInt(Mathf.Min(a.y, b.y) / Grid.CellSize) - Grid.Minimum.y;
            int z1 = Mathf.FloorToInt(Mathf.Max(a.y, b.y) / Grid.CellSize) - Grid.Minimum.y;
            for (int z = Mathf.Max(0, z0 - 1); z <= Mathf.Min(Grid.Depth - 1, z1); z++)
            for (int x = Mathf.Max(0, x0 - 1); x <= Mathf.Min(Grid.Width - 1, x1); x++)
            {
                int i = z * Grid.Width + x;
                if (Grid[i].Walkable)
                    continue;
                Vector2 half = Vector2.one * Grid.CellSize * .5f;
                if (IntersectsBox(a, b, Grid.Centre(i) - half, Grid.Centre(i) + half))
                    return false;
            }
            if (safety == PathSafety.Normal)
                for (int i = 0; i < Holes.Count; i++)
                {
                    if (i == target)
                        continue;
                    // Departure exception permits only outward motion while still inside its circle.
                    if (
                        i == departure
                        && (a - Holes[i]).sqrMagnitude < holeRadius * holeRadius
                        && Vector2.Dot(a - Holes[i], b - a) >= -.000001f
                    )
                        continue;
                    if (DistanceToSegment(Holes[i], a, b) < holeRadius - .00001f)
                        return false;
                }
            if (safety != PathSafety.IgnoreObstacles)
                foreach (var obstacle in obstacles)
                {
                    // Exit exception: a mole already under a newly placed object may only dig outward, never back in.
                    // Only the start can lie inside a circle, since entering one from outside is always blocked below.
                    if (
                        (a - obstacle).sqrMagnitude < obstacleRadius * obstacleRadius
                        && Vector2.Dot(a - obstacle, b - a) >= -.000001f
                    )
                        continue;
                    if (DistanceToSegment(obstacle, a, b) < obstacleRadius - .00001f)
                        return false;
                }
            return true;
        }

        static bool IntersectsBox(Vector2 a, Vector2 b, Vector2 min, Vector2 max)
        {
            float lo = 0,
                hi = 1;
            Vector2 d = b - a;
            for (int axis = 0; axis < 2; axis++)
            {
                if (Mathf.Abs(d[axis]) < .0000001f)
                {
                    if (a[axis] < min[axis] || a[axis] > max[axis])
                        return false;
                }
                else
                {
                    float t0 = (min[axis] - a[axis]) / d[axis],
                        t1 = (max[axis] - a[axis]) / d[axis];
                    lo = Mathf.Max(lo, Mathf.Min(t0, t1));
                    hi = Mathf.Min(hi, Mathf.Max(t0, t1));
                    if (lo > hi + .000001f)
                        return false;
                }
            }
            return true;
        }

        public static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 d = b - a;
            return Vector2.Distance(
                p,
                a + d * (d.sqrMagnitude < .00000001f ? 0 : Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude))
            );
        }

        public static bool Finite(Vector2 p) =>
            !float.IsNaN(p.x) && !float.IsNaN(p.y) && !float.IsInfinity(p.x) && !float.IsInfinity(p.y);

        sealed class MinHeap
        {
            readonly List<(int node, float cost, int order)> items = new List<(int, float, int)>();
            int sequence;
            public int Count => items.Count;

            static bool Less((int node, float cost, int order) a, (int node, float cost, int order) b) =>
                a.cost < b.cost || (a.cost == b.cost && a.order < b.order);

            public void Push(int node, float cost)
            {
                var item = (node, cost, sequence++);
                int i = items.Count;
                items.Add(item);
                while (i > 0)
                {
                    int p = (i - 1) / 2;
                    if (!Less(item, items[p]))
                        break;
                    items[i] = items[p];
                    i = p;
                }
                items[i] = item;
            }

            public int Pop()
            {
                int result = items[0].node;
                var last = items[items.Count - 1];
                items.RemoveAt(items.Count - 1);
                if (items.Count == 0)
                    return result;
                int i = 0;
                while (i * 2 + 1 < items.Count)
                {
                    int c = i * 2 + 1;
                    if (c + 1 < items.Count && Less(items[c + 1], items[c]))
                        c++;
                    if (!Less(items[c], last))
                        break;
                    items[i] = items[c];
                    i = c;
                }
                items[i] = last;
                return result;
            }
        }
    }
}
