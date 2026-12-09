using System;
using System.Collections.Generic;
using System.Linq;

namespace ArHunt.Core
{
    /// <summary>One stack per definition ID. Zero stock is represented by no entry.</summary>
    [Serializable]
    public sealed class OwnedQuantity
    {
        public string id;
        public int quantity;
    }

    [Serializable]
    public sealed class EquipmentSelection
    {
        public string slotId,
            itemId;
    }

    /// <summary>Owned stock and equipment save data. Crafting transactions are handled by CraftRecipe and the progress store.</summary>
    [Serializable]
    public sealed class PlayerInventoryData
    {
        public List<OwnedQuantity> materials = new List<OwnedQuantity>();
        public List<OwnedQuantity> items = new List<OwnedQuantity>();
        public List<EquipmentSelection> equipped = new List<EquipmentSelection>();

        /// <summary>
        /// The consumables taken along on a hunt, in the order they were chosen: item IDs, at most CarriedLimit of
        /// them count. An ID whose stock ran out stays until the next change, so that making the item again
        /// brings it back; it takes no room meanwhile.
        /// </summary>
        public List<string> carried = new List<string>();
        public const int CarriedLimit = 4;

        /// <summary>How many of an item are owned (0 when none).</summary>
        public int Count(string itemId) => items.Find(i => i.id == itemId)?.quantity ?? 0;

        /// <summary>How many of a material are owned (0 when none).</summary>
        public int MaterialCount(string materialId) => materials.Find(m => m.id == materialId)?.quantity ?? 0;

        /// <summary>The carried items that are in stock, in order, cut at the limit: what a hunt starts with.</summary>
        public IEnumerable<string> CarriedInStock() => carried.Where(id => Count(id) > 0).Take(CarriedLimit);

        public void NormalizeAndValidate()
        {
            materials = materials ?? new List<OwnedQuantity>();
            items = items ?? new List<OwnedQuantity>();
            equipped = equipped ?? new List<EquipmentSelection>();
            carried = carried ?? new List<string>();
            var taken = new HashSet<string>(StringComparer.Ordinal);
            foreach (var id in carried)
                if (string.IsNullOrWhiteSpace(id) || !taken.Add(id))
                    throw new ArgumentException("Carried items require unique item IDs");
            void Stacks(List<OwnedQuantity> entries)
            {
                var ids = new HashSet<string>(StringComparer.Ordinal);
                foreach (var entry in entries)
                    if (
                        entry == null
                        || string.IsNullOrWhiteSpace(entry.id)
                        || entry.quantity <= 0
                        || !ids.Add(entry.id)
                    )
                        throw new ArgumentException("Inventory stacks require unique IDs and positive quantities");
            }
            Stacks(materials);
            Stacks(items);
            var slots = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in equipped)
                if (
                    entry == null
                    || string.IsNullOrWhiteSpace(entry.slotId)
                    || string.IsNullOrWhiteSpace(entry.itemId)
                    || !slots.Add(entry.slotId)
                )
                    throw new ArgumentException("Equipment requires unique slot IDs and an item ID");
            foreach (var group in equipped.GroupBy(e => e.itemId))
                if (group.Count() > (items.Find(i => i.id == group.Key)?.quantity ?? 0))
                    throw new ArgumentException("Equipped quantity exceeds owned quantity: " + group.Key);
            // Unknown content IDs are retained when content is temporarily absent or changed.
            // The equipment service must resolve slot/type compatibility before applying effects.
        }
    }
}
