using System.Collections.Generic;
using UnityEngine;

namespace MoleHunt.Prototype.Core
{
    /// <summary>Immutable, displayed centreline graph. Runtime routes never leave these segments.</summary>
    public sealed class TunnelNetwork
    {
        public readonly struct Edge
        {
            public readonly Vector2 A, B;
            internal readonly int From, To;
            internal Edge(int from, int to, List<Vector2> nodes)
            { From = from; To = to; A = nodes[from]; B = nodes[to]; }
        }
        readonly List<Vector2> nodes = new List<Vector2>();
        readonly List<Edge> edges = new List<Edge>();
        public IReadOnlyList<Edge> Edges => edges.AsReadOnly();
        const float Tolerance = .001f;
        int Node(Vector2 point)
        {
            for (int i = 0; i < nodes.Count; i++) if ((nodes[i] - point).sqrMagnitude < Tolerance * Tolerance) return i;
            nodes.Add(point); return nodes.Count - 1;
        }
        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
        static bool On(Vector2 p, Vector2 a, Vector2 b) => HuntNavigation.DistanceToSegment(p, a, b) < Tolerance;
        public bool Contains(Vector2 p)
        { foreach (var e in edges) if (On(p, e.A, e.B)) return true; return false; }

        // Only degree-two corners are rounded for display. Junctions and actual movement nodes stay fixed.
        public List<Vector2> DisplayPoints(Edge edge)
        {
            List<Vector2> End(int node, int toward)
            {
                int degree = 0, other = -1;
                foreach (var e in edges)
                {
                    int neighbour = e.From == node ? e.To : e.To == node ? e.From : -1;
                    if (neighbour < 0) continue;
                    degree++; if (neighbour != toward) other = neighbour;
                }
                if (degree != 2 || other < 0) return new List<Vector2> { nodes[node] };
                Vector2 centre = nodes[node];
                float radius = Mathf.Min(.02f, Vector2.Distance(centre, nodes[other]) * .25f,
                    Vector2.Distance(centre, nodes[toward]) * .25f);
                Vector2 a = Vector2.MoveTowards(centre, nodes[other], radius);
                Vector2 b = Vector2.MoveTowards(centre, nodes[toward], radius);
                var result = new List<Vector2>();
                for (int i = 0; i <= 3; i++)
                {
                    float t = .5f + i / 6f;
                    result.Add((1 - t) * (1 - t) * a + 2 * (1 - t) * t * centre + t * t * b);
                }
                return result;
            }
            var points = End(edge.From, edge.To);
            var finish = End(edge.To, edge.From); finish.Reverse(); points.AddRange(finish);
            return points;
        }

        public static TunnelNetwork Build(HuntNavigation floor)
        {
            var network = new TunnelNetwork();
            var raw = new List<(Vector2 a, Vector2 b)>();
            // Pair routes give a connected backbone and alternate branches. Shared sections are deduplicated below.
            for (int a = 0; a < floor.Holes.Count; a++) for (int b = a + 1; b < floor.Holes.Count; b++)
            {
                var path = floor.Find(floor.Holes[a], b, gridSteps: true);
                if (path == null) continue;
                for (int i = 1; i < path.Points.Count; i++)
                {
                    var p = path.Points[i - 1]; var q = path.Points[i];
                    if ((p - q).sqrMagnitude < Tolerance * Tolerance) continue;
                    raw.Add((p, q)); network.Node(p); network.Node(q);
                }
            }
            // True intersections become shared graph nodes; collinear overlaps are split at their endpoints.
            for (int i = 0; i < raw.Count; i++) for (int j = i + 1; j < raw.Count; j++)
            {
                var a = raw[i]; var b = raw[j]; var u = a.b - a.a; var v = b.b - b.a;
                float d = Cross(u, v);
                if (Mathf.Abs(d) < .000001f) continue;
                float t = Cross(b.a - a.a, v) / d, s = Cross(b.a - a.a, u) / d;
                if (t >= 0 && t <= 1 && s >= 0 && s <= 1) network.Node(a.a + t * u);
            }
            var used = new HashSet<(int, int)>();
            foreach (var segment in raw)
            {
                var along = new List<int>();
                for (int i = 0; i < network.nodes.Count; i++)
                    if (On(network.nodes[i], segment.a, segment.b)) along.Add(i);
                along.Sort((a, b) => (network.nodes[a] - segment.a).sqrMagnitude.CompareTo((network.nodes[b] - segment.a).sqrMagnitude));
                for (int i = 1; i < along.Count; i++)
                {
                    int a = along[i - 1], b = along[i];
                    if (used.Add((Mathf.Min(a, b), Mathf.Max(a, b)))) network.edges.Add(new Edge(a, b, network.nodes));
                }
            }
            return network;
        }

        public HuntPath Find(HuntNavigation nav, Vector2 from, int target, PathSafety safety)
        {
            if (!Contains(from)) return null;
            int count = nodes.Count, source = count, goal = -1, departure = -1;
            for (int i = 0; i < count; i++) if ((nodes[i] - nav.Holes[target]).sqrMagnitude < Tolerance * Tolerance) goal = i;
            if (goal < 0) return null;
            // SegmentClear determines the actual departure exception using the hole footprint.
            for (int i = 0; i < nav.Holes.Count; i++)
                if (i != target && (from - nav.Holes[i]).sqrMagnitude < (from - nav.Holes[target]).sqrMagnitude
                    && (departure < 0 || (from - nav.Holes[i]).sqrMagnitude < (from - nav.Holes[departure]).sqrMagnitude)) departure = i;
            var distance = new float[count + 1]; var parent = new int[count + 1]; var closed = new bool[count + 1];
            for (int i = 0; i <= count; i++) { distance[i] = float.PositiveInfinity; parent[i] = -1; }
            distance[source] = 0;
            void Relax(int a, int b, Vector2 p, Vector2 q)
            {
                if (closed[b] || !nav.SegmentClear(p, q, target, departure, safety)) return;
                float next = distance[a] + Vector2.Distance(p, q);
                if (next < distance[b]) { distance[b] = next; parent[b] = a; }
            }
            for (int step = 0; step <= count; step++)
            {
                int current = -1;
                for (int i = 0; i <= count; i++)
                    if (!closed[i] && !float.IsPositiveInfinity(distance[i]) && (current < 0 || distance[i] < distance[current])) current = i;
                if (current < 0) break;
                if (current == goal)
                {
                    var route = new List<Vector2>();
                    for (int at = goal; at >= 0; at = parent[at]) route.Add(at == source ? from : nodes[at]);
                    route.Reverse(); return new HuntPath(target, route, safety);
                }
                closed[current] = true;
                foreach (var e in edges)
                {
                    if (current == source && On(from, e.A, e.B))
                    { Relax(source, e.From, from, e.A); Relax(source, e.To, from, e.B); }
                    else if (current == e.From) Relax(current, e.To, e.A, e.B);
                    else if (current == e.To) Relax(current, e.From, e.B, e.A);
                }
            }
            return null;
        }
    }
}
