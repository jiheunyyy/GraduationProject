using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// The quests of the field: the toggle under the status card and the list it opens. The map review and the hunt
    /// draw the same panel, so the toggle, the cards, the scrolling and the open state are shared.
    /// </summary>
    public sealed class QuestPanel
    {
        // The check mark of a quest that is not achieved yet.
        static readonly Color PendingCheck = new Color32(150, 154, 150, 255);

        /// <summary>Whether the list is open under the toggle.</summary>
        public bool Expanded { get; set; }
        Vector2 scroll;

        static float ToggleHeight => CozyGui.Skin != null ? 50 : 40;

        /// <summary>The toggle and the open list together: a touch outside this closes the list.</summary>
        public Rect OpenArea(IQuestSession app, float top, float width, float h) =>
            new Rect(
                CozyGui.Margin,
                top,
                width,
                ToggleHeight + 8 + Mathf.Min(QuestListHeight(app, QuestContentWidth(app, width, h)), h * .32f)
            );

        /// <summary>
        /// Draws the toggle and, while open, the list under it. Returns where what stands under the panel starts.
        /// A caller that does not close the list on an outside touch itself passes dismissOutside.
        /// </summary>
        public float Draw(
            IQuestSession app,
            float notesTop,
            float width,
            float h,
            bool dismissOutside = false,
            bool interactive = true
        )
        {
            if (!interactive)
                Expanded = false;
            if (dismissOutside && Expanded && HuntHud.DismissOutside(OpenArea(app, notesTop, width, h), Event.current))
                Expanded = false;
            var progress = app.QuestProgress;
            if (progress.Length > 0)
            {
                int achieved = 0;
                foreach (var quest in progress)
                    if (quest.Achieved)
                        achieved++;
                var toggle = new Rect(CozyGui.Margin, notesTop, width, ToggleHeight);
                if (
                    CozyGui.Skin != null
                        ? PlateToggle(
                            toggle,
                            string.Format(app.Text.hunt.quests, achieved, progress.Length),
                            CozyIcon.Notebook,
                            interactive
                        )
                        : CozyGui.Button(
                            toggle,
                            string.Format(app.Text.hunt.quests, achieved, progress.Length),
                            CozyGui.Cream,
                            interactive,
                            CozyIcon.Notebook
                        )
                )
                    Expanded = !Expanded;
                notesTop = toggle.yMax + 8;
                if (Expanded)
                {
                    float contentWidth = QuestContentWidth(app, width, h);
                    float contentHeight = QuestListHeight(app, contentWidth);
                    float listHeight = Mathf.Min(contentHeight, h * .32f);
                    var listRect = new Rect(CozyGui.Margin, notesTop, width, listHeight);
                    CozyGui.BlockWorldInput(listRect);
                    scroll = GUI.BeginScrollView(listRect, scroll, new Rect(0, 0, contentWidth, contentHeight));
                    DrawQuestList(app, new Rect(0, 0, contentWidth, contentHeight));
                    GUI.EndScrollView();
                    notesTop = listRect.yMax + 8;
                }
            }
            return notesTop;
        }

        /// <summary>Space between a quest card's edge and its text; a skinned card has a drawn rim inside that space.</summary>
        static float QuestPad => CozyGui.Skin != null ? CozyGui.Padding + 6 : CozyGui.Padding;

        /// <summary>Room the check mark takes at the left of a quest's title.</summary>
        const float QuestMarkWidth = 32;

        static float QuestCardHeight(UiText text, QuestProgress quest, float width)
        {
            // The same widths the card is drawn with (DrawQuestList), so a line that wraps there is counted here.
            float inner = width - QuestPad * 2;
            return QuestPad * 2
                + Mathf.Max(
                    24,
                    CozyGui.TextHeight(quest.Quest.Name, inner - QuestMarkWidth, CozyGui.BodySize, true, true)
                )
                + CozyGui.Gap
                + CozyGui.TextHeight(quest.Quest.Description, inner, CozyGui.SmallSize)
                + (
                    quest.Quest.BiomeIds.Length > 0
                        ? CozyGui.Gap + CozyGui.TextHeight(text.QuestAreas(quest), inner, CozyGui.SmallSize)
                        : 0
                );
        }

        static float QuestContentWidth(IQuestSession app, float width, float screenHeight) =>
            QuestListHeight(app, width) > screenHeight * .32f ? width - 18 : width;

        static float QuestListHeight(IQuestSession app, float width)
        {
            var progress = app.QuestProgress;
            float height = Mathf.Max(0, progress.Length - 1) * 8;
            foreach (var quest in progress)
                height += QuestCardHeight(app.Text, quest, width);
            return height;
        }

        static void DrawQuestList(IQuestSession app, Rect bounds)
        {
            float y = bounds.y;
            foreach (var quest in app.QuestProgress)
            {
                float height = QuestCardHeight(app.Text, quest, bounds.width);
                var card = new Rect(bounds.x, y, bounds.width, height);
                CozyGui.Card(card, false, face: CozyGui.QuestFace); // The scroll viewport owns input blocking in screen coordinates.
                float x = card.x + QuestPad,
                    width = card.width - QuestPad * 2;
                Color accent =
                    quest.Achieved ? CozyGui.LeafDark
                    : quest.Failed ? CozyGui.PeachDark
                    : CozyGui.InkSoft;
                float titleHeight = Mathf.Max(
                    24,
                    CozyGui.TextHeight(quest.Quest.Name, width - QuestMarkWidth, CozyGui.BodySize, true, true)
                );
                float lineY = card.y + QuestPad;
                CozyIcons.Draw(
                    new Rect(x, lineY + 1, 24, 24),
                    CozyIcon.Check,
                    quest.Achieved ? CozyGui.LeafDark : PendingCheck
                );
                CozyGui.Title(
                    new Rect(x + QuestMarkWidth, lineY, width - QuestMarkWidth, titleHeight),
                    quest.Quest.Name,
                    CozyGui.BodySize,
                    CozyGui.Ink,
                    TextAnchor.UpperLeft,
                    true
                );
                lineY += titleHeight + CozyGui.Gap;
                string description = quest.Quest.Description;
                float descriptionHeight = CozyGui.TextHeight(description, width, CozyGui.SmallSize);
                CozyGui.Text(
                    new Rect(x, lineY, width, descriptionHeight),
                    description,
                    CozyGui.SmallSize,
                    CozyGui.InkSoft
                );
                if (quest.Quest.BiomeIds.Length > 0)
                {
                    lineY += descriptionHeight + CozyGui.Gap;
                    string areas = app.Text.QuestAreas(quest);
                    CozyGui.Text(
                        new Rect(x, lineY, width, CozyGui.TextHeight(areas, width, CozyGui.SmallSize)),
                        areas,
                        CozyGui.SmallSize,
                        accent
                    );
                }
                y += height + 8;
            }
        }

        /// <summary>
        /// A skinned product's wide toggle: a dark wooden plate like the tool bar's, so that it
        /// stands apart from the light status card above it, with a picture and a light label. A press lightens
        /// the plate and moves nothing: a pixel picture snaps to whole screen pixels and the label does not, so
        /// a button that sinks makes the two jump apart.
        /// </summary>
        static bool PlateToggle(Rect rect, string label, CozyIcon icon, bool enabled)
        {
            bool clicked = CozyGui.Clickable(rect, enabled, out bool hot);
            CozyGui.Skin.Plank(rect);
            if (hot)
                CozyGui.Box(
                    new Rect(rect.x + 6, rect.y + 6, rect.width - 12, rect.height - 14),
                    CozyGui.Shades.PressedWash
                );
            var face = new Rect(rect.x, rect.y, rect.width, rect.height - 6);
            Color ink = CozyGui.Faded(CozyGui.Cream, enabled ? 1 : .45f);
            const float s = 30;
            float textWidth = CozyGui
                .Style(CozyGui.ButtonSize, TextAnchor.MiddleLeft, true, true)
                .CalcSize(new GUIContent(label))
                .x;
            float start = face.center.x - (s + 12 + textWidth) * .5f;
            CozyIcons.Draw(new Rect(start, face.center.y - s * .5f, s, s), icon, ink);
            CozyGui.Title(
                new Rect(start + s + 12, face.y, textWidth + 4, face.height),
                label,
                CozyGui.ButtonSize,
                ink,
                TextAnchor.MiddleLeft,
                true
            );
            return clicked;
        }
    }
}
