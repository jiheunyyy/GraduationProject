using System;
using System.Collections.Generic;
using System.Linq;

namespace MoleHunt.Prototype.Core
{
    /// <summary>One stack per definition ID. Zero stock is represented by no entry.</summary>
    [Serializable] public sealed class OwnedQuantity
    {
        public string id;
        public int quantity;
    }
    [Serializable] public sealed class EquipmentSelection
    {
        public string slotId, itemId;
    }
    /// <summary>Owned stock and equipment save data. Crafting transactions are handled by CraftRecipe and the progress store.</summary>
    [Serializable] public sealed class PlayerInventoryData
    {
        public List<OwnedQuantity> materials=new List<OwnedQuantity>();
        public List<OwnedQuantity> items=new List<OwnedQuantity>();
        public List<EquipmentSelection> equipped=new List<EquipmentSelection>();

        public void NormalizeAndValidate()
        {
            materials=materials??new List<OwnedQuantity>();
            items=items??new List<OwnedQuantity>();
            equipped=equipped??new List<EquipmentSelection>();
            void Stacks(List<OwnedQuantity> entries)
            {
                var ids=new HashSet<string>(StringComparer.Ordinal);
                foreach(var entry in entries)
                    if(entry==null||string.IsNullOrWhiteSpace(entry.id)||entry.quantity<=0||!ids.Add(entry.id))
                        throw new ArgumentException("Inventory stacks require unique IDs and positive quantities");
            }
            Stacks(materials);Stacks(items);
            var slots=new HashSet<string>(StringComparer.Ordinal);
            foreach(var entry in equipped)
                if(entry==null||string.IsNullOrWhiteSpace(entry.slotId)||string.IsNullOrWhiteSpace(entry.itemId)||!slots.Add(entry.slotId))
                    throw new ArgumentException("Equipment requires unique slot IDs and an item ID");
            foreach(var group in equipped.GroupBy(e=>e.itemId))
                if(group.Count()>(items.Find(i=>i.id==group.Key)?.quantity??0))
                    throw new ArgumentException("Equipped quantity exceeds owned quantity: "+group.Key);
            // Unknown content IDs are retained when content is temporarily absent or changed.
            // The equipment service must resolve slot/type compatibility before applying effects.
        }
    }
}
