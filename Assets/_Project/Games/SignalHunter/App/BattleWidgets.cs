using System.Collections.Generic;
using ArHunt;
using ArHunt.Core;
using UnityEngine;

namespace SignalHunter
{
    /// <summary>
    /// The building blocks of the battle and result screens: the words written over the scene, the three dodge
    /// plates, hand-sign rows, the two kinds of action button and the reward list. Each draws from its arguments
    /// alone and keeps no state.
    /// </summary>
    internal static class BattleWidgets
    {
        internal static void Say(float w, float y, string text, int size) =>
            SignalSkin.Outlined(new Rect(0, y, w, size + 10), text, size, SignalSkin.Light, SignalSkin.TitleOutline, 2);

        internal static readonly Color Hurt = new Color32(255, 132, 110, 255),
            Faint = new Color32(206, 214, 226, 255);

        /// <summary>
        /// The three sides as plates in a row: the two outer ones arrows pointing their way, the middle one plain.
        /// One of them is lit in the given colour (the side the player faces, or the side the boss struck).
        /// </summary>
        internal static void DrawSides(UiText text, float w, float y, int lit, Color colour)
        {
            const float plate = 96,
                gap = 26;
            float x = w * .5f - (plate * 3 + gap * 2) * .5f;
            for (int side = 0; side < 3; side++)
            {
                var rect = new Rect(x + side * (plate + gap), y, plate, 40);
                SignalSkin.ArrowPlate(rect, side - 1, side == lit ? colour : new Color(.16f, .1f, .06f, .7f));
                CozyGui.Text(
                    rect,
                    text.battle.Direction((DodgeDirection)side),
                    18,
                    side == lit ? SignalSkin.Ink : SignalSkin.Light,
                    TextAnchor.MiddleCenter,
                    true
                );
            }
        }

        /// <summary>
        /// What just happened, on two lines: who did what, then how it went, larger and in its own colour (gold for
        /// what went the player's way, red for damage taken). A third, smaller line adds the element's effect.
        /// </summary>
        internal static void DrawOutcome(
            SignalText words,
            BossBattleController battle,
            BossBattle fight,
            float w,
            float h
        )
        {
            string what,
                result,
                note = null;
            Color tone;
            if (fight.Phase == BattlePhase.PlayerAttack)
            {
                bool miss = fight.LastHitPart == BossPart.Miss;
                what = miss
                    ? fight.LastSpell
                    : string.Format(words.battle.hitOn, fight.LastSpell, battle.Text.battle.Part(fight.LastHitPart));
                result = miss ? words.battle.missed : string.Format(words.battle.damage, fight.LastDamage);
                tone = miss ? Faint : SignalSkin.Gold;
                if (fight.Interrupted)
                    note = words.battle.blockedNext;
                else if (fight.InterruptRefused)
                    note = words.battle.notBlocked;
                else if (!miss)
                    note =
                        fight.LastAttackElementMultiplier > 1 ? words.battle.effective
                        : fight.LastAttackElementMultiplier < 1 ? words.battle.weak
                        : null;
            }
            else if (fight.Interrupted)
            {
                what = string.Format(words.battle.attackOf, battle.MonsterName);
                result = words.battle.blockSucceeded;
                tone = SignalSkin.Gold;
            }
            else
            {
                what = string.Format(
                    words.battle.directedAttackOf,
                    battle.MonsterName,
                    battle.Text.battle.Direction(fight.BossDirection)
                );
                result = fight.LastDodged
                    ? words.battle.dodged
                    : string.Format(words.battle.damage, fight.LastReceivedDamage);
                tone = fight.LastDodged ? SignalSkin.Gold : Hurt;
            }
            Say(w, h * .5f - 132, what, 22);
            SignalSkin.Outlined(new Rect(0, h * .5f - 98, w, 46), result, 34, tone, SignalSkin.TitleOutline, 3);
            if (note != null)
                Say(w, h * .5f - 50, note, 18);
            // The boss's swing looks the same whichever side it strikes: the three plates show which one it was.
            if (fight.Phase != BattlePhase.PlayerAttack && !fight.Interrupted)
                DrawSides(battle.Text, w, h * .5f + 74, (int)fight.BossDirection, Hurt);
        }

