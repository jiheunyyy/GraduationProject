using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>
    /// Records when the mole enters a biome kind from outside (expansion plan decision 17), by walking the cells
    /// under every movement segment rather than looking at the tick's end position: a big tick that goes in and out
    /// still counts, a bent route is checked piece by piece. Each entry is one BiomeEntered event (detail = biome
    /// id); the quest judge counts kinds, so repeats never add up. Sync adopts the current cell without an event.
    /// </summary>
    public sealed class BiomeVisitTracker
    {
        readonly FloorGrid grid;
        readonly BiomeLayout biomes;
        int current = -1;
        public int Entries { get; private set; }
        readonly HashSet<string> visited = new HashSet<string>();
        public IReadOnlyCollection<string> Visited => visited;

        public BiomeVisitTracker(FloorGrid grid, BiomeLayout biomes, Vector2 molePosition)
        {
            this.grid = grid;
            this.biomes = biomes;
            current = At(molePosition);
        }

        int At(Vector2 p) => biomes == null || grid == null ? -1 : biomes.BiomeAt(grid, p);

        string IdOf(int biome) =>
            biome < 0
            || biomes?.Definitions == null
            || biome >= biomes.Definitions.Count
            || biomes.Definitions[biome] == null
                ? null
                : biomes.Definitions[biome].Id;

        public void Sync(Vector2 molePosition)
        {
            current = At(molePosition);
        }

        /// <summary>Walks each segment in half-cell samples; a change into a biome records an entry at the crossing's exact time (bisected on the cell boundary).</summary>
        public int Observe(IReadOnlyList<MoveSegment> segments, RoundEventLog events)
        {
            if (grid == null || biomes == null)
                return 0;
            int entered = 0;
            float step = grid.CellSize * .5f;
            foreach (var segment in segments)
            {
                int n = Mathf.Max(1, Mathf.CeilToInt(segment.Length / step));
                float previous = 0;
                int previousBiome = current;
                for (int i = 1; i <= n; i++)
                {
                    float t = i / (float)n;
                    int here = At(segment.At(t));
                    if (here != current)
                    {
                        if (here >= 0 && IdOf(here) is string id)
                        {
                            // The crossing lies between the previous sample (still previousBiome) and this one: bisect it.
                            float lo = previous,
                                hi = t;
                            for (int k = 0; k < 24; k++)
                            {
                                float mid = (lo + hi) * .5f;
                                if (At(segment.At(mid)) == here)
                                    hi = mid;
                                else
                                    lo = mid;
                            }
                            entered++;
                            Entries++;
                            visited.Add(id);
                            events?.Record(
                                segment.TimeAt(hi),
                                RoundEventKind.BiomeEntered,
                                RoundEventSource.System,
                                -1,
                                segment.At(hi),
                                id
                            );
                        }
                        current = here;
                        previousBiome = here;
                    }
                    previous = t;
                }
            }
            return entered;
        }

        /// <summary>Convenience for tests: segments that take no time.</summary>
        public int Observe(IReadOnlyList<(Vector2 from, Vector2 to)> segments, float time, RoundEventLog events)
        {
            var list = new List<MoveSegment>();
            foreach (var (from, to) in segments)
                list.Add(new MoveSegment(from, to, time, time));
            return Observe(list, events);
        }
    }
}
