using UnityEngine;
using MoleHunt.Prototype;
namespace SignalHunter
{
    public enum ItemKind {Consumable,Equipment}
    [CreateAssetMenu(menuName="Signal Hunter/Item")]
    public sealed class ItemDefinition:ScriptableObject
    {public string id,displayName;public ItemKind kind;public HuntItemAsset consumable;public Sprite icon;public float damageReductionPercent;public int bonusHealth;}
}