        internal static string SignIcon(HandSign sign) =>
            sign == HandSign.Rock ? SignalIconId.SignRock
            : sign == HandSign.Scissors ? SignalIconId.SignScissors
            : SignalIconId.SignPaper;

        /// <summary>Hand signs in a row, each as its picture (when the icon set has one) and its name, with arrows between.</summary>
        internal static void DrawSigns(UiText text, Rect rect, IReadOnlyList<HandSign> signs, int size, bool soft)
        {
            float x = rect.x,
                s = Mathf.Min(rect.height, size + 12);
            for (int i = 0; i < signs.Count; i++)
            {
                if (i > 0)
                {
                    SignalSkin.Text(new Rect(x, rect.y, 24, rect.height), "→", size, true, TextAnchor.MiddleCenter);
                    x += 24;
                }
                var icon = SignalSkin.Icon(SignIcon(signs[i]));
                if (icon)
                {
                    SignalSkin.DrawIcon(new Rect(x, rect.center.y - s * .5f, s, s), icon, false, true);
                    x += s + 4;
                }
                string name = text.battle.Sign(signs[i]);
                float width = CozyGui.Style(size, TextAnchor.MiddleLeft, !soft).CalcSize(new GUIContent(name)).x + 4;
                SignalSkin.Text(
                    new Rect(x, rect.y, width, rect.height),
                    name,
                    size,
                    soft,
                    TextAnchor.MiddleLeft,
                    !soft
                );
                x += width + 2;
            }
        }

        /// <summary>An action without a box, for the scene: a line icon over its word, both outlined by a shadow.</summary>
        internal static bool BareAction(Rect rect, string label, CozyIcon icon, bool enabled)
        {
            bool clicked = CozyGui.Clickable(rect, enabled, out bool hot);
            float sink = hot ? 2 : 0,
                alpha = enabled ? 1 : .35f;
            const float s = 38;
            var at = new Rect(rect.center.x - s * .5f, rect.y + 8 + sink, s, s);
            CozyIcons.Draw(
                new Rect(at.x, at.y + 3, s, s),
                icon,
                new Color(SignalSkin.TitleOutline.r, SignalSkin.TitleOutline.g, SignalSkin.TitleOutline.b, alpha)
            );
            CozyIcons.Draw(at, icon, new Color(SignalSkin.Light.r, SignalSkin.Light.g, SignalSkin.Light.b, alpha));
            if (enabled)
                SignalSkin.Outlined(
                    new Rect(rect.x, rect.y + 50 + sink, rect.width, 26),
                    label,
                    17,
                    SignalSkin.Light,
                    SignalSkin.TitleOutline,
                    2
                );
            else
                CozyGui.Title(
                    new Rect(rect.x, rect.y + 50, rect.width, 26),
                    label,
                    17,
                    new Color(SignalSkin.Light.r, SignalSkin.Light.g, SignalSkin.Light.b, alpha),
                    TextAnchor.MiddleCenter,
                    true
                );
            if (clicked)
                SignalAudio.Play(SignalSound.Back);
            return clicked;
        }

        /// <summary>Battle button with a pixel icon: stacked on a square button, side by side on a wide one.</summary>
        internal static bool ActionButton(
            Rect rect,
            string label,
            Texture2D icon,
            SignalSkin.Tone tone,
            bool enabled,
            int size
        )
        {
            bool clicked = SignalSkin.Button(rect, "", tone, enabled, size);
            Color ink = !enabled ? new Color(1, 1, 1, .85f) : SignalSkin.Ink;
            var face = new Rect(rect.x, rect.y, rect.width, rect.height - 6);
            if (rect.width < 120)
            {
                if (icon)
                    SignalSkin.DrawIcon(new Rect(face.center.x - 20, face.y + 8, 40, 40), icon, !enabled);
                CozyGui.Title(
                    new Rect(face.x, face.yMax - 28, face.width, 24),
                    label,
                    size,
                    ink,
                    TextAnchor.MiddleCenter,
                    true
                );
            }
            else
            {
                const float s = 56;
                float textWidth = CozyGui
                    .Style(size, TextAnchor.MiddleLeft, true, true)
                    .CalcSize(new GUIContent(label))
                    .x;
                float start = face.center.x - (s + 12 + textWidth) * .5f;
                if (icon)
                    SignalSkin.DrawIcon(new Rect(start, face.center.y - s * .5f, s, s), icon, !enabled);
                CozyGui.Title(
                    new Rect(start + s + 12, face.y, textWidth + 6, face.height),
                    label,
                    size,
                    ink,
                    TextAnchor.MiddleLeft,
                    true
                );
            }
            return clicked;
        }

