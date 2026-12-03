using System;
using System.Linq;
using ArHunt;
using ArHunt.Core;
using UnityEngine;
using static SignalHunter.DetailWidgets;

namespace SignalHunter
{
    public sealed partial class SignalHunterApp
    {
        /// <summary>The battle rules for the hunter as saved now (see PlayerLoadout.BattleRules).</summary>
        public PlayerBattleSettings EquippedPlayerRules(PlayerBattleSettings original) =>
            Hunter.BattleRules(original);

        // What the menu says after an equip or a carry: the same words for both, but for what was not owned.
        string EquipNotice(EquipStatus result, bool put, string notOwned) =>
            result switch
            {
                EquipStatus.Completed => put ? Words.equipment.equipped : Words.equipment.unequipped,
                EquipStatus.NoChange => Words.equipment.noChange,
                EquipStatus.NotOwned => notOwned,
                EquipStatus.Full => string.Format(Words.equipment.full, PlayerInventoryData.CarriedLimit),
                EquipStatus.StorageUnavailable => Words.common.storageWaiting,
                EquipStatus.SaveFailed => Words.equipment.saveFailed,
                _ => Words.equipment.cannotEquip,
            };

        public EquipStatus Equip(string slotId, string itemId)
        {
            if (
                !Hunter.Saves
                || !session.Opening
                || session.Boss.Active
                || CurrentPage != Page.Inventory
                || PopupOpen
            )
                return EquipStatus.Unavailable;
            if (string.IsNullOrWhiteSpace(slotId))
                return EquipStatus.InvalidSlot;
            if (itemId != null)
            {
                var slot = catalog.equipmentSlots.FirstOrDefault(s => s && s.id == slotId);
                if (!slot)
                    return EquipStatus.InvalidSlot;
                var item = catalog.Item(itemId);
                if (!item || item.kind != ItemKind.Equipment || item.equipmentSlot != slot)
                    return EquipStatus.InvalidItem;
            }
            var result = Progress.TryEquip(slotId, itemId);
            SignalAudio.Play(result == EquipStatus.Completed ? "equip" : "error");
            notice = EquipNotice(result, itemId != null, Words.equipment.gearNotOwned);
            return result;
        }

        /// <summary>Takes a consumable along on hunts (up to four), or leaves it at home. In the menu's inventory only.</summary>
        public EquipStatus Carry(string itemId, bool carry)
        {
            if (
                !Hunter.Saves
                || !session.Opening
                || session.Boss.Active
                || CurrentPage != Page.Inventory
                || PopupOpen
            )
                return EquipStatus.Unavailable;
            var item = catalog.Item(itemId);
            if (carry && (!item || item.kind != ItemKind.Consumable || !item.consumable))
                return EquipStatus.InvalidItem;
            var result = Progress.TryCarry(itemId, carry);
            SignalAudio.Play(result == EquipStatus.Completed ? "equip" : "error");
            notice = EquipNotice(result, carry, Words.equipment.itemNotOwned);
            return result;
        }

        double retiredRetryAt;

        /// <summary>
        /// A save may still take along an item that an update removed from the game. It cannot be seen or used, so
        /// it must not hold one of the four places. Keep its stock and retry a failed save after a short delay.
        /// </summary>
        void LeaveRetiredItems(double now)
        {
            if (!Hunter.Saves || !Progress.CanSpend || now < retiredRetryAt)
                return;
            foreach (var id in Progress.Player.Data.inventory.carried)
            {
                if (catalog.items.Any(i => i && i.id == id && i.kind == ItemKind.Consumable && i.consumable))
                    continue;
                if (Progress.TryCarry(id, false) == EquipStatus.SaveFailed)
                {
                    retiredRetryAt = now + 3;
                    return;
                }
            }
        }

