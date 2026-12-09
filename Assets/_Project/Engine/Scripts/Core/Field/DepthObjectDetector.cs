using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    public sealed class DepthCandidate
    {
        public int Id,
            Samples,
            Hits;
        public Vector2 Ground;
        public float Height,
            Width;
        public double LastSeen,
            FirstSeen;
        public int RequiredHits = 3;

        /// <summary>Cluster bins (board cells) from the latest observation; compared against the pre-game baseline.</summary>
        public readonly List<Vector2Int> Cells = new List<Vector2Int>();
        public bool Stable => Hits >= RequiredHits;
    }

    /// <summary>Board-space geometry only. Candidates are observations, never game obstacles.</summary>
    public sealed class DepthObjectDetector
    {
        public float Cell = .1f,
            MaximumHeight = 1.2f,
            MaximumWidth = .8f;
        public float MatchDistance = .25f,
            HitGap = .4f,
            ExpirySeconds = .75f;
        public int MinimumSamples = 5,
            StableFrames = 3,
            MaximumCandidates = 24;
        readonly Dictionary<Vector2Int, List<Vector3>> bins = new Dictionary<Vector2Int, List<Vector3>>();
        readonly List<DepthCandidate> candidates = new List<DepthCandidate>();
        readonly HashSet<int> matched = new HashSet<int>();
        readonly List<Vector2Int> footprint = new List<Vector2Int>();
        int nextId;
        double lastTimestamp = double.NegativeInfinity;
        public IReadOnlyList<DepthCandidate> Candidates => candidates;

        public void Clear()
        {
            candidates.Clear();
            bins.Clear();
            lastTimestamp = double.NegativeInfinity;
        }

        public void Expire(double now) => candidates.RemoveAll(c => now - c.LastSeen > ExpirySeconds);

        public bool Observe(IReadOnlyList<Vector3> points, float minimumHeight, double timestamp, double now)
        {
            Expire(now);
            if (double.IsNaN(timestamp) || double.IsInfinity(timestamp) || timestamp <= lastTimestamp)
                return false;
            lastTimestamp = timestamp;
            bins.Clear();
            matched.Clear();
            foreach (var p in points)
            {
                if (!Finite(p) || p.y < minimumHeight || p.y > MaximumHeight)
                    continue;
                var key = Key(p, Cell);
                if (!bins.TryGetValue(key, out var list))
                    bins[key] = list = new List<Vector3>();
                list.Add(p);
            }
            var pending = new Queue<Vector2Int>();
            var keys = new List<Vector2Int>(bins.Keys);
            foreach (var key in keys)
            {
                if (!bins.ContainsKey(key))
                    continue;
                int count = 0;
                Vector3 sum = Vector3.zero;
                footprint.Clear();
                Vector3 min = Vector3.one * float.PositiveInfinity,
                    max = Vector3.one * float.NegativeInfinity;
                pending.Enqueue(key);
                while (pending.Count > 0)
                {
                    var k = pending.Dequeue();
                    if (!bins.TryGetValue(k, out var samples))
                        continue;
                    bins.Remove(k);
                    footprint.Add(k);
                    foreach (var p in samples)
                    {
                        count++;
                        sum += p;
                        min = Vector3.Min(min, p);
                        max = Vector3.Max(max, p);
                    }
                    for (int x = -1; x <= 1; x++)
                    for (int z = -1; z <= 1; z++)
                        if (x != 0 || z != 0)
                        {
                            var n = k + new Vector2Int(x, z);
                            if (bins.ContainsKey(n))
                                pending.Enqueue(n);
                        }
                }
                // Broad surfaces (e.g. walls) are not small-object candidates. This is not semantic recognition.
                float width = Mathf.Max(max.x - min.x, max.z - min.z);
                if (count < MinimumSamples || width > MaximumWidth)
                    continue;
                var ground = new Vector2(sum.x / count, sum.z / count);
                DepthCandidate match = null;
                float distance = MatchDistance;
                foreach (var c in candidates)
                {
                    float d = Vector2.Distance(c.Ground, ground);
                    if (!matched.Contains(c.Id) && d < distance)
                    {
                        match = c;
                        distance = d;
                    }
                }
                if (match == null)
                {
                    if (candidates.Count >= MaximumCandidates)
                        continue;
                    match = new DepthCandidate { Id = ++nextId, FirstSeen = now };
                    candidates.Add(match);
                }
                match.RequiredHits = StableFrames;
                match.Hits = now - match.LastSeen > HitGap ? 1 : match.Hits + 1;
                match.Ground = ground;
                match.Height = max.y;
                match.Width = width;
                match.Samples = count;
                match.LastSeen = now;
                match.Cells.Clear();
                match.Cells.AddRange(footprint);
                matched.Add(match.Id);
            }
            foreach (var c in candidates)
                if (!matched.Contains(c.Id))
                    c.Hits = 0;
            return true;
        }

        public static Vector2Int Key(Vector3 p, float cell) =>
            new Vector2Int(Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.z / cell));

        public static bool Finite(Vector3 p) =>
            !(
                float.IsNaN(p.x)
                || float.IsNaN(p.y)
                || float.IsNaN(p.z)
                || float.IsInfinity(p.x)
                || float.IsInfinity(p.y)
                || float.IsInfinity(p.z)
            );

        // Exactly the row-vector multiply used by the ARCore background shader, including its orientation/crop.
        public static Vector2 ImageUv(Matrix4x4 display, Vector2 viewport) =>
            new Vector2(
                viewport.x * display.m00 + viewport.y * display.m10 + display.m20,
                viewport.x * display.m01 + viewport.y * display.m11 + display.m21
            );

        // Depth is camera-axis Z, not distance along a normalized ray. Unity view space points forward along -Z.
        public static Vector3 CameraPoint(Matrix4x4 inverseProjection, Vector2 viewport, float depth)
        {
            Vector4 h = inverseProjection * new Vector4(viewport.x * 2 - 1, viewport.y * 2 - 1, 1, 1);
            Vector3 direction = new Vector3(h.x, h.y, -h.z);
            return direction * (depth / direction.z);
        }
    }
}
