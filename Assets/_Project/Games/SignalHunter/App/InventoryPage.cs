using System.Linq;
using ArHunt;
using ArHunt.Core;
using UnityEngine;
using static SignalHunter.GridWidgets;

namespace SignalHunter
{
    /// <summary>The inventory's tabs, in the order they are drawn.</summary>
    internal enum InventoryTab
    {
        Materials,
        Items,
        Equipment,
    }

    /// <summary>
    /// The menu's inventory: the materials as a bag of slots, the consumables with the four that are taken along,
    /// and the gear with what is worn. A tap opens the entry's detail, where it is equipped or taken along.
    /// </summary>
    internal sealed class InventoryPage : ISheetPage
    {
        // The letter on a tile without a picture, by what the tile holds, and the tone of a material's row.
        static readonly Color ItemGlyph = new Color(.7f, .85f, .98f),
            EquipmentGlyph = new Color(.82f, .86f, .95f),
            MaterialTone = new Color(.8f, .9f, .7f);

        // A caption's line over a row of tiles, and how far under the caption's top the row starts.
        const float CaptionHeight = 24,
            CaptionRoom = 26;

        readonly SignalHunterApp game;
        readonly HuntSession session;
        readonly MenuState menu;
        readonly DetailPopup details;
        readonly HunterLoadout loadout;

        public InventoryPage(SignalHunterApp game, MenuState menu, DetailPopup details, HunterLoadout loadout)
        {
            this.game = game;
            session = game.session;
            this.menu = menu;
            this.details = details;
            this.loadout = loadout;
        }

        SignalHunterCatalog Catalog => game.catalog;
        SignalText Words => game.Words;
        ProgressStore Progress => game.Progress;

        public string Title => Words.home.inventory;
        public string[] Tabs => Words.inventory.tabs;

        public void Draw(float x, float y, float width, float height)
        {
            switch ((InventoryTab)menu.Tab)
            {
                case InventoryTab.Equipment:
                    DrawEquipment(x, y, width, height);
                    break;
                case InventoryTab.Items:
                    DrawItems(x, y, width, height);
                    break;
                default:
                    DrawMaterialBag(x, y, width, height, Progress.Player.Data);
                    break;
            }
        }

