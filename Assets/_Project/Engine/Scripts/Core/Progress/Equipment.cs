using System;
using System.Linq;

namespace ArHunt.Core
{
    public enum EquipStatus
    {
        Completed,
        NoChange,
        NotOwned,
        InvalidItem,
        InvalidSlot,
        StorageUnavailable,
        SaveFailed,
        Unavailable,
        Full,
    }

    public static class Equipment
    {
        // itemId null explicitly means unequip. Definition/slot compatibility is resolved by the catalog first.
        public static EquipStatus Apply(PlayerInventoryData inventory, string slotId, string itemId)
        {
            if (string.IsNullOrWhiteSpace(slotId))
                return EquipStatus.InvalidSlot;
            if (itemId != null && string.IsNullOrWhiteSpace(itemId))
                return EquipStatus.InvalidItem;
            var current = inventory.equipped.Find(e => e.slotId == slotId);
            if (current?.itemId == itemId)
                return EquipStatus.NoChange;
            if (itemId != null)
            {
                int owned = inventory.items.Find(i => i.id == itemId)?.quantity ?? 0;
                if (owned <= inventory.equipped.Count(e => e.slotId != slotId && e.itemId == itemId))
                    return EquipStatus.NotOwned;
            }
            if (current != null)
                inventory.equipped.Remove(current);
            if (itemId != null)
                inventory.equipped.Add(new EquipmentSelection { slotId = slotId, itemId = itemId });
            return EquipStatus.Completed;
        }

        /// <summary>
        /// Takes a consumable along on hunts, or leaves it at home. Only an item in stock can be taken, and only
        /// while fewer than the limit are; IDs whose stock ran out make room first. Whether the item is a
        /// consumable at all is resolved by the catalog before this.
        /// </summary>
        public static EquipStatus Carry(PlayerInventoryData inventory, string itemId, bool carry)
        {
            if (string.IsNullOrWhiteSpace(itemId))
                return EquipStatus.InvalidItem;
            bool carried = inventory.carried.Contains(itemId);
            if (!carry)
            {
                if (!carried)
                    return EquipStatus.NoChange;
                inventory.carried.Remove(itemId);
                return EquipStatus.Completed;
            }
            if ((inventory.items.Find(i => i.id == itemId)?.quantity ?? 0) <= 0)
                return EquipStatus.NotOwned;
            if (carried)
                return EquipStatus.NoChange;
            inventory.carried.RemoveAll(id => (inventory.items.Find(i => i.id == id)?.quantity ?? 0) <= 0);
            if (inventory.carried.Count >= PlayerInventoryData.CarriedLimit)
                return EquipStatus.Full;
            inventory.carried.Add(itemId);
            return EquipStatus.Completed;
        }
    }
}
