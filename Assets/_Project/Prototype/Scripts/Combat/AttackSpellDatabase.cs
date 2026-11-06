using System;
using System.Collections.Generic;
using MoleHunt.Prototype.Core;
using UnityEngine;

namespace MoleHunt.Prototype
{
    [CreateAssetMenu(menuName = "Mole Hunt/Combat/Attack Spell Database")]
    public sealed class AttackSpellDatabase : ScriptableObject
    {
        [Tooltip("이 목록에 등록된 기술만 전투에서 사용합니다.")]
        public AttackSpellDefinition[] spells = new AttackSpellDefinition[0];

        public List<string> ValidationErrors()
        {
            var errors=new List<string>();
            var ids=new HashSet<string>(StringComparer.Ordinal);
            var sequences=new HashSet<string>(StringComparer.Ordinal);
            if(spells==null || spells.Length==0) { errors.Add("기술을 1개 이상 등록해 주세요."); return errors; }
            for(int i=0;i<spells.Length;i++)
            {
                var spell=spells[i];
                if(!spell) { errors.Add($"목록 {i+1}번의 기술 에셋이 비어 있습니다."); continue; }
                foreach(var error in spell.ValidationErrors()) errors.Add($"{spell.name}: {error}");
                if(!string.IsNullOrWhiteSpace(spell.id) && !ids.Add(spell.id.Trim())) errors.Add($"중복 기술 ID: {spell.id}");
                if(spell.sequence!=null && spell.sequence.Length>0 && !sequences.Add(string.Join(",",spell.sequence)))
                    errors.Add($"중복 입력 조합: {spell.name}");
            }
            return errors;
        }

        // Snapshot at battle start: editing an asset never mutates an in-progress turn.
        public AttackSpellCatalog BuildCatalog()
        {
            var errors=ValidationErrors();
            if(errors.Count>0) throw new InvalidOperationException($"{name}:\n"+string.Join("\n",errors));
            var entries=new AttackSpell[spells.Length];
            for(int i=0;i<spells.Length;i++) entries[i]=spells[i].CreateSnapshot();
            return new AttackSpellCatalog(entries);
        }
    }
}
