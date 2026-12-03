using System;
using System.Collections.Generic;
using System.Linq;
using ArHunt;
using ArHunt.Core;
using UnityEngine;
using static SignalHunter.BattleWidgets;
using static SignalHunter.DetailWidgets;

namespace SignalHunter
{
    /// <summary>
    /// What a tapped tile of the bag or the codex opens: a popup over the page, not a page of its own. A light
    /// sheet of one size for every entry, with the entry's name written at its top between two stars, its picture
    /// in a frame, a row of chips (element, how many, ...), figures in a recessed box and its text; what can be
    /// done with the entry (equip) is a button at the sheet's bottom. A touch outside it, or its X, closes it.
    /// </summary>
    internal sealed class DetailPopup
    {
        readonly SignalHunterApp game;
        readonly HuntSession session;
        readonly MenuState menu;
        readonly MonsterPortraits portraits;
        readonly HunterLoadout loadout;

        // What the open card draws into the sheet; null while the popup is closed.
        Action<Rect> card;
        string heading = "";

        public DetailPopup(SignalHunterApp game, MenuState menu, MonsterPortraits portraits, HunterLoadout loadout)
        {
            this.game = game;
            session = game.session;
            this.menu = menu;
            this.portraits = portraits;
            this.loadout = loadout;
        }

        SignalHunterCatalog Catalog => game.catalog;
        SignalText Words => game.Words;
        ProgressStore Progress => game.Progress;

        public bool Showing => card != null && game.OnMenu;

        /// <summary>Closes the popup; what the page under it had to say goes with it.</summary>
        public void Close()
        {
            card = null;
            menu.Notice = "";
        }

        public void ShowStack(string id, Sprite icon, string name, int count, string text) =>
            card = StackDetail(id, icon, name, count, text);

        public void ShowItem(ItemDefinition item) => card = ItemDetail(item);

        public void ShowMonster(MonsterEntry m, MonsterCodexEntry entry) => card = MonsterDetail(m, entry);

        public void ShowBoss(BossStage b, bool cleared) => card = BossDetail(b, cleared);

        public void ShowSpell(AttackSpellDefinition s) => card = SpellDetail(s);

        public void ShowGear(ItemDefinition item, string itemId, string slotId, bool worn) =>
            card = a => GearDetail(a, item, itemId, slotId, worn);

        /// <summary>The entry's name, written at the top of the sheet.</summary>
        void DetailHeader(Rect area, string title) => heading = title;

        public void Draw(float w, float h)
        {
            if (!Showing)
                return;
            if (Event.current.type == EventType.Repaint)
                CozyGui.Box(new Rect(-20, -20, w + 40, h + 40), SignalSkin.Scrim, 0);
            // One window, one size, for every entry: what it holds starts at the top and the rest stays empty.
            var panel = SignalSkin.PopupRect(w, h);
            SignalSkin.Popup(panel);
            var open = card;
            open(PopupArea(panel));
            // A button inside may have closed it (equip) or opened another.
            if (card != open)
                return;
            if (PopupHead(panel, heading))
            {
                Close();
                return;
            }
            // Asked last: what is on the card has had its turn. A touch on the dimmed page closes the card.
            if (CozyGui.Clickable(new Rect(0, 0, w, h), true, out _) && !panel.Contains(Event.current.mousePosition))
                Close();
        }

        /// <summary>A material's and a recipe's picture and name, for the list of what a monster or a boss drops.</summary>
        IEnumerable<(Texture2D icon, string name)> DropGifts(MaterialDrop[] drops, RecipeDrop[] recipeDrops)
        {
            foreach (var drop in drops)
                if (drop?.material)
                    yield return (
                        drop.material.icon ? drop.material.icon.texture : SignalSkin.Icon(drop.material.id),
                        drop.material.displayName
                    );
            foreach (var drop in recipeDrops)
                if (drop?.recipe)
                    yield return (drop.recipe.icon ? drop.recipe.icon.texture : null, drop.recipe.displayName);
        }

