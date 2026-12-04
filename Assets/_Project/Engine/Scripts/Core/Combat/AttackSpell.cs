using System;
using System.Collections.Generic;

namespace ArHunt.Core
{
    public enum SpellAcquisition
    {
        Level,
        RecipeCraft,
    }

    /// <summary>
    /// A spell as a battle's rules see it: the signs that cast it, its damage and how it is obtained. The effect it
    /// is shown with is the engine's.
    /// </summary>
    public class AttackSpell
    {
        public readonly string Id,
            Name;
        public readonly IReadOnlyList<HandSign> Sequence;
        public readonly int Damage;
        public SpellAcquisition Acquisition { get; }
        public int UnlockLevel { get; } = 1;
        public string ElementId { get; }

        public AttackSpell(
            string id,
            string name,
            int damage,
            SpellAcquisition acquisition,
            int unlockLevel,
            string elementId,
            params HandSign[] sequence
        )
            : this(id, name, damage, sequence)
        {
            Acquisition = acquisition;
            UnlockLevel = unlockLevel;
            ElementId = elementId;
        }

        public AttackSpell(string id, string name, int damage, params HandSign[] sequence)
        {
            Id = id;
            Name = name;
            Sequence = Array.AsReadOnly((HandSign[])sequence.Clone());
            Damage = damage;
        }

        public bool Matches(IReadOnlyList<HandSign> combo)
        {
            if (combo == null || combo.Count != Sequence.Count)
                return false;
            for (int i = 0; i < Sequence.Count; i++)
                if (combo[i] != Sequence[i])
                    return false;
            return true;
        }
    }

    public sealed class AttackSpellCatalog
    {
        const HandSign S = HandSign.Scissors,
            R = HandSign.Rock,
            P = HandSign.Paper;
        public IReadOnlyList<AttackSpell> All { get; }

        public AttackSpellCatalog(IEnumerable<AttackSpell> spells)
        {
            if (spells == null)
                throw new ArgumentNullException(nameof(spells));
            All = new List<AttackSpell>(spells).AsReadOnly();
        }

        public AttackSpell Find(IReadOnlyList<HandSign> combo)
        {
            if (combo == null || combo.Count == 0)
                return null;
            foreach (var s in All)
                if (s.Matches(combo))
                    return s;
            return null;
        }

    }
}