        /// <summary>One line of a result list: what it is against the left edge (with its picture), how much against the right.</summary>
        /// <summary>Space inside the sheet a result list stands on.</summary>
        internal const float ResultPad = 18;

        internal readonly struct ResultRow
        {
            public readonly Texture2D Icon;
            public readonly CozyIcon? Mark;
            public readonly string Name,
                Amount;
            public readonly bool Highlight,
                Soft;

            public ResultRow(
                Texture2D icon,
                string name,
                string amount,
                bool highlight = false,
                CozyIcon? mark = null,
                bool soft = false
            )
            {
                Icon = icon;
                Name = name;
                Amount = amount;
                Highlight = highlight;
                Mark = mark;
                Soft = soft;
            }
        }

        internal const float RowHeight = 44;

        internal static readonly Color Earned = new Color32(172, 84, 58, 255),
            Done = new Color32(92, 122, 52, 255);

        /// <summary>Height of a captioned list box holding up to <paramref name="most"/> rows before it scrolls.</summary>
        internal static float ListHeight(int count, int most) =>
            count == 0 ? 0 : 30 + Mathf.Min(count, most) * RowHeight + 8 + 12;

        /// <summary>A caption and, under it, the rows in their own recessed box. Returns the y below it.</summary>
        internal static float DrawList(
            float x,
            float y,
            float width,
            string caption,
            List<ResultRow> rows,
            int most,
            ref Vector2 scroll
        )
        {
            if (rows.Count == 0)
                return y;
            float content = rows.Count * RowHeight,
                shown = Mathf.Min(rows.Count, most) * RowHeight;
            SignalSkin.Text(new Rect(x, y, width, 26), caption, 18, true, TextAnchor.MiddleLeft, true);
            var box = new Rect(x, y + 30, width, shown + 8);
            SignalSkin.Slot(box);
            bool scrolls = content > shown + .5f;
            float inner = width - 16 - (scrolls ? 18 : 0);
            scroll = GUI.BeginScrollView(
                new Rect(box.x + 8, box.y + 4, width - 16, shown),
                scroll,
                new Rect(0, 0, inner, content)
            );
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                float ry = i * RowHeight;
                if (i > 0)
                    CozyGui.Box(new Rect(0, ry, inner, 2), new Color(.55f, .42f, .28f, .35f), 0);
                if (row.Icon)
                    SignalSkin.DrawIcon(new Rect(2, ry + 6, 32, 32), row.Icon);
                else if (row.Mark.HasValue)
                    CozyIcons.Draw(
                        new Rect(6, ry + 10, 24, 24),
                        row.Mark.Value,
                        row.Soft ? new Color32(176, 160, 138, 255) : Done
                    );
                Color amount =
                    row.Highlight ? Earned
                    : row.Soft ? SignalSkin.InkSoft
                    : SignalSkin.Ink;
                float amountWidth = Mathf.Min(
                    inner * .5f,
                    CozyGui.Style(18, TextAnchor.MiddleRight, true).CalcSize(new GUIContent(row.Amount)).x + 8
                );
                SignalSkin.Text(
                    new Rect(44, ry, inner - 44 - amountWidth - 6, RowHeight),
                    row.Name,
                    18,
                    row.Soft,
                    TextAnchor.MiddleLeft,
                    !row.Soft
                );
                CozyGui.Text(
                    new Rect(inner - amountWidth - 4, ry, amountWidth, RowHeight),
                    row.Amount,
                    18,
                    amount,
                    TextAnchor.MiddleRight,
                    true
                );
            }
            GUI.EndScrollView();
            return y + 30 + shown + 8 + 12;
        }

        /// <summary>The outcome written large over the scene, like the title: gold for a success.</summary>
        internal static void ResultTitle(float w, float y, string text, bool good) =>
            SignalSkin.Outlined(
                new Rect(0, y, w, 60),
                text,
                44,
                good ? SignalSkin.Gold : SignalSkin.Light,
                SignalSkin.TitleOutline,
                3
            );
    }
}
