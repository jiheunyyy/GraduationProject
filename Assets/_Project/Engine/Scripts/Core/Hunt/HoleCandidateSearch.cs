using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>Everything the candidate search needs from the settings (copied, so the search is testable without the asset).</summary>
    public struct HoleSearchSettings
    {
        public float EdgeMargin,
            Spacing,
            HoleRadius,
            ObstacleRadius,
            FootprintRadius,
            RequiredCoverage;
        public int Candidates,
            TopCandidates,
            SampleAttempts;

        /// <summary>Candidates within this fraction of the best total are tied; the seed picks among them (decision 7).</summary>
        public float Tolerance;
        public HoleScoreWeights Weights;
        public static HoleSearchSettings Default =>
            new HoleSearchSettings
            {
                EdgeMargin = .3f,
                Spacing = 1.2f,
                HoleRadius = .4f,
                ObstacleRadius = .3f,
                FootprintRadius = .1f,
                RequiredCoverage = .8f,
                Candidates = 24,
                TopCandidates = 3,
                SampleAttempts = 40,
                Tolerance = .05f,
                Weights = HoleScoreWeights.Default,
            };
    }

    /// <summary>Which check a candidate failed; None for one that passed them all.</summary>
    public enum HoleRejection
    {
        None,
        Spacing,
        BrokenRoute,
        Coverage,
    }

    /// <summary>A candidate's fate, for the diagnostics log (plan: 생성 시드·평가 점수·탈락 사유 기록).</summary>
    public struct HoleCandidateReport
    {
        public int Index,
            Seed;

        /// <summary>The failed check, and its wording with the numbers of this candidate.</summary>
        public HoleRejection RejectionKind;
        public string Rejection;
        public HoleCandidateScore Score;
        public float Total;
        public bool Fitted,
            Chosen;

        public override string ToString() =>
            $"#{Index} seed {Seed}: {(Rejection != null ? "rejected · " + Rejection : $"{Total:F2} ({Score}){(Fitted ? " fitted" : "")}{(Chosen ? " ← chosen" : "")}")}";
    }

    /// <summary>
    /// Burrow layout search (expansion plan stage 2): N seeded candidates of exactly the requested count → hard
    /// conditions (observed floor with margin, spacing, every pair connected, route coverage) → quality score →
    /// the best few get biomes and objects fitted (data only) and their Extras term → the best total wins, with the
    /// seed choosing only among near-ties. Deterministic for the same grid, settings and seed. Runs in slices so the
    /// scanner can keep working: call Step with a budget until it returns true, or RunNow in tests and on PC.
    /// </summary>
    public sealed class HoleCandidateSearch
    {
        /// <summary>
        /// What a layout's seed is mixed with for its biomes and for its objects, so the three draws do not follow
        /// one another. Whoever rebuilds a layer of a searched layout must use the same values.
        /// </summary>
        public const int BiomeSeedSalt = 0x5B10A3,
            ObjectSeedSalt = 0x0B1EC7;

        // Candidate number i draws from the search's seed mixed with i times a prime, plus an offset, so that
        // neighbouring candidates do not get neighbouring seeds.
        const int SeedStride = 7919,
            SeedOffset = 17;

        // Scoring values chosen during development; none comes from a recorded measurement.
        // The objects' share of a layout's extras when it has scares or lures but not a usable set of them.
        const float PartialObjectsScore = .4f;

        // Route lengths whose coefficient of variation reaches this count as a full mix.
        const float FullLengthMix = .4f;

        // Burrows whose convex hull covers this share of the observed area count as full use of the space.
        const float FullSpaceUse = .35f;

        public readonly FloorGrid Grid;
        public readonly int Count,
            Seed;
        public readonly HoleSearchSettings Settings;
        readonly IReadOnlyList<BiomeDefinition> biomeDefinitions;
        readonly BiomeSettings biomeSettings;
        readonly bool biomesEnabled;
        readonly IReadOnlyList<InteractiveObjectDefinition> objectDefinitions;
        readonly InteractiveObjectSettings objectSettings;
        readonly bool objectsEnabled;
        readonly IBiomeLayoutProvider biomeProvider = new RuleBasedBiomeLayoutProvider();
        readonly List<Vector2> cellCandidates = new List<Vector2>();
        readonly List<Candidate> candidates = new List<Candidate>();
        readonly List<HoleCandidateReport> reports = new List<HoleCandidateReport>();
        readonly Stopwatch clock = new Stopwatch();
        int next,
            fitIndex;
        List<Candidate> ranked;

        // Work in progress between slices: the candidate being generated (its route pairs come one per unit) and the one being fitted.
        Candidate generating;
        int pairA,
            pairB;
        HoleCandidateReport generatingReport;
        Candidate fitting;
        int fitPhase;
        public bool Done { get; private set; }
        public PreparedField Result { get; private set; }
        public string FailureReason { get; private set; }
        public IReadOnlyList<HoleCandidateReport> Reports => reports;
        public int CandidatesTried => next;
        public int Fitted { get; private set; }
        public double ElapsedMs => clock.Elapsed.TotalMilliseconds;

        sealed class Candidate
        {
            public int Index,
                Seed;
            public Vector2[] Holes;
            public HuntNavigation Navigation;
            public List<HuntPath> Routes;
            public float Coverage;
            public HoleCandidateScore Score;
            public float Total;
            public BiomeLayout Biomes;
            public InteractiveObjectLayout Objects;
            public bool Valid;
        }

        public HoleCandidateSearch(
            FloorGrid grid,
            int count,
            int seed,
            HoleSearchSettings settings,
            IReadOnlyList<BiomeDefinition> biomeDefinitions,
            BiomeSettings biomeSettings,
            bool biomesEnabled,
            IReadOnlyList<InteractiveObjectDefinition> objectDefinitions,
            InteractiveObjectSettings objectSettings,
            bool objectsEnabled
        )
        {
            Grid = grid ?? throw new ArgumentNullException(nameof(grid));
            Count = count;
            Seed = seed;
            Settings = settings;
            this.biomeDefinitions = biomeDefinitions;
            this.biomeSettings = biomeSettings;
            this.biomesEnabled = biomesEnabled;
            this.objectDefinitions = objectDefinitions;
            this.objectSettings = objectSettings;
            this.objectsEnabled = objectsEnabled;
            for (int i = 0; i < grid.Count; i++)
                if (grid[i].Observed && HasMargin(grid, grid.Centre(i), settings.EdgeMargin))
                    cellCandidates.Add(grid.Centre(i));
            if (count < HoleCountRule.FirstCount)
                Finish(null, "굴 개수 부족");
            else if (cellCandidates.Count < count)
                Finish(null, $"굴을 놓을 바닥 부족: 후보 칸 {cellCandidates.Count} / 필요 {count}");
        }

        /// <summary>
        /// Works for about budgetMs and returns true when finished. One unit is small (a sample, one route pair, a
        /// score, one biome fit, one object fit) so the budget is respected to within a unit; never less than one unit per call.
        /// </summary>
        public bool Step(double budgetMs)
        {
            if (Done)
                return true;
            clock.Start();
            double start = clock.Elapsed.TotalMilliseconds;
            do
            {
                if (next < Settings.Candidates || generating != null)
                    GenerateUnit();
                else if (ranked == null)
                    Rank();
                else if (fitting != null || fitIndex < ranked.Count && Fitted < Settings.TopCandidates)
                    TrialFitUnit();
                else
                {
                    Select();
                    break;
                }
            } while (!Done && clock.Elapsed.TotalMilliseconds - start < budgetMs);
            clock.Stop();
            return Done;
        }

        public int Units { get; private set; }

        void GenerateUnit()
        {
            Units++;
            if (generating == null)
            {
                int index = next++;
                int seed = Seed ^ (index * SeedStride + SeedOffset);
                generatingReport = new HoleCandidateReport { Index = index, Seed = seed };
                var random = new System.Random(seed);
                var holes = Sample(cellCandidates, Count, Settings.Spacing, random, Settings.SampleAttempts);
                if (holes == null)
                {
                    generatingReport.RejectionKind = HoleRejection.Spacing;
                    generatingReport.Rejection = "간격 확보 실패";
                    reports.Add(generatingReport);
                    return;
                }
                generating = new Candidate
                {
                    Index = index,
                    Seed = seed,
                    Holes = holes,
                    Navigation = new HuntNavigation(Grid, holes, Settings.HoleRadius, Settings.ObstacleRadius),
                    Routes = new List<HuntPath>(),
                };
                pairA = 0;
                pairB = 0;
                return;
            }
            var c = generating;
            if (pairA < c.Holes.Length)
            {
                // One route per unit, in (a, b) order; a missing route ends the candidate.
                if (pairB == pairA)
                    pairB++;
                if (pairB >= c.Holes.Length)
                {
                    pairA++;
                    pairB = 0;
                    return;
                }
                var path = c.Navigation.Find(c.Holes[pairA], pairB);
                if (path == null)
                {
                    generatingReport.RejectionKind = HoleRejection.BrokenRoute;
                    generatingReport.Rejection = $"경로 끊김 {pairA + 1}→{pairB + 1}";
                    reports.Add(generatingReport);
                    generating = null;
                    return;
                }
                c.Routes.Add(path);
                pairB++;
                return;
            }
            c.Coverage = RouteCoverage(Grid, c.Holes, c.Routes, Settings.FootprintRadius, out _);
            if (c.Coverage + .0001f < Settings.RequiredCoverage)
            {
                generatingReport.RejectionKind = HoleRejection.Coverage;
                generatingReport.Rejection = $"길 관측 {c.Coverage:P0} < {Settings.RequiredCoverage:P0}";
                reports.Add(generatingReport);
                generating = null;
                return;
            }
            c.Score = Evaluate(Grid, c.Holes, c.Navigation, c.Routes);
            c.Total = c.Score.Total(Settings.Weights);
            candidates.Add(c);
            generatingReport.Score = c.Score;
            generatingReport.Total = c.Total;
            reports.Add(generatingReport);
            generating = null;
        }

        void TrialFitUnit()
        {
            Units++;
            if (fitting == null)
            {
                fitting = ranked[fitIndex++];
                fitPhase = 0;
            }
            var c = fitting;
            if (fitPhase == 0)
            {
                c.Biomes =
                    biomesEnabled && biomeDefinitions != null
                        ? biomeProvider.Create(Grid, c.Navigation, biomeDefinitions, biomeSettings, c.Seed ^ BiomeSeedSalt)
                        : BiomeLayout.Manual(
                            Grid,
                            Array.Empty<int>(),
                            0,
                            biomeDefinitions ?? Array.Empty<BiomeDefinition>()
                        );
                fitPhase = 1;
                return;
            }
            c.Objects =
                objectsEnabled && objectDefinitions != null
                    ? InteractiveObjectSpawner.Create(
                        Grid,
                        c.Navigation,
                        biomesEnabled ? c.Biomes : null,
                        objectDefinitions,
                        objectSettings,
                        c.Seed ^ ObjectSeedSalt
                    )
                    : new InteractiveObjectLayout(
                        new List<InteractiveObjectPlacement>(),
                        objectDefinitions,
                        c.Seed,
                        "objects off"
                    );
            FinishFit(c);
            fitting = null;
        }

        public PreparedField RunNow()
        {
            while (!Step(double.PositiveInfinity)) { }
            return Result;
        }

        void Rank()
        {
            ranked = new List<Candidate>(candidates);
            ranked.Sort((a, b) => b.Total != a.Total ? b.Total.CompareTo(a.Total) : a.Index.CompareTo(b.Index));
            if (ranked.Count == 0)
                Finish(null, MostCommonRejection());
        }

        /// <summary>Data only: no view is touched. The fit decides the Extras term; a fitted candidate is valid whatever the input method (review fix 8: input readiness is judged at the start, not here).</summary>
        void FinishFit(Candidate c)
        {
            float patches = biomesEnabled
                ? Mathf.Clamp01(c.Biomes.Patches.Count / Mathf.Max(1f, biomeSettings.MaximumPatches))
                : 1;
            int scares = c.Objects.Count(InteractiveEffect.Scare),
                lures = c.Objects.Count(InteractiveEffect.Lure);
            float objects =
                !objectsEnabled ? 1
                : c.Objects.Usable ? 1
                : scares + lures > 0 ? PartialObjectsScore
                : 0;
            float balance = scares + lures == 0 ? 0 : 1 - Mathf.Abs(scares - lures) / (float)(scares + lures);
            c.Score.Extras = (patches + objects + balance) / 3;
            c.Total = c.Score.Total(Settings.Weights);
            c.Valid = true;
            for (int i = 0; i < reports.Count; i++)
                if (reports[i].Index == c.Index)
                {
                    var r = reports[i];
                    r.Fitted = true;
                    r.Score = c.Score;
                    r.Total = c.Total;
                    reports[i] = r;
                }
            if (c.Valid)
                Fitted++;
        }

        void Select()
        {
            var fitted = new List<Candidate>();
            foreach (var c in ranked)
                if (c.Biomes != null && c.Valid)
                    fitted.Add(c);
            if (fitted.Count == 0)
            {
                Finish(null, ranked.Count == 0 ? MostCommonRejection() : "상위 후보에 바이옴·오브젝트 배치 실패");
                return;
            }
            fitted.Sort((a, b) => b.Total != a.Total ? b.Total.CompareTo(a.Total) : a.Index.CompareTo(b.Index));
            float best = fitted[0].Total;
            var ties = new List<Candidate>();
            foreach (var c in fitted)
                if (c.Total + .000001f >= best * (1 - Settings.Tolerance))
                    ties.Add(c);
            var chosen = ties[new System.Random(Seed).Next(ties.Count)];
            for (int i = 0; i < reports.Count; i++)
                if (reports[i].Index == chosen.Index)
                {
                    var r = reports[i];
                    r.Chosen = true;
                    reports[i] = r;
                }
            var log = new StringBuilder(
                $"count={Count} seed={Seed} candidates={next} valid={candidates.Count} fitted={Fitted} ties={ties.Count} chosen=#{chosen.Index} {chosen.Total:F2}"
            );
            Finish(
                new PreparedField(
                    Grid,
                    chosen.Holes,
                    chosen.Biomes,
                    chosen.Objects,
                    chosen.Seed,
                    Settings.Spacing,
                    Settings.EdgeMargin,
                    chosen.Coverage,
                    chosen.Score,
                    chosen.Total,
                    log.ToString()
                ),
                null
            );
        }

        void Finish(PreparedField result, string failure)
        {
            Result = result;
            FailureReason = failure;
            Done = true;
        }

        string MostCommonRejection()
        {
            var counts = new Dictionary<HoleRejection, int>();
            string best = "후보 없음";
            int n = 0;
            foreach (var r in reports)
            {
                if (r.RejectionKind == HoleRejection.None)
                    continue;
                var key = r.RejectionKind;
                counts[key] = counts.TryGetValue(key, out int k) ? k + 1 : 1;
                if (counts[key] > n)
                {
                    n = counts[key];
                    best = r.Rejection;
                }
            }
            return $"유효 후보 없음 ({reports.Count}개 시도) · 주된 사유: {best}";
        }

        // ---- building blocks (public and static so the verification can probe them)

        public static Vector2[] Sample(
            List<Vector2> cells,
            int count,
            float spacing,
            System.Random random,
            int attempts
        )
        {
            if (cells.Count < count)
                return null;
            var pool = new List<Vector2>(cells);
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                for (int i = pool.Count - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    var t = pool[i];
                    pool[i] = pool[j];
                    pool[j] = t;
                }
                var selected = new List<Vector2>();
                foreach (var p in pool)
                {
                    bool far = true;
                    foreach (var h in selected)
                        if (Vector2.Distance(h, p) < spacing)
                        {
                            far = false;
                            break;
                        }
                    if (!far)
                        continue;
                    selected.Add(p);
                    if (selected.Count == count)
                        return selected.ToArray();
                }
            }
            return null;
        }

        public static bool HasMargin(FloorGrid grid, Vector2 p, float margin)
        {
            int reach = Mathf.CeilToInt(margin / grid.CellSize) + 1;
            int centre = grid.Index(p);
            if (centre < 0)
                return false;
            int cx = centre % grid.Width,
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

        /// <summary>Observed share of the burrow footprints and all connecting routes (the routes are given, so no second A*).</summary>
        public static float RouteCoverage(
            FloorGrid grid,
            IReadOnlyList<Vector2> holes,
            IReadOnlyList<HuntPath> routes,
            float footprintRadius,
            out Vector2 missing
        )
        {
            missing = Vector2.zero;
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
                    var o = new Vector2(x, z) * grid.CellSize;
                    if (o.magnitude <= footprintRadius)
                        Include(hole + o);
                }
            }
            foreach (var route in routes)
                for (int i = 1; i < route.Points.Count; i++)
                {
                    Vector2 s = route.Points[i - 1],
                        e = route.Points[i];
                    int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(s, e) / (grid.CellSize * .5f)));
                    for (int k = 0; k <= steps; k++)
                        Include(Vector2.Lerp(s, e, k / (float)steps));
                }
            int seen = 0;
            bool found = false;
            foreach (var key in required)
            {
                Vector2 centre = (new Vector2(key.x, key.y) + Vector2.one * .5f) * grid.CellSize;
                int index = grid.Index(centre);
                if (index >= 0 && grid[index].Observed)
                    seen++;
                else if (!found)
                {
                    missing = centre;
                    found = true;
                }
            }
            return required.Count == 0 ? 0 : seen / (float)required.Count;
        }

        public static HoleCandidateScore Evaluate(
            FloorGrid grid,
            Vector2[] holes,
            HuntNavigation nav,
            IReadOnlyList<HuntPath> routes
        )
        {
            int n = holes.Length;
            var score = new HoleCandidateScore();
            // Direction spread: the smallest angular gap between burrows seen from their centroid, relative to an even spread.
            Vector2 centroid = Vector2.zero;
            foreach (var h in holes)
                centroid += h;
            centroid /= n;
            var angles = new List<float>();
            foreach (var h in holes)
                angles.Add(Mathf.Atan2(h.y - centroid.y, h.x - centroid.x));
            angles.Sort();
            float minGap = float.PositiveInfinity;
            for (int i = 0; i < n; i++)
            {
                float gap = (i + 1 < n ? angles[i + 1] : angles[0] + 2 * Mathf.PI) - angles[i];
                minGap = Mathf.Min(minGap, gap);
            }
            score.DirectionSpread = Mathf.Clamp01(minGap / (2 * Mathf.PI / n));
            // Route variety: 1 − mean Jaccard overlap of the cell sets of distinct pair routes (a→b counted once).
            var cellSets = new List<HashSet<int>>();
            for (int i = 0; i < routes.Count; i++)
            {
                if (routes[i].Hole < 0)
                    continue;
                var set = new HashSet<int>();
                for (int k = 1; k < routes[i].Points.Count; k++)
                {
                    Vector2 s = routes[i].Points[k - 1],
                        e = routes[i].Points[k];
                    int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(s, e) / grid.CellSize));
                    for (int t = 0; t <= steps; t++)
                    {
                        int c = grid.Index(Vector2.Lerp(s, e, t / (float)steps));
                        if (c >= 0)
                            set.Add(c);
                    }
                }
                cellSets.Add(set);
            }
            float overlap = 0;
            int pairs = 0;
            for (int i = 0; i < cellSets.Count; i++)
            for (int j = i + 1; j < cellSets.Count; j++)
            {
                int inter = 0;
                foreach (int c in cellSets[i])
                    if (cellSets[j].Contains(c))
                        inter++;
                int union = cellSets[i].Count + cellSets[j].Count - inter;
                if (union > 0)
                {
                    overlap += inter / (float)union;
                    pairs++;
                }
            }
            score.RouteVariety = pairs == 0 ? 0 : 1 - overlap / pairs;
            // Length mix: coefficient of variation of the route lengths; 0.4 and above counts as a full mix.
            float mean = 0;
            foreach (var r in routes)
                mean += r.Length;
            mean /= Mathf.Max(1, routes.Count);
            float variance = 0;
            foreach (var r in routes)
                variance += (r.Length - mean) * (r.Length - mean);
            variance /= Mathf.Max(1, routes.Count);
            score.LengthMix = mean <= 0 ? 0 : Mathf.Clamp01(Mathf.Sqrt(variance) / mean / FullLengthMix);
            // Trap lure: the trap (farthest from the start) lies towards the edge of the layout and every burrow reaches it.
            int trap = HuntSimulation.FarthestHole(nav, 0);
            if (trap < 0)
                score.TrapLure = 0;
            else
            {
                float maxFromCentroid = 0;
                foreach (var h in holes)
                    maxFromCentroid = Mathf.Max(maxFromCentroid, Vector2.Distance(h, centroid));
                bool reachable = true;
                for (int i = 0; i < n; i++)
                    if (i != trap && nav.Find(holes[i], trap) == null)
                        reachable = false;
                score.TrapLure = !reachable
                    ? 0
                    : Mathf.Clamp01(Vector2.Distance(holes[trap], centroid) / Mathf.Max(.0001f, maxFromCentroid));
            }
            // Space use: the burrows' convex hull against the observed area; 35 % of it counts as full use.
            score.SpaceUse = Mathf.Clamp01(HullArea(holes) / Mathf.Max(.0001f, grid.PlayableArea) / FullSpaceUse);
            return score;
        }

        public static float HullArea(IReadOnlyList<Vector2> points)
        {
            if (points.Count < 3)
                return 0;
            var sorted = new List<Vector2>(points);
            sorted.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
            var hull = new List<Vector2>();
            foreach (var p in sorted)
            {
                while (hull.Count >= 2 && Cross(hull[hull.Count - 2], hull[hull.Count - 1], p) <= 0)
                    hull.RemoveAt(hull.Count - 1);
                hull.Add(p);
            }
            int lower = hull.Count + 1;
            for (int i = sorted.Count - 2; i >= 0; i--)
            {
                var p = sorted[i];
                while (hull.Count >= lower && Cross(hull[hull.Count - 2], hull[hull.Count - 1], p) <= 0)
                    hull.RemoveAt(hull.Count - 1);
                hull.Add(p);
            }
            hull.RemoveAt(hull.Count - 1);
            float area = 0;
            for (int i = 0; i < hull.Count; i++)
            {
                var a = hull[i];
                var b = hull[(i + 1) % hull.Count];
                area += a.x * b.y - b.x * a.y;
            }
            return Mathf.Abs(area) * .5f;
        }

        /// <summary>
        /// Every spatial condition again on the latest floor (decision 6): burrows on observed floor with margin, spacing,
        /// every pair connected, route coverage. Null when valid. Input readiness (touch-only needs usable objects) is a
        /// start condition, judged separately, so it can never discard a layout (review fix 8).
        /// </summary>
        public static string Revalidate(PreparedField field, FloorGrid latest, HoleSearchSettings s)
        {
            if (field == null)
                return "준비된 배치 없음";
            if (latest == null)
                return "바닥 없음";
            var holes = field.Holes;
            for (int i = 0; i < holes.Length; i++)
            {
                int index = latest.Index(holes[i]);
                if (index < 0 || !latest[index].Observed || !HasMargin(latest, holes[i], s.EdgeMargin))
                    return $"굴 {i + 1} 바닥 밖";
                for (int j = 0; j < i; j++)
                    if (Vector2.Distance(holes[i], holes[j]) < s.Spacing - .0001f)
                        return $"굴 {i + 1}·{j + 1} 간격 부족";
            }
            var nav = new HuntNavigation(latest, holes, s.HoleRadius, s.ObstacleRadius);
            var routes = new List<HuntPath>();
            for (int a = 0; a < holes.Length; a++)
            for (int b = 0; b < holes.Length; b++)
            {
                if (a == b)
                    continue;
                var path = nav.Find(holes[a], b);
                if (path == null)
                    return $"경로 끊김 {a + 1}→{b + 1}";
                routes.Add(path);
            }
            float coverage = RouteCoverage(latest, holes, routes, s.FootprintRadius, out _);
            if (coverage + .0001f < s.RequiredCoverage)
                return $"길 관측 {coverage:P0} < {s.RequiredCoverage:P0}";
            return null;
        }
    }
}