        /// <summary>
        /// The consumables: on top the four places of the hunt's bag with what is taken along, below everything
        /// owned. A tap opens the item, where it is taken along or left at home.
        /// </summary>
        void DrawItems(float x, float y, float width, float height)
        {
            LeaveRetiredItems(Time.realtimeSinceStartupAsDouble);
            var data = Progress.Player.Data;
            bool canChange = Progress.CanWrite && !Progress.HasUnsaved;
            var owned = catalog
                .items.Where(i =>
                    i.kind == ItemKind.Consumable && data.inventory.Count(i.id) > 0
                )
                .ToArray();
            var carried = data
                .inventory.CarriedInStock()
                .Select(id => owned.FirstOrDefault(i => i.id == id))
                .Where(i => i)
                .ToArray();
            int Count(ItemDefinition item) => data.inventory.Count(item.id);
            const float gap = CellGap,
                listTop = 26 + ItemCell + 38;
            string message =
                !canChange ? Words.equipment.itemsLocked
                : !string.IsNullOrEmpty(notice) ? notice
                : owned.Length == 0 ? Words.equipment.noItems
                : "";
            float messageRoom = string.IsNullOrEmpty(message) ? 0 : 34;
            int cells = FillCells(owned.Length, height - listTop - messageRoom, ItemCell);
            float cell = CellWidth(width, height - listTop - messageRoom, cells, ItemCell);
            SignalSkin.Text(new Rect(x, y, width, 24), Words.equipment.carrying, 15, true, TextAnchor.MiddleLeft);
            SignalSkin.Text(
                new Rect(x, y, width, 24),
                $"{carried.Length} / {PlayerInventoryData.CarriedLimit}",
                15,
                true,
                TextAnchor.MiddleRight
            );
            for (int i = 0; i < PlayerInventoryData.CarriedLimit && i < Columns; i++)
            {
                var r = new Rect(x + i * (cell + gap), y + 26, cell, ItemCell);
                if (i >= carried.Length)
                {
                    SignalSkin.Slot(r);
                    continue;
                }
                var item = carried[i];
                if (
                    Tile(
                        r,
                        item.displayName,
                        sprite: item.icon,
                        iconId: item.id,
                        glyph: Glyph(item.displayName),
                        glyphColor: new Color(.7f, .85f, .98f),
                        badge: "×" + Count(item),
                        selected: true
                    )
                )
                    detail = ItemDetail(item);
            }
            SignalSkin.Text(
                new Rect(x, y + listTop - 26, width, 24),
                Words.equipment.ownedItems,
                15,
                true,
                TextAnchor.MiddleLeft
            );
            float below = Grid(x, y + listTop, width, height - listTop - messageRoom, cells, ItemCell, (i, r) =>
            {
                if (i >= owned.Length)
                {
                    SignalSkin.Slot(r);
                    return;
                }
                var item = owned[i];
                bool taken = carried.Contains(item);
                if (
                    Tile(
                        r,
                        item.displayName,
                        sprite: item.icon,
                        iconId: item.id,
                        glyph: Glyph(item.displayName),
                        glyphColor: new Color(.7f, .85f, .98f),
                        badge: "×" + Count(item),
                        mark: taken ? Words.equipment.carry : null,
                        selected: taken
                    )
                )
                    detail = ItemDetail(item);
            });
            if (messageRoom > 0)
                SignalSkin.Text(new Rect(x, below + 6, width, 28), message, 15, true, TextAnchor.MiddleCenter);
        }

        void DrawEquipment(float x, float y, float width, float height)
        {
            var data = Progress.Player.Data;
            var rules = EquippedPlayerRules(session.settings.playerBattle);
            bool canChange = Progress.CanWrite && !Progress.HasUnsaved;
            // Worn slots on top with what they add up to listed beside them, the owned gear below; a tap opens the
            // item with its stats and the equip action.
            var slots = catalog
                .equipmentSlots.Select(s => s.id)
                .Union(data.inventory.equipped.Select(e => e.slotId))
                .ToArray();
            var owned = catalog
                .items.Where(i =>
                    i.kind == ItemKind.Equipment && data.inventory.Count(i.id) > 0
                )
                .ToArray();
            // The worn row lines up with the owned grid under it, with or without that grid's scrollbar gutter.
            const float gap = CellGap,
                wornTop = 26,
                listTop = wornTop + ItemCell + 38;
            // The line under the grid is only there while it has something to say.
            string message = canChange ? notice : Words.equipment.gearLocked;
            float messageRoom = string.IsNullOrEmpty(message) ? 0 : 34;
            int cells = FillCells(owned.Length, height - listTop - messageRoom, ItemCell);
            float cell = CellWidth(width, height - listTop - messageRoom, cells, ItemCell);
            SignalSkin.Text(new Rect(x, y, width, 24), Words.equipment.wearing, 15, true, TextAnchor.MiddleLeft);
            // Beside the worn slots (the game has two, so half the row is free): the hunter's totals, one under the
            // other, the name against the left edge and the number against the right.
            int shown = Mathf.Min(slots.Length, Columns);
            float statsX = x + shown * (cell + gap) + 6,
                statsWidth = x + width - statsX,
                line = ItemCell / 3;
            var attack = AttackStat(rules);
            var stats = new (string name, string value)[]
            {
                (Words.equipment.health, rules.health.ToString()),
                (Words.equipment.damageTaken, $"-{rules.damageReductionPercent:0.#}%"),
                attack,
            };
            for (int i = 0; i < stats.Length && statsWidth >= 120; i++)
            {
                var row = new Rect(statsX, y + wornTop + i * line, statsWidth, line);
                SignalSkin.Text(row, stats[i].name, 16, true, TextAnchor.MiddleLeft);
                SignalSkin.Text(row, stats[i].value, 18, false, TextAnchor.MiddleRight, true);
            }
            for (int i = 0; i < shown; i++)
            {
                string slot = slots[i];
                string label = catalog.equipmentSlots.FirstOrDefault(s => s.id == slot)?.displayName ?? slot;
                var equipped = data.inventory.equipped.Find(e => e.slotId == slot);
                var item = equipped == null ? null : catalog.Item(equipped.itemId);
                var r = new Rect(x + i * (cell + gap), y + wornTop, cell, ItemCell);
                if (
                    Tile(
                        r,
                        item ? item.displayName : label,
                        sprite: item ? item.icon : catalog.equipmentSlots.FirstOrDefault(s => s.id == slot)?.icon,
                        iconId: item ? item.id : "slot_" + slot,
                        glyph: item ? Glyph(item.displayName) : "+",
                        glyphColor: new Color(.82f, .86f, .95f),
                        badge: item ? label : null,
                        selected: item,
                        dim: !item,
                        clickable: equipped != null
                    )
                )
                    detail = a => GearDetail(a, item, equipped.itemId, slot, true);
            }
            SignalSkin.Text(
                new Rect(x, y + listTop - 26, width, 24),
                Words.equipment.ownedGear,
                15,
                true,
                TextAnchor.MiddleLeft
            );
            float below = Grid(x, y + listTop, width, height - listTop - messageRoom, cells, ItemCell, (i, r) =>
            {
                if (i >= owned.Length)
                {
                    SignalSkin.Slot(r);
                    return;
                }
                var item = owned[i];
                bool worn = data.inventory.equipped.Any(e => e.itemId == item.id);
                if (
                    Tile(
                        r,
                        item.displayName,
                        sprite: item.icon,
                        iconId: item.id,
                        glyph: Glyph(item.displayName),
                        glyphColor: new Color(.82f, .86f, .95f),
                        badge: worn ? Words.equipment.worn : "×" + data.inventory.Count(item.id),
                        selected: worn
                    )
                )
                    detail = a => GearDetail(a, item, item.id, item.equipmentSlot ? item.equipmentSlot.id : null, worn);
            });
            if (messageRoom > 0)
                SignalSkin.Text(new Rect(x, below + 6, width, 28), message, 15, true, TextAnchor.MiddleCenter);
        }

