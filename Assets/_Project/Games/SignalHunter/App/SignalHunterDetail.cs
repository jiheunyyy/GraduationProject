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
    public sealed partial class SignalHunterApp
    {
        string detailTitle = "";
        bool DetailShowing => detail != null && OnMenu;

        void CloseDetail()
        {
            detail = null;
            notice = "";
        }

        /// <summary>The entry's name, written at the top of the sheet.</summary>
        void DetailHeader(Rect area, string title) => detailTitle = title;

        void DrawDetail(float w, float h)
        {
            if (!DetailShowing)
                return;
            if (Event.current.type == EventType.Repaint)
                CozyGui.Box(new Rect(-20, -20, w + 40, h + 40), new Color(.13f, .08f, .05f, .7f), 0);
            // One window, one size, for every entry: what it holds starts at the top and the rest stays empty.
            var panel = SignalSkin.PopupRect(w, h);
            SignalSkin.Popup(panel);
            var open = detail;
            open(PopupArea(panel));
            // A button inside may have closed it (equip) or opened another.
            if (detail != open)
                return;
            if (PopupHead(panel, detailTitle))
            {
                CloseDetail();
                return;
            }
            // Asked last: what is on the card has had its turn. A touch on the dimmed page closes the card.
            if (CozyGui.Clickable(new Rect(0, 0, w, h), true, out _) && !panel.Contains(Event.current.mousePosition))
                CloseDetail();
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
                float bottom = Chips(a, frame.yMax + 14, ("보유 " + count + "개", null));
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
                int count = inventory.items.Find(s => s.id == item.id)?.quantity ?? 0;
                bool usable = item.consumable,
                    taken = count > 0 && inventory.carried.Contains(item.id);
                int room = PlayerInventoryData.CarriedLimit - inventory.CarriedInStock().Count();
                DetailHeader(a, item.displayName);
                var frame = Frame(a, a.y + 6, 112);
                SignalSkin.DrawIcon(Inset(frame, 16), item.icon ? item.icon.texture : SignalSkin.Icon(item.id));
                float bottom = Chips(
                    a,
                    frame.yMax + 14,
                    ("보유 " + count + "개", null),
                    (taken ? "장착 중" : null, SignalSkin.Gold)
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
                    if (SignalSkin.Button(button, "해제", SignalSkin.Tone.Wood, canChange))
                    {
                        Carry(item.id, false);
                        detail = null;
                    }
                }
                else if (
                    SignalSkin.Button(
                        button,
                        room > 0 ? "장착" : "장착 칸이 가득 찼어요",
                        SignalSkin.Tone.Gold,
                        canChange && room > 0
                    )
                )
                {
                    Carry(item.id, true);
                    detail = null;
                }
            };

        /// <summary>A found monster: its portrait, element and floor, how often it was met, and what it drops, each with its picture.</summary>
        Action<Rect> MonsterDetail(MonsterEntry m, MonsterCodexEntry entry) =>
            a =>
            {
                DetailHeader(a, m.monster.displayName);
                var frame = Frame(a, a.y + 6, 150);
                GUI.DrawTexture(Inset(frame, 6), Preview(m.monster), ScaleMode.ScaleToFit, true);
                float bottom = Chips(
                    a,
                    frame.yMax + 14,
                    ElementChip(m.element),
                    (
                        m.preferredFloors.Length > 0
                            ? string.Join(", ", m.preferredFloors.Select(FloorMaterials.Korean)) + " 바닥"
                            : null,
                        null
                    )
                );
                bottom = Counts(a, bottom, ("발견", entry.seen), ("포획", entry.captured), ("토벌", entry.defeated));
                bottom = Paragraph(a, bottom, m.description);
                if (m.drops.Length + m.recipeDrops.Length > 0)
                {
                    bottom = Caption(a, bottom, "떨어뜨리는 것");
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
                GUI.DrawTexture(Inset(frame, 6), Preview(b.boss), ScaleMode.ScaleToFit, true);
                GUI.color = color;
                float bottom = Chips(
                    a,
                    frame.yMax + 14,
                    (b.stage + "단계", null),
                    cleared ? ElementChip(b.element) : default,
                    (cleared ? "클리어" : "도전 가능", cleared ? SignalSkin.Gold : (Color?)null)
                );
                bottom = Stats(
                    a,
                    bottom,
                    (SignalSkin.Icon("reward_exp"), "경험치", b.experienceReward.ToString()),
                    (SignalSkin.Icon("gold"), "골드", b.goldReward.ToString("N0"))
                );
                if (cleared)
                {
                    bottom = Paragraph(a, bottom, b.description);
                    if (b.drops.Length + b.recipeDrops.Length > 0)
                    {
                        bottom = Caption(a, bottom, "떨어뜨리는 것");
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
                var element = catalog.elements.FirstOrDefault(e => e && e.id == s.elementId);
                var recipe = catalog.recipes.FirstOrDefault(c => c && c.resultSpell == s);
                DetailHeader(a, available ? s.displayName : "???");
                if (available)
                {
                    bool effect = s.presentation != null && s.presentation.effectSheet;
                    var picture = Frame(a, a.y + 6, 116, effect ? -66 : 0);
                    SignalSkin.DrawIcon(Inset(picture, 18), s.icon ? s.icon.texture : SignalSkin.Icon("spell_" + s.id));
                    if (effect)
                        DrawEffect(Inset(Frame(a, a.y + 6, 116, 66), 6), s.presentation);
                    float bottom = Chips(a, picture.yMax + 14, ElementChip(element), ("기본 피해 " + s.damage, null));
                    bottom = Caption(a, bottom, "손동작");
                    var signs = new Rect(a.x, bottom, a.width, 52);
                    SignalSkin.Slot(signs);
                    DrawSigns(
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
                        (s.acquisitionMode == SpellAcquisition.Level ? "Lv." + s.unlockLevel : "제작", null)
                    );
                    Paragraph(
                        a,
                        bottom,
                        s.acquisitionMode == SpellAcquisition.Level ? $"레벨 {s.unlockLevel}이 되면 자동으로 배워요."
                            : recipe && data.knownRecipeIds.Contains(recipe.id)
                                ? "제작법을 갖고 있어요. 제작대에서 만들면 영구히 배워요."
                            : RecipeSource(recipe) + " 제작대에서 만들면 영구히 배워요.",
                        TextAnchor.UpperCenter
                    );
                }
            };

        /// <summary>Opens the detail of a codex entry or of a bag stack by its ID (reviews; the screens open them by a tap).</summary>
        public bool OpenDetail(string kind, string id)
        {
            var data = Progress.Player.Data;
            if (kind == "monster")
            {
                var m = catalog.monsters.FirstOrDefault(x => x.monster && x.monster.id == id);
                var entry = data.codex.Find(c => c.monsterId == id);
                if (m == null || entry == null)
                    return false;
                detail = MonsterDetail(m, entry);
            }
            else if (kind == "boss")
            {
                var b = catalog.bosses.FirstOrDefault(x => x.stage.ToString() == id);
                if (b == null)
                    return false;
                detail = BossDetail(b, b.stage <= data.bossStagesCleared);
            }
            else if (kind == "spell")
            {
                var s = session.settings.attackSpells.spells.FirstOrDefault(x => x && x.id == id);
                if (!s)
                    return false;
                detail = SpellDetail(s);
            }
            else if (kind == "material")
            {
                var m = catalog.materials.FirstOrDefault(x => x && x.id == id);
                if (!m)
                    return false;
                detail = StackDetail(
                    m.id,
                    m.icon,
                    m.displayName,
                    data.inventory.materials.Find(o => o.id == id)?.quantity ?? 0,
                    m.description
                );
            }
            else if (kind == "item")
            {
                var i = catalog.items.FirstOrDefault(x => x && x.id == id);
                if (!i)
                    return false;
                if (i.kind == ItemKind.Equipment)
                    detail = a =>
                        GearDetail(
                            a,
                            i,
                            i.id,
                            i.equipmentSlot ? i.equipmentSlot.id : null,
                            data.inventory.equipped.Any(e => e.itemId == i.id)
                        );
                else
                    detail = ItemDetail(i);
            }
            else
                return false;
            return true;
        }
    }
}
