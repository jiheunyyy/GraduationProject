using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>The quests of the field: the toggle under the status card and the list it opens.</summary>
    public sealed partial class HuntHud
    {
        // Shared by map review and gameplay: same toggle, cards, scrolling and open state.
        public float DrawQuestToggle(
            HuntSession app,
            float notesTop,
            float width,
            float h,
            bool dismissOutside = false,
            bool interactive = true
        )
        {
            if (!interactive)
                questsExpanded = false;
            if (dismissOutside && questsExpanded)
            {
                var popup = new Rect(
                    CozyGui.Margin,
                    notesTop,
                    width,
                    (CozyGui.Skin != null ? 58 : 48)
                        + Mathf.Min(QuestListHeight(app, QuestContentWidth(app, width, h)), h * .32f)
                );
                if (DismissOutside(popup, Event.current))
                    questsExpanded = false;
            }
            var progress = app.QuestProgress;
            if (progress.Length > 0)
            {
                int achieved = 0;
                foreach (var quest in progress)
                    if (quest.Achieved)
                        achieved++;
                var toggle = new Rect(CozyGui.Margin, notesTop, width, CozyGui.Skin != null ? 50 : 40);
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
                    questsExpanded = !questsExpanded;
                notesTop = toggle.yMax + 8;
                if (questsExpanded)
                {
                    float contentWidth = QuestContentWidth(app, width, h);
                    float contentHeight = QuestListHeight(app, contentWidth);
                    float listHeight = Mathf.Min(contentHeight, h * .32f);
                    var listRect = new Rect(CozyGui.Margin, notesTop, width, listHeight);
                    CozyGui.BlockWorldInput(listRect);
                    questScroll = GUI.BeginScrollView(
                        listRect,
                        questScroll,
                        new Rect(0, 0, contentWidth, contentHeight)
                    );
                    DrawQuestList(app, new Rect(0, 0, contentWidth, contentHeight));
                    GUI.EndScrollView();
                    notesTop = listRect.yMax + 8;
                }
            }
            return notesTop;
        }

        /// <summary>Space between a quest card's edge and its text; a skinned card has a drawn rim inside that space.</summary>
        static float QuestPad => CozyGui.Skin != null ? CozyGui.Padding + 6 : CozyGui.Padding;

        static float QuestCardHeight(QuestProgress quest, float width)
        {
            return QuestPad * 2
                + Mathf.Max(24, CozyGui.TextHeight(quest.Quest.Name, width - 64, CozyGui.BodySize, true, true))
                + CozyGui.Gap
                + CozyGui.TextHeight(quest.Quest.Description, width - 32, CozyGui.SmallSize)
                + (
                    quest.Quest.BiomeIds.Length > 0
                        ? CozyGui.Gap + CozyGui.TextHeight(quest.Detail, width - 32, CozyGui.SmallSize)
                        : 0
                );
        }

        static float QuestContentWidth(HuntSession app, float width, float screenHeight) =>
            QuestListHeight(app, width) > screenHeight * .32f ? width - 18 : width;

        static float QuestListHeight(HuntSession app, float width)
        {
            var progress = app.QuestProgress;
            float height = Mathf.Max(0, progress.Length - 1) * 8;
            foreach (var quest in progress)
                height += QuestCardHeight(quest, width);
            return height;
        }

        static void DrawQuestList(HuntSession app, Rect bounds)
        {
            float y = bounds.y;
            foreach (var quest in app.QuestProgress)
            {
                float height = QuestCardHeight(quest, bounds.width);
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
                    CozyGui.TextHeight(quest.Quest.Name, width - 32, CozyGui.BodySize, true, true)
                );
                float lineY = card.y + QuestPad;
                CozyIcons.Draw(
                    new Rect(x, lineY + 1, 24, 24),
                    CozyIcon.Check,
                    quest.Achieved ? CozyGui.LeafDark : new Color32(150, 154, 150, 255)
                );
                CozyGui.Title(
                    new Rect(x + 32, lineY, width - 32, titleHeight),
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
                    CozyGui.Text(
                        new Rect(x, lineY, width, CozyGui.TextHeight(quest.Detail, width, CozyGui.SmallSize)),
                        quest.Detail,
                        CozyGui.SmallSize,
                        accent
                    );
                }
                y += height + 8;
            }
        }
    }
}
