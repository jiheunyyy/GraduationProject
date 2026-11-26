using System;
using System.Collections.Generic;
using ArHunt.Core;
using UnityEditor;
using UnityEngine;

namespace ArHunt.Editor
{
    /// <summary>Stage 3 biome generation: regions, exclusions, shape, traverse length, caps, variety, reproducibility, sound slots.</summary>
    public static class BiomeVerification
    {
        static List<string> checks;

        static void Check(bool value, string label)
        {
            if (!value)
                throw new Exception("FAILED: " + label);
            checks.Add(label);
        }

        [MenuItem("AR Hunt/Verify Biomes")]
        public static void FromMenu() => Debug.Log(Run());

        static FloorGrid Floor(int cells, Func<int, int, FloorMaterial?> material, Color? colour = null)
        {
            var b = new FloorGridBuilder(.1f);
            for (int x = 0; x < cells; x++)
            for (int z = 0; z < cells; z++)
            {
                var m = material(x, z);
                for (int v = 0; v < 3; v++)
                    b.Observe(new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f), colour ?? Color.gray, 1, 1, m, 1);
            }
            return b.Freeze(1);
        }

        static BiomeDefinition Definition(string id, Color colour, float weight = 1)
        {
            var d = ScriptableObject.CreateInstance<BiomeDefinition>();
            d.id = id;
            d.tileColor = colour;
            d.weight = weight;
            d.hideFlags = HideFlags.HideAndDontSave;
            return d;
        }

