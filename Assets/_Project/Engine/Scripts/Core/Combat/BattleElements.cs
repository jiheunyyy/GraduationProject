using System;
using System.Collections.Generic;
using System.Linq;

namespace ArHunt.Core
{
    public enum ArmorElementAggregation
    {
        Average,
        WeightedAverage,
    }

    public readonly struct ElementMatchup
    {
        public readonly string Attacker,
            Defender;
        public readonly double Multiplier;

        public ElementMatchup(string attacker, string defender, double multiplier)
        {
            Attacker = attacker;
            Defender = defender;
            Multiplier = multiplier;
        }
    }

    public readonly struct ArmorElementSlot
    {
        public readonly string Element;
        public readonly double Weight;

        public ArmorElementSlot(string element, double weight = 1)
        {
            Element = element;
            Weight = weight;
        }
    }

    /// <summary>Immutable per-battle matchup and loadout snapshot. Null/unknown pairs always mean neutral.</summary>
    public sealed class BattleElements
    {
        public static readonly BattleElements Neutral = new BattleElements(
            null,
            Array.Empty<ElementMatchup>(),
            Array.Empty<ArmorElementSlot>()
        );
        readonly string monsterElement;
        readonly Dictionary<(string, string), double> matchups = new Dictionary<(string, string), double>();
        readonly ArmorElementSlot[] armor;
        readonly ArmorElementAggregation aggregation;

        public BattleElements(
            string monsterElement,
            IEnumerable<ElementMatchup> relations,
            IEnumerable<ArmorElementSlot> slots,
            ArmorElementAggregation aggregation = ArmorElementAggregation.Average
        )
        {
            if (!Enum.IsDefined(typeof(ArmorElementAggregation), aggregation))
                throw new ArgumentException("Unknown armor aggregation rule");
            this.monsterElement = monsterElement;
            this.aggregation = aggregation;
            armor = slots.ToArray();
            if (armor.Any(s => !double.IsFinite(s.Weight) || s.Weight < 0))
                throw new ArgumentException("Armor element weights must be finite and nonnegative");
            foreach (var r in relations)
            {
                if (
                    string.IsNullOrWhiteSpace(r.Attacker)
                    || string.IsNullOrWhiteSpace(r.Defender)
                    || !double.IsFinite(r.Multiplier)
                    || r.Multiplier <= 0
                    || !matchups.TryAdd((r.Attacker, r.Defender), r.Multiplier)
                )
                    throw new ArgumentException("Invalid or duplicate elemental matchup");
            }
        }

        double Lookup(string attack, string defence) =>
            string.IsNullOrEmpty(attack) || string.IsNullOrEmpty(defence) ? 1
            : matchups.TryGetValue((attack, defence), out var multiplier) ? multiplier
            : 1;

        public double Outgoing(string spellElement) => Lookup(spellElement, monsterElement);

        public double Incoming(string attackElement = null)
        {
            string attack = string.IsNullOrEmpty(attackElement) ? monsterElement : attackElement;
            double total = 0,
                weights = 0;
            foreach (var slot in armor)
            {
                double weight = aggregation == ArmorElementAggregation.Average ? 1 : slot.Weight;
                total += Lookup(attack, slot.Element) * weight;
                weights += weight;
            }
            return weights > 0 ? total / weights : 1;
        }

        // Apply part, element and defence factors before rounding once. Valid extreme data saturates safely.
        public static int Damage(int basis, double multiplier)
        {
            if (basis < 0 || !double.IsFinite(multiplier) || multiplier < 0)
                throw new ArgumentException("Invalid damage factor");
            return (int)Math.Min(int.MaxValue, Math.Round(basis * multiplier, MidpointRounding.AwayFromZero));
        }
    }
}