        /// <summary>
        /// The consumables: on top the four places of the hunt's bag with what is taken along, below everything
        /// owned. A tap opens the item, where it is taken along or left at home.
        /// </summary>
        void DrawItems(float x, float y, float width, float height)
        {
            loadout.LeaveRetiredItems(Time.realtimeSinceStartupAsDouble);
            var data = Progress.Player.Data;
            bool canChange = Progress.CanWrite && !Progress.HasUnsaved;
            var owned = Catalog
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
                listTop = CaptionRoom + ItemCell + 38;
            string message =
                !canChange ? Words.equipment.itemsLocked
                : !string.IsNullOrEmpty(menu.Notice) ? menu.Notice
                : owned.Length == 0 ? Words.equipment.noItems
                : "";
            float messageRoom = string.IsNullOrEmpty(message) ? 0 : 34;
            int cells = FillCells(owned.Length, height - listTop - messageRoom, ItemCell);
            float cell = CellWidth(width, height - listTop - messageRoom, cells, ItemCell);
            var caption = new Rect(x, y, width, CaptionHeight);
            SignalSkin.Text(caption, Words.equipment.carrying, 15, true, TextAnchor.MiddleLeft);
            SignalSkin.Text(
                caption,
                $"{carried.Length} / {PlayerInventoryData.CarriedLimit}",
                15,
                true,
                TextAnchor.MiddleRight
            );
            for (int i = 0; i < PlayerInventoryData.CarriedLimit && i < Columns; i++)
            {
                var r = new Rect(x + i * (cell + gap), y + CaptionRoom, cell, ItemCell);
                if (i >= carried.Length)
                {
                    SignalSkin.Slot(r);
                    continue;
                }
                var item = carried[i];
                if (
                    Tile(
                        r,
                        new TileContent
                        {
                            caption = item.displayName,
                            sprite = item.icon,
                            iconId = item.id,
                            glyph = Glyph(item.displayName),
                            glyphColor = ItemGlyph,
                            badge = "×" + Count(item),
                            selected = true,
                        }
                    )
                )
                    details.ShowItem(item);
            }
            SignalSkin.Text(
                new Rect(x, y + listTop - CaptionRoom, width, CaptionHeight),
                Words.equipment.ownedItems,
                15,
                true,
                TextAnchor.MiddleLeft
            );
            float below = Grid(ref menu.Scroll, x, y + listTop, width, height - listTop - messageRoom, cells, ItemCell, (i, r) =>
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
                        new TileContent
                        {
                            caption = item.displayName,
                            sprite = item.icon,
                            iconId = item.id,
                            glyph = Glyph(item.displayName),
                            glyphColor = ItemGlyph,
                            badge = "×" + Count(item),
                            mark = taken ? Words.equipment.carry : null,
                            selected = taken,
                        }
                    )
                )
                    details.ShowItem(item);
            });
            if (messageRoom > 0)
                SignalSkin.Text(new Rect(x, below + 6, width, 28), message, 15, true, TextAnchor.MiddleCenter);
        }

        void DrawEquipment(float x, float y, float width, float height)
        {
            var data = Progress.Player.Data;
            var rules = game.EquippedPlayerRules(session.settings.playerBattle);
            bool canChange = Progress.CanWrite && !Progress.HasUnsaved;
            // Worn slots on top with what they add up to listed beside them, the owned gear below; a tap opens the
            // item with its stats and the equip action.
            var slots = Catalog
                .equipmentSlots.Select(s => s.id)
                .Union(data.inventory.equipped.Select(e => e.slotId))
                .ToArray();
            var owned = Catalog
                .items.Where(i =>
                    i.kind == ItemKind.Equipment && data.inventory.Count(i.id) > 0
                )
                .ToArray();
            // The worn row lines up with the owned grid under it, with or without that grid's scrollbar gutter.
            const float gap = CellGap,
                wornTop = CaptionRoom,
                listTop = wornTop + ItemCell + 38;
            // The line under the grid is only there while it has something to say.
            string message = canChange ? menu.Notice : Words.equipment.gearLocked;
            float messageRoom = string.IsNullOrEmpty(message) ? 0 : 34;
            int cells = FillCells(owned.Length, height - listTop - messageRoom, ItemCell);
            float cell = CellWidth(width, height - listTop - messageRoom, cells, ItemCell);
            SignalSkin.Text(
                new Rect(x, y, width, CaptionHeight),
                Words.equipment.wearing,
                15,
                true,
                TextAnchor.MiddleLeft
            );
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
                string label = Catalog.equipmentSlots.FirstOrDefault(s => s.id == slot)?.displayName ?? slot;
                var equipped = data.inventory.equipped.Find(e => e.slotId == slot);
                var item = equipped == null ? null : Catalog.Item(equipped.itemId);
                var r = new Rect(x + i * (cell + gap), y + wornTop, cell, ItemCell);
                if (
                    Tile(
                        r,
                        new TileContent
                        {
                            caption = item ? item.displayName : label,
                            sprite = item ? item.icon : Catalog.equipmentSlots.FirstOrDefault(s => s.id == slot)?.icon,
                            iconId = item ? item.id : SignalIconId.Slot(slot),
                            glyph = item ? Glyph(item.displayName) : "+",
                            glyphColor = EquipmentGlyph,
                            badge = item ? label : null,
                            selected = item,
                            dim = !item,
                            locked = equipped == null,
                        }
                    )
                )
                    details.ShowGear(item, equipped.itemId, slot, true);
            }
            SignalSkin.Text(
                new Rect(x, y + listTop - CaptionRoom, width, CaptionHeight),
                Words.equipment.ownedGear,
                15,
                true,
                TextAnchor.MiddleLeft
            );
            float below = Grid(ref menu.Scroll, x, y + listTop, width, height - listTop - messageRoom, cells, ItemCell, (i, r) =>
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
                        new TileContent
                        {
                            caption = item.displayName,
                            sprite = item.icon,
                            iconId = item.id,
                            glyph = Glyph(item.displayName),
                            glyphColor = EquipmentGlyph,
                            badge = worn ? Words.equipment.worn : "×" + data.inventory.Count(item.id),
                            selected = worn,
                        }
                    )
                )
                    details.ShowGear(item, item.id, item.equipmentSlot ? item.equipmentSlot.id : null, worn);
            });
            if (messageRoom > 0)
                SignalSkin.Text(new Rect(x, below + 6, width, 28), message, 15, true, TextAnchor.MiddleCenter);
        }

        /// <summary>What the worn weapon adds to spell damage: which spells ("마법 피해", "불 마법 피해") and how much ("+8%").</summary>
        (string name, string value) AttackStat(PlayerBattleSettings rules)
        {
            var element = string.IsNullOrEmpty(rules.elementAttackBonusId)
                ? null
                : Catalog.elements.FirstOrDefault(e => e && e.id == rules.elementAttackBonusId);
            if (element && rules.elementAttackBonusPercent > 0)
                return (
                    string.Format(Words.equipment.elementDamage, element.displayName),
                    $"+{rules.attackBonusPercent + rules.elementAttackBonusPercent:0.#}%"
                );
            return (Words.equipment.spellDamage, $"+{rules.attackBonusPercent:0.#}%");
        }

        // The materials tab.
        void DrawMaterialBag(float x, float y, float width, float height, PlayerProgressData data)
        {
            // A bag of slots: owned stacks first, empty slots after, so it reads as a bag even when nearly empty.
            var owned = data
                .inventory.materials.Select(m =>
                    (
                        id: m.id,
                        icon: Catalog.Material(m.id)?.icon,
                        name: Catalog.Material(m.id)?.displayName ?? m.id,
                        count: m.quantity,
                        text: Catalog.Material(m.id)?.description,
                        color: MaterialTone
                    )
                )
                .ToArray();
            float hint = owned.Length == 0 ? 48 : 0;
            int slots = FillCells(owned.Length, height - hint, ItemCell);
            float below = Grid(ref menu.Scroll, x, y, width, height - hint, slots, ItemCell, (i, r) =>
            {
                if (i >= owned.Length)
                {
                    SignalSkin.Slot(r);
                    return;
                }
                var o = owned[i];
                if (
                    Tile(
                        r,
                        new TileContent
                        {
                            caption = o.name,
                            sprite = o.icon,
                            iconId = o.id,
                            glyph = Glyph(o.name),
                            glyphColor = o.color,
                            badge = "×" + o.count,
                        }
                    )
                )
                    details.ShowStack(o.id, o.icon, o.name, o.count, o.text);
            });
            if (owned.Length == 0)
            {
                SignalSkin.Text(
                    new Rect(x, below + 8, width, 40),
                    Words.inventory.noMaterials,
                    16,
                    true,
                    TextAnchor.MiddleCenter
                );
            }
        }
    }
}
