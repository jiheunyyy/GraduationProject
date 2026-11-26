using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>Movement only. Destination choice, breath and victory belong to later game rules.</summary>
    public sealed class RouteMotion
    {
        readonly List<Vector2> route = new List<Vector2>();
        readonly IReadOnlyList<Vector2> routeView;
        public Vector2 Position { get; private set; }
        public IReadOnlyList<Vector2> Route => routeView;
        public int Waypoint { get; private set; }
        public bool Moving => Waypoint < route.Count;
        public float Travelled { get; private set; }
        public float RemainingDistance
        {
            get
            {
                float distance = 0;
                Vector2 from = Position;
                for (int i = Waypoint; i < route.Count; i++)
                {
                    distance += Vector2.Distance(from, route[i]);
                    from = route[i];
                }
                return distance;
            }
        }

        /// <summary>Distance to the end of the current segment (0 when not moving). Stage 4 splits movement steps here.</summary>
        public float DistanceToWaypoint => Moving ? Vector2.Distance(Position, route[Waypoint]) : 0;
        public Vector2 Heading
        {
            get
            {
                if (!Moving)
                    return Vector2.zero;
                var d = route[Waypoint] - Position;
                return d.sqrMagnitude < .000000001f ? Vector2.zero : d.normalized;
            }
        }

        /// <summary>
        /// Distance along the current heading to the next grid line (cells are cellSize-aligned at the origin), so a
        /// step can stop exactly where the floor cell — and with it the biome speed (stage 5) — changes. On a line
        /// already, the next line beyond it counts; not moving = infinity.
        /// </summary>
        public float DistanceToCellBoundary(float cellSize)
        {
            if (!Moving || cellSize <= 0)
                return float.PositiveInfinity;
            Vector2 direction = Heading;
            if (direction == Vector2.zero)
                return float.PositiveInfinity;
            float best = float.PositiveInfinity;
            for (int axis = 0; axis < 2; axis++)
            {
                float d = direction[axis];
                if (Mathf.Abs(d) < .000001f)
                    continue;
                float c = Position[axis] / cellSize;
                float next = d > 0 ? Mathf.Floor(c + .0001f) + 1 : Mathf.Ceil(c - .0001f) - 1;
                best = Mathf.Min(best, (next - c) * cellSize / d);
            }
            return best;
        }

        public RouteMotion(Vector2 start)
        {
            Position = start;
            routeView = route.AsReadOnly();
        }

        public void Follow(IReadOnlyList<Vector2> points)
        {
            if (points == null)
                throw new ArgumentNullException(nameof(points));
            // Copy first: callers can also pass this motor's read-only route.
            var copy = new List<Vector2>(points.Count);
            for (int i = 0; i < points.Count; i++)
                copy.Add(points[i]);
            route.Clear();
            route.AddRange(copy);
            Waypoint = 0;
        }

        public void Tick(float seconds, float metresPerSecond)
        {
            if (
                float.IsNaN(seconds)
                || float.IsInfinity(seconds)
                || seconds < 0
                || float.IsNaN(metresPerSecond)
                || float.IsInfinity(metresPerSecond)
                || metresPerSecond < 0
            )
                throw new ArgumentOutOfRangeException();
            float budget = seconds * metresPerSecond;
            while (Moving && budget > 0)
            {
                Vector2 target = route[Waypoint];
                float distance = Vector2.Distance(Position, target);
                float moved = Mathf.Min(distance, budget);
                Position = Vector2.MoveTowards(Position, target, moved);
                Travelled += moved;
                budget -= moved;
                if (distance > moved)
                    break;
                Waypoint++;
            }
        }
    }
}
