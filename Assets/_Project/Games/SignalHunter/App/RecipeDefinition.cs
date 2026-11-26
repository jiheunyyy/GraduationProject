using System;
using System.Linq;
using ArHunt;
using ArHunt.Core;
using UnityEngine;

namespace SignalHunter
{
    [Serializable]
    public sealed class Ingredient
    {
        public MaterialAsset material;
        public int amount = 1;
    }

    [CreateAssetMenu(menuName = "Signal Hunter/Recipe")]
    public sealed class RecipeDefinition : ScriptableObject
    {
        public string id,
            displayName;

        [TextArea]
        public string description;
        public Sprite icon;
        public AttackSpellDefinition resultSpell;
        public ItemDefinition resultItem;

        [Min(1), Tooltip("제작 1회당 결과 수량. 영구 습득 마법은 반드시 1입니다.")]
        public int resultAmount = 1;

        [Min(0)]
        public int goldCost;

        public bool CanAffordGold(long balance) => goldCost >= 0 && balance >= goldCost;

        public Ingredient[] ingredients = Array.Empty<Ingredient>();

        public CraftRecipe CraftRules()
        {
            if (resultSpell && resultSpell.acquisitionMode != SpellAcquisition.RecipeCraft)
                throw new InvalidOperationException("Only craft-acquired spells can be crafted");
            return new CraftRecipe(
                id,
                resultItem ? resultItem.id : null,
                resultSpell ? resultSpell.id : null,
                resultAmount,
                goldCost,
                ingredients
                    ?.Select(i => new CraftRecipe.Material(i?.material ? i.material.id : null, i?.amount ?? 0))
                    .ToArray()
            );
        }
    }
}