        /// <summary>A stack of the bag (a material): its picture, how many are owned and what it is.</summary>
        Action<Rect> StackDetail(string id, Sprite icon, string name, int count, string text) =>
            a =>
            {
                DetailHeader(a, name);
                var frame = Frame(a, a.y + 6, 112);
                SignalSkin.DrawIcon(Inset(frame, 16), icon ? icon.texture : SignalSkin.Icon(id));
                float bottom = Chips(a, frame.yMax + 14, (string.Format(Words.detail.owned, count), null));
                Paragraph(a, bottom, text, TextAnchor.UpperCenter);
            };

        /// <summary>
        /// A consumable: its picture, how many are owned, what it does in a hunt, and at the bottom the button that
        /// takes it along on hunts or leaves it at home (up to four are taken; see PlayerInventoryData.carried).
        /// </summary>
        Action<Rect> ItemDetail(ItemDefinition item) =>
            a =>
            {
                var inventory = Progress.Player.Data.inventory;
                int count = inventory.Count(item.id);
                bool usable = item.consumable,
                    taken = count > 0 && inventory.carried.Contains(item.id);
                int room = PlayerInventoryData.CarriedLimit - inventory.CarriedInStock().Count();
                DetailHeader(a, item.displayName);
                var frame = Frame(a, a.y + 6, 112);
                SignalSkin.DrawIcon(Inset(frame, 16), item.icon ? item.icon.texture : SignalSkin.Icon(item.id));
                float bottom = Chips(
                    a,
                    frame.yMax + 14,
                    (string.Format(Words.detail.owned, count), null),
                    (taken ? Words.equipment.carrying : null, SignalSkin.Gold)
                );
                Paragraph(
                    a,
                    bottom,
                    usable ? item.consumable.Snapshot().Description : item.description,
                    TextAnchor.UpperCenter
                );
                if (!usable || count <= 0)
                    return;
                bool canChange = Progress.CanWrite && !Progress.HasUnsaved;
                var button = DetailButton(a);
                if (taken)
                {
                    if (SignalSkin.Button(button, Words.equipment.unequip, SignalSkin.Tone.Wood, canChange))
                    {
                        loadout.Carry(item.id, false);
                        card = null;
                    }
                }
                else if (
                    SignalSkin.Button(
                        button,
                        room > 0 ? Words.equipment.carry : Words.detail.slotsFull,
                        SignalSkin.Tone.Gold,
                        canChange && room > 0
                    )
                )
                {
                    loadout.Carry(item.id, true);
                    card = null;
                }
            };

        /// <summary>A found monster: its portrait, element and floor, how often it was met, and what it drops, each with its picture.</summary>
        Action<Rect> MonsterDetail(MonsterEntry m, MonsterCodexEntry entry) =>
            a =>
            {
                DetailHeader(a, m.monster.displayName);
                var frame = Frame(a, a.y + 6, 150);
                GUI.DrawTexture(Inset(frame, 6), portraits.Of(m.monster), ScaleMode.ScaleToFit, true);
                float bottom = Chips(
                    a,
                    frame.yMax + 14,
                    ElementChip(m.element),
                    (
                        m.preferredFloors.Length > 0
                            ? string.Format(
                                Words.detail.floors,
                                string.Join(", ", m.preferredFloors.Select(FloorMaterials.Korean))
                            )
                            : null,
                        null
                    )
                );
                bottom = Counts(
                    a,
                    bottom,
                    (Words.detail.seen, entry.seen),
                    (Words.detail.captured, entry.captured),
                    (Words.detail.defeated, entry.defeated)
                );
                bottom = Paragraph(a, bottom, m.description);
                if (m.drops.Length + m.recipeDrops.Length > 0)
                {
                    bottom = Caption(a, bottom, Words.detail.drops);
                    bottom = Gifts(a, bottom, DropGifts(m.drops, m.recipeDrops));
                }
            };

