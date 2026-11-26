using System;
using System.Collections.Generic;
using System.Linq;
using ArHunt;
using ArHunt.Core;
using UnityEngine;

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

        /// <summary>Where an entry's one action stands: against the bottom of the sheet, whatever is above it.</summary>
        static Rect DetailButton(Rect area) => new Rect(area.x, area.yMax - 60, area.width, 60);

        static readonly Color DetailStar = new Color32(236, 168, 64, 255),
            DetailRule = new Color(.55f, .42f, .28f, .35f);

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

        /// <summary>
        /// The head of every centre popup (an entry, settings): its name on the sheet itself, a thin rule under it
        /// and the X against the right edge. An entry's name stands between two stars; a popup with a line icon of
        /// its own (settings: the gear) shows that before its name instead. Returns true when the X is tapped.
        /// </summary>
        static bool PopupHead(Rect panel, string title, CozyIcon? icon = null)
        {
            var head = new Rect(panel.x + 26, panel.y + 18, panel.width - 52, 44);
            float name = CozyGui.Style(24, TextAnchor.MiddleCenter, true, true).CalcSize(new GUIContent(title)).x;
            if (icon.HasValue)
            {
                const float s = 26,
                    gap = 10;
                float start = head.center.x - (s + gap + name) * .5f;
                CozyIcons.Draw(new Rect(start, head.center.y - s * .5f, s, s), icon.Value, SignalSkin.Ink);
                CozyGui.Title(
                    new Rect(start + s + gap, head.y, name + 6, head.height),
                    title,
                    24,
                    SignalSkin.Ink,
                    TextAnchor.MiddleLeft,
                    true
                );
            }
            else
            {
                CozyGui.Title(head, title, 24, SignalSkin.Ink, TextAnchor.MiddleCenter, true);
                SignalSkin.Star(new Vector2(head.center.x - name * .5f - 22, head.center.y), 2, DetailStar);
                SignalSkin.Star(new Vector2(head.center.x + name * .5f + 22, head.center.y), 2, DetailStar);
            }
            CozyGui.Box(new Rect(head.x, head.yMax + 2, head.width, 2), DetailRule, 0);
            return SignalSkin.Close(new Rect(panel.xMax - 46, head.center.y - 11, 22, 22));
        }

        /// <summary>The room of a centre popup under its head.</summary>
        static Rect PopupArea(Rect panel) =>
            new Rect(panel.x + 26, panel.y + 76, panel.width - 52, panel.height - 76 - 32);

        static Rect Inset(Rect r, float margin) =>
            new Rect(r.x + margin, r.y + margin, r.width - margin * 2, r.height - margin * 2);

        /// <summary>A recessed square for the entry's picture, centred in the card (or shifted sideways when two stand together).</summary>
        static Rect Frame(Rect area, float y, float size, float shift = 0)
        {
            var frame = new Rect(area.center.x - size * .5f + shift, y, size, size);
            SignalSkin.Slot(frame);
            return frame;
        }

        /// <summary>
        /// Short facts as rounded chips in one centred row: dark with light text, or in the given colour (an
        /// element's) with dark text. Entries without text are left out. Returns the y below the row.
        /// </summary>
        static float Chips(Rect area, float y, params (string text, Color? color)[] chips)
        {
            const float height = 30,
                gap = 8;
            float total = -gap;
            var widths = new List<float>();
            foreach (var chip in chips)
            {
                if (string.IsNullOrEmpty(chip.text))
                {
                    widths.Add(0);
                    continue;
                }
                float width =
                    CozyGui.Style(15, TextAnchor.MiddleCenter, true).CalcSize(new GUIContent(chip.text)).x + 26;
                widths.Add(width);
                total += width + gap;
            }
            if (total <= 0)
                return y;
            float x = area.center.x - total * .5f;
            for (int i = 0; i < chips.Length; i++)
            {
                if (widths[i] <= 0)
                    continue;
                var rect = new Rect(x, y, widths[i], height);
                CozyGui.Box(rect, chips[i].color ?? SignalSkin.Track, 8);
                CozyGui.Text(
                    rect,
                    chips[i].text,
                    15,
                    chips[i].color.HasValue ? SignalSkin.Ink : SignalSkin.Light,
                    TextAnchor.MiddleCenter,
                    true
                );
                x += widths[i] + gap;
            }
            return y + height + 12;
        }

        /// <summary>Figures in a recessed box, one per row: a picture, what it is against the left edge, how much against the right.</summary>
        static float Stats(Rect area, float y, params (Texture2D icon, string name, string value)[] rows)
        {
            const float row = 38;
            var box = new Rect(area.x, y, area.width, rows.Length * row + 8);
            SignalSkin.Slot(box);
            for (int i = 0; i < rows.Length; i++)
            {
                float ry = box.y + 4 + i * row;
                if (i > 0)
                    CozyGui.Box(new Rect(box.x + 10, ry, box.width - 20, 2), new Color(.55f, .42f, .28f, .35f), 0);
                if (rows[i].icon)
                    SignalSkin.DrawIcon(new Rect(box.x + 10, ry + 6, 26, 26), rows[i].icon, false, true);
                SignalSkin.Text(
                    new Rect(box.x + 46, ry, box.width - 60, row),
                    rows[i].name,
                    17,
                    false,
                    TextAnchor.MiddleLeft
                );
                SignalSkin.Text(
                    new Rect(box.x + 46, ry, box.width - 60, row),
                    rows[i].value,
                    17,
                    false,
                    TextAnchor.MiddleRight,
                    true
                );
            }
            return box.yMax + 12;
        }

        /// <summary>Three counts side by side in one recessed box: the number large, what it counts small under it.</summary>
        static float Counts(Rect area, float y, params (string name, int value)[] counts)
        {
            var box = new Rect(area.x, y, area.width, 62);
            SignalSkin.Slot(box);
            float cell = box.width / counts.Length;
            for (int i = 0; i < counts.Length; i++)
            {
                var r = new Rect(box.x + i * cell, box.y, cell, box.height);
                if (i > 0)
                    CozyGui.Box(new Rect(r.x - 1, r.y + 10, 2, r.height - 20), new Color(.55f, .42f, .28f, .35f), 0);
                CozyGui.Title(
                    new Rect(r.x, r.y + 6, r.width, 30),
                    counts[i].value.ToString(),
                    22,
                    SignalSkin.Ink,
                    TextAnchor.MiddleCenter,
                    true
                );
                SignalSkin.Text(
                    new Rect(r.x, r.y + 34, r.width, 22),
                    counts[i].name,
                    14,
                    true,
                    TextAnchor.MiddleCenter
                );
            }
            return box.yMax + 12;
        }

        static float Paragraph(
            Rect area,
            float y,
            string text,
            TextAnchor anchor = TextAnchor.UpperLeft,
            bool soft = false
        )
        {
            if (string.IsNullOrEmpty(text))
                return y;
            float height = CozyGui.TextHeight(text, area.width, 17);
            SignalSkin.Text(new Rect(area.x, y, area.width, height), text, 17, soft, anchor);
            return y + height + 12;
        }

        static float Caption(Rect area, float y, string text)
        {
            SignalSkin.Text(new Rect(area.x, y, area.width, 24), text, 15, true, TextAnchor.MiddleLeft, true);
            return y + 28;
        }

        /// <summary>What something gives, as small tiles two to a row: the picture and the name of each.</summary>
        static float Gifts(Rect area, float y, IEnumerable<(Texture2D icon, string name)> gifts)
        {
            const float cell = 40,
                gap = 6;
            float half = (area.width - gap) * .5f;
            int count = 0;
            foreach (var gift in gifts)
            {
                var r = new Rect(area.x + count % 2 * (half + gap), y + count / 2 * (cell + gap), half, cell);
                SignalSkin.Slot(r);
                if (gift.icon)
                    SignalSkin.DrawIcon(new Rect(r.x + 8, r.y + 6, 28, 28), gift.icon, false, true);
                SignalSkin.Text(
                    new Rect(r.x + 42, r.y, r.width - 48, cell),
                    gift.name,
                    15,
                    false,
                    TextAnchor.MiddleLeft
                );
                count++;
            }
            return count == 0 ? y : y + (count + 1) / 2 * (cell + gap) + 6;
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

        /// <summary>The spell's effect, playing in a dark window: the frames of its flipbook sheet in a loop.</summary>
        static void DrawEffect(Rect rect, SpellPresentation effect)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            CozyGui.Box(rect, new Color32(38, 30, 34, 255), 0);
            if (effect == null || !effect.effectSheet)
                return;
            int columns = Mathf.Max(1, effect.effectColumns),
                rows = Mathf.Max(1, effect.effectRows),
                frames = Mathf.Clamp(effect.effectFrames, 1, columns * rows);
            // A short pause between two plays, so that the effect is seen to start and end.
            float seconds = Mathf.Max(.2f, effect.effectSeconds),
                t = Mathf.Repeat(Time.unscaledTime, seconds + .45f);
            if (t >= seconds)
                return;
            int index = Mathf.Min(frames - 1, (int)(t / seconds * frames)),
                column = index % columns,
                row = index / columns;
            GUI.DrawTextureWithTexCoords(
                Inset(rect, 4),
                effect.effectSheet,
                new Rect(column / (float)columns, 1 - (row + 1f) / rows, 1f / columns, 1f / rows),
                true
            );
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
