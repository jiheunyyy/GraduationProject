using System;
using System.Linq;

namespace ArHunt.Core
{
    public enum CraftStatus
    {
        Ready,
        Completed,
        Duplicate,
        UnknownRecipe,
        RecipeNotOwned,
        AlreadyLearned,
        InsufficientMaterials,
        InsufficientGold,
        InventoryFull,
        StorageUnavailable,
        SaveFailed,
        WorkbenchUnavailable,
    }

    /// <summary>One craft's data snapshot, independent of Unity assets and inventory state.</summary>
    public sealed class CraftRecipe
    {
        public readonly string Id,
            ItemId,
            SpellId;
        public readonly int Amount,
            GoldCost;

        public readonly struct Material
        {
            public readonly string Id;
            public readonly int Amount;

            public Material(string id, int amount)
            {
                Id = id;
                Amount = amount;
            }
        }

        readonly Material[] materials;

        public CraftRecipe(string id, string itemId, string spellId, int amount, int goldCost, Material[] ingredients)
        {
            if (
                string.IsNullOrWhiteSpace(id)
                || string.IsNullOrWhiteSpace(itemId) == string.IsNullOrWhiteSpace(spellId)
                || amount < 1
                || (!string.IsNullOrWhiteSpace(spellId) && amount != 1)
                || goldCost < 0
                || ingredients == null
                || ingredients.Length == 0
                || ingredients.Any(i => string.IsNullOrWhiteSpace(i.Id) || i.Amount < 1)
                || ingredients.Select(i => i.Id).Distinct(StringComparer.Ordinal).Count() != ingredients.Length
            )
                throw new ArgumentException("Invalid crafting recipe");
            Id = id;
            ItemId = itemId;
            SpellId = spellId;
            Amount = amount;
            GoldCost = goldCost;
            materials = (Material[])ingredients.Clone();
        }

        public CraftStatus Check(PlayerProgressData data)
        {
            if (!data.knownRecipeIds.Contains(Id))
                return CraftStatus.RecipeNotOwned;
            if (!string.IsNullOrWhiteSpace(SpellId) && data.craftedSpellIds.Contains(SpellId))
                return CraftStatus.AlreadyLearned;
            if (data.gold < GoldCost)
                return CraftStatus.InsufficientGold;
            if (materials.Any(i => (data.inventory.materials.Find(m => m.id == i.Id)?.quantity ?? 0) < i.Amount))
                return CraftStatus.InsufficientMaterials;
            if (
                !string.IsNullOrWhiteSpace(ItemId)
                && (long)(data.inventory.items.Find(i => i.id == ItemId)?.quantity ?? 0) + Amount > int.MaxValue
            )
                return CraftStatus.InventoryFull;
            return CraftStatus.Ready;
        }

        // Only applied to a private candidate by the store. Every precondition is checked before any change.
        public CraftStatus Apply(PlayerProgressData data, string operationId)
        {
            if (string.IsNullOrWhiteSpace(operationId))
                throw new ArgumentException("Craft operation ID required");
            string source = "craft:" + operationId;
            if (data.grantedSources.Contains(source))
                return CraftStatus.Duplicate;
            var status = Check(data);
            if (status != CraftStatus.Ready)
                return status;
            foreach (var material in materials)
            {
                var stack = data.inventory.materials.Find(m => m.id == material.Id);
                stack.quantity -= material.Amount;
                if (stack.quantity == 0)
                    data.inventory.materials.Remove(stack);
            }
            data.gold -= GoldCost;
            if (!string.IsNullOrWhiteSpace(SpellId))
                data.craftedSpellIds.Add(SpellId);
            else
            {
                var stack = data.inventory.items.Find(i => i.id == ItemId);
                if (stack == null)
                    data.inventory.items.Add(new OwnedQuantity { id = ItemId, quantity = Amount });
                else
                    stack.quantity += Amount;
            }
            data.grantedSources.Add(source);
            return CraftStatus.Completed;
        }
    }
}
