using UnityEngine;
using MoleHunt.Prototype;
namespace SignalHunter
{
    public enum ItemKind {Consumable,Equipment}
    [CreateAssetMenu(menuName="Signal Hunter/Item")]
    public sealed class ItemDefinition:ScriptableObject
    {
        public string id,displayName;
        [TextArea] public string description;
        public ItemKind kind;
        public HuntItemAsset consumable;
        public Sprite icon;
        [Tooltip("장비에만 사용. null은 중립(1배)입니다. 지정 슬롯의 방어 상성 계산에 사용합니다.")]
        public ElementDefinition element;
        [Tooltip("장비 장착 위치. 콘텐츠 작성 전에는 비워 둘 수 있습니다.")]
        public EquipmentSlotDefinition equipmentSlot;
        [Range(0,100)] public float damageReductionPercent;
        [Min(0)] public int bonusHealth;
    }
}
