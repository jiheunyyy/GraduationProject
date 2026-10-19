using System.Collections.Generic;
using UnityEngine;

namespace MoleHunt.Prototype.Core
{
    /// <summary>
    /// Floor outline of a real object the player aimed at: raised depth points (board x, height, z) near the aim,
    /// joined into one cluster, projected to the floor and wrapped in a convex hull. Display only; the game rules
    /// keep treating the object as a circle around the returned centre.
    /// </summary>
    public static class ObjectFootprint
    {
        public static Vector2[] Outline(IReadOnlyList<Vector3> points, Vector2 aim, float searchRadius, float minimumHeight,
            float link = .08f, int minimumPoints = 4)
        {
            var near = new List<Vector2>();
            foreach (var p in points)
            {
                var g = new Vector2(p.x, p.z);
                if (p.y >= minimumHeight && (g - aim).sqrMagnitude <= searchRadius * searchRadius) near.Add(g);
            }
            if (near.Count < minimumPoints) return null;
            // Grow one cluster from the raised point nearest the aim, so a neighbouring object is not merged in.
            int seed = 0;
            for (int i = 1; i < near.Count; i++) if ((near[i] - aim).sqrMagnitude < (near[seed] - aim).sqrMagnitude) seed = i;
            var cluster = new List<Vector2>(); var used = new bool[near.Count]; var open = new Queue<int>();
            used[seed] = true; open.Enqueue(seed);
            while (open.Count > 0)
            {
                var p = near[open.Dequeue()]; cluster.Add(p);
                for (int i = 0; i < near.Count; i++)
                    if (!used[i] && (near[i] - p).sqrMagnitude <= link * link) { used[i] = true; open.Enqueue(i); }
            }
            if (cluster.Count < minimumPoints) return null;
            var hull = Hull(cluster);
            return hull.Length >= 3 ? hull : null;
        }

        public static Vector2 Centre(Vector2[] outline)
        {
            Vector2 sum = Vector2.zero;
            foreach (var p in outline) sum += p;
            return sum / outline.Length;
        }

        // Andrew's monotone chain, counter-clockwise, collinear points removed.
        public static Vector2[] Hull(List<Vector2> points)
        {
            var sorted = new List<Vector2>(points);
            sorted.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            if (sorted.Count < 3) return sorted.ToArray();
            var hull = new Vector2[sorted.Count * 2]; int k = 0;
            for (int i = 0; i < sorted.Count; i++)
            {
                while (k >= 2 && Cross(hull[k - 2], hull[k - 1], sorted[i]) <= 0) k--;
                hull[k++] = sorted[i];
            }
            for (int i = sorted.Count - 2, lower = k + 1; i >= 0; i--)
            {
                while (k >= lower && Cross(hull[k - 2], hull[k - 1], sorted[i]) <= 0) k--;
                hull[k++] = sorted[i];
            }
            var result = new Vector2[k - 1];
            System.Array.Copy(hull, result, k - 1);
            return result;
        }
        static float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
    }
}
