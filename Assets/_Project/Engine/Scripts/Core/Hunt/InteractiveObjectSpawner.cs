using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>
    /// Rule-based object placement (plan stage 4). Deterministic for the same inputs and seed; index-ordered passes
    /// and one seeded random. Biome patches get their own objects first, the rest of the count goes to common objects
    /// on plain floor; kinds alternate so scare and lure never differ by more than one. Nothing here touches the grid
    /// or the mole's routes: objects are not obstacles.
    /// </summary>
    public static class InteractiveObjectSpawner
    {
        public static string Tag(FloorGrid grid, BiomeLayout biomes, int cell)
        {
            var biome =
                biomes?.Definitions != null
                && biomes.BiomeAt(cell) >= 0
                && biomes.BiomeAt(cell) < biomes.Definitions.Count
                    ? biomes.Definitions[biomes.BiomeAt(cell)]
                    : null;
            return biome != null ? FloorTags.Biome(biome.Id) : FloorTags.Real(grid[cell].Material);
        }

        public static InteractiveObjectLayout Create(
            FloorGrid grid,
            HuntNavigation navigation,
            BiomeLayout biomes,
            IReadOnlyList<InteractiveObjectDefinition> definitions,
            InteractiveObjectSettings s,
            int seed
        )
        {
            if (grid == null)
                throw new ArgumentNullException(nameof(grid));
            if (definitions == null || definitions.Count == 0)
                return new InteractiveObjectLayout(
                    new List<InteractiveObjectPlacement>(),
                    definitions,
                    seed,
                    "no definitions"
                );
            var placing = new Placing(grid, navigation, biomes, definitions, s, seed);
            placing.PlaceInBiomes();
            placing.PlaceOnPlainFloor();
            placing.PlaceMissingKinds();
            return placing.Layout();
        }

        /// <summary>How a cell is weighed when an object is drawn for it.</summary>
        enum CellScoring
        {
            /// <summary>The route band: nothing on the route, most beside it, less further out.</summary>
            RouteBand,

            /// <summary>Relaxed: any cell off the route counts the same.</summary>
            OffRoute,

            /// <summary>
            /// Inside a biome patch. The patch follows the route, so no cell is excluded for being on it, but a cell
            /// the object's effect radius cannot reach the route from is no candidate at all (a useless object would
            /// only take count and spacing).
            /// </summary>
            BiomePatch,
        }

        /// <summary>One placement: the scored cells, what is placed so far, and the passes that place.</summary>
        sealed class Placing
        {
            static readonly Vector2Int[] Four = { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down };

            readonly FloorGrid grid;
            readonly HuntNavigation navigation;
            readonly BiomeLayout biomes;
            readonly IReadOnlyList<InteractiveObjectDefinition> definitions;
            readonly InteractiveObjectSettings s;
            readonly int seed;
            readonly System.Random random;
            readonly float[] footprints;
            readonly List<List<Vector2>> routes = new List<List<Vector2>>();
            readonly float[] routeDistance;
            readonly float[] score;
            readonly bool[] allowed;
            readonly int target;
            readonly List<InteractiveObjectPlacement> placed = new List<InteractiveObjectPlacement>();
            readonly StringBuilder log = new StringBuilder();
            readonly Dictionary<string, List<int>> plain = new Dictionary<string, List<int>>();
            readonly List<string> plainTags = new List<string>();
            int scares,
                lures;

            public Placing(
                FloorGrid grid,
                HuntNavigation navigation,
                BiomeLayout biomes,
                IReadOnlyList<InteractiveObjectDefinition> definitions,
                InteractiveObjectSettings s,
                int seed
            )
            {
                this.grid = grid;
                this.navigation = navigation;
                this.biomes = biomes;
                this.definitions = definitions;
                this.s = s;
                this.seed = seed;
                random = new System.Random(seed);
                footprints = new float[definitions.Count];
                for (int d = 0; d < definitions.Count; d++)
                    footprints[d] = definitions[d] ? definitions[d].FootprintRadius : 0;
                for (int a = 0; a < navigation.Holes.Count; a++)
                for (int b = a + 1; b < navigation.Holes.Count; b++)
                {
                    var path = navigation.Find(navigation.Holes[a], b);
                    if (path != null)
                        routes.Add(new List<Vector2>(path.Points));
                }
                routeDistance = new float[grid.Count];
                score = new float[grid.Count];
                allowed = new bool[grid.Count];
                ScoreCells();
                float cellArea = grid.CellSize * grid.CellSize;
                target = Mathf.Clamp(
                    Mathf.FloorToInt(grid.PlayableCellCount * cellArea / Mathf.Max(.1f, s.AreaPerObject)),
                    2,
                    Mathf.Max(2, s.Maximum)
                );
                GroupPlainFloor();
            }

            /// <summary>Candidate cells with their route score; exclusions are hard.</summary>
            void ScoreCells()
            {
                for (int i = 0; i < grid.Count; i++)
                {
                    // Unknown floor (observed but no material verdict yet) gets nothing; direct and interpolated verdicts both count.
                    if (!grid[i].Observed || grid[i].Source == MaterialSource.Unknown)
                        continue;
                    var p = grid.Centre(i);
                    if (Excluded(p))
                        continue;
                    float d = float.PositiveInfinity;
                    foreach (var route in routes)
                        for (int k = 1; k < route.Count; k++)
                            d = Mathf.Min(d, HuntNavigation.DistanceToSegment(p, route[k - 1], route[k]));
                    routeDistance[i] = d;
                    allowed[i] = true;
                    score[i] =
                        d < s.RouteNear ? 0
                        : d <= s.RouteFull ? 1
                        : d >= s.RouteBand ? 0
                        : 1 - (d - s.RouteFull) / (s.RouteBand - s.RouteFull);
                }
            }

            bool Excluded(Vector2 p)
            {
                foreach (var h in navigation.Holes)
                    if (Vector2.Distance(p, h) < s.HoleMargin)
                        return true;
                foreach (var o in navigation.Obstacles)
                    if (Vector2.Distance(p, o) < s.ObstacleMargin)
                        return true;
                return false;
            }

            /// <summary>The plain floor's candidate cells by real-material tag, tags in ordinal order.</summary>
            void GroupPlainFloor()
            {
                for (int i = 0; i < grid.Count; i++)
                {
                    if (!allowed[i] || biomes != null && biomes.BiomeAt(i) >= 0)
                        continue;
                    string tag = Tag(grid, biomes, i);
                    if (!plain.TryGetValue(tag, out var list))
                        plain[tag] = list = new List<int>();
                    list.Add(i);
                }
                plainTags.AddRange(plain.Keys);
                plainTags.Sort(StringComparer.Ordinal);
            }

            /// <summary>The kind that is behind.</summary>
            InteractiveEffect Next() => scares <= lures ? InteractiveEffect.Scare : InteractiveEffect.Lure;

            static InteractiveEffect Other(InteractiveEffect effect) =>
                effect == InteractiveEffect.Scare ? InteractiveEffect.Lure : InteractiveEffect.Scare;

            int Count(InteractiveEffect effect) => effect == InteractiveEffect.Scare ? scares : lures;

            void Counted(InteractiveEffect effect, int change)
            {
                if (effect == InteractiveEffect.Scare)
                    scares += change;
                else
                    lures += change;
            }

            /// <summary>Whether an object of this definition would stand clear of the placed objects, the holes and the obstacles.</summary>
            bool Far(Vector2 p, int definition)
            {
                float radius = footprints[definition];
                foreach (var o in placed)
                    if (
                        Vector2.Distance(o.Position, p)
                        < Mathf.Max(s.Spacing, radius + footprints[o.Definition] + VisualFootprint.Gap)
                    )
                        return false;
                foreach (var h in navigation.Holes)
                    if (
                        Vector2.Distance(h, p)
                        < Mathf.Max(s.HoleMargin, radius + s.HoleVisualRadius + VisualFootprint.Gap)
                    )
                        return false;
                foreach (var o in navigation.Obstacles)
                    if (
                        Vector2.Distance(o, p)
                        < Mathf.Max(s.ObstacleMargin, radius + navigation.ObstacleRadius + VisualFootprint.Gap)
                    )
                        return false;
                return true;
            }

            /// <summary>Whether the object's effect reaches a route from there.</summary>
            bool Usable(Vector2 p, InteractiveObjectDefinition d)
            {
                foreach (var route in routes)
                    for (int k = 1; k < route.Count; k++)
                        if (HuntNavigation.DistanceToSegment(p, route[k - 1], route[k]) <= d.radius)
                            return true;
                return false;
            }

            float CellScore(int cell, CellScoring scoring) =>
                scoring == CellScoring.BiomePatch ? Mathf.Max(routeDistance[cell], .05f)
                : scoring == CellScoring.OffRoute ? (routeDistance[cell] < s.RouteNear ? 0 : 1)
                : score[cell];

            /// <summary>
            /// Places one object of the effect on one of the cells: a weighted draw over (cell score × definition
            /// weight) among definitions that allow the tag and match the effect. Returns the cell, or -1 when
            /// nothing fits.
            /// </summary>
            int Pick(IReadOnlyList<int> cells, string tag, InteractiveEffect effect, CellScoring scoring)
            {
                var options = new List<(int cell, int def, float w)>();
                float total = 0;
                foreach (int c in cells)
                {
                    if (!allowed[c])
                        continue;
                    float cellScore = CellScore(c, scoring);
                    if (cellScore <= 0)
                        continue;
                    for (int d = 0; d < definitions.Count; d++)
                    {
                        var def = definitions[d];
                        if (def == null || def.effect != effect || def.weight <= 0 || !def.Allows(tag))
                            continue;
                        if (!Far(grid.Centre(c), d))
                            continue;
                        if (scoring == CellScoring.BiomePatch && routeDistance[c] > def.radius)
                            continue;
                        options.Add((c, d, cellScore * def.weight));
                        total += cellScore * def.weight;
                    }
                }
                if (options.Count == 0)
                    return -1;
                double pick = random.NextDouble() * total;
                var chosen = options[options.Count - 1];
                foreach (var o in options)
                {
                    pick -= o.w;
                    if (pick <= 0)
                    {
                        chosen = o;
                        break;
                    }
                }
                var position = grid.Centre(chosen.cell);
                var definition = definitions[chosen.def];
                placed.Add(new InteractiveObjectPlacement(position, chosen.def, tag, Usable(position, definition)));
                Counted(effect, 1);
                return chosen.cell;
            }

            bool PickPlain(InteractiveEffect effect, CellScoring scoring)
            {
                foreach (var t in plainTags)
                    if (Pick(plain[t], t, effect, scoring) >= 0)
                        return true;
                return false;
            }

            /// <summary>1. One (or two) per biome patch, inner cells only, the patch's own tag.</summary>
            public void PlaceInBiomes()
            {
                if (biomes == null)
                    return;
                foreach (var patch in biomes.Patches)
                {
                    if (placed.Count >= target)
                        break;
                    var inner = InnerCells(patch);
                    string tag = Tag(grid, biomes, patch.Cells[0]);
                    int wanted = patch.Area + .0001f >= s.DoublePatchArea ? 2 : 1;
                    for (int k = 0; k < wanted && placed.Count < target; k++)
                    {
                        // The kind that is behind first; if no definition of that kind lives on this biome, the other kind.
                        var effect = Next();
                        if (
                            Pick(inner, tag, effect, CellScoring.BiomePatch) < 0
                            && Pick(inner, tag, Other(effect), CellScoring.BiomePatch) < 0
                        )
                            break;
                    }
                }
            }

            /// <summary>The patch's cells whose four neighbours are all of the same biome.</summary>
            List<int> InnerCells(BiomePatch patch)
            {
                var inner = new List<int>();
                foreach (int c in patch.Cells)
                {
                    int x = c % grid.Width,
                        z = c / grid.Width;
                    bool edge = false;
                    foreach (var d in Four)
                    {
                        int nx = x + d.x,
                            nz = z + d.y;
                        if (
                            nx < 0
                            || nz < 0
                            || nx >= grid.Width
                            || nz >= grid.Depth
                            || biomes.BiomeAt(nz * grid.Width + nx) != patch.Biome
                        )
                        {
                            edge = true;
                            break;
                        }
                    }
                    if (!edge)
                        inner.Add(c);
                }
                return inner;
            }

            /// <summary>2. Common objects on plain floor, by real-material tag, alternating kinds.</summary>
            public void PlaceOnPlainFloor()
            {
                // The kind with fewer objects goes first; a kind that once found no room never will (candidates only shrink),
                // so its flag stays set and the other kind fills the rest. The counters count real placements only.
                bool scareFull = false,
                    lureFull = false;
                while (placed.Count < target && !(scareFull && lureFull))
                {
                    var effect = Next();
                    if (effect == InteractiveEffect.Scare && scareFull)
                        effect = InteractiveEffect.Lure;
                    else if (effect == InteractiveEffect.Lure && lureFull)
                        effect = InteractiveEffect.Scare;
                    if (!PickPlain(effect, CellScoring.RouteBand))
                    {
                        if (effect == InteractiveEffect.Scare)
                            scareFull = true;
                        else
                            lureFull = true;
                    }
                }
                if (scareFull && placed.Count < target || scareFull && lures > scares + 1)
                    log.Append(" · scare: out of room");
                if (lureFull && placed.Count < target || lureFull && scares > lures + 1)
                    log.Append(" · lure: out of room");
            }

            /// <summary>
            /// 3. A kind that is still missing gets one object with the route score relaxed (exclusions stay), within
            /// the cap: when full, the last object of the other kind makes room (and comes back if nothing fits anyway).
            /// </summary>
            public void PlaceMissingKinds()
            {
                foreach (var effect in new[] { InteractiveEffect.Scare, InteractiveEffect.Lure })
                {
                    if (Count(effect) > 0)
                        continue;
                    InteractiveObjectPlacement removed = null;
                    if (placed.Count >= target)
                    {
                        for (int i = placed.Count - 1; i >= 0; i--)
                            if (definitions[placed[i].Definition].effect != effect)
                            {
                                removed = placed[i];
                                placed.RemoveAt(i);
                                break;
                            }
                        if (removed == null)
                            continue;
                        Counted(Other(effect), -1);
                    }
                    if (!PickPlain(effect, CellScoring.OffRoute))
                    {
                        log.Append($" · no room for a {effect} object");
                        if (removed != null)
                        {
                            placed.Add(removed);
                            Counted(Other(effect), 1);
                        }
                    }
                }
            }

            public InteractiveObjectLayout Layout()
            {
                int scareCount = 0,
                    lureCount = 0,
                    usable = 0;
                foreach (var o in placed)
                {
                    if (definitions[o.Definition].effect == InteractiveEffect.Scare)
                        scareCount++;
                    else
                        lureCount++;
                    if (o.Usable)
                        usable++;
                }
                log.Insert(
                    0,
                    $"target={target} placed={placed.Count} scare={scareCount} lure={lureCount} usable={usable}"
                );
                return new InteractiveObjectLayout(placed, definitions, seed, log.ToString());
            }
        }
    }
}
