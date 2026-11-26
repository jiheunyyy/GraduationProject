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
                errors.Add("콤보 입력 한도는 1 이상이어야 합니다.");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var sequences = new HashSet<string>(StringComparer.Ordinal);
            if (spells == null || spells.Length == 0)
            {
                errors.Add("기술을 1개 이상 등록해 주세요.");
                return errors;
            }
            for (int i = 0; i < spells.Length; i++)
            {
                var spell = spells[i];
                if (!spell)
                {
                    errors.Add($"목록 {i + 1}번의 기술 에셋이 비어 있습니다.");
                    continue;
                }
                if (maximumCombo.HasValue && spell.sequence != null && spell.sequence.Length > maximumCombo.Value)
                    errors.Add(
                        $"{spell.displayName}: {spell.sequence.Length}동작 기술이 콤보 입력 한도 {maximumCombo.Value}를 초과합니다."
                    );
                foreach (var error in spell.ValidationErrors())
                    errors.Add($"{spell.name}: {error}");
                if (!string.IsNullOrWhiteSpace(spell.id) && !ids.Add(spell.id.Trim()))
                    errors.Add($"중복 기술 ID: {spell.id}");
                if (
                    spell.sequence != null
                    && spell.sequence.Length > 0
                    && !sequences.Add(string.Join(",", spell.sequence))
                )
                    errors.Add($"중복 입력 조합: {spell.name}");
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
                throw new InvalidOperationException("사용 가능한 마법이 없습니다.");
            return new AttackSpellCatalog(entries.ToArray());
        }
    }
}