        /// <summary>A boss stage. An uncleared boss keeps its secrets: a silhouette, and only what beating it pays.</summary>
        Action<Rect> BossDetail(BossStage b, bool cleared) =>
            a =>
            {
                DetailHeader(a, cleared ? b.displayName : "???");
                var frame = Frame(a, a.y + 6, 150);
                var color = GUI.color;
                GUI.color = cleared ? Color.white : Color.black;
                GUI.DrawTexture(Inset(frame, 6), portraits.Of(b.boss), ScaleMode.ScaleToFit, true);
                GUI.color = color;
                float bottom = Chips(
                    a,
                    frame.yMax + 14,
                    (string.Format(Words.common.stage, b.stage), null),
                    cleared ? ElementChip(b.element) : default,
                    (cleared ? Words.common.cleared : Words.detail.open, cleared ? SignalSkin.Gold : (Color?)null)
                );
                bottom = Stats(
                    a,
                    bottom,
                    (SignalSkin.Icon("reward_exp"), Words.common.experience, b.experienceReward.ToString()),
                    (SignalSkin.Icon("gold"), Words.common.gold, b.goldReward.ToString("N0"))
                );
                if (cleared)
                {
                    bottom = Paragraph(a, bottom, b.description);
                    if (b.drops.Length + b.recipeDrops.Length > 0)
                    {
                        bottom = Caption(a, bottom, Words.detail.drops);
                        bottom = Gifts(a, bottom, DropGifts(b.drops, b.recipeDrops));
                    }
                }
            };

        /// <summary>
        /// A spell. Learnt: its picture and, beside it, its effect playing as in a battle; its element and damage;
        /// the hand signs that cast it. Not learnt yet: a lock and how it is learnt.
        /// </summary>
        Action<Rect> SpellDetail(AttackSpellDefinition s) =>
            a =>
            {
                var data = Progress.Player.Data;
                bool available = s.Available(Progress.Player.Level, data.craftedSpellIds);
                var element = Catalog.elements.FirstOrDefault(e => e && e.id == s.elementId);
                var recipe = Catalog.RecipeFor(s);
                DetailHeader(a, available ? s.displayName : "???");
                if (available)
                {
                    bool effect = s.presentation != null && s.presentation.effectSheet;
                    var picture = Frame(a, a.y + 6, 116, effect ? -66 : 0);
                    SignalSkin.DrawIcon(Inset(picture, 18), s.icon ? s.icon.texture : SignalSkin.Icon("spell_" + s.id));
                    if (effect)
                        DrawEffect(Inset(Frame(a, a.y + 6, 116, 66), 6), s.presentation);
                    float bottom = Chips(
                        a,
                        picture.yMax + 14,
                        ElementChip(element),
                        (string.Format(Words.detail.baseDamageOf, s.damage), null)
                    );
                    bottom = Caption(a, bottom, Words.detail.signs);
                    var signs = new Rect(a.x, bottom, a.width, 52);
                    SignalSkin.Slot(signs);
                    DrawSigns(
                        session.Text,
                        new Rect(signs.x + 14, signs.y, signs.width - 28, signs.height - 4),
                        s.sequence,
                        22,
                        false
                    );
                    Paragraph(a, signs.yMax + 12, s.description);
                }
                else
                {
                    var picture = Frame(a, a.y + 6, 116);
                    SignalSkin.DrawIcon(Inset(picture, 18), SignalSkin.Icon("lock"), true);
                    float bottom = Chips(
                        a,
                        picture.yMax + 14,
                        (
                            s.acquisitionMode == SpellAcquisition.Level
                                ? string.Format(Words.codex.atLevel, s.unlockLevel)
                                : Words.codex.byCrafting,
                            null
                        )
                    );
                    Paragraph(
                        a,
                        bottom,
                        s.acquisitionMode == SpellAcquisition.Level
                                ? string.Format(Words.detail.learnAtLevel, s.unlockLevel)
                            : recipe && data.knownRecipeIds.Contains(recipe.id)
                                ? Words.detail.haveRecipe
                            : RecipeSource(recipe) + "\n" + Words.detail.learnByCrafting,
                        TextAnchor.UpperCenter
                    );
                }
            };

