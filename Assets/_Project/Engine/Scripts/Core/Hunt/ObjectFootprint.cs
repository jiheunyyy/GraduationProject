using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>
    /// Floor outline of a real object the player aimed at: raised depth points (board x, height, z) near the aim,
    /// joined into one cluster, projected to the floor and wrapped in a rounded box along the object. Display only; the game rules
    /// keep treating the object as a circle around the returned centre.
    /// </summary>
    public static class ObjectFootprint
    {
        /// <summary>Oriented rectangle on the floor: centre, unit axes and half sizes along them.</summary>
        public struct Box
        {
            public Vector2 Centre,
                U,
                V;
            public float HalfA,
                HalfB;

            public bool Contains(Vector2 p, float margin = 0)
            {
                var d = p - Centre;
                return Mathf.Abs(Vector2.Dot(d, U)) <= HalfA + margin && Mathf.Abs(Vector2.Dot(d, V)) <= HalfB + margin;
            }
        }

        /// <param name="points">Depth points near the aim, including floor points (board x, height, z).</param>
        /// <param name="minimumHeight">Height above the locally measured floor that counts as the object.</param>
        /// <param name="colored">Optional depth points with their camera colour: refine the box edges by colour.</param>
        public static Vector2[] Outline(
            IReadOnlyList<Vector3> points,
            Vector2 aim,
            float searchRadius,
            float minimumHeight,
            float link = .08f,
            int minimumPoints = 4,
            IReadOnlyList<(Vector3 point, Color color)> colored = null
        )
        {
            var area = new List<Vector3>();
            foreach (var p in points)
                if ((new Vector2(p.x, p.z) - aim).sqrMagnitude <= searchRadius * searchRadius)
                    area.Add(p);
            if (area.Count < minimumPoints)
                return null;
            // Local floor: a low percentile of the heights around the aim, so a slightly misplaced board or depth
            // noise on the floor is not mistaken for the object.
            var heights = new List<float>(area.Count);
            foreach (var p in area)
                heights.Add(p.y);
            heights.Sort();
            float floor = Mathf.Clamp(heights[(int)(heights.Count * .15f)], -.1f, .1f);
            var near = new List<Vector2>();
            foreach (var p in area)
                if (p.y >= floor + minimumHeight)
                    near.Add(new Vector2(p.x, p.z));
            if (near.Count < minimumPoints)
                return null;
            // Grow one cluster from the raised point nearest the aim, so a neighbouring object is not merged in.
            int seed = 0;
            for (int i = 1; i < near.Count; i++)
                if ((near[i] - aim).sqrMagnitude < (near[seed] - aim).sqrMagnitude)
                    seed = i;
            var cluster = new List<Vector2>();
            var used = new bool[near.Count];
            var open = new Queue<int>();
            used[seed] = true;
            open.Enqueue(seed);
            while (open.Count > 0)
            {
                var p = near[open.Dequeue()];
                cluster.Add(p);
                for (int i = 0; i < near.Count; i++)
                    if (!used[i] && (near[i] - p).sqrMagnitude <= link * link)
                    {
                        used[i] = true;
                        open.Enqueue(i);
                    }
            }
            if (cluster.Count < minimumPoints)
                return null;
            var box = FitBox(cluster);
            if (colored != null)
                box = RefineByColor(box, colored, floor, minimumHeight);
            return RoundedOutline(box);
        }

        static float Percentile(List<float> sorted, float q) =>
            sorted[Mathf.Clamp(Mathf.RoundToInt((sorted.Count - 1) * q), 0, sorted.Count - 1)];

        /// <summary>
        /// Everyday objects (bags, boxes, chairs) are mostly rectangular: fit a rectangle along the main direction
        /// of the points, sized by the 5th-95th percentile on each axis so a few stray points do not inflate it.
        /// </summary>
        public static Box FitBox(List<Vector2> cluster)
        {
            Vector2 mean = Vector2.zero;
            foreach (var p in cluster)
                mean += p;
            mean /= cluster.Count;
            float xx = 0,
                xz = 0,
                zz = 0;
            foreach (var p in cluster)
            {
                var d = p - mean;
                xx += d.x * d.x;
                xz += d.x * d.y;
                zz += d.y * d.y;
            }
            float angle = .5f * Mathf.Atan2(2 * xz, xx - zz);
            var u = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            var v = new Vector2(-u.y, u.x);
            return Extent(cluster, mean, u, v);
        }

        static Box Extent(List<Vector2> points, Vector2 origin, Vector2 u, Vector2 v)
        {
            var a = new List<float>(points.Count);
            var b = new List<float>(points.Count);
            foreach (var p in points)
            {
                var d = p - origin;
                a.Add(Vector2.Dot(d, u));
                b.Add(Vector2.Dot(d, v));
            }
            a.Sort();
            b.Sort();
            float a0 = Percentile(a, .05f),
                a1 = Percentile(a, .95f),
                b0 = Percentile(b, .05f),
                b1 = Percentile(b, .95f);
            // Depth points sit a few centimetres apart: keep a minimum size so a small object still shows.
            const float minimumHalf = .03f;
            return new Box
            {
                Centre = origin + u * ((a0 + a1) * .5f) + v * ((b0 + b1) * .5f),
                U = u,
                V = v,
                HalfA = Mathf.Max(minimumHalf, (a1 - a0) * .5f),
                HalfB = Mathf.Max(minimumHalf, (b1 - b0) * .5f),
            };
        }

        /// <summary>
        /// Colour refinement within the margin of the depth box. Positions still come from depth; colour only decides
        /// whether a point near the edge is object or floor, which also recovers low drooping edges below the height
        /// threshold. Without a clear colour difference between object and floor the depth box is kept.
        /// </summary>
        public static Box RefineByColor(
            Box box,
            IReadOnlyList<(Vector3 point, Color color)> colored,
            float floor,
            float minimumHeight,
            float margin = .1f,
            float minimumContrast = .12f
        )
        {
            Vector3 objectSum = Vector3.zero,
                floorSum = Vector3.zero;
            int objectCount = 0,
                floorCount = 0;
            var core = box;
            core.HalfA *= .6f;
            core.HalfB *= .6f;
            foreach (var (p, c) in colored)
            {
                var g = new Vector2(p.x, p.z);
                if (p.y >= floor + minimumHeight && core.Contains(g))
                {
                    objectSum += new Vector3(c.r, c.g, c.b);
                    objectCount++;
                }
                else if (p.y < floor + .03f && !box.Contains(g, .05f) && box.Contains(g, .2f))
                {
                    floorSum += new Vector3(c.r, c.g, c.b);
                    floorCount++;
                }
            }
            if (objectCount < 8 || floorCount < 8)
                return box;
            Vector3 objectColor = objectSum / objectCount,
                floorColor = floorSum / floorCount;
            if (Vector3.Distance(objectColor, floorColor) < minimumContrast)
                return box;
            var members = new List<Vector2>();
            foreach (var (p, c) in colored)
            {
                var g = new Vector2(p.x, p.z);
                if (!box.Contains(g, margin))
                    continue;
                var rgb = new Vector3(c.r, c.g, c.b);
                if (Vector3.Distance(rgb, objectColor) < Vector3.Distance(rgb, floorColor) * .7f)
                    members.Add(g);
            }
            if (members.Count < 8)
                return box;
            var refined = Extent(members, box.Centre, box.U, box.V);
            // Colour moves each edge by at most the margin from where depth put it.
            refined.HalfA = Mathf.Clamp(refined.HalfA, box.HalfA - margin, box.HalfA + margin);
            refined.HalfB = Mathf.Clamp(refined.HalfB, box.HalfB - margin, box.HalfB + margin);
            var shift = refined.Centre - box.Centre;
            refined.Centre =
                box.Centre
                + box.U * Mathf.Clamp(Vector2.Dot(shift, box.U), -margin, margin)
                + box.V * Mathf.Clamp(Vector2.Dot(shift, box.V), -margin, margin);
            return refined;
        }

        /// <summary>Rounded-corner polygon of a box (corner radius 30% of the shorter half size).</summary>
        public static Vector2[] RoundedOutline(Box box)
        {
            float radius = Mathf.Min(box.HalfA, box.HalfB) * .3f;
            var result = new List<Vector2>();
            var corners = new[] { new Vector2(1, 1), new Vector2(-1, 1), new Vector2(-1, -1), new Vector2(1, -1) };
            for (int c = 0; c < 4; c++)
            {
                var corner = new Vector2(corners[c].x * (box.HalfA - radius), corners[c].y * (box.HalfB - radius));
                for (int i = 0; i <= 4; i++)
                {
                    float t = (c * 90f + i * 22.5f) * Mathf.Deg2Rad;
                    var local = corner + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * radius;
                    result.Add(box.Centre + box.U * local.x + box.V * local.y);
                }
            }
            return result.ToArray();
        }

        public static Vector2 Centre(Vector2[] outline)
        {
            Vector2 sum = Vector2.zero;
            foreach (var p in outline)
                sum += p;
            return sum / outline.Length;
        }

        // Andrew's monotone chain, counter-clockwise, collinear points removed.
        public static Vector2[] Hull(List<Vector2> points)
        {
            var sorted = new List<Vector2>(points);
            sorted.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            if (sorted.Count < 3)
                return sorted.ToArray();
            var hull = new Vector2[sorted.Count * 2];
            int k = 0;
            for (int i = 0; i < sorted.Count; i++)
            {
                while (k >= 2 && Cross(hull[k - 2], hull[k - 1], sorted[i]) <= 0)
                    k--;
                hull[k++] = sorted[i];
            }
            for (int i = sorted.Count - 2, lower = k + 1; i >= 0; i--)
            {
                while (k >= lower && Cross(hull[k - 2], hull[k - 1], sorted[i]) <= 0)
                    k--;
                hull[k++] = sorted[i];
            }
            var result = new Vector2[k - 1];
            System.Array.Copy(hull, result, k - 1);
            return result;
        }

        static float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
    }
}