        public static object Run()
        {
            checks = new List<string>();
            var provider = new RuleBasedBiomeLayoutProvider();
            var s = BiomeSettings.Default;
            Check(
                Mathf.Abs(RuleBasedBiomeLayoutProvider.TargetArea(2, s) - .7f) < .0001f,
                "small region stays within its total coverage budget"
            );
            Check(
                Mathf.Abs(RuleBasedBiomeLayoutProvider.TargetArea(4, s) - .8f) < .0001f
                    && Mathf.Abs(RuleBasedBiomeLayoutProvider.TargetArea(8, s) - 1.4f) < .0001f
                    && Mathf.Abs(RuleBasedBiomeLayoutProvider.TargetArea(16, s) - 2.8f) < .0001f,
                "patch target grows with the region above the baseline area"
            );
            Check(
                Mathf.Abs(RuleBasedBiomeLayoutProvider.TargetArea(40, s) - 3f) < .0001f,
                "very large regions respect the per-patch maximum"
            );
            var dark = Definition("dark", new Color(.1f, .1f, .1f));
            var bright = Definition("bright", new Color(.95f, .95f, .95f));
            var defs = new List<BiomeDefinition> { dark, bright };
            try
            {
                // Uniform 4×4 m white floor, four holes in a square: one region, patches appear on the routes between holes.
                var grid = Floor(40, (x, z) => FloorMaterial.Stone, new Color(.85f, .85f, .85f));
                var holes = new[]
                {
                    new Vector2(.5f, .5f),
                    new Vector2(3.5f, .5f),
                    new Vector2(.5f, 3.5f),
                    new Vector2(3.5f, 3.5f),
                };
                var navigation = new HuntNavigation(grid, holes, .4f, .3f);
                var layout = provider.Create(grid, navigation, defs, s, 17);
                Check(
                    layout.RegionCount == 1 && layout.CandidateRegionCount == 1 && layout.Patches.Count >= 1,
                    $"monotone floor produces patches ({layout.Patches.Count}; {layout.Summary})"
                );
                Check(layout.Patches.Count <= s.MaximumPatches, "global patch cap respected");
                float cellArea = grid.CellSize * grid.CellSize;
                float total = 0;
                foreach (var p in layout.Patches)
                {
                    total += p.Area;
                    Check(p.Area <= s.MaximumPatchArea + .0001f, "patch area within the maximum");
                    Check(
                        p.TraverseLength + .0001f >= RuleBasedBiomeLayoutProvider.RequiredTraverse(s, defs[p.Biome]),
                        $"a route stays inside the patch for at least the minimum traverse at the biome's own speed ({p.TraverseLength:F2}m)"
                    );

                    foreach (int c in p.Cells)
                    {
                        var centre = grid.Centre(c);
                        foreach (var h in holes)
                            Check(Vector2.Distance(centre, h) >= s.HoleExclusionRadius, "patch keeps clear of burrows");
                        Check(grid[c].DirectMaterial.HasValue, "patch cells have a direct classification");
                    }
                    // Full 3×3 support prevents thin appendages, even when attached to a broad patch.
                    var set = new HashSet<int>(p.Cells);
                    foreach (int c in p.Cells)
                    {
                        bool inBlock = false;
                        int cx = c % grid.Width,
                            cz = c / grid.Width;
                        for (int ox = -1; ox <= 1 && !inBlock; ox++)
                        for (int oz = -1; oz <= 1 && !inBlock; oz++)
                        {
                            bool full = true;
                            for (int dx = -1; dx <= 1 && full; dx++)
                            for (int dz = -1; dz <= 1; dz++)
                            {
                                int x = cx + ox + dx,
                                    z = cz + oz + dz;
                                if (
                                    x < 0
                                    || z < 0
                                    || x >= grid.Width
                                    || z >= grid.Depth
                                    || !set.Contains(z * grid.Width + x)
                                )
                                {
                                    full = false;
                                    break;
                                }
                            }
                            if (full)
                                inBlock = true;
                        }
                        Check(inBlock, "each patch cell belongs to a full 3×3 support, not a thin appendage");
                    }
                }
                Check(
                    total <= grid.PlayableCellCount * cellArea * s.CoverageShare + .0001f,
                    "patches cover at most the coverage share of the region"
                );
                // Walkable is untouched: the layout never writes to the grid.
                int walkable = grid.WalkableCount;
                provider.Create(grid, navigation, defs, s, 17);
                Check(grid.WalkableCount == walkable, "generation leaves Walkable unchanged");
                // Reproducibility: same inputs and seed, and hole order reversed, give the same cells; another seed differs.
                var again = provider.Create(grid, navigation, defs, s, 17);
                Check(layout.SameAs(again), "same inputs and seed reproduce the same layout");
                var reversed = new HuntNavigation(grid, new[] { holes[3], holes[2], holes[1], holes[0] }, .4f, .3f);
                Check(
                    layout.SameAs(provider.Create(grid, reversed, defs, s, 17)),
                    "hole order does not change the layout"
                );
                bool differs = false;
                for (int seed = 1; seed < 6 && !differs; seed++)
                    if (!layout.SameAs(provider.Create(grid, navigation, defs, s, seed)))
                        differs = true;
                Check(differs, "another seed gives another layout");
                int gapCells = Mathf.CeilToInt(s.PatchGap / grid.CellSize);
                for (int seed = 0; seed < 20; seed++)
                {
                    var sample = provider.Create(grid, navigation, defs, s, seed);
                    bool gaps = true,
                        connected = true;
                    foreach (var p in sample.Patches)
                        connected &=
                            RuleBasedBiomeLayoutProvider.LargestComponent(grid, new List<int>(p.Cells)).Count
                            == p.Cells.Count;
                    for (int a = 0; a < sample.Patches.Count; a++)
                    for (int b = a + 1; b < sample.Patches.Count; b++)
                        foreach (int ca in sample.Patches[a].Cells)
                        foreach (int cb in sample.Patches[b].Cells)
                            gaps &=
                                Mathf.Abs(ca % grid.Width - cb % grid.Width) > gapCells
                                || Mathf.Abs(ca / grid.Width - cb / grid.Width) > gapCells;
                    Check(
                        gaps && connected,
                        $"seed {seed}: cleaned patches remain connected and retain the configured inter-patch gap"
                    );
                }
                // Varied floor: 0.3 m stripes of six materials (1.2 m² each, 7.5 %), no region reaches the area or share thresholds.
                var striped = Floor(40, (x, z) => (FloorMaterial)(x / 3 % 6));
                var none = provider.Create(striped, new HuntNavigation(striped, holes, .4f, .3f), defs, s, 17);
                Check(none.CandidateRegionCount == 0 && none.Patches.Count == 0, "a varied floor gets no patches");
                // Unknown cells never join a region; interpolated ones neither.
                var holed = Floor(
                    40,
                    (x, z) => x >= 15 && x < 25 ? (FloorMaterial?)null : FloorMaterial.Stone,
                    new Color(.85f, .85f, .85f)
                );
                var unknownLayout = provider.Create(holed, new HuntNavigation(holed, holes, .4f, .3f), defs, s, 17);
                foreach (var p in unknownLayout.Patches)
                foreach (int c in p.Cells)
                    Check(holed[c].DirectMaterial.HasValue, "unknown cells are never part of a patch");
                Check(unknownLayout.RegionCount == 2, "an unknown band splits the floor into two regions");
                // Obstacles are excluded.
                var blocked = new HuntNavigation(grid, holes, .4f, .3f, new[] { new Vector2(2, 2) });
                var withObstacle = provider.Create(grid, blocked, defs, s, 17);
                foreach (var p in withObstacle.Patches)
                foreach (int c in p.Cells)
                    Check(
                        Vector2.Distance(grid.Centre(c), new Vector2(2, 2)) >= s.ObstacleRadius,
                        "patches keep clear of obstacles"
                    );
                // Floor brightness no longer filters biome candidates.
                var darkFloor = Floor(40, (x, z) => FloorMaterial.Earth, new Color(.15f, .1f, .08f));
                var darkLayout = provider.Create(
                    darkFloor,
                    new HuntNavigation(darkFloor, holes, .4f, .3f),
                    defs,
                    s,
                    17
                );
                Check(layout.SameAs(darkLayout), "floor colour does not change biome selection or positions");
                var selected = new HashSet<int>();
                foreach (var patch in layout.Patches)
                    Check(selected.Add(patch.Biome), "unused eligible biomes are selected before repeats");
                var mid = Floor(40, (x, z) => FloorMaterial.Stone, new Color(.5f, .5f, .5f));
                var midLayout = provider.Create(
                    mid,
                    new HuntNavigation(mid, holes, .4f, .3f),
                    new List<BiomeDefinition> { Definition("mid", new Color(.55f, .55f, .55f)) },
                    s,
                    17
                );
                Check(midLayout.Patches.Count > 0, "similar floor and biome brightness does not prevent placement");
                // Opening removes a 2-wide strip and keeps a 4×4 block.
                var strip = new List<int>();
                for (int x = 5; x < 25; x++)
                for (int z = 10; z < 12; z++)
                    strip.Add(z * grid.Width + x);
                var allowed = new bool[grid.Count];
                for (int i = 0; i < allowed.Length; i++)
                    allowed[i] = true;
                var opened = RuleBasedBiomeLayoutProvider.Open(
                    grid,
                    strip,
                    allowed,
                    new bool[grid.Count],
                    new bool[grid.Count]
                );
                Check(opened.Count == 0, "a 2-cell-wide strip is removed by the opening");
                var block = new List<int>();
                for (int x = 5; x < 9; x++)
                for (int z = 10; z < 14; z++)
                    block.Add(z * grid.Width + x);
                Check(
                    RuleBasedBiomeLayoutProvider
                        .Open(grid, block, allowed, new bool[grid.Count], new bool[grid.Count])
                        .Count == 16,
                    "a broad 4×4 block is preserved; visible corners are chamfered by the view"
                );
                VerifySpurs(grid, allowed);
                // Traverse length counts the longest continuous stretch, not the sum of re-entries.
                var route = new List<List<Vector2>>
                {
                    new List<Vector2> { new Vector2(0, 1.05f), new Vector2(4, 1.05f) },
                };
                var twoPieces = new List<int>();
                for (int x = 5; x < 10; x++)
                    twoPieces.Add(grid.Index(new Vector2(x * .1f + .05f, 1.05f)));
                for (int x = 20; x < 22; x++)
                    twoPieces.Add(grid.Index(new Vector2(x * .1f + .05f, 1.05f)));
                float traverse = RuleBasedBiomeLayoutProvider.TraverseLength(grid, twoPieces, route);
                Check(
                    Mathf.Abs(traverse - .5f) < .03f,
                    $"traverse is the longest continuous run (0.5m), not 0.7m ({traverse:F2})"
                );
                // Sound slot: biome cells ask for a biome slot, others for the material; the hold suppresses flapping.
                var manual = BiomeLayout.Manual(grid, new[] { grid.Index(new Vector2(2, 2)) }, 1, defs);
                Check(
                    MovementSoundResolver.Slot(grid, manual, new Vector2(2, 2))
                        == MovementSoundResolver.MaterialSlots + 1
                        && MovementSoundResolver.Slot(grid, manual, new Vector2(1, 1)) == (int)FloorMaterial.Stone
                        && MovementSoundResolver.Slot(grid, null, new Vector2(2, 2)) == (int)FloorMaterial.Stone,
                    "resolver: biome slot inside a patch, material slot elsewhere or when biomes are off"
                );
                var stabilizer = new SoundSlotStabilizer();
                Check(stabilizer.Update(3, 0, .4) == 3, "first request applies at once");
                Check(
                    stabilizer.Update(7, 0.1, .4) == 3
                        && stabilizer.Update(3, 0.2, .4) == 3
                        && stabilizer.Update(7, 0.3, .4) == 3,
                    "a flapping request never switches"
                );
                Check(
                    stabilizer.Update(7, 0.5, .4) == 3 && stabilizer.Update(7, 0.71, .4) == 7,
                    "a request held for the hold time switches"
                );
                // Review fix: a fast biome needs a longer patch (traverse / (speed × multiplier) ≥ minimum seconds).
                var fast = Definition("fast", new Color(.1f, .1f, .1f));
                fast.speedMultiplier = 1.2f;
                defs.Add(fast);
                var fastLayout = provider.Create(grid, navigation, new List<BiomeDefinition> { fast }, s, 23);
                Check(
                    fastLayout.Patches.Count >= 1,
                    $"setup: the fast biome still gets patches ({fastLayout.Summary})"
                );
                foreach (var p in fastLayout.Patches)
                    Check(
                        p.TraverseLength / (s.MoleSpeed * 1.2f) + .001f >= s.MinimumTraverseSeconds,
                        $"a 1.2× biome patch takes at least {s.MinimumTraverseSeconds}s to cross ({p.TraverseLength / (s.MoleSpeed * 1.2f):F2}s)"
                    );
                Check(
                    Mathf.Abs(
                        RuleBasedBiomeLayoutProvider.RequiredTraverse(s, fast)
                            - s.MoleSpeed * 1.2f * s.MinimumTraverseSeconds
                    ) < .0001f,
                    "RequiredTraverse scales with the multiplier"
                );
                // Stage 5: cell boundaries, the speed scale and the pitch mapping.
                var motion = new RouteMotion(new Vector2(.05f, .05f));
                motion.Follow(new[] { new Vector2(3, .05f) });
                Check(
                    Mathf.Abs(motion.DistanceToCellBoundary(.1f) - .05f) < .0001f,
                    "distance to the next grid line from a cell centre"
                );
                var onLine = new RouteMotion(new Vector2(.1f, .05f));
                onLine.Follow(new[] { new Vector2(3, .05f) });
                Check(
                    Mathf.Abs(onLine.DistanceToCellBoundary(.1f) - .1f) < .0001f,
                    "on a grid line the next line beyond counts"
                );
                var back = new RouteMotion(new Vector2(.1f, .05f));
                back.Follow(new[] { new Vector2(-3, .05f) });
                Check(
                    Mathf.Abs(back.DistanceToCellBoundary(.1f) - .1f) < .0001f,
                    "heading backwards counts the previous line"
                );
                var diagonal = new RouteMotion(new Vector2(.05f, .02f));
                diagonal.Follow(new[] { new Vector2(3, 2.97f) });
                Check(
                    Mathf.Abs(diagonal.DistanceToCellBoundary(.1f) - .05f * Mathf.Sqrt(2)) < .0001f,
                    "a diagonal heading stops at the first line of either axis"
                );
                Check(
                    float.IsPositiveInfinity(new RouteMotion(Vector2.zero).DistanceToCellBoundary(.1f)),
                    "not moving: no boundary"
                );
                var rules = new HuntRules
                {
                    HoleRadius = .4f,
                    ObstacleRadius = .3f,
                    DirectionOverlap = 45,
                    EscapeSampleLength = .5f,
                    EscapeConeDegrees = 90,
                    EscapeTieDegrees = 30,
                    Speed = .15f,
                    ExhaustedMultiplier = 2,
                    BreathSeconds = 40,
                    ScareLoss = .2f,
                    Threshold = .25f,
                    PauseSeconds = 2.5f,
                    RetrySeconds = 1,
                    RecoverySeconds = 3,
                    StompRange = 1.2f,
                    ObstacleLimit = 3,
                    MinimumEscapeDistance = 1.5f,
                    TrapCaptureBreath = .5f,
                    ObstacleBlockDegrees = 30,
                };
                var speedHoles = new[] { new Vector2(.5f, .5f), new Vector2(2.5f, .5f), new Vector2(3.5f, 3.5f) };
                Func<HuntSimulation> make = () =>
                    new HuntSimulation(
                        new HuntNavigation(grid, speedHoles, .4f, .3f),
                        rules,
                        new HuntInputQueue(),
                        0,
                        3
                    );
                var plain = make();
                var half = make();
                half.SpeedScale = p => .5f;
                plain.Tick(5);
                half.Tick(5);
                Check(
                    Mathf.Abs(plain.Motion.Travelled - .75f) < .001f
                        && Mathf.Abs(half.Motion.Travelled - .375f) < .001f,
                    $"a 0.5× floor halves the distance covered in the same time ({half.Motion.Travelled:F3} vs {plain.Motion.Travelled:F3})"
                );
                Check(
                    Mathf.Abs(plain.Breath - half.Breath) < .0001f && Mathf.Abs(plain.Elapsed - half.Elapsed) < .0001f,
                    "breath and time stay time-based on a slow floor (decision 12)"
                );
                Check(
                    Mathf.Abs(half.Speed - .075f) < .0001f && Mathf.Abs(half.BaseSpeed - .15f) < .0001f,
                    "Speed reports the scaled value, BaseSpeed the rule value"
                );
                Func<Vector2, float> band = p => p.x >= 1 && p.x < 2 ? .5f : 1;
                var one = make();
                one.SpeedScale = band;
                var many = make();
                many.SpeedScale = band;
                one.Tick(10);
                for (int i = 0; i < 100; i++)
                    many.Tick(.1f);
                Check(
                    (one.Motion.Position - many.Motion.Position).magnitude < .0001f
                        && Mathf.Abs(one.Motion.Travelled - many.Motion.Travelled) < .0001f
                        && Mathf.Abs(one.Breath - many.Breath) < .0001f,
                    "a slow band: one 10 s tick equals a hundred 0.1 s ticks (cell boundaries split the step)"
                );
                Check(
                    one.Motion.Travelled < plain.Motion.Travelled * 2 && one.Motion.Travelled > .75f,
                    $"the band slows only the part inside it ({one.Motion.Travelled:F3} m in 10 s; 1.5 m plain, 0.75 m half)"
                );
                var unchanged = make();
                unchanged.SpeedScale = p => 1;
                var bare = make();
                unchanged.Tick(7.3f);
                bare.Tick(7.3f);
                Check(
                    (unchanged.Motion.Position - bare.Motion.Position).magnitude < .00001f
                        && unchanged.Destination == bare.Destination,
                    "a scale of 1 reproduces the unscaled simulation exactly"
                );
                var guarded = make();
                guarded.SpeedScale = p => 0;
                guarded.Tick(1);
                Check(
                    Mathf.Abs(guarded.Motion.Travelled - .15f) < .0001f,
                    "an invalid scale (0) falls back to 1 instead of freezing the mole"
                );
                Check(
                    Mathf.Abs(MovementSoundResolver.PitchFor(1, .85f, 1.2f) - 1) < .0001f
                        && Mathf.Abs(MovementSoundResolver.PitchFor(.5f, .85f, 1.2f) - .85f) < .0001f
                        && Mathf.Abs(MovementSoundResolver.PitchFor(1.5f, .85f, 1.2f) - 1.2f) < .0001f
                        && Mathf.Abs(MovementSoundResolver.PitchFor(.25f, .85f, 1.2f) - .85f) < .0001f
                        && Mathf.Abs(MovementSoundResolver.PitchFor(3, .85f, 1.2f) - 1.2f) < .0001f
                        && Mathf.Abs(MovementSoundResolver.PitchFor(.6f, .85f, 1.2f) - .88f) < .0001f
                        && Mathf.Abs(MovementSoundResolver.PitchFor(1.2f, .85f, 1.2f) - 1.08f) < .0001f,
                    "pitch mapping: 0.5× → 0.85, 1× → 1, 1.5× → 1.2, linear between and clamped"
                );
                return new { passed = checks.Count, checks = checks.ToArray() };
            }
            finally
            {
                foreach (var d in defs)
                    UnityEngine.Object.DestroyImmediate(d);
            }
        }

