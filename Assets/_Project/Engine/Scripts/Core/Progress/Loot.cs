using System;
using System.Collections.Generic;
using System.Linq;

namespace ArHunt.Core
{
    public readonly struct LootStack
    {
        public readonly string Id;
        public readonly int Quantity;

        public LootStack(string id, int quantity)
        {
            Id = id;
            Quantity = quantity;
        }
    }

    /// <summary>Immutable rolled payload. Pending saves replay these quantities, never roll again.</summary>
    public sealed class LootReward
    {
        public static readonly LootReward Empty = new LootReward(Array.Empty<LootStack>(), Array.Empty<string>());
        public IReadOnlyList<LootStack> Materials { get; }
        public IReadOnlyList<string> Recipes { get; }
        public bool IsEmpty => Materials.Count == 0 && Recipes.Count == 0;

        public LootReward(IEnumerable<LootStack> materials, IEnumerable<string> recipes)
        {
            var m = materials.ToArray();
            var r = recipes.ToArray();
            if (
                m.Any(s => string.IsNullOrWhiteSpace(s.Id) || s.Quantity < 1)
                || m.Select(s => s.Id).Distinct().Count() != m.Length
                || r.Any(string.IsNullOrWhiteSpace)
                || r.Distinct().Count() != r.Length
            )
                throw new ArgumentException("Invalid loot payload");
            Materials = Array.AsReadOnly(m);
            Recipes = Array.AsReadOnly(r);
        }

        public LootReward Grant(PlayerProgressData data)
        {
            var added = new List<LootStack>();
            var learned = new List<string>();
            foreach (var reward in Materials)
            {
                var stack = data.inventory.materials.Find(m => m.id == reward.Id);
                int amount = (int)Math.Min(reward.Quantity, (long)int.MaxValue - (stack?.quantity ?? 0));
                if (amount == 0)
                    continue;
                if (stack == null)
                    data.inventory.materials.Add(new OwnedQuantity { id = reward.Id, quantity = amount });
                else
                    stack.quantity += amount;
                added.Add(new LootStack(reward.Id, amount));
            }
            foreach (var id in Recipes)
                if (!data.knownRecipeIds.Contains(id))
                {
                    data.knownRecipeIds.Add(id);
                    learned.Add(id);
                }
            return new LootReward(added, learned);
        }
    }

    public readonly struct LootRoll
    {
        public readonly string Id;
        public readonly int Minimum,
            Maximum;
        public readonly double Chance;

        public LootRoll(string id, int minimum, int maximum, double chance)
        {
            if (
                string.IsNullOrWhiteSpace(id)
                || minimum < 1
                || maximum < minimum
                || double.IsNaN(chance)
                || double.IsInfinity(chance)
                || chance < 0
                || chance > 1
            )
                throw new ArgumentException("Invalid drop rule");
            Id = id;
            Minimum = minimum;
            Maximum = maximum;
            Chance = chance;
        }
    }

    public sealed class LootTable
    {
        public static readonly LootTable Empty = new LootTable(Array.Empty<LootRoll>(), Array.Empty<LootRoll>());
        readonly LootRoll[] materials,
            recipes;

        public LootTable(IEnumerable<LootRoll> materials, IEnumerable<LootRoll> recipes)
        {
            this.materials = materials.ToArray();
            this.recipes = recipes.ToArray();
            foreach (var list in new[] { this.materials, this.recipes })
                if (
                    list.Any(x =>
                        string.IsNullOrWhiteSpace(x.Id)
                        || x.Minimum < 1
                        || x.Maximum < x.Minimum
                        || double.IsNaN(x.Chance)
                        || double.IsInfinity(x.Chance)
                        || x.Chance < 0
                        || x.Chance > 1
                    )
                    || list.Select(x => x.Id).Distinct().Count() != list.Length
                )
                    throw new ArgumentException("Invalid or duplicate drop rule");
            if (this.recipes.Any(x => x.Minimum != 1 || x.Maximum != 1))
                throw new ArgumentException("Recipes are permanent ownership, not stacks");
        }

        public LootReward Roll(Random random)
        {
            var m = new List<LootStack>();
            var r = new List<string>();
            foreach (var rule in materials)
                if (random.NextDouble() < rule.Chance)
                    m.Add(
                        new LootStack(
                            rule.Id,
                            rule.Minimum + (int)(random.NextDouble() * ((long)rule.Maximum - rule.Minimum + 1))
                        )
                    );
            foreach (var rule in recipes)
                if (random.NextDouble() < rule.Chance)
                    r.Add(rule.Id);
            return new LootReward(m, r);
        }
    }
}
