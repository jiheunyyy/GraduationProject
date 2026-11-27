using System;
using System.Linq;
using ArHunt;
using ArHunt.Core;

namespace SignalHunter
{
    /// <summary>
    /// What the hunter brings along, worked out from the saved inventory and the catalog alone: the battle rules
    /// the equipment gives, and the bag of consumables for a hunt. No screen is involved, so the rules can be read
    /// and checked apart from the menus that show them.
    /// </summary>
    public static class PlayerLoadout
    {
        /// <summary>The shared battle rules with the hunter's level health and equipment applied.</summary>
        public static PlayerBattleSettings BattleRules(
            PlayerBattleSettings original,
            PlayerProgress player,
            SignalHunterCatalog catalog
        )
        {
            long health = player.Health;
            double reduction = original.damageReductionPercent,
                attack = original.attackBonusPercent,
                elementAttack = 0;
            string attackElement = null;
            foreach (var equipped in player.Data.inventory.equipped)
            {
                var item = catalog.EquippedItem(player.Data.inventory, equipped.slotId);
                if (!item)
                    continue;
                health = Math.Min(int.MaxValue, health + item.bonusHealth);
                reduction += item.damageReductionPercent;
                // A weapon of an element sharpens that element's spells only; one without an element, every spell.
                if (item.attackBonusPercent <= 0)
                    continue;
                if (!item.element)
                    attack += item.attackBonusPercent;
                else if (item.attackBonusPercent > elementAttack)
                {
                    elementAttack = item.attackBonusPercent;
                    attackElement = item.element.id;
                }
            }
            return new PlayerBattleSettings
            {
                health = (int)health,
                damageReductionPercent = (float)Math.Min(100, reduction),
                maximumCombo = original.maximumCombo,
                attackSeconds = original.attackSeconds,
                attackBonusPercent = (float)attack,
                elementAttackBonusPercent = (float)elementAttack,
                elementAttackBonusId = attackElement,
            };
        }

        /// <summary>
        /// The hunt's bag is what the player chose to carry in the menu's inventory: up to four owned consumables
        /// with a hunt effect, each at its owned quantity, in the order they were chosen. Whatever was not chosen
        /// stays at home, as do materials and equipment.
        /// </summary>
        public static HuntInventory HuntSupplies(PlayerInventoryData owned, SignalHunterCatalog catalog)
        {
            var usable = owned
                .CarriedInStock()
                .Select(catalog.Item)
                .Where(i => i && i.kind == ItemKind.Consumable && i.consumable)
                .ToArray();
            var inventory = new HuntInventory(
                usable.Select(i =>
                {
                    var d = i.consumable.Snapshot();
                    return new HuntItemDefinition(i.id, i.displayName, d.Description, d.Effect, d.Duration, d.Range);
                })
            );
            foreach (var item in usable)
                inventory.Add(item.id, owned.Count(item.id));
            return inventory;
        }
    }
}