        static void VerifySpurs(FloorGrid grid, bool[] allowed)
        {
            var empty = new bool[grid.Count];
            for (int rotation = 0; rotation < 4; rotation++)
            for (int width = 1; width <= 2; width++)
            for (int depth = 1; depth <= 2; depth++)
            {
                int Cell(int x, int z)
                {
                    for (int turn = 0; turn < rotation; turn++)
                    {
                        int oldX = x;
                        x = -z;
                        z = oldX;
                    }
                    return (z + 15) * grid.Width + x + 15;
                }
                var core = new HashSet<int>();
                for (int x = 0; x < 6; x++)
                for (int z = 0; z < 6; z++)
                    core.Add(Cell(x, z));
                var patch = new List<int>(core);
                for (int x = -depth; x < 0; x++)
                for (int z = 2; z < 2 + width; z++)
                    patch.Add(Cell(x, z));
                var clean = RuleBasedBiomeLayoutProvider.Open(grid, patch, allowed, empty, empty);
                Check(
                    core.SetEquals(clean),
                    $"rotation {rotation}, spur {depth}×{width}: remove attached thin spur and preserve broad body"
                );
            }
            // Exact outline from the seed-317 swamp preview, before the diagonal view exposed its left spur.
            var rows = new[]
            {
                ".###...",
                "#####..",
                "#####..",
                ".####..",
                "..####.",
                "..#####",
                "..#####",
                "...####",
                "....###",
                ".....#.",
            };
            var swamp = new List<int>();
            for (int z = 0; z < rows.Length; z++)
            for (int x = 0; x < rows[z].Length; x++)
                if (rows[z][x] == '#')
                    swamp.Add((z + 5) * grid.Width + x + 5);
            var result = RuleBasedBiomeLayoutProvider.Open(grid, swamp, allowed, empty, empty);
            Check(
                !result.Contains(6 * grid.Width + 5)
                    && !result.Contains(7 * grid.Width + 5)
                    && !result.Contains(14 * grid.Width + 10),
                "Swamp preview regression: both left protrusion cells and the one-cell top tip are removed"
            );
            Check(
                result.Count > 0 && RuleBasedBiomeLayoutProvider.LargestComponent(grid, result).Count == result.Count,
                "Swamp preview regression: broad body remains connected"
            );
            Check(new HashSet<int>(result).IsSubsetOf(swamp), "Cleaning never expands the gameplay area");
            Check(
                new HashSet<int>(result).SetEquals(
                    RuleBasedBiomeLayoutProvider.Open(grid, result, allowed, empty, empty)
                ),
                "Repeated cleaning is stable, without progressive shrinking"
            );
        }
    }
}
