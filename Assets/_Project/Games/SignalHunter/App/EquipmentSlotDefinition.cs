using UnityEngine;

namespace SignalHunter
{
    /// <summary>Author one asset per equipment slot. Slot IDs are persisted; labels may change.</summary>
    [CreateAssetMenu(menuName = "Signal Hunter/Equipment Slot")]
    public sealed class EquipmentSlotDefinition : ScriptableObject
    {
        public string id,
            displayName;
        public Sprite icon;

        [
            Min(0),
            Tooltip(
                "가중 평균 모드의 속성 가중치. 빈 슬롯도 같은 가중치로 중립(1배)을 적용합니다. 0이면 계산에서 제외합니다."
            )
        ]
        public float elementWeight = 1;
    }
}
