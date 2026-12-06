using System;
using System.Collections.Generic;
using System.Linq;
using ArHunt;
using ArHunt.Core;
using UnityEngine;

namespace SignalHunter
{
    /// <summary>
    /// The building blocks of a detail card: its head, chips, stat rows, paragraphs and gift lists. Each draws from
    /// its arguments alone and keeps no state, so every screen that shows a card composes it from the same pieces.
    /// </summary>
    internal static class DetailWidgets
    {
        /// <summary>Where an entry's one action stands: against the bottom of the sheet, whatever is above it.</summary>
        internal static Rect DetailButton(Rect area) => new Rect(area.x, area.yMax - 60, area.width, 60);

        // The star of a rarity, the thin line between the rows or cells of a box, and the dark stage a spell's
        // effect plays on.
        internal static readonly Color DetailStar = new Color32(236, 168, 64, 255),
            DetailRule = new Color(.55f, .42f, .28f, .35f);
        static readonly Color EffectStage = new Color32(38, 30, 34, 255);

        /// <summary>
        /// The head of every centre popup (an entry, settings): its name on the sheet itself, a thin rule under it
        /// and the X against the right edge. An entry's name stands between two stars; a popup with a line icon of
        /// its own (settings: the gear) shows that before its name instead. Returns true when the X is tapped.
        /// </summary>
        internal static bool PopupHead(Rect panel, string title, CozyIcon? icon = null)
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
        internal static Rect PopupArea(Rect panel) =>
            new Rect(panel.x + 26, panel.y + 76, panel.width - 52, panel.height - 76 - 32);

        internal static Rect Inset(Rect r, float margin) =>
            new Rect(r.x + margin, r.y + margin, r.width - margin * 2, r.height - margin * 2);

        /// <summary>A recessed square for the entry's picture, centred in the card (or shifted sideways when two stand together).</summary>
        internal static Rect Frame(Rect area, float y, float size, float shift = 0)
        {
            var frame = new Rect(area.center.x - size * .5f + shift, y, size, size);
            SignalSkin.Slot(frame);
            return frame;
        }

        /// <summary>
        /// Short facts as rounded chips in one centred row: dark with light text, or in the given colour (an
        /// element's) with dark text. Entries without text are left out. Returns the y below the row.
        /// </summary>
        internal static float Chips(Rect area, float y, params (string text, Color? color)[] chips)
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

        /// <summary>
        /// What a piece of gear gives, one row per figure it has: what it adds to spells, what it takes off a blow and
        /// what it adds to health. A figure of zero has no row. Every screen that shows gear lists these rows, so
        /// they agree with each other and with what the gear does in a battle (PlayerLoadout).
        /// </summary>
        internal static (Texture2D icon, string name, string value)[] GearStats(ItemDefinition item, SignalText words)
        {
            var rows = new List<(Texture2D icon, string name, string value)>();
            if (item.attackBonusPercent > 0)
                rows.Add(
                    (
                        SignalSkin.Icon(SignalIconId.ActionBoss),
                        item.element
                            ? string.Format(words.equipment.elementDamage, item.element.displayName)
                            : words.equipment.allSpellDamage,
                        $"+{item.attackBonusPercent:0.#}%"
                    )
                );
            if (item.damageReductionPercent > 0)
                rows.Add(
                    (
                        SignalSkin.Icon(SignalIconId.BodySlot),
                        words.equipment.damageTaken,
                        $"-{item.damageReductionPercent:0.#}%"
                    )
                );
            if (item.bonusHealth > 0)
                rows.Add((SignalSkin.Icon(SignalIconId.RewardHealth), words.equipment.maxHealth, "+" + item.bonusHealth));
            return rows.ToArray();
        }

        /// <summary>Figures in a recessed box, one per row: a picture, what it is against the left edge, how much against the right.</summary>
        internal static float Stats(Rect area, float y, params (Texture2D icon, string name, string value)[] rows)
        {
            const float row = 38;
            var box = new Rect(area.x, y, area.width, rows.Length * row + 8);
            SignalSkin.Slot(box);
            for (int i = 0; i < rows.Length; i++)
            {
                float ry = box.y + 4 + i * row;
                if (i > 0)
                    CozyGui.Box(new Rect(box.x + 10, ry, box.width - 20, 2), DetailRule, 0);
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
        internal static float Counts(Rect area, float y, params (string name, int value)[] counts)
        {
            var box = new Rect(area.x, y, area.width, 62);
            SignalSkin.Slot(box);
            float cell = box.width / counts.Length;
            for (int i = 0; i < counts.Length; i++)
            {
                var r = new Rect(box.x + i * cell, box.y, cell, box.height);
                if (i > 0)
                    CozyGui.Box(new Rect(r.x - 1, r.y + 10, 2, r.height - 20), DetailRule, 0);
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

        internal static float Paragraph(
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

        internal static float Caption(Rect area, float y, string text)
        {
            SignalSkin.Text(new Rect(area.x, y, area.width, 24), text, 15, true, TextAnchor.MiddleLeft, true);
            return y + 28;
        }

        /// <summary>What something gives, as small tiles two to a row: the picture and the name of each.</summary>
        internal static float Gifts(Rect area, float y, IEnumerable<(Texture2D icon, string name)> gifts)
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

        /// <summary>The spell's effect, playing in a dark window: the frames of its flipbook sheet in a loop.</summary>
        internal static void DrawEffect(Rect rect, SpellPresentation effect)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            CozyGui.Box(rect, EffectStage, 0);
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
    }
}