        /// <summary>Opens the detail of a codex entry or of a bag stack by its ID (reviews; the screens open them by a tap).</summary>
        public bool ShowById(string kind, string id)
        {
            var data = Progress.Player.Data;
            if (kind == "monster")
            {
                var m = Catalog.monsters.FirstOrDefault(x => x.monster && x.monster.id == id);
                var entry = data.codex.Find(c => c.monsterId == id);
                if (m == null || entry == null)
                    return false;
                card = MonsterDetail(m, entry);
            }
            else if (kind == "boss")
            {
                var b = Catalog.bosses.FirstOrDefault(x => x.stage.ToString() == id);
                if (b == null)
                    return false;
                card = BossDetail(b, b.stage <= data.bossStagesCleared);
            }
            else if (kind == "spell")
            {
                var s = session.settings.attackSpells.spells.FirstOrDefault(x => x && x.id == id);
                if (!s)
                    return false;
                card = SpellDetail(s);
            }
            else if (kind == "material")
            {
                var m = Catalog.Material(id);
                if (!m)
                    return false;
                card = StackDetail(
                    m.id,
                    m.icon,
                    m.displayName,
                    data.inventory.MaterialCount(id),
                    m.description
                );
            }
            else if (kind == "item")
            {
                var i = Catalog.Item(id);
                if (!i)
                    return false;
                if (i.kind == ItemKind.Equipment)
                    card = a =>
                        GearDetail(
                            a,
                            i,
                            i.id,
                            i.equipmentSlot ? i.equipmentSlot.id : null,
                            data.inventory.equipped.Any(e => e.itemId == i.id)
                        );
                else
                    card = ItemDetail(i);
            }
            else
                return false;
            return true;
        }

        /// <summary>A piece of gear: what it adds, and at the bottom the button that puts it on or takes it off.</summary>
        void GearDetail(Rect a, ItemDefinition item, string itemId, string slotId, bool worn)
        {
            bool canChange = Progress.CanWrite && !Progress.HasUnsaved;
            string slotName =
                Catalog.equipmentSlots.FirstOrDefault(s => s.id == slotId)?.displayName ?? Words.equipment.noSlot;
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
            bool wearable = item && item.equipmentSlot && Catalog.equipmentSlots.Contains(item.equipmentSlot);
            var button = DetailButton(a);
            if (worn)
            {
                if (SignalSkin.Button(button, Words.equipment.unequip, SignalSkin.Tone.Wood, canChange))
                {
                    loadout.Equip(slotId, null);
                    card = null;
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
                loadout.Equip(slotId, itemId);
                card = null;
            }
        }

        /// <summary>An element as a chip of the detail card: its name on its colour (grey for none).</summary>
        (string text, Color? color) ElementChip(ElementDefinition element) =>
            (
                element ? element.displayName : Words.common.noElement,
                element ? element.color : new Color(.86f, .84f, .8f)
            );

        /// <summary>Where a recipe is learnt, as a sentence for the codex: the first boss stage that drops it, else the first monster.</summary>
        string RecipeSource(RecipeDefinition recipe)
        {
            var stage = recipe ? Catalog.bosses.FirstOrDefault(b => b.recipeDrops.Any(d => d.recipe == recipe)) : null;
            if (stage != null)
                return string.Format(Words.codex.recipeFromStage, stage.stage);
            var entry = recipe
                ? Catalog.monsters.FirstOrDefault(m => m.recipeDrops.Any(d => d.recipe == recipe))
                : null;
            return entry != null
                ? string.Format(Words.codex.recipeFromMonster, entry.monster.displayName)
                : Words.codex.recipeFromMonsters;
        }
    }
}
