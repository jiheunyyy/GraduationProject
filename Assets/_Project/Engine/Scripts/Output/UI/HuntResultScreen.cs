using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>The end of a hunt on the phone: the outcome, the score row by row, the quests, and the way on.</summary>
    public sealed class HuntResultScreen
    {
        const float ResultDelay = 1.5f, RevealStep = .7f;
        public HuntRound Round { get; private set; }
        public Vector2 Scroll => resultScroll;
        Vector2 resultScroll;
        float resultShownAt;
        bool revealSkipped, resultDragging;

        // Returns true when a navigation action changes the session.
        public bool Draw(IResultSession app, float w, float h, HuntRound round)
        {
            if (Round != round)
            {
                Round = round;
                resultShownAt = Time.unscaledTime + ResultDelay;
                revealSkipped = false;
                resultScroll = Vector2.zero;
                resultDragging = false;
            }
            // A caught monster is fought before the hunt's result is read. While that battle is still ahead the
            // result stays away, however long the catch is shown: the delay above is only the pause before it.
            if (Time.unscaledTime < resultShownAt || app.CaptureAhead(round))
                return false;
            if (app.FrontEnd is IHuntResultFrontEnd product)
            {
                product.DrawHuntResult(round, w, h);
                return false;
            }
            return DrawCard(app, w, h, round);
        }

        /// <summary>
        /// Result card (stage 7): the items appear one after another (outcome, capture points, quest 1, quest 2,
        /// total and time, rank / personal best) and the total counts up with them; a tap on the card skips the
        /// reveal only: the score and the record were fixed and saved when the round ended, nothing is recomputed.
        /// </summary>
        bool DrawCard(IResultSession app, float w, float h, HuntRound round)
        {
            var result = round.Result.Value;
            var score = app.Settlement.LastScore;
            // Height from the content: header (mole, outcome, reason), the score rows, rank (+ save error), two button rows.
            float contentWidth = w - CozyGui.Margin * 2 - CozyGui.Padding * 2 - 24;
            string progressText = app.Presentation?.HuntResultText(round.RoundId);
            float rowsH = RowsHeight(app, score, progressText, contentWidth);
            var layout = new ResultPanelLayout(w, h, CozyGui.SafeTop, CozyGui.SafeBottom, rowsH);
            var card = layout.Card;
            CozyGui.Card(card);
            float x = card.x + CozyGui.Padding,
                cw = card.width - CozyGui.Padding * 2;
            int items = 2 + (score?.Quests.Length ?? 0) + 2;
            float elapsed = Time.unscaledTime - resultShownAt;
            int shown = revealSkipped ? items : Mathf.Min(items, 1 + (int)(elapsed / RevealStep));
            HandleResultDrag(Event.current, layout.List, rowsH);
            if (
                !revealSkipped
                && Event.current.type == EventType.MouseDown
                && card.Contains(Event.current.mousePosition)
            )
            {
                SkipReveal();
                shown = items;
                Event.current.Use();
            }
            DrawHeadline(app, result, card, x, cw);
            // Items in order; the running total adds each item as it appears and counts up to it.
            resultScroll = GUI.BeginScrollView(layout.List, resultScroll, new Rect(0, 0, contentWidth, rowsH));
            DrawScoreRows(app, result, score, progressText, contentWidth, shown, items, elapsed);
            GUI.EndScrollView();
            if (shown < items)
                return false;
            return DrawButtons(app, layout, x, cw);
        }

        /// <summary>Height of the scrolled rows: the progress line, the capture points, each quest, the total and the rank (with a save problem under it).</summary>
        static float RowsHeight(IResultSession app, RoundScore score, string progressText, float contentWidth)
        {
            float rowsH = 0;
            if (score != null)
            {
                rowsH = 26;
                foreach (var q in score.Quests)
                    rowsH += QuestResultHeight(app.Text, q, contentWidth - 90);
                rowsH += 60 + 52 + (app.RecordProblem != RecordProblem.None ? 26 : 0);
            }
            if (!string.IsNullOrEmpty(progressText))
                rowsH += 55;
            return rowsH;
        }

        /// <summary>The monster's portrait, whether it was caught, and why the round ended.</summary>
        static void DrawHeadline(IResultSession app, RoundResult result, Rect card, float x, float cw)
        {
            // Caught mole sways dizzily; a mole that got away hops and waves.
            if (app.Portrait)
                app.Portrait.SetMood(result.Won ? PortraitMood.Caught : PortraitMood.Escaped);
            // The enlarged portrait (slot x Spread) must sit wholly inside the card so moving arms are never cut off.
            CozyGui.Mole(app.Portrait, new Rect(card.center.x - 55, card.y + 67, 110, 110), card);
            CozyGui.Title(
                new Rect(x, card.y + 228, cw, 48),
                result.Won ? app.Text.result.won : app.Text.result.ended,
                40,
                result.Won ? CozyGui.LeafDark : CozyGui.PeachDark,
                TextAnchor.MiddleCenter,
                true
            );
            string reason = result.Won ? app.Text.result.caught : app.Text.result.escaped;
            CozyGui.Text(
                new Rect(x, card.y + 278, cw, 36),
                reason,
                CozyGui.BodySize,
                CozyGui.InkSoft,
                TextAnchor.MiddleCenter
            );
        }

        /// <summary>
        /// The rows inside the scroll view, in the order they appear: the running total adds each item as it shows
        /// and counts up to it, and the rank comes once every item is out.
        /// </summary>
        void DrawScoreRows(
            IResultSession app,
            RoundResult result,
            RoundScore score,
            string progressText,
            float contentWidth,
            int shown,
            int items,
            float elapsed
        )
        {
            float x = 0,
                cw = contentWidth,
                ly = 0;
            int running = 0,
                item = 1;
            if (!string.IsNullOrEmpty(progressText))
            {
                CozyGui.Text(new Rect(x, ly, cw, 50), progressText, CozyGui.HintSize, CozyGui.LeafDark);
                ly += 55;
            }
            if (score != null)
            {
                if (shown > item++)
                {
                    CozyGui.Text(
                        new Rect(x, ly, cw - 90, 26),
                        result.Won ? app.Text.result.captureScore : app.Text.result.captureFailed,
                        CozyGui.SmallSize,
                        CozyGui.Ink,
                        TextAnchor.MiddleLeft
                    );
                    CozyGui.Numbers(
                        new Rect(cw - 90, ly, 90, 26),
                        $"+{score.Capture}",
                        CozyGui.SmallSize,
                        CozyGui.Ink,
                        TextAnchor.MiddleRight,
                        true
                    );
                    running += score.Capture;
                }
                ly += 26;
                foreach (var q in score.Quests)
                {
                    float rowHeight = QuestResultHeight(app.Text, q, cw - 90);
                    if (shown > item++)
                    {
                        CozyGui.Text(
                            new Rect(x, ly, cw - 90, rowHeight - 6),
                            QuestResultText(app.Text, q),
                            CozyGui.SmallSize,
                            q.Achieved ? CozyGui.LeafDark : CozyGui.InkSoft,
                            TextAnchor.UpperLeft
                        );
                        CozyGui.Numbers(
                            new Rect(cw - 90, ly, 90, 26),
                            $"+{q.Points}",
                            CozyGui.SmallSize,
                            q.Achieved ? CozyGui.LeafDark : CozyGui.InkSoft,
                            TextAnchor.MiddleRight,
                            true
                        );
                        running += q.Points;
                    }
                    ly += rowHeight;
                }
                if (shown > item++)
                {
                    // The total ticks up to the running sum over the step after it appears.
                    // item was incremented past this entry: it appeared when elapsed reached (item - 1) × step.
                    float t = revealSkipped ? 1 : Mathf.Clamp01((elapsed - (item - 1) * RevealStep) / RevealStep);
                    int lastGain =
                        score.Quests.Length > 0 ? score.Quests[score.Quests.Length - 1].Points : score.Capture;
                    int counted = Mathf.RoundToInt(Mathf.Lerp(Mathf.Max(0, running - lastGain), running, t));
                    CozyGui.Text(
                        new Rect(x, ly, cw - 120, 56),
                        string.Format(
                            app.Text.result.total,
                            result.Won ? app.Text.result.captureTime : app.Text.result.playTime,
                            RoundRecord.Clock(result.Seconds)
                        ),
                        CozyGui.BodySize,
                        CozyGui.Ink,
                        TextAnchor.MiddleLeft,
                        true
                    );
                    CozyGui.Numbers(
                        new Rect(cw - 120, ly, 120, 30),
                        string.Format(app.Text.result.points, counted),
                        CozyGui.TitleSize,
                        CozyGui.LeafDark,
                        TextAnchor.MiddleRight,
                        true
                    );
                }
                ly += 60;
                if (shown >= items)
                {
                    int holes = app.Settlement.LastRecord?.holeCount ?? 0;
                    string rank =
                        !result.Won ? app.Text.result.noRankOnFail
                        : app.Settlement.LastPersonalBest ? string.Format(app.Text.result.personalBest, holes)
                        : app.Settlement.LastRank > 0 ? string.Format(app.Text.result.rank, holes, app.Settlement.LastRank)
                        : string.Format(app.Text.result.outOfRank, holes);
                    bool best = app.Settlement.LastPersonalBest && result.Won;
                    CozyGui.Text(
                        new Rect(x, ly, cw, 52),
                        rank,
                        CozyGui.SmallSize,
                        best ? CozyGui.LeafDark : CozyGui.InkSoft,
                        TextAnchor.MiddleLeft,
                        best
                    );
                    if (app.RecordProblem != RecordProblem.None)
                        CozyGui.Text(
                            new Rect(x, ly + 52, cw, 24),
                            app.Text.records.Problem(app.RecordProblem),
                            CozyGui.SmallSize,
                            CozyGui.PeachDark,
                            TextAnchor.MiddleLeft
                        );
                }
            }
        }

        /// <summary>The buttons under the card: the same field again, the records, and home; true when one of them left the result.</summary>
        static bool DrawButtons(IResultSession app, ResultPanelLayout layout, float x, float cw)
        {
            bool navigated = false;
            // Same field again on its own row; the records and the opening share the row under it.
            float half = (cw - 12) * .5f,
                second = layout.FooterY,
                first = layout.RetryY;
            bool retryAllowed = app.Rules.CanStartHunt(app.Round);
            string retryText = retryAllowed
                ? (app.Presentation?.RetryText ?? app.Text.common.retry)
                : (app.Presentation?.HuntRetryHint ?? app.Text.common.cannotStart);
            if (CozyGui.Primary(new Rect(x, first, cw, CozyGui.Action), retryText, retryAllowed, CozyIcon.Refresh))
            {
                app.Restart();
                navigated = true;
            }
            if (
                CozyGui.Secondary(
                    new Rect(x, second, half, CozyGui.Touch),
                    app.Text.common.records,
                    true,
                    CozyIcon.Clock
                )
            )
                app.OpenRecords();
            if (
                CozyGui.Button(
                    new Rect(x + half + 12, second, half, CozyGui.Touch),
                    app.Text.common.home,
                    CozyGui.AlertRed,
                    true,
                    CozyIcon.Back
                )
            )
            {
                app.ReturnToOpening();
                navigated = true;
            }
            return navigated;
        }

        public void SkipReveal() => revealSkipped = true;

        public void HandleResultDrag(Event e, Rect viewport, float contentHeight)
        {
            var dragArea = viewport;
            dragArea.width = Mathf.Max(0, dragArea.width - 24);
            if (e.type == EventType.MouseDown)
                resultDragging = dragArea.Contains(e.mousePosition);
            else if (e.type == EventType.MouseDrag && resultDragging)
            {
                resultScroll.y -= e.delta.y;
                e.Use();
            }
            else if (e.type == EventType.MouseUp || e.type == EventType.Ignore)
                resultDragging = false;
            resultScroll.y = Mathf.Clamp(resultScroll.y, 0, Mathf.Max(0, contentHeight - viewport.height));
        }

        static string QuestResultText(UiText text, QuestProgress q) =>
            q.Quest.Name + " " + (q.Achieved ? text.result.achieved : text.result.notAchieved)
            + (q.Visited != null ? "\n" + text.QuestAreas(q) : "");

        static float QuestResultHeight(UiText text, QuestProgress q, float width) =>
            Mathf.Max(26, CozyGui.TextHeight(QuestResultText(text, q), width, CozyGui.SmallSize) + 6);
    }
}
