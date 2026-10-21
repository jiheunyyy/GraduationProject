using System.Collections.Generic;
using UnityEngine;

namespace MoleHunt.Prototype.Core
{
    /// <summary>
    /// Floor outline of a real object the player aimed at: raised depth points (board x, height, z) near the aim,
    /// joined into one cluster, projected to the floor and wrapped in a rounded box along the object. Display only; the game rules
    /// keep treating the object as a circle around the returned centre.
    /// </summary>
    public static class ObjectFootprint
    {
        /// <param name="points">Depth points near the aim, including floor points (board x, height, z).</param>
        /// <param name="minimumHeight">Height above the locally measured floor that counts as the object.</param>
        public static Vector2[] Outline(IReadOnlyList<Vector3> points, Vector2 aim, float searchRadius, float minimumHeight,
            float link = .08f, int minimumPoints = 4)
        {
            var area = new List<Vector3>();
            foreach (var p in points)
                if ((new Vector2(p.x, p.z) - aim).sqrMagnitude <= searchRadius * searchRadius) area.Add(p);
            if (area.Count < minimumPoints) return null;
            // Local floor: a low percentile of the heights around the aim, so a slightly misplaced board or depth
            // noise on the floor is not mistaken for the object.
            var heights = new List<float>(area.Count);
            foreach (var p in area) heights.Add(p.y);
            heights.Sort();
            float floor = Mathf.Clamp(heights[(int)(heights.Count * .15f)], -.1f, .1f);
            var near = new List<Vector2>();
            foreach (var p in area) if (p.y >= floor + minimumHeight) near.Add(new Vector2(p.x, p.z));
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
            return RoundedBox(cluster);
        }

        /// <summary>
        /// Everyday objects (bags, boxes, chairs) are mostly rectangular: fit a rectangle along the points' main
        /// direction, sized by the 5th-95th percentile on each axis so a few stray points do not inflate it, with
        /// rounded corners.
        /// </summary>
        public static Vector2[] RoundedBox(List<Vector2> cluster)
        {
            Vector2 mean = Vector2.zero;
            foreach (var p in cluster) mean += p;
            mean /= cluster.Count;
            float xx = 0, xz = 0, zz = 0;
            foreach (var p in cluster) { var d = p - mean; xx += d.x * d.x; xz += d.x * d.y; zz += d.y * d.y; }
            float angle = .5f * Mathf.Atan2(2 * xz, xx - zz);
            var u = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)); var v = new Vector2(-u.y, u.x);
            var a = new List<float>(cluster.Count); var b = new List<float>(cluster.Count);
            foreach (var p in cluster) { var d = p - mean; a.Add(Vector2.Dot(d, u)); b.Add(Vector2.Dot(d, v)); }
            a.Sort(); b.Sort();
            float Percentile(List<float> s, float q) => s[Mathf.Clamp(Mathf.RoundToInt((s.Count - 1) * q), 0, s.Count - 1)];
            float a0 = Percentile(a, .05f), a1 = Percentile(a, .95f), b0 = Percentile(b, .05f), b1 = Percentile(b, .95f);
            // Depth points sit a few centimetres apart: keep a minimum size so a small object still shows.
            const float minimumHalf = .03f;
            Vector2 centre = mean + u * ((a0 + a1) * .5f) + v * ((b0 + b1) * .5f);
            float halfA = Mathf.Max(minimumHalf, (a1 - a0) * .5f), halfB = Mathf.Max(minimumHalf, (b1 - b0) * .5f);
            float radius = Mathf.Min(halfA, halfB) * .3f;
            var result = new List<Vector2>();
            var corners = new[] { new Vector2(1, 1), new Vector2(-1, 1), new Vector2(-1, -1), new Vector2(1, -1) };
            for (int c = 0; c < 4; c++)
            {
                var corner = new Vector2(corners[c].x * (halfA - radius), corners[c].y * (halfB - radius));
                float start = c * 90f;
                for (int i = 0; i <= 4; i++)
                {
                    float t = (start + i * 22.5f) * Mathf.Deg2Rad;
                    var local = corner + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * radius;
                    result.Add(centre + u * local.x + v * local.y);
                }
            }
            return result.ToArray();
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
