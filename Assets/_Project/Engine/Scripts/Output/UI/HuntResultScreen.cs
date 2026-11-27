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
        public bool Draw(HuntSession app, float w, float h, HuntRound round)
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
            if (Time.unscaledTime < resultShownAt || app.Capture.Pending(round, app.Boss))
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
        bool DrawCard(HuntSession app, float w, float h, HuntRound round)
        {
            var result = round.Result.Value;
            var score = app.LastScore;
            // Height from the content: header (mole, outcome, reason), the score rows, rank (+ save error), two button rows.
            float contentWidth = w - CozyGui.Margin * 2 - CozyGui.Padding * 2 - 24;
            float rowsH = 0;
            string progressText = app.HuntResultText?.Invoke(round.RoundId);
            if (score != null)
            {
                rowsH = 26;
                foreach (var q in score.Quests)
                    rowsH += QuestResultHeight(q, contentWidth - 90);
                rowsH += 60 + 52 + (app.Records.LastError != null ? 26 : 0);
            }
            if (!string.IsNullOrEmpty(progressText))
                rowsH += 55;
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
            // Caught mole sways dizzily; a mole that got away hops and waves.
            if (MonsterPortrait.Instance)
                MonsterPortrait.Instance.SetMood(result.Won ? PortraitMood.Caught : PortraitMood.Escaped);
            // The enlarged portrait (slot x Spread) must sit wholly inside the card so moving arms are never cut off.
            CozyGui.Mole(new Rect(card.center.x - 55, card.y + 67, 110, 110), card);
            CozyGui.Title(
                new Rect(x, card.y + 228, cw, 48),
                result.Won ? "포획 성공" : "몰이 종료",
                40,
                result.Won ? CozyGui.LeafDark : CozyGui.PeachDark,
                TextAnchor.MiddleCenter,
                true
            );
            string reason = result.Won ? "몰이 대상을 잡았어요" : "몰이 대상이 탈출했어요";
            CozyGui.Text(
                new Rect(x, card.y + 278, cw, 36),
                reason,
                CozyGui.BodySize,
                CozyGui.InkSoft,
                TextAnchor.MiddleCenter
            );
            // Items in order; the running total adds each item as it appears and counts up to it.
            resultScroll = GUI.BeginScrollView(layout.List, resultScroll, new Rect(0, 0, contentWidth, rowsH));
            float ly = 0;
            int running = 0,
                item = 1;
            float outerX = x,
                outerWidth = cw;
            x = 0;
            cw = contentWidth;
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
                        result.Won ? "기본 포획 점수" : "포획 실패",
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
                    float rowHeight = QuestResultHeight(q, cw - 90);
                    if (shown > item++)
                    {
                        CozyGui.Text(
                            new Rect(x, ly, cw - 90, rowHeight - 6),
                            QuestResultText(q),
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
                        $"총점\n{(result.Won ? "포획 시간" : "플레이 시간")} {RoundRecord.Clock(result.Seconds)}",
                        CozyGui.BodySize,
                        CozyGui.Ink,
                        TextAnchor.MiddleLeft,
                        true
                    );
                    CozyGui.Numbers(
                        new Rect(cw - 120, ly, 120, 30),
                        $"{counted}점",
                        CozyGui.TitleSize,
                        CozyGui.LeafDark,
                        TextAnchor.MiddleRight,
                        true
                    );
                }
                ly += 60;
                if (shown >= items)
                {
                    int holes = app.LastRecord?.holeCount ?? 0;
                    string rank =
                        !result.Won ? "실패한 판은 랭킹에 오르지 않아요"
                        : app.LastPersonalBest ? $"개인 최고 기록!\n굴 {holes}개 랭킹 1위"
                        : app.LastRank > 0 ? $"굴 {holes}개 랭킹 {app.LastRank}위"
                        : $"굴 {holes}개 랭킹 10위 밖";
                    bool best = app.LastPersonalBest && result.Won;
                    CozyGui.Text(
                        new Rect(x, ly, cw, 52),
                        rank,
                        CozyGui.SmallSize,
                        best ? CozyGui.LeafDark : CozyGui.InkSoft,
                        TextAnchor.MiddleLeft,
                        best
                    );
                    if (app.Records.LastError != null)
                        CozyGui.Text(
                            new Rect(x, ly + 52, cw, 24),
                            app.Records.LastError,
                            CozyGui.SmallSize,
                            CozyGui.PeachDark,
                            TextAnchor.MiddleLeft
                        );
                }
            }
            GUI.EndScrollView();
            x = outerX;
            cw = outerWidth;
            if (shown < items)
                return false;
            bool navigated = false;
            // Same field again on its own row; the records and the opening share the row under it.
            float half = (cw - 12) * .5f,
                second = layout.FooterY,
                first = layout.RetryY;
            bool retryAllowed = app.CanStartHunt?.Invoke(app.Round) ?? true;
            string retryText = retryAllowed
                ? (app.HuntRetryText?.Invoke() ?? "다시 도전")
                : (app.HuntRetryHint?.Invoke() ?? "지금은 시작할 수 없어요");
            if (CozyGui.Primary(new Rect(x, first, cw, CozyGui.Action), retryText, retryAllowed, CozyIcon.Refresh))
            {
                app.Restart();
                navigated = true;
            }
            if (CozyGui.Secondary(new Rect(x, second, half, CozyGui.Touch), "내 기록", true, CozyIcon.Clock))
                app.FlowHud.OpenRecords();
            if (
                CozyGui.Button(
                    new Rect(x + half + 12, second, half, CozyGui.Touch),
                    "처음으로",
                    CozyGui.AlertRed,
                    new Color32(170, 45, 40, 255),
                    true,
                    CozyGui.BodySize,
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

        static string QuestResultText(QuestProgress q) =>
            $"{q.Quest.Name} {(q.Achieved ? "달성" : "미달성")}"
            + (q.Quest.Kind == QuestKind.AllAsPlanned ? "\n" + q.Detail : "");

        static float QuestResultHeight(QuestProgress q, float width) =>
            Mathf.Max(26, CozyGui.TextHeight(QuestResultText(q), width, CozyGui.SmallSize) + 6);
    }
}
