using System;
using System.Linq;
using System.Collections.Generic;

namespace MoleHunt.Prototype.Core
{
    public readonly struct MonsterSpawnCandidate
    {
        public readonly string Id;
        public readonly FloorMaterial[] Preferred;
        public readonly double Weight;
        public MonsterSpawnCandidate(string id, FloorMaterial[] preferred, double weight)
        { Id = id; Preferred = (FloorMaterial[])(preferred ?? Array.Empty<FloorMaterial>()).Clone(); Weight = weight; }
    }

    public sealed class MonsterSelectionResult
    {
        public string MonsterId { get; }
        public FloorMaterial Dominant { get; }
        public double Share { get; }
        public string Reason { get; }
        public MonsterSelectionResult(string id, FloorMaterial dominant, double share, double weight, double total)
        {
            MonsterId = id; Dominant = dominant; Share = share;
            Reason = $"최다 {dominant} {share:P0} · {id} 가중치 {weight:F1} / 합 {total:F1}";
        }
    }

    public static class MonsterSelection
    {
        public static MonsterSelectionResult Select(FloorGrid grid, IReadOnlyList<MonsterSpawnCandidate> candidates, double bonus, int seed)
        {
            if (double.IsNaN(bonus) || double.IsInfinity(bonus) || bonus <= 0) throw new ArgumentException("Invalid floor bonus");
            if (candidates == null) throw new ArgumentNullException(nameof(candidates));
            if (grid == null) return null;
            var counts = new int[Enum.GetValues(typeof(FloorMaterial)).Length];
            // Only observed cells vote. The walkable halo around the scan is filled with unobserved Earth cells,
            // which would otherwise outnumber a small real floor and bias every selection towards Earth.
            for (int i = 0; i < grid.Count; i++) if (grid[i].Walkable && grid[i].Observed) counts[(int)grid[i].Material]++;
            int count = counts.Sum();
            if (count == 0) return null;
            var dominant = (FloorMaterial)Array.IndexOf(counts, counts.Max());
            var weights = new double[candidates.Count];
            double total = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                if (c.Weight < 0 || double.IsNaN(c.Weight) || double.IsInfinity(c.Weight)) throw new ArgumentException("Invalid weight");
                weights[i] = c.Weight * (c.Preferred.Contains(dominant) ? bonus : 1);
                total += weights[i];
            }
            if (total <= 0) return null;
            if (double.IsInfinity(total)) throw new ArgumentException("Weights overflow");
            double draw = new Random(seed).NextDouble() * total;
            for (int i = 0; i < weights.Length; i++)
            {
                draw -= weights[i];
                if (weights[i] > 0 && draw < 0)
                    return new MonsterSelectionResult(candidates[i].Id, dominant, (double)counts[(int)dominant] / count, weights[i], total);
            }
            return null;
        }
    }
}
