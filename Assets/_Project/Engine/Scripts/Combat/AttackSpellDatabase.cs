using System;
using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    [CreateAssetMenu(menuName = "AR Hunt/Combat/Attack Spell Database")]
    public sealed class AttackSpellDatabase : ScriptableObject
    {
        [Tooltip("이 목록에 등록된 기술만 전투에서 사용합니다.")]
        public AttackSpellDefinition[] spells = new AttackSpellDefinition[0];

        public List<string> ValidationErrors(int? maximumCombo = null)
        {
            var errors = new List<string>();
            if (maximumCombo.HasValue && maximumCombo.Value < 1)
                errors.Add("The combo input limit must be 1 or more.");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var sequences = new HashSet<string>(StringComparer.Ordinal);
            if (spells == null || spells.Length == 0)
            {
                errors.Add("Register at least one spell.");
                return errors;
            }
            for (int i = 0; i < spells.Length; i++)
            {
                var spell = spells[i];
                if (!spell)
                {
                    errors.Add($"Entry {i + 1} of the list has no spell asset.");
                    continue;
                }
                if (maximumCombo.HasValue && spell.sequence != null && spell.sequence.Length > maximumCombo.Value)
                    errors.Add(
                        $"{spell.displayName}: a spell of {spell.sequence.Length} poses exceeds the combo input limit of {maximumCombo.Value}."
                    );
                foreach (var error in spell.ValidationErrors())
                    errors.Add($"{spell.name}: {error}");
                if (!string.IsNullOrWhiteSpace(spell.id) && !ids.Add(spell.id.Trim()))
                    errors.Add($"Duplicate spell ID: {spell.id}");
                if (
                    spell.sequence != null
                    && spell.sequence.Length > 0
                    && !sequences.Add(string.Join(",", spell.sequence))
                )
                    errors.Add($"Duplicate input sequence: {spell.name}");
            }
            return errors;
        }

        // Snapshot at battle start: editing an asset never mutates an in-progress turn.
        public AttackSpellCatalog BuildCatalog(
            int? maximumCombo = null,
            Func<AttackSpellDefinition, bool> available = null
        )
        {
            var errors = ValidationErrors(maximumCombo);
            if (errors.Count > 0)
                throw new InvalidOperationException($"{name}:\n" + string.Join("\n", errors));
            var entries = new List<AttackSpell>();
            foreach (var spell in spells)
                if (available == null || available(spell))
                    entries.Add(spell.CreateSnapshot());
            if (entries.Count == 0)
                throw new InvalidOperationException("No spell is available.");
            return new AttackSpellCatalog(entries.ToArray());
        }
    }
}