        /// <summary>What the worn weapon adds to spell damage: which spells ("마법 피해", "불 마법 피해") and how much ("+8%").</summary>
        (string name, string value) AttackStat(PlayerBattleSettings rules)
        {
            var element = string.IsNullOrEmpty(rules.elementAttackBonusId)
                ? null
                : catalog.elements.FirstOrDefault(e => e && e.id == rules.elementAttackBonusId);
            if (element && rules.elementAttackBonusPercent > 0)
                return (
                    string.Format(Words.equipment.elementDamage, element.displayName),
                    $"+{rules.attackBonusPercent + rules.elementAttackBonusPercent:0.#}%"
                );
            return (Words.equipment.spellDamage, $"+{rules.attackBonusPercent:0.#}%");
        }

        void GearDetail(Rect a, ItemDefinition item, string itemId, string slotId, bool worn)
        {
            bool canChange = Progress.CanWrite && !Progress.HasUnsaved;
            string slotName =
                catalog.equipmentSlots.FirstOrDefault(s => s.id == slotId)?.displayName ?? Words.equipment.noSlot;
            DetailHeader(a, item ? item.displayName : itemId);
            var frame = Frame(a, a.y + 6, 112);
            float bottom = frame.yMax + 14;
            if (item)
            {
                SignalSkin.DrawIcon(Inset(frame, 16), item.icon ? item.icon.texture : SignalSkin.Icon(item.id));
                bottom = Chips(
                    a,
                    bottom,
                    (slotName, null),
                    ElementChip(item.element),
                    (worn ? Words.equipment.wearing : null, SignalSkin.Gold)
                );
                // A weapon says what it adds to spells; armour, what it takes off a blow and adds to health.
                bottom =
                    item.attackBonusPercent > 0
                        ? Stats(
                            a,
                            bottom,
                            (
                                SignalSkin.Icon("action_boss"),
                                item.element
                                    ? string.Format(Words.equipment.elementDamage, item.element.displayName)
                                    : Words.equipment.allSpellDamage,
                                $"+{item.attackBonusPercent:0.#}%"
                            )
                        )
                        : Stats(
                            a,
                            bottom,
                            (
                                SignalSkin.Icon("slot_body"),
                                Words.equipment.damageTaken,
                                $"-{item.damageReductionPercent:0.#}%"
                            ),
                            (SignalSkin.Icon("reward_health"), Words.equipment.maxHealth, "+" + item.bonusHealth)
                        );
                bottom = Paragraph(a, bottom, item.description);
            }
            bool wearable = item && item.equipmentSlot && catalog.equipmentSlots.Contains(item.equipmentSlot);
            var button = DetailButton(a);
            if (worn)
            {
                if (SignalSkin.Button(button, Words.equipment.unequip, SignalSkin.Tone.Wood, canChange))
                {
                    Equip(slotId, null);
                    detail = null;
                }
            }
            else if (
                SignalSkin.Button(
                    button,
                    wearable ? Words.equipment.carry : Words.equipment.cannotEquip,
                    SignalSkin.Tone.Gold,
                    canChange && wearable
                )
            )
            {
                Equip(slotId, itemId);
                detail = null;
            }
        }
    }
}
