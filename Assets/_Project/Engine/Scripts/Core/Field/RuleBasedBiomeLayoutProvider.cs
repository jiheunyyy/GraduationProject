using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>
    /// Rule-based biome placement (plan stage 3). Every pass walks cells in index order and draws from one seeded
    /// random, so the same inputs give the same layout whatever order the holes or obstacles were listed in.
    /// 1 regions of equal confirmed material → 2 large enough regions → 3 exclusions → 4 route proximity score →
    /// 5 grow a patch, open it with the configured square support, keep the main piece → 6 continuous traverse length → 7 caps → 8 biome by least-used weighted random.
    /// </summary>
    public sealed class RuleBasedBiomeLayoutProvider : IBiomeLayoutProvider
    {
        public static float TargetArea(float regionArea, BiomeSettings s) =>
            Mathf.Min(
                Mathf.Max(s.PatchTargetArea, regionArea * s.PatchAreaShare),
                s.MaximumPatchArea,
                regionArea * s.CoverageShare
            );

        static readonly Vector2Int[] Four = { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down };

        public BiomeLayout Create(
            FloorGrid grid,
            HuntNavigation navigation,
            IReadOnlyList<BiomeDefinition> definitions,
            BiomeSettings s,
            int seed
        )
        {
            if (grid == null)
                throw new ArgumentNullException(nameof(grid));
            s.Validate();
            var map = new int[grid.Count];
            for (int i = 0; i < map.Length; i++)
                map[i] = -1;
            var patches = new List<BiomePatch>();
            var regionCells = MaterialRegions(grid);
            var candidates = CandidateRegions(grid, regionCells, s);
            var log = new StringBuilder($"regions={regionCells.Count} candidates={candidates.Count}");
            if (candidates.Count == 0 || definitions == null || definitions.Count == 0)
                log.Append(" · no candidate region or no definitions");
            else
            {
                var placing = new Placing(grid, navigation, definitions, s, new System.Random(seed), map, patches, log);
                // 5~8 per candidate region, regions in index order.
                foreach (int r in candidates)
                {
                    if (patches.Count >= s.MaximumPatches)
                        break;
                    placing.PlaceIn(r, regionCells[r]);
                }
                log.Append($" · patches={patches.Count}");
            }
            return new BiomeLayout(
                map,
                patches,
                definitions,
                seed,
                regionCells.Count,
                candidates.Count,
                log.ToString()
            );
        }

        /// <summary>1. Regions of the same confirmed material (4-connected, index order), each with its cells sorted.</summary>
        static List<List<int>> MaterialRegions(FloorGrid grid)
        {
            int n = grid.Count;
            var region = new int[n];
            for (int i = 0; i < n; i++)
                region[i] = -1;
            var regionCells = new List<List<int>>();
            for (int i = 0; i < n; i++)
            {
                if (region[i] >= 0 || !grid[i].Observed || !grid[i].DirectMaterial.HasValue)
                    continue;
                var material = grid[i].DirectMaterial.Value;
                int id = regionCells.Count;
                var cells = new List<int>();
                var queue = new Queue<int>();
                queue.Enqueue(i);
                region[i] = id;
                while (queue.Count > 0)
                {
                    int c = queue.Dequeue();
                    cells.Add(c);
                    foreach (var d in Four)
                    {
                        int x = c % grid.Width + d.x,
                            z = c / grid.Width + d.y;
                        if (x < 0 || z < 0 || x >= grid.Width || z >= grid.Depth)
                            continue;
                        int k = z * grid.Width + x;
                        if (region[k] >= 0 || !grid[k].Observed || grid[k].DirectMaterial != material)
                            continue;
                        region[k] = id;
                        queue.Enqueue(k);
                    }
                }
                cells.Sort();
                regionCells.Add(cells);
            }
            return regionCells;
        }

        /// <summary>2. Regions big enough to need a biome: by area, or by their share of the playable floor.</summary>
        static List<int> CandidateRegions(FloorGrid grid, List<List<int>> regionCells, BiomeSettings s)
        {
            float cellArea = grid.CellSize * grid.CellSize;
            var candidates = new List<int>();
            for (int r = 0; r < regionCells.Count; r++)
            {
                float area = regionCells[r].Count * cellArea;
                if (
                    area + .0001f >= s.RegionMinimumArea
                    || grid.PlayableCellCount > 0
                        && area / (grid.PlayableCellCount * cellArea) + .0001f >= s.RegionMinimumShare
                )
                    candidates.Add(r);
            }
            return candidates;
        }

        /// <summary>
        /// Steps 3 to 8 of one layout: the grid's exclusions and route scores, the cells already given away, and the
        /// patches placed so far.
        /// </summary>
        sealed class Placing
        {
            readonly FloorGrid grid;
            readonly IReadOnlyList<BiomeDefinition> definitions;
            readonly BiomeSettings s;
            readonly System.Random random;
            readonly int[] map;
            readonly List<BiomePatch> patches;
            readonly StringBuilder log;
            readonly List<List<Vector2>> routes;
            readonly bool[] excluded;
            readonly float[] score;
            readonly float[] noise;

            /// <summary>Patch cells plus their gap.</summary>
            readonly bool[] taken;
            readonly float cellArea;
            readonly float minimumTraverse;
            readonly int gapCells;

            public Placing(
                FloorGrid grid,
                HuntNavigation navigation,
                IReadOnlyList<BiomeDefinition> definitions,
                BiomeSettings s,
                System.Random random,
                int[] map,
                List<BiomePatch> patches,
                StringBuilder log
            )
            {
                this.grid = grid;
                this.definitions = definitions;
                this.s = s;
                this.random = random;
                this.map = map;
                this.patches = patches;
                this.log = log;
                int n = grid.Count;
                cellArea = grid.CellSize * grid.CellSize;
                routes = Routes(navigation);
                excluded = new bool[n];
                score = new float[n];
                ScoreCells(navigation);
                minimumTraverse = MinimumTraverse();
                noise = new float[n];
                for (int i = 0; i < n; i++)
                    noise[i] = (float)random.NextDouble();
                gapCells = Mathf.CeilToInt(s.PatchGap / grid.CellSize);
                taken = new bool[n];
            }

            /// <summary>3 + 4. Exclusions and route proximity, once for the whole grid.</summary>
            void ScoreCells(HuntNavigation navigation)
            {
                for (int i = 0; i < excluded.Length; i++)
                {
                    var p = grid.Centre(i);
                    foreach (var hole in navigation.Holes)
                        if (Vector2.Distance(p, hole) < s.HoleExclusionRadius)
                        {
                            excluded[i] = true;
                            break;
                        }
                    if (!excluded[i])
                        foreach (var o in navigation.Obstacles)
                            if (Vector2.Distance(p, o) < s.ObstacleRadius)
                            {
                                excluded[i] = true;
                                break;
                            }
                    float distance = RouteDistance(p, routes);
                    score[i] =
                        distance <= s.RouteNear ? 1
                        : distance >= s.RouteBand ? 0
                        : 1 - (distance - s.RouteNear) / (s.RouteBand - s.RouteNear);
                }
            }

            /// <summary>The cheapest traverse any definition accepts (a slow biome needs less); ChooseBiome re-checks per definition.</summary>
            float MinimumTraverse()
            {
                float minimum = float.PositiveInfinity;
                foreach (var d in definitions)
                    if (d != null && d.weight > 0)
                        minimum = Mathf.Min(minimum, RequiredTraverse(s, d));
                return float.IsPositiveInfinity(minimum) ? s.MoleSpeed * s.MinimumTraverseSeconds : minimum;
            }

            /// <summary>5 to 8 for one candidate region: draws centres and grows patches until the region's budget is used.</summary>
            public void PlaceIn(int r, List<int> cells)
            {
                float regionArea = cells.Count * cellArea;
                // A small qualifying region should still fit one smaller patch rather than lose all biomes.
                float targetArea = TargetArea(regionArea, s);
                int budget = Mathf.Min(
                    s.PatchesPerRegion,
                    Mathf.FloorToInt(regionArea * s.CoverageShare / Mathf.Max(.01f, targetArea) + .0001f)
                );
                float used = 0;
                int placed = 0,
                    attempts = 0;
                var inRegion = new bool[excluded.Length];
                foreach (int c in cells)
                    inRegion[c] = true;
                while (placed < budget && patches.Count < s.MaximumPatches && attempts++ < budget * s.AttemptsPerPatch)
                {
                    int centre = DrawCentre(cells);
                    if (centre < 0)
                        break;
                    var patch = Grow(grid, centre, inRegion, excluded, taken, noise, score, targetArea / cellArea, s);
                    patch = Open(grid, patch, inRegion, excluded, taken, s.MinimumWidthCells);
                    patch = LargestComponent(grid, patch);
                    float area = patch.Count * cellArea;
                    float traverse = TraverseLength(grid, patch, routes);
                    bool ok =
                        patch.Count > 0
                        && area <= s.MaximumPatchArea + .0001f
                        && traverse + .0001f >= minimumTraverse
                        && used + area <= regionArea * s.CoverageShare + .0001f;
                    if (!ok)
                    {
                        // Give up on this centre (and its neighbourhood) so the next draw tries elsewhere.
                        MarkGap(grid, new List<int> { centre }, taken, gapCells);
                        log.Append(
                            $" · region {r} rejected patch at {centre} (area {area:F2}, traverse {traverse:F2})"
                        );
                        continue;
                    }
                    // The traverse check above used the base speed; each biome re-checks it with its own speed multiplier
                    // (a fast biome needs a longer patch), so a patch that fits no biome is dropped and another centre tried.
                    int biome = ChooseBiome(grid, patch, definitions, s, patches, map, random, traverse);
                    if (biome < 0)
                    {
                        MarkGap(grid, new List<int> { centre }, taken, gapCells);
                        log.Append($" · region {r}: no biome fits patch at {centre} (traverse {traverse:F2}m)");
                        continue;
                    }
                    patch.Sort();
                    foreach (int c in patch)
                        map[c] = biome;
                    MarkGap(grid, patch, taken, gapCells);
                    patches.Add(new BiomePatch(biome, r, patch, area, traverse));
                    used += area;
                    placed++;
                }
            }

            /// <summary>A weighted draw among the region's cells that are allowed, free and scored; -1 when there is none.</summary>
            int DrawCentre(List<int> cells)
            {
                float total = 0;
                var centres = new List<int>();
                foreach (int c in cells)
                    if (!excluded[c] && !taken[c] && score[c] > 0)
                    {
                        centres.Add(c);
                        total += score[c];
                    }
                if (centres.Count == 0)
                    return -1;
                double pick = random.NextDouble() * total;
                foreach (int c in centres)
                {
                    pick -= score[c];
                    if (pick <= 0)
                        return c;
                }
                return centres[centres.Count - 1];
            }
        }

        static List<List<Vector2>> Routes(HuntNavigation navigation)
        {
            var routes = new List<List<Vector2>>();
            for (int a = 0; a < navigation.Holes.Count; a++)
            for (int b = a + 1; b < navigation.Holes.Count; b++)
            {
                var path = navigation.Find(navigation.Holes[a], b);
                if (path != null)
                    routes.Add(new List<Vector2>(path.Points));
            }
            return routes;
        }

        static float RouteDistance(Vector2 p, List<List<Vector2>> routes)
        {
            float best = float.PositiveInfinity;
            foreach (var route in routes)
                for (int i = 1; i < route.Count; i++)
                    best = Mathf.Min(best, HuntNavigation.DistanceToSegment(p, route[i - 1], route[i]));
            return best;
        }

        /// <summary>
        /// Grow a rotated ellipse with coherent noise from the centre, up to the target cell count.
        /// Cells near a route are cheaper, so the patch leans towards the route instead of growing away from it and
        /// then failing the traverse check (route score 1 = free, 0 = three cells of extra distance).
        /// </summary>
        static List<int> Grow(
            FloorGrid grid,
            int centre,
            bool[] inRegion,
            bool[] excluded,
            bool[] taken,
            float[] noise,
            float[] routeScore,
            float targetCells,
            BiomeSettings settings
        )
        {
            var patch = new List<int>();
            var inPatch = new HashSet<int> { centre };
            var frontier = new List<int> { centre };
            var c0 = grid.Centre(centre);
            float angle = noise[centre] * Mathf.PI * 2,
                co = Mathf.Cos(angle),
                si = Mathf.Sin(angle);
            float stretch = Mathf.Lerp(
                settings.StretchMinimum,
                settings.StretchMaximum,
                noise[(centre + 1) % noise.Length]
            );
            float phase = noise[(centre + 2) % noise.Length] * 100;
            while (frontier.Count > 0 && patch.Count < targetCells)
            {
                int bestIndex = 0;
                float bestKey = float.PositiveInfinity;
                for (int i = 0; i < frontier.Count; i++)
                {
                    int k = frontier[i];
                    Vector2 p = grid.Centre(k) - c0;
                    var rotated = new Vector2((co * p.x - si * p.y) / stretch, (si * p.x + co * p.y) * stretch);
                    // World-space noise controls the size of coherent lobes.
                    float variation =
                        Mathf.PerlinNoise(p.x / settings.NoiseWorldSize + phase, p.y / settings.NoiseWorldSize + phase)
                        * settings.NoiseStrength;
                    float key =
                        rotated.magnitude / grid.CellSize + variation + (1 - routeScore[k]) * settings.RouteAttraction;
                    if (key < bestKey)
                    {
                        bestKey = key;
                        bestIndex = i;
                    }
                }
                int c = frontier[bestIndex];
                frontier.RemoveAt(bestIndex);
                patch.Add(c);
                foreach (var d in Four)
                {
                    int x = c % grid.Width + d.x,
                        z = c / grid.Width + d.y;
                    if (x < 0 || z < 0 || x >= grid.Width || z >= grid.Depth)
                        continue;
                    int k = z * grid.Width + x;
                    if (!inRegion[k] || excluded[k] || taken[k] || !inPatch.Add(k))
                        continue;
                    frontier.Add(k);
                }
            }
            return patch;
        }

        /// <summary>
        /// Keep only cells covered by a full minimumWidthCells square. Supports odd and even widths.
        /// Opening only removes cells; the view separately chamfers corners for a diagonal outline.
        /// </summary>
        public static List<int> Open(
            FloorGrid grid,
            List<int> patch,
            bool[] inRegion,
            bool[] excluded,
            bool[] taken,
            int minimumWidthCells = 3
        )
        {
            if (minimumWidthCells < 1)
                throw new ArgumentOutOfRangeException(nameof(minimumWidthCells));
            var set = new HashSet<int>(patch);
            bool Allowed(int k) => inRegion[k] && !excluded[k] && !taken[k];
            bool Has(HashSet<int> s, int x, int z) =>
                x >= 0 && z >= 0 && x < grid.Width && z < grid.Depth && s.Contains(z * grid.Width + x);
            var eroded = new HashSet<int>();
            foreach (int c in set)
            {
                int cx = c % grid.Width,
                    cz = c / grid.Width;
                bool full = true;
                for (int dz = 0; dz < minimumWidthCells && full; dz++)
                for (int dx = 0; dx < minimumWidthCells; dx++)
                    if (!Has(set, cx + dx, cz + dz))
                    {
                        full = false;
                        break;
                    }
                if (full)
                    eroded.Add(c);
            }
            var result = new List<int>();
            foreach (int c in eroded)
            {
                int cx = c % grid.Width,
                    cz = c / grid.Width;
                for (int dz = 0; dz < minimumWidthCells; dz++)
                for (int dx = 0; dx < minimumWidthCells; dx++)
                {
                    int x = cx + dx,
                        z = cz + dz;
                    if (x < 0 || z < 0 || x >= grid.Width || z >= grid.Depth)
                        continue;
                    int k = z * grid.Width + x;
                    if (Allowed(k) && !result.Contains(k))
                        result.Add(k);
                }
            }
            result.Sort();
            return result;
        }

        public static List<int> LargestComponent(FloorGrid grid, List<int> patch)
        {
            var set = new HashSet<int>(patch);
            var seen = new HashSet<int>();
            var best = new List<int>();
            foreach (int start in patch)
            {
                if (!seen.Add(start))
                    continue;
                var component = new List<int>();
                var queue = new Queue<int>();
                queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    int c = queue.Dequeue();
                    component.Add(c);
                    foreach (var d in Four)
                    {
                        int x = c % grid.Width + d.x,
                            z = c / grid.Width + d.y;
                        if (x < 0 || z < 0 || x >= grid.Width || z >= grid.Depth)
                            continue;
                        int k = z * grid.Width + x;
                        if (set.Contains(k) && seen.Add(k))
                            queue.Enqueue(k);
                    }
                }
                if (component.Count > best.Count)
                    best = component;
            }
            best.Sort();
            return best;
        }

        /// <summary>Longest continuous stretch of any route inside the patch (sampled every quarter cell).</summary>
        public static float TraverseLength(FloorGrid grid, List<int> patch, List<List<Vector2>> routes)
        {
            var set = new HashSet<int>(patch);
            float best = 0,
                step = grid.CellSize * .25f;
            foreach (var route in routes)
            {
                float run = 0;
                for (int i = 1; i < route.Count; i++)
                {
                    Vector2 a = route[i - 1],
                        b = route[i];
                    float length = Vector2.Distance(a, b);
                    int steps = Mathf.Max(1, Mathf.CeilToInt(length / step));
                    for (int k = 1; k <= steps; k++)
                    {
                        var p = Vector2.Lerp(a, b, (float)k / steps);
                        if (set.Contains(grid.Index(p)))
                        {
                            run += length / steps;
                            best = Mathf.Max(best, run);
                        }
                        else
                            run = 0;
                    }
                }
            }
            return best;
        }

        static void MarkGap(FloorGrid grid, List<int> cells, bool[] taken, int reach)
        {
            foreach (int c in cells)
            {
                int cx = c % grid.Width,
                    cz = c / grid.Width;
                for (int dz = -reach; dz <= reach; dz++)
                for (int dx = -reach; dx <= reach; dx++)
                {
                    int x = cx + dx,
                        z = cz + dz;
                    if (x < 0 || z < 0 || x >= grid.Width || z >= grid.Depth)
                        continue;
                    taken[z * grid.Width + x] = true;
                }
            }
        }

        /// <summary>Weighted draw among the least-used eligible definitions; floor brightness does not filter candidates.</summary>
        /// <summary>Minimum traverse length for a biome: the mole must take MinimumTraverseSeconds to cross it at that biome's speed.</summary>
        public static float RequiredTraverse(BiomeSettings s, BiomeDefinition definition) =>
            s.MoleSpeed * Mathf.Max(.01f, definition ? definition.speedMultiplier : 1) * s.MinimumTraverseSeconds;

        static int ChooseBiome(
            FloorGrid grid,
            List<int> patch,
            IReadOnlyList<BiomeDefinition> definitions,
            BiomeSettings s,
            List<BiomePatch> existing,
            int[] map,
            System.Random random,
            float traverse
        )
        {
            var neighbours = new HashSet<int>();
            foreach (var other in existing)
            {
                bool near = false;
                foreach (int a in patch)
                {
                    var pa = grid.Centre(a);
                    foreach (int b in other.Cells)
                        if (Vector2.Distance(pa, grid.Centre(b)) < s.SameBiomeDistance)
                        {
                            near = true;
                            break;
                        }
                    if (near)
                        break;
                }
                if (near)
                    neighbours.Add(other.Biome);
            }
            var options = new List<int>();
            float total = 0;
            int leastUsed = int.MaxValue;
            for (int i = 0; i < definitions.Count; i++)
            {
                var d = definitions[i];
                if (d == null || d.weight <= 0 || neighbours.Contains(i) || traverse + .0001f < RequiredTraverse(s, d))
                    continue;
                int used = 0;
                foreach (var other in existing)
                    if (other.Biome == i)
                        used++;
                if (used > leastUsed)
                    continue;
                if (used < leastUsed)
                {
                    options.Clear();
                    total = 0;
                    leastUsed = used;
                }
                options.Add(i);
                total += d.weight;
            }
            if (options.Count == 0)
                return -1;
            double pick = random.NextDouble() * total;
            int chosen = options[options.Count - 1];
            foreach (int i in options)
            {
                pick -= definitions[i].weight;
                if (pick <= 0)
                {
                    chosen = i;
                    break;
                }
            }
            return chosen;
        }
    }
}
