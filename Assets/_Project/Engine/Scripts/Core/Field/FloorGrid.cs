using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    public enum FloorMaterial
    {
        Water,
        Wood,
        Grass,
        Earth,
        Sand,
        Stone,
    }

    /// <summary>Where a cell's gameplay material (FloorCell.Material) came from.</summary>
    public enum MaterialSource
    {
        /// <summary>No direct classification and nothing to borrow from: Material is the Earth fallback.</summary>
        Unknown,

        /// <summary>Material equals the cell's own confirmed classification.</summary>
        Direct,

        /// <summary>Material was filled from nearby direct classifications.</summary>
        Interpolated,
    }

    public readonly struct FloorCell
    {
        public readonly bool Observed;
        public readonly bool Walkable;
        public readonly Color Color;
        public readonly float Height;
        public readonly float ObservationConfidence;

        /// <summary>Colour-patch uniformity of the recorded sample (1 = flat colour). Not a classification confidence.</summary>
        public readonly float ColorConfidence;

        /// <summary>Gameplay material (sound, display). Always has a value; Earth when nothing is known.</summary>
        public readonly FloorMaterial Material;

        /// <summary>The cell's own confirmed classification from the vote window, or null when none was confirmed.</summary>
        public readonly FloorMaterial? DirectMaterial;
        public readonly float DirectConfidence;
        public readonly MaterialSource Source;

        public FloorCell(
            bool observed,
            bool walkable,
            Color color,
            float height,
            float observationConfidence,
            float colorConfidence,
            FloorMaterial material
        )
            : this(
                observed,
                walkable,
                color,
                height,
                observationConfidence,
                colorConfidence,
                observed ? material : FloorMaterial.Earth,
                observed ? material : (FloorMaterial?)null,
                observed ? 1 : 0,
                observed ? MaterialSource.Direct : MaterialSource.Unknown
            ) { }

        public FloorCell(
            bool observed,
            bool walkable,
            Color color,
            float height,
            float observationConfidence,
            float colorConfidence,
            FloorMaterial material,
            FloorMaterial? directMaterial,
            float directConfidence,
            MaterialSource source
        )
        {
            Observed = observed;
            Walkable = walkable;
            Color = color;
            Height = height;
            ObservationConfidence = observationConfidence;
            ColorConfidence = colorConfidence;
            Material = material;
            DirectMaterial = observed ? directMaterial : null;
            DirectConfidence = observed && directMaterial.HasValue ? directConfidence : 0;
            Source =
                !observed && !(walkable && source == MaterialSource.Interpolated) ? MaterialSource.Unknown : source;
        }

        public FloorCell WithWalkable() =>
            new FloorCell(
                Observed,
                true,
                Color,
                Height,
                ObservationConfidence,
                ColorConfidence,
                Material,
                DirectMaterial,
                DirectConfidence,
                Source
            );

        /// <summary>Same observation with a different gameplay material (smoothing); the direct classification is kept.</summary>
        public FloorCell WithMaterial(FloorMaterial material, MaterialSource source) =>
            new FloorCell(
                Observed,
                Walkable,
                Color,
                Height,
                ObservationConfidence,
                ColorConfidence,
                material,
                DirectMaterial,
                DirectConfidence,
                source
            );

        public FloorCell WithDirect(FloorMaterial? direct, float confidence) =>
            new FloorCell(
                Observed,
                Walkable,
                Color,
                Height,
                ObservationConfidence,
                ColorConfidence,
                direct ?? FloorMaterial.Earth,
                direct,
                confidence,
                direct.HasValue ? MaterialSource.Direct : MaterialSource.Unknown
            );
    }

    /// <summary>Confirmation thresholds of the per-cell material vote (plan stage 2).</summary>
    public readonly struct MaterialVoteRule
    {
        public readonly int Window,
            MinimumVotes;
        public readonly float TopShare,
            Margin,
            MinimumWeight;

        public MaterialVoteRule(int window, int minimumVotes, float topShare, float margin, float minimumWeight)
        {
            Window = Mathf.Max(1, window);
            MinimumVotes = Mathf.Max(1, minimumVotes);
            TopShare = topShare;
            Margin = margin;
            MinimumWeight = minimumWeight;
        }

        public static MaterialVoteRule Default => new MaterialVoteRule(8, 3, .6f, .2f, 1f);
    }

    /// <summary>
    /// How a cell's colour vote stands. NoVote: the cell was seen but no reading of it could vote (a busy pattern,
    /// too dark, blown out). FewVotes: fewer readings than a decision needs. Weak: enough readings, but so unsure
    /// that their weights do not add up. Split: the readings disagree (no clear leader, or too close a runner-up).
    /// </summary>
    public enum VoteOutcome
    {
        Decided,
        NoVote,
        FewVotes,
        Weak,
        Split,
    }

    /// <summary>
    /// Ring buffer of the last N (material, confidence) votes of one cell. The window makes early misreads fall out
    /// instead of hardening; confirmation needs enough votes, a clear leader and a clear gap to the runner-up.
    /// </summary>
    public sealed class MaterialVotes
    {
        static readonly int MaterialCount = FloorMaterials.Count;
        readonly FloorMaterial[] materials;
        readonly float[] weights;
        int next,
            count;

        public MaterialVotes(int window)
        {
            materials = new FloorMaterial[window];
            weights = new float[window];
        }

        public int Count => count;

        public void Add(FloorMaterial material, float weight)
        {
            materials[next] = material;
            weights[next] = Mathf.Max(0, weight);
            next = (next + 1) % materials.Length;
            if (count < materials.Length)
                count++;
        }

        /// <summary>Score per material over the window (sum of weights), top two and totals for the decision.</summary>
        public void Tally(float[] scores, out float total)
        {
            Array.Clear(scores, 0, scores.Length);
            total = 0;
            for (int i = 0; i < count; i++)
            {
                scores[(int)materials[i]] += weights[i];
                total += weights[i];
            }
        }

        public FloorMaterial? Decide(MaterialVoteRule rule, out float confidence)
        {
            var scores = new float[MaterialCount];
            Tally(scores, out float total);
            confidence = 0;
            if (count < rule.MinimumVotes || total < rule.MinimumWeight || total <= 0)
                return null;
            int best = 0,
                second = -1;
            for (int m = 1; m < scores.Length; m++)
                if (scores[m] > scores[best])
                    best = m;
            for (int m = 0; m < scores.Length; m++)
                if (m != best && (second < 0 || scores[m] > scores[second]))
                    second = m;
            float share = scores[best] / total,
                gap = (scores[best] - (second < 0 ? 0 : scores[second])) / total;
            if (share < rule.TopShare || gap < rule.Margin)
                return null;
            // Average confidence of the winning votes, scaled by how decisive the vote was.
            int winners = 0;
            for (int i = 0; i < count; i++)
                if (materials[i] == (FloorMaterial)best)
                    winners++;
            confidence = Mathf.Clamp01(scores[best] / Mathf.Max(1, winners)) * share;
            return (FloorMaterial)best;
        }

        /// <summary>Why this cell has no decision (Decided when it has one): the first rule of Decide that fails.</summary>
        public VoteOutcome Outcome(MaterialVoteRule rule)
        {
            var scores = new float[MaterialCount];
            Tally(scores, out float total);
            if (count < rule.MinimumVotes)
                return VoteOutcome.FewVotes;
            if (total < rule.MinimumWeight || total <= 0)
                return VoteOutcome.Weak;
            return Decide(rule, out _).HasValue ? VoteOutcome.Decided : VoteOutcome.Split;
        }

        /// <summary>Top two (material, share) for diagnostics.</summary>
        public (FloorMaterial? first, float firstShare, FloorMaterial? second, float secondShare) Top()
        {
            var scores = new float[MaterialCount];
            Tally(scores, out float total);
            if (total <= 0)
                return (null, 0, null, 0);
            int best = 0;
            for (int m = 1; m < scores.Length; m++)
                if (scores[m] > scores[best])
                    best = m;
            int second = -1;
            for (int m = 0; m < scores.Length; m++)
                if (m != best && scores[m] > 0 && (second < 0 || scores[m] > scores[second]))
                    second = m;
            return (
                (FloorMaterial)best,
                scores[best] / total,
                second < 0 ? (FloorMaterial?)null : (FloorMaterial)second,
                second < 0 ? 0 : scores[second] / total
            );
        }
    }

    /// <summary>Why a scan's observations could not be frozen into a board.</summary>
    public enum FloorFreezeIssue
    {
        None,

        /// <summary>The observed floor spans more than one board can hold.</summary>
        TooScattered,
    }

    /// <summary>Mutable only while gathering observations; Freeze returns an independent immutable board.</summary>
    public sealed class FloorGridBuilder
    {
        readonly Dictionary<Vector2Int, FloorCell> observations = new Dictionary<Vector2Int, FloorCell>();
        readonly Dictionary<Vector2Int, MaterialVotes> votes = new Dictionary<Vector2Int, MaterialVotes>();
        readonly float cellSize,
            minimumObservationConfidence,
            heightTolerance;
        readonly MaterialVoteRule voteRule;
        public int ObservedCount => observations.Count;
        public float ObservedArea => ObservedCount * cellSize * cellSize;
        public float CellSize => cellSize;

        /// <summary>Preserve world-space sample heights when the board origin moves vertically.</summary>
        public void RebaseHeight(float delta)
        {
            if (!Finite(delta))
                throw new ArgumentOutOfRangeException(nameof(delta));
            foreach (var key in new List<Vector2Int>(observations.Keys))
            {
                var c = observations[key];
                observations[key] = new FloorCell(
                    c.Observed,
                    c.Walkable,
                    c.Color,
                    c.Height - delta,
                    c.ObservationConfidence,
                    c.ColorConfidence,
                    c.Material,
                    c.DirectMaterial,
                    c.DirectConfidence,
                    c.Source
                );
            }
        }

        /// <summary>Every collected cell, before any play-area clipping (scan feedback only).</summary>
        public IEnumerable<Vector2Int> ObservedKeys => observations.Keys;
        HashSet<Vector2Int> lockedArea;

        /// <summary>True once the maximum area was reached: only the locked region is play area from then on.</summary>
        public bool AreaLocked => lockedArea != null;
        public string LastFreezeIssue { get; private set; }

        /// <summary>Why the last Freeze gave no grid, for a screen to word (LastFreezeIssue is its trace).</summary>
        public FloorFreezeIssue FreezeIssue { get; private set; }

        // Only for selecting the play region: one missing cell may bridge evidence, but is never marked observed.
        public HashSet<Vector2Int> MainObservedRegion()
        {
            var keys = new List<Vector2Int>(observations.Keys);
            keys.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            var unseen = new HashSet<Vector2Int>(keys);
            var best = new HashSet<Vector2Int>();
            var queue = new Queue<Vector2Int>();
            foreach (var key in keys)
            {
                if (!unseen.Remove(key))
                    continue;
                var component = new HashSet<Vector2Int> { key };
                queue.Enqueue(key);
                while (queue.Count > 0)
                {
                    var p = queue.Dequeue();
                    for (int z = -2; z <= 2; z++)
                    for (int x = -2; x <= 2; x++)
                    {
                        if (x * x + z * z > 4)
                            continue;
                        var q = p + new Vector2Int(x, z);
                        if (unseen.Remove(q))
                        {
                            component.Add(q);
                            queue.Enqueue(q);
                        }
                    }
                }
                if (component.Count > best.Count)
                    best = component;
            }
            return best;
        }

        /// <summary>
        /// Maximum-area rule: freeze the main observed region, widened by <paramref name="margin"/>
        /// so gaps inside it and along its edge can still be filled. Cells observed later outside it stay out of play.
        /// </summary>
        public void LockArea(float margin, HashSet<Vector2Int> region = null)
        {
            if (lockedArea != null || observations.Count == 0)
                return;
            if (!Finite(margin) || margin < 0)
                throw new ArgumentOutOfRangeException(nameof(margin));
            region = region ?? MainObservedRegion();
            if (region.Count == 0)
                return;
            int reach = Mathf.CeilToInt(margin / cellSize);
            lockedArea = new HashSet<Vector2Int>();
            foreach (var key in region)
                for (int z = -reach; z <= reach; z++)
                for (int x = -reach; x <= reach; x++)
                    if (x * x + z * z <= reach * reach)
                        lockedArea.Add(new Vector2Int(key.x + x, key.y + z));
            // Fill enclosed holes in the admission mask only. They still need real observations before counting as floor.
            var min = new Vector2Int(int.MaxValue, int.MaxValue);
            var max = new Vector2Int(int.MinValue, int.MinValue);
            foreach (var p in lockedArea)
            {
                min = Vector2Int.Min(min, p);
                max = Vector2Int.Max(max, p);
            }
            min -= Vector2Int.one;
            max += Vector2Int.one;
            if ((long)(max.x - min.x + 1) * (max.y - min.y + 1) > 65536)
                return;
            var outside = new HashSet<Vector2Int> { min };
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(min);
            var directions = new[] { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down };
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                foreach (var d in directions)
                {
                    var q = p + d;
                    if (
                        q.x < min.x
                        || q.y < min.y
                        || q.x > max.x
                        || q.y > max.y
                        || lockedArea.Contains(q)
                        || !outside.Add(q)
                    )
                        continue;
                    queue.Enqueue(q);
                }
            }
            for (int z = min.y; z <= max.y; z++)
            for (int x = min.x; x <= max.x; x++)
                if (!outside.Contains(new Vector2Int(x, z)))
                    lockedArea.Add(new Vector2Int(x, z));
        }

        /// <summary>Whether a collected cell belongs to the play area (inside the locked region once there is one).</summary>
        public bool InPlay(Vector2Int key) => lockedArea == null || lockedArea.Contains(key);

        public FloorGridBuilder(
            float cellSize,
            float minimumObservationConfidence = 0.7f,
            float heightTolerance = 0.05f,
            MaterialVoteRule? voteRule = null
        )
        {
            if (!Finite(cellSize) || cellSize <= 0 || !Finite(heightTolerance) || heightTolerance < 0)
                throw new ArgumentOutOfRangeException(nameof(cellSize));
            this.cellSize = cellSize;
            this.minimumObservationConfidence = minimumObservationConfidence;
            this.heightTolerance = heightTolerance;
            this.voteRule = voteRule ?? MaterialVoteRule.Default;
        }

        /// <summary>Drop every material vote (a colour-correction setting changed mid-scan); shape observations stay.</summary>
        public void ClearVotes()
        {
            votes.Clear();
            var keys = new List<Vector2Int>(observations.Keys);
            foreach (var key in keys)
                observations[key] = observations[key].WithDirect(null, 0);
        }

        /// <summary>Top two materials of a cell's vote window (diagnostics); null first when the cell has no votes.</summary>
        public (FloorMaterial? first, float firstShare, FloorMaterial? second, float secondShare, int votes) TopVotes(
            Vector2Int key
        )
        {
            if (!votes.TryGetValue(key, out var v))
                return (null, 0, null, 0, 0);
            var top = v.Top();
            return (top.first, top.firstShare, top.second, top.secondShare, v.Count);
        }

        public Vector2Int Key(Vector3 boardPoint) =>
            new Vector2Int(Mathf.FloorToInt(boardPoint.x / cellSize), Mathf.FloorToInt(boardPoint.z / cellSize));

        /// <summary>
        /// Records floor evidence at a point and, when a material is given, casts one vote for it. The caller must
        /// supply evidence of visible floor; a plane polygon alone is never an observation. Colour never decides whether
        /// the point is floor: a sample whose colour was unusable still arrives here with material null.
        /// Returns true when the stored cell changed (shape or confirmed material), i.e. the board needs rebuilding.
        /// </summary>
        public bool Observe(
            Vector3 boardPoint,
            Color color,
            float observationConfidence,
            float colorConfidence,
            FloorMaterial? material = FloorMaterial.Earth,
            float materialConfidence = 1
        )
        {
            if (
                !Finite(boardPoint.x)
                || !Finite(boardPoint.y)
                || !Finite(boardPoint.z)
                || !Finite(observationConfidence)
                || !Finite(colorConfidence)
                || observationConfidence < minimumObservationConfidence
                || Mathf.Abs(boardPoint.y) > heightTolerance
            )
                return false;
            var key = Key(boardPoint);
            bool changed = false;
            observations.TryGetValue(key, out var existing);
            // Shape: keep the better-attested sample; camera values jitter every frame, so sub-noise differences are not changes.
            bool better =
                !existing.Observed
                || Mathf.Min(existing.ObservationConfidence, existing.ColorConfidence)
                    <= Mathf.Min(observationConfidence, colorConfidence);
            bool same =
                existing.Observed
                && Mathf.Abs(existing.Color.r - color.r) < .01f
                && Mathf.Abs(existing.Color.g - color.g) < .01f
                && Mathf.Abs(existing.Color.b - color.b) < .01f
                && Mathf.Abs(existing.Height - boardPoint.y) < .005f
                && Mathf.Abs(existing.ObservationConfidence - Mathf.Clamp01(observationConfidence)) < .01f
                && Mathf.Abs(existing.ColorConfidence - Mathf.Clamp01(colorConfidence)) < .01f;
            if (better && !same)
            {
                existing = new FloorCell(
                    true,
                    true,
                    color,
                    boardPoint.y,
                    Mathf.Clamp01(observationConfidence),
                    Mathf.Clamp01(colorConfidence),
                    existing.DirectMaterial ?? FloorMaterial.Earth,
                    existing.DirectMaterial,
                    existing.DirectConfidence,
                    existing.Observed ? existing.Source : MaterialSource.Unknown
                );
                observations[key] = existing;
                changed = true;
            }
            else if (!existing.Observed)
                return false;
            // Vote: only a usable colour votes; the decision changes the cell only when it actually differs.
            if (material.HasValue && Finite(materialConfidence) && materialConfidence > 0)
            {
                if (!votes.TryGetValue(key, out var v))
                    votes[key] = v = new MaterialVotes(voteRule.Window);
                v.Add(material.Value, materialConfidence);
                var decided = v.Decide(voteRule, out float confidence);
                if (decided != existing.DirectMaterial || Mathf.Abs(confidence - existing.DirectConfidence) > .02f)
                {
                    observations[key] = existing.WithDirect(decided, confidence);
                    changed = true;
                }
            }
            return changed;
        }

        /// <summary>How many scanned cells stand at each vote outcome (indexed by VoteOutcome): why cells are left undecided.</summary>
        public int[] VoteSummary()
        {
            var summary = new int[Enum.GetValues(typeof(VoteOutcome)).Length];
            foreach (var pair in observations)
            {
                if (!InPlay(pair.Key))
                    continue;
                var outcome =
                    pair.Value.DirectMaterial.HasValue ? VoteOutcome.Decided
                    : !votes.TryGetValue(pair.Key, out var v) || v.Count == 0 ? VoteOutcome.NoVote
                    : v.Outcome(voteRule);
                // A decision is taken when a vote arrives; a cell marked undecided whose votes now pass counts as decided.
                summary[(int)outcome]++;
            }
            return summary;
        }

        static readonly Vector2Int[] EightNeighbours =
        {
            new Vector2Int(-1, -1),
            new Vector2Int(0, -1),
            new Vector2Int(1, -1),
            new Vector2Int(-1, 0),
            new Vector2Int(1, 0),
            new Vector2Int(-1, 1),
            new Vector2Int(0, 1),
            new Vector2Int(1, 1),
        };

        /// <summary>
        /// The depth samples are a sparse grid, so a scanned floor shows one- and two-cell gaps. A gap cell with at
        /// least 5 of its 8 neighbours scanned is floor too: it takes their average colour, height and confidence
        /// and their most common confirmed material (no direct classification of its own: Interpolated). Two passes
        /// close two-cell gaps; open edges are not extended. The raw observations are untouched.
        /// </summary>
        void FillGaps(Dictionary<Vector2Int, FloorCell> cells, int passes = 2)
        {
            var counts = new int[FloorMaterials.Count];
            for (int pass = 0; pass < passes; pass++)
            {
                var added = new Dictionary<Vector2Int, FloorCell>();
                foreach (var key in cells.Keys)
                foreach (var offset in EightNeighbours)
                {
                    var gap = key + offset;
                    if (cells.ContainsKey(gap) || added.ContainsKey(gap) || !InPlay(gap))
                        continue;
                    int around = 0,
                        known = 0;
                    Color color = Color.clear;
                    float height = 0,
                        observation = 0,
                        colour = 0;
                    Array.Clear(counts, 0, counts.Length);
                    foreach (var o in EightNeighbours)
                    {
                        if (!cells.TryGetValue(gap + o, out var n))
                            continue;
                        around++;
                        color += n.Color;
                        height += n.Height;
                        observation += n.ObservationConfidence;
                        colour += n.ColorConfidence;
                        if (n.DirectMaterial.HasValue)
                        {
                            counts[(int)n.DirectMaterial.Value]++;
                            known++;
                        }
                    }
                    if (around < 5)
                        continue;
                    int material = 0;
                    for (int m = 1; m < counts.Length; m++)
                        if (counts[m] > counts[material])
                            material = m;
                    added[gap] = new FloorCell(
                        true,
                        true,
                        color / around,
                        height / around,
                        observation / around,
                        colour / around,
                        known > 0 ? (FloorMaterial)material : FloorMaterial.Earth,
                        null,
                        0,
                        known > 0 ? MaterialSource.Interpolated : MaterialSource.Unknown
                    );
                }
                if (added.Count == 0)
                    break;
                foreach (var pair in added)
                    cells[pair.Key] = pair.Value;
            }
        }

        public FloorGrid Freeze(float walkableDistance, float extraBoundsMargin = 0.1f)
        {
            LastFreezeIssue = null;
            FreezeIssue = FloorFreezeIssue.None;
            if (observations.Count == 0)
                throw new InvalidOperationException("At least one reliable floor observation is required.");
            if (
                !Finite(walkableDistance)
                || walkableDistance < 0
                || !Finite(extraBoundsMargin)
                || extraBoundsMargin < 0
            )
                throw new ArgumentOutOfRangeException(nameof(walkableDistance));
            var accepted = new Dictionary<Vector2Int, FloorCell>();
            foreach (var pair in observations)
                if (InPlay(pair.Key))
                    accepted.Add(pair.Key, pair.Value);
            if (accepted.Count == 0)
                return null;
            FillGaps(accepted);
            var min = new Vector2Int(int.MaxValue, int.MaxValue);
            var max = new Vector2Int(int.MinValue, int.MinValue);
            foreach (var key in accepted.Keys)
            {
                min = Vector2Int.Min(min, key);
                max = Vector2Int.Max(max, key);
            }
            int padding = Mathf.CeilToInt((walkableDistance + extraBoundsMargin) / cellSize);
            min -= Vector2Int.one * padding;
            max += Vector2Int.one * padding;
            int width = checked(max.x - min.x + 1),
                depth = checked(max.y - min.y + 1);
            if (width > 256 || depth > 256 || (long)width * depth > 65536)
            {
                LastFreezeIssue = "바닥이 너무 넓게 흩어져 있어요. 한 구역에서 다시 스캔해 주세요.";
                FreezeIssue = FloorFreezeIssue.TooScattered;
                return null;
            }
            var cells = new FloorCell[checked(width * depth)];
            for (int i = 0; i < cells.Length; i++)
                cells[i] = new FloorCell(false, false, Color.clear, 0, 0, 0, FloorMaterial.Earth);
            foreach (var pair in accepted)
                cells[(pair.Key.y - min.y) * width + pair.Key.x - min.x] = pair.Value;
            int reach = Mathf.CeilToInt(walkableDistance / cellSize);
            float distanceSquared = walkableDistance * walkableDistance + 0.000001f;
            foreach (var key in accepted.Keys)
                for (int z = -reach; z <= reach; z++)
                for (int x = -reach; x <= reach; x++)
                {
                    // True horizontal distance between cell centres, not a square or a count of grid steps.
                    if ((x * x + z * z) * cellSize * cellSize > distanceSquared)
                        continue;
                    // The movement halo stays inside the play area too, so the mole never leaves it.
                    if (!InPlay(new Vector2Int(key.x + x, key.y + z)))
                        continue;
                    int index = (key.y + z - min.y) * width + key.x + x - min.x;
                    var cell = cells[index];
                    cells[index] = cell.Observed
                        ? cell.WithWalkable()
                        : new FloorCell(false, true, Color.clear, 0, 0, 0, FloorMaterial.Earth);
                }
            return new FloorGrid(cellSize, min, width, depth, cells, accepted.Count);
        }

        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }

    public sealed class FloorGrid
    {
        readonly FloorCell[] cells;
        public float CellSize { get; }
        public Vector2Int Minimum { get; }
        public int Width { get; }
        public int Depth { get; }
        public int Count => cells.Length;

        /// <summary>Cells on the board: real observations plus one- and two-cell gaps filled by FillGaps. Playable area,
        /// not a count of measurements; the builder's ObservedCount is the measured one.</summary>
        public int PlayableCellCount { get; }
        public int WalkableCount { get; }

        /// <summary>Observed cells with no confirmed classification (Material is the Earth fallback or borrowed).</summary>
        public int UnknownCount { get; }
        public float PlayableArea => PlayableCellCount * CellSize * CellSize;
        public float WalkableArea => WalkableCount * CellSize * CellSize;

        internal FloorGrid(float size, Vector2Int minimum, int width, int depth, FloorCell[] cells, int observed)
        {
            CellSize = size;
            Minimum = minimum;
            Width = width;
            Depth = depth;
            this.cells = cells;
            PlayableCellCount = observed;
            int count = 0,
                unknown = 0;
            foreach (var cell in cells)
            {
                if (cell.Walkable)
                    count++;
                if (cell.Observed && !cell.DirectMaterial.HasValue)
                    unknown++;
            }
            WalkableCount = count;
            UnknownCount = unknown;
        }

        public FloorCell this[int index] => cells[index];

        public Vector2 Centre(int index) =>
            new Vector2((Minimum.x + index % Width + 0.5f) * CellSize, (Minimum.y + index / Width + 0.5f) * CellSize);

        public int Index(Vector2 point)
        {
            int x = Mathf.FloorToInt(point.x / CellSize) - Minimum.x;
            int z = Mathf.FloorToInt(point.y / CellSize) - Minimum.y;
            return x < 0 || z < 0 || x >= Width || z >= Depth ? -1 : z * Width + x;
        }

        public bool IsWalkable(Vector2 point)
        {
            int index = Index(point);
            return index >= 0 && cells[index].Walkable;
        }

        // Heights are measured at cell centres. Renormalize at the edge of observed ground so an
        // unmeasured movement-only cell cannot pull an object down to the board's reference plane.
        public float SurfaceHeight(Vector2 point)
        {
            var local = point / CellSize - new Vector2(Minimum.x + .5f, Minimum.y + .5f);
            int x = Mathf.FloorToInt(local.x),
                z = Mathf.FloorToInt(local.y);
            float fx = local.x - x,
                fz = local.y - z,
                sum = 0,
                weight = 0;
            void Sample(int col, int row, float contribution)
            {
                if (col < 0 || row < 0 || col >= Width || row >= Depth)
                    return;
                var cell = cells[row * Width + col];
                if (!cell.Observed)
                    return;
                sum += contribution * cell.Height;
                weight += contribution;
            }
            Sample(x, z, (1 - fx) * (1 - fz));
            Sample(x + 1, z, fx * (1 - fz));
            Sample(x, z + 1, (1 - fx) * fz);
            Sample(x + 1, z + 1, fx * fz);
            return weight > .0001f ? sum / weight : 0;
        }

        public FloorMaterial MaterialAt(Vector2 point)
        {
            int index = Index(point);
            return index >= 0 && (cells[index].Observed || cells[index].Source == MaterialSource.Interpolated)
                ? cells[index].Material
                : FloorMaterial.Earth;
        }

        static readonly int MaterialCount = FloorMaterials.Count;

        /// <summary>
        /// Fill only unclassified walkable cells from direct observations within the metric radius.
        /// Distance and classification confidence weight the vote. Mixed boundaries stay unknown;
        /// interpolated cells never become evidence, and direct readings always win.
        /// </summary>
        public FloorGrid WithSmoothedMaterials(float radius)
        {
            int reach = Mathf.CeilToInt(radius / CellSize);
            if (radius <= 0 || reach <= 0)
                return this;
            var copy = (FloorCell[])cells.Clone();
            var scores = new float[MaterialCount];
            var counts = new int[MaterialCount];
            for (int z = 0; z < Depth; z++)
            for (int x = 0; x < Width; x++)
            {
                int index = z * Width + x;
                var c = cells[index];
                if (c.DirectMaterial.HasValue)
                {
                    copy[index] = c.WithMaterial(c.DirectMaterial.Value, MaterialSource.Direct);
                    continue;
                }
                if (!c.Walkable)
                    continue;
                copy[index] = c.WithMaterial(FloorMaterial.Earth, MaterialSource.Unknown);
                Array.Clear(scores, 0, scores.Length);
                Array.Clear(counts, 0, counts.Length);
                float total = 0;
                for (int dz = -reach; dz <= reach; dz++)
                for (int dx = -reach; dx <= reach; dx++)
                {
                    int nx = x + dx,
                        nz = z + dz;
                    float distanceSquared = (dx * dx + dz * dz) * CellSize * CellSize;
                    if (distanceSquared > radius * radius + .000001f || nx < 0 || nz < 0 || nx >= Width || nz >= Depth)
                        continue;
                    var n = cells[nz * Width + nx];
                    if (!n.Observed || !n.DirectMaterial.HasValue || n.DirectConfidence < .3f)
                        continue;
                    int material = (int)n.DirectMaterial.Value;
                    float weight =
                        n.DirectConfidence * CellSize * CellSize / Mathf.Max(CellSize * CellSize, distanceSquared);
                    scores[material] += weight;
                    counts[material]++;
                    total += weight;
                }
                int best = 0;
                for (int m = 1; m < scores.Length; m++)
                    if (scores[m] > scores[best])
                        best = m;
                if (total > 0 && counts[best] >= 2 && scores[best] / total >= .75f)
                    copy[index] = c.WithMaterial((FloorMaterial)best, MaterialSource.Interpolated);
            }
            return new FloorGrid(CellSize, Minimum, Width, Depth, copy, PlayableCellCount);
        }

        /// <summary>PC test zones: the six materials in one-metre strips, counted as direct classifications.</summary>
        public FloorGrid WithVirtualMaterials()
        {
            var copy = (FloorCell[])cells.Clone();
            for (int i = 0; i < copy.Length; i++)
            {
                var c = copy[i];
                var m = FloorMaterials.Virtual(Centre(i));
                copy[i] = new FloorCell(
                    c.Observed,
                    c.Walkable,
                    c.Color,
                    c.Height,
                    c.ObservationConfidence,
                    c.ColorConfidence,
                    m,
                    m,
                    1,
                    MaterialSource.Direct
                );
            }
            return new FloorGrid(CellSize, Minimum, Width, Depth, copy, PlayableCellCount);
        }
    }
}
