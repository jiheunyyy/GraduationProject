using System;
using System.Linq;

namespace MoleHunt.Prototype.Core
{
    public enum EquipStatus { Completed, NoChange, NotOwned, InvalidItem, InvalidSlot, StorageUnavailable, SaveFailed, Unavailable }
    public static class Equipment
    {
        // itemId null explicitly means unequip. Definition/slot compatibility is resolved by the catalog first.
        public static EquipStatus Apply(PlayerInventoryData inventory,string slotId,string itemId)
        {
            if(string.IsNullOrWhiteSpace(slotId))return EquipStatus.InvalidSlot;
            if(itemId!=null&&string.IsNullOrWhiteSpace(itemId))return EquipStatus.InvalidItem;
            var current=inventory.equipped.Find(e=>e.slotId==slotId);
            if(current?.itemId==itemId)return EquipStatus.NoChange;
            if(itemId!=null)
            {
                int owned=inventory.items.Find(i=>i.id==itemId)?.quantity??0;
                if(owned<=inventory.equipped.Count(e=>e.slotId!=slotId&&e.itemId==itemId))return EquipStatus.NotOwned;
            }
            if(current!=null)inventory.equipped.Remove(current);
            if(itemId!=null)inventory.equipped.Add(new EquipmentSelection{slotId=slotId,itemId=itemId});
            return EquipStatus.Completed;
        }
    }
}
