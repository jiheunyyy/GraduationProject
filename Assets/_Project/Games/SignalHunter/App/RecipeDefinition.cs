using System;
using UnityEngine;
using MoleHunt.Prototype;
namespace SignalHunter
{
    [Serializable]public sealed class Ingredient {public MaterialAsset material;public int amount=1;}
    [CreateAssetMenu(menuName="Signal Hunter/Recipe")]
    public sealed class RecipeDefinition:ScriptableObject
    {public string id,displayName;[TextArea]public string description;public Sprite icon;public AttackSpellDefinition resultSpell;public ItemDefinition resultItem;public Ingredient[] ingredients=Array.Empty<Ingredient>();}
}
