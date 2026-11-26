using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>A connected group of board cells that rose above the scanned environment and stayed there.</summary>
    public sealed class HeightChange
    {
        public Vector2 Ground;
        public float Rise,
            Seconds;
        public int Observations;
        public readonly List<Vector2Int> Cells = new List<Vector2Int>();
    }

    /// <summary>
    /// Change detection against the scanned room. Every depth frame gives each 10 cm board cell one height
    /// (median of its points). Before the game those heights form the environment (median of many
    /// frames, so momentary noise and passers-by do not stick). During the game a cell has changed only when
    /// most of its recent heights stay at least <see cref="Rise"/> above the environment for
    /// <see cref="PersistSeconds"/>. Cells never scanned have no reference: they are learned, never reported.
    /// </summary>
    public sealed class DepthHeightMap
    {
        public float Cell = .1f,
            Rise = .1f,
            PersistSeconds = 1f,
            WindowSeconds = 2.5f,
            MinimumFraction = .75f;
        public int MinimumPoints = 2,
            ReferenceFrames = 3,
            MinimumObservations = 5,
            MinimumCells = 3;
        public float MaximumReferenceSpread = .04f,
            MaximumObservationGap = .4f;
        const int Keep = 24;

        sealed class Data
        {
            public readonly float[] reference = new float[Keep];
            public int referenceCount,
                referenceCursor;
            public float environment;
            public readonly float[] live = new float[Keep];
            public readonly double[] liveTime = new double[Keep];
            public int liveCount,
                liveCursor;
            public bool consumed,
                stableReference;

            public bool Known(int frames) => referenceCount >= frames && stableReference;
        }

        readonly Dictionary<Vector2Int, Data> cells = new Dictionary<Vector2Int, Data>();
        readonly Dictionary<Vector2Int, List<float>> frame = new Dictionary<Vector2Int, List<float>>();
        readonly Stack<List<float>> spare = new Stack<List<float>>();
        readonly float[] scratch = new float[Keep];

        /// <summary>True before the game: every observation becomes environment.</summary>
        public bool Learning = true;
        public int KnownCells { get; private set; }

        public void Clear()
        {
            cells.Clear();
            KnownCells = 0;
            Learning = true;
        }

        public static Vector2Int Key(Vector2 ground, float cell) =>
            new Vector2Int(Mathf.FloorToInt(ground.x / cell), Mathf.FloorToInt(ground.y / cell));

        public Vector2 Centre(Vector2Int key) => new Vector2((key.x + .5f) * Cell, (key.y + .5f) * Cell);

        /// <summary>All reliable board points of one depth frame (x, height, z).</summary>
        public void ObserveFrame(IEnumerable<Vector3> points, double now)
        {
            foreach (var list in frame.Values)
            {
                list.Clear();
                spare.Push(list);
            }
            frame.Clear();
            foreach (var p in points)
            {
                if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z) || float.IsInfinity(p.y))
                    continue;
                var key = Key(new Vector2(p.x, p.z), Cell);
                if (!frame.TryGetValue(key, out var list))
                    frame[key] = list = spare.Count > 0 ? spare.Pop() : new List<float>();
                list.Add(p.y);
            }
            foreach (var pair in frame)
            {
                if (pair.Value.Count < MinimumPoints)
                    continue;
                pair.Value.Sort();
                float height = pair.Value[(pair.Value.Count - 1) / 2];
                if (!cells.TryGetValue(pair.Key, out var d))
                    cells[pair.Key] = d = new Data();
                // Unscanned cells keep learning during the game: something seen there for the first time is environment.
                if (Learning || !d.Known(ReferenceFrames))
                    AddReference(d, height);
                else
                {
                    int previous = (d.liveCursor + Keep - 1) % Keep;
                    // A low observation or a gap breaks persistence; old high samples must not bridge it.
                    if (
                        height - d.environment < Rise
                        || (d.liveCount > 0 && now - d.liveTime[previous] > MaximumObservationGap)
                    )
                        d.liveCount = d.liveCursor = 0;
                    d.live[d.liveCursor] = height;
                    d.liveTime[d.liveCursor] = now;
                    d.liveCursor = (d.liveCursor + 1) % Keep;
                    d.liveCount = Mathf.Min(d.liveCount + 1, Keep);
                }
            }
        }

        void AddReference(Data d, float height)
        {
            bool known = d.Known(ReferenceFrames);
            d.reference[d.referenceCursor] = height;
            d.referenceCursor = (d.referenceCursor + 1) % Keep;
            d.referenceCount = Mathf.Min(d.referenceCount + 1, Keep);
            Array.Copy(d.reference, scratch, d.referenceCount);
            Array.Sort(scratch, 0, d.referenceCount);
            d.environment = scratch[d.referenceCount / 2];
            d.stableReference =
                scratch[(d.referenceCount - 1) * 3 / 4] - scratch[(d.referenceCount - 1) / 4] <= MaximumReferenceSpread;
            if (!known && d.Known(ReferenceFrames))
                KnownCells++;
            else if (known && !d.Known(ReferenceFrames))
                KnownCells--;
        }

        /// <summary>How long and how consistently a cell has stood above the environment within the recent window.</summary>
        bool Changed(Data d, double now, out float rise, out float seconds, out int observations)
        {
            rise = seconds = 0;
            observations = 0;
            if (!d.Known(ReferenceFrames) || d.consumed)
                return false;
            if (d.liveCount == 0)
                return false;
            int latest = (d.liveCursor + Keep - 1) % Keep;
            // All cells in a registered footprint must still be supported by this depth frame.
            if (now - d.liveTime[latest] > .001 || d.live[latest] - d.environment < Rise)
                return false;
            double first = double.PositiveInfinity,
                last = double.NegativeInfinity;
            for (int i = 0; i < d.liveCount; i++)
                if (now - d.liveTime[i] <= WindowSeconds && d.live[i] - d.environment >= Rise)
                {
                    first = Math.Min(first, d.liveTime[i]);
                    last = Math.Max(last, d.liveTime[i]);
                }
            // Still raised now, raised long enough, and raised in most observations since it first rose.
            if (double.IsInfinity(first) || now - last > .6 || last - first < PersistSeconds)
                return false;
            int high = 0,
                n = 0;
            float sum = 0;
            for (int i = 0; i < d.liveCount; i++)
            {
                if (d.liveTime[i] < first)
                    continue;
                n++;
                float delta = d.live[i] - d.environment;
                if (delta >= Rise)
                {
                    high++;
                    sum += delta;
                }
            }
            observations = n;
            rise = sum / high;
            seconds = (float)(last - first);
            return n >= MinimumObservations && high >= n * MinimumFraction;
        }

        /// <summary>Groups of changed cells sharing edges, with at least MinimumCells cells.</summary>
        public List<HeightChange> FindChanges(double now)
        {
            var changed = new Dictionary<Vector2Int, (float rise, float seconds, int n)>();
            foreach (var pair in cells)
                if (Changed(pair.Value, now, out float rise, out float seconds, out int n))
                    changed[pair.Key] = (rise, seconds, n);
            var result = new List<HeightChange>();
            foreach (var group in Groups(new HashSet<Vector2Int>(changed.Keys)))
            {
                var change = new HeightChange { Seconds = float.PositiveInfinity };
                Vector2 sum = Vector2.zero;
                float rise = 0;
                foreach (var key in group)
                {
                    var info = changed[key];
                    change.Cells.Add(key);
                    sum += Centre(key);
                    rise += info.rise;
                    change.Seconds = Mathf.Min(change.Seconds, info.seconds);
                    change.Observations += info.n;
                }
                change.Ground = sum / group.Count;
                change.Rise = rise / group.Count;
                result.Add(change);
            }
            return result;
        }

        List<List<Vector2Int>> Groups(HashSet<Vector2Int> open)
        {
            var groups = new List<List<Vector2Int>>();
            var queue = new Queue<Vector2Int>();
            while (open.Count > 0)
            {
                var seed = default(Vector2Int);
                foreach (var k in open)
                {
                    seed = k;
                    break;
                }
                var group = new List<Vector2Int>();
                open.Remove(seed);
                queue.Enqueue(seed);
                while (queue.Count > 0)
                {
                    var k = queue.Dequeue();
                    group.Add(k);
                    for (int x = -1; x <= 1; x++)
                    for (int z = -1; z <= 1; z++)
                    {
                        if (Math.Abs(x) + Math.Abs(z) != 1)
                            continue;
                        var n = k + new Vector2Int(x, z);
                        if (open.Remove(n))
                            queue.Enqueue(n);
                    }
                }
                if (group.Count >= MinimumCells)
                    groups.Add(group);
            }
            return groups;
        }

        /// <summary>Stops a reported change (and its rim) from being reported again this round.</summary>
        public void Consume(HeightChange change, int margin = 1)
        {
            foreach (var c in change.Cells)
                for (int x = -margin; x <= margin; x++)
                for (int z = -margin; z <= margin; z++)
                    if (cells.TryGetValue(c + new Vector2Int(x, z), out var d))
                        d.consumed = true;
        }

        /// <summary>
        /// Between rounds: whatever stands on the floor now (objects placed last round) becomes the environment.
        /// </summary>
        public int CommitEnvironment(double now)
        {
            int updated = 0;
            foreach (var d in cells.Values)
            {
                int n = 0;
                for (int i = 0; i < d.liveCount; i++)
                    if (now - d.liveTime[i] <= WindowSeconds * 4)
                        scratch[n++] = d.live[i];
                if (n >= MinimumObservations)
                {
                    Array.Sort(scratch, 0, n);
                    float current = scratch[n / 2];
                    if (Mathf.Abs(current - d.environment) >= Rise)
                    {
                        for (int i = 0; i < Keep; i++)
                            d.reference[i] = current;
                        d.referenceCount = Keep;
                        d.environment = current;
                        d.stableReference = true;
                        updated++;
                    }
                }
                d.liveCount = d.liveCursor = 0;
                d.consumed = false;
            }
            return updated;
        }

        /// <summary>Scanned cells whose environment is itself raised (furniture), grouped for display.</summary>
        public List<HeightChange> Environment(float minimumHeight)
        {
            var raised = new HashSet<Vector2Int>();
            foreach (var pair in cells)
                if (pair.Value.Known(ReferenceFrames) && pair.Value.environment >= minimumHeight)
                    raised.Add(pair.Key);
            var result = new List<HeightChange>();
            foreach (var group in Groups(raised))
            {
                var item = new HeightChange();
                Vector2 sum = Vector2.zero;
                foreach (var key in group)
                {
                    item.Cells.Add(key);
                    sum += Centre(key);
                    item.Rise = Mathf.Max(item.Rise, cells[key].environment);
                }
                item.Ground = sum / group.Count;
                result.Add(item);
            }
            return result;
        }

        public bool IsKnown(Vector2 ground) =>
            cells.TryGetValue(Key(ground, Cell), out var d) && d.Known(ReferenceFrames);
    }
}
