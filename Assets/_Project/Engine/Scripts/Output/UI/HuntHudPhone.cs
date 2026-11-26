using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// Portrait phone play HUD: only a slim mole status bar at the top (plus tool icons); the round flashlight
    /// button appears at the bottom while the mole is out of its hole. The desktop HUD stays in HuntHud.cs.
    /// </summary>
    public sealed partial class HuntHud
    {
        /// <summary>Editor: draw the phone HUD on the desktop build for previewing.</summary>
        public bool PhonePreview;
        readonly ReactionFeedbackState reactionFeedback = new ReactionFeedbackState();
        const float ResultDelay = 1.5f;
        HuntRound resultRound;
        float resultShownAt;

        /// <summary>Stage 1: the obstacle release card is open (lists registered obstacles with a 해제 button each).</summary>
        public bool Releasing
        {
            get => bootstrap.Tools.Mode == ToolMode.Release;
            private set => bootstrap.Tools.SetMode(ToolMode.Release, value);
        }
        public bool InventoryOpen
        {
            get => bootstrap.Tools.Mode == ToolMode.Inventory;
            private set => bootstrap.Tools.SetMode(ToolMode.Inventory, value);
        }
        Vector2 inventoryScroll,
            resultScroll;
        bool questsExpanded;
        bool installationMenuOpen
        {
            get => bootstrap && bootstrap.Tools.Mode == ToolMode.Menu;
            set
            {
                if (bootstrap)
                    bootstrap.Tools.SetMode(ToolMode.Menu, value);
            }
        }

        void DrawPhone(HuntSession app)
        {
            var sim = app.Simulation;
            var round = app.Round;
            if (MonsterPortrait.Instance)
            {
                MonsterPortrait.Instance.Startled = sim != null && sim.State == TargetState.Startled;
                MonsterPortrait.Instance.Calm = true;
                MonsterPortrait.Instance.Still = false;
                MonsterPortrait.Instance.Moving = sim != null && sim.Moving && !app.GameplayPaused;
            }
            if (sim == null)
                return; // preparation screens belong to FlowHud
            if (app.FlowHud && (app.FlowHud.SettingsOpen || app.FlowHud.RecordsOpen))
                return; // the settings / records screens are drawn by FlowHud
            CozyGui.Begin();
            float w = CozyGui.Width,
                h = CozyGui.Height;
            if (round.Phase == RoundPhase.Confirming)
                DrawPhoneConfirm(app, w, h, sim, round);
            else if (round.Finished)
            {
                // Let the catch (or the escape) play out on the AR view first; the result card follows.
                if (resultRound != round)
                {
                    resultRound = round;
                    resultShownAt = Time.unscaledTime + ResultDelay;
                    revealSkipped = false;
                    resultScroll = Vector2.zero;
                    resultDragging = false;
                }
                if (Time.unscaledTime < resultShownAt) { }
                else if (app.FrontEnd is IHuntResultFrontEnd product)
                    product.DrawHuntResult(round, w, h);
                else
                    DrawPhoneResult(app, w, h, round);
            }
            else
                DrawPhonePlay(app, w, h, sim, round);
            if (app.Torch.ScreenAlpha > 0)
            {
                var saved = GUI.color;
                GUI.color = new Color(1, 1, .85f, app.Torch.ScreenAlpha);
                GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
                GUI.color = saved;
            }
            CozyGui.End();
        }

        /// <summary>
        /// PC test shown with the phone screens: a phone prepares a hunt by scanning the floor, which a PC has no
        /// camera for. This card stands in for those steps: it starts the round on the test floor.
        /// </summary>
        void DrawDesktopStart(HuntSession app)
        {
            if (app.Simulation != null || app.Opening || app.BossActive)
                return;
            if (app.FlowHud && (app.FlowHud.SettingsOpen || app.FlowHud.RecordsOpen))
                return;
            var round = app.Round;
            CozyGui.Begin();
            float w = CozyGui.Width,
                h = CozyGui.Height;
            if (app.FlowHud)
                FlowHud.DrawToolColumn(app, w, CozyGui.SafeTop, app.FlowHud.OpenSettings);
            var card = new Rect(CozyGui.Margin, h - CozyGui.SafeBottom - 16 - 232, w - CozyGui.Margin * 2, 232);
            CozyGui.Card(card);
            float x = card.x + CozyGui.Padding,
                cw = card.width - CozyGui.Padding * 2;
            CozyGui.Title(new Rect(x, card.y + CozyGui.Padding, cw, 32), "PC 시험 모드", CozyGui.TitleSize);
            CozyGui.Text(
                new Rect(x, card.y + CozyGui.Padding + 40, cw, 84),
                "휴대폰에서는 바닥을 스캔한 뒤 몰이를 시작해요. PC에서는 시험용 바닥에서 바로 시작해요.\nWASD 이동, 우클릭 시점, Space 놀래키기, F 빛",
                CozyGui.HintSize,
                CozyGui.InkSoft
            );
            bool ready = round != null && round.CanStart && (app.CanStartHunt?.Invoke(round) ?? true);
            if (
                CozyGui.Primary(
                    new Rect(x, card.yMax - CozyGui.Padding - CozyGui.Action, cw, CozyGui.Action),
                    "몰이 시작",
                    ready,
                    CozyIcon.Play
                )
            )
                app.StartRound();
            CozyGui.End();
        }

        void DrawPhoneConfirm(HuntSession app, float w, float h, HuntSimulation sim, HuntRound round)
        {
            var card = new Rect(w * .5f - 160, CozyGui.SafeTop, 320, 124);
            CozyGui.Card(card);
            CozyGui.Mole(new Rect(card.x + 20, card.center.y - 42, 84, 84), card);
            CozyGui.Numbers(
                new Rect(card.x + 130, card.y + 8, 170, 66),
                Mathf.CeilToInt(round.Remaining).ToString(),
                52,
                CozyGui.LeafDark,
                TextAnchor.MiddleCenter,
                true
            );
            CozyGui.Text(
                new Rect(card.x + 112, card.y + 78, 200, 28),
                "덫과 시작 굴 확인",
                CozyGui.HintSize,
                CozyGui.InkSoft,
                TextAnchor.MiddleCenter
            );
            // What the product has to say about this field (its floor, what lives on it), under the countdown.
            string note = app.FieldNote?.Invoke();
            if (!string.IsNullOrEmpty(note))
            {
                float width = w - CozyGui.Margin * 2,
                    height = Mathf.Max(56, CozyGui.TextHeight(note, width - 40, CozyGui.BodySize) + 20);
                Note(new Rect(CozyGui.Margin, card.yMax + CozyGui.Gap, width, height), note, CozyGui.Leaf);
            }
        }

        bool revealSkipped,
            resultDragging;
        const float RevealStep = .7f;

        /// <summary>
        /// Result card (stage 7): the items appear one after another (outcome, capture points, quest 1, quest 2,
        /// total and time, rank / personal best) and the total counts up with them; a tap on the card skips the
        /// reveal only: the score and the record were fixed and saved when the round ended, nothing is recomputed.
        /// </summary>
        void DrawPhoneResult(HuntSession app, float w, float h, HuntRound round)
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
                revealSkipped = true;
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
                return;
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
                refreshAt = 0;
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
                refreshAt = 0;
            }
        }

        void HandleResultDrag(Event e, Rect viewport, float contentHeight)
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

        void DrawPhonePlay(HuntSession app, float w, float h, HuntSimulation sim, HuntRound round)
        {
            // Slim top bar: mole model, breath, time / lights / objects. Tool icons on the right.
            // The bar spans exactly the two tool buttons on the right (top of the first to bottom of the second).

            float top = CozyGui.SafeTop;
            var bar = CozyGui.HeaderRect(w, top);
            float alignedWidth = w - CozyGui.Margin * 2;
            // Dismiss before drawing any background button, so the same press cannot activate it or the world.
            // A skinned product keeps its tool bar at the bottom edge: the debug text sits above the bar, not under it.
            float debugHeight = Mathf.Min(380, h * .26f),
                toolBar = CozyGui.Skin != null ? 76 + 12 : 0;
            var debugPanel = new Rect(
                16,
                h - (CozyGui.Skin != null ? CozyGui.SafeBottom : 16) - toolBar - debugHeight,
                w - 32,
                debugHeight
            );
            float popupBottom = app.boardView.DebugVisible ? debugPanel.y - 12 : h - CozyGui.SafeBottom;
            bool toolsOpen = InventoryOpen || installationMenuOpen || Releasing || app.Tools.Mode == ToolMode.Placement;
            Rect? openPopup = null;
            if (installationMenuOpen)
                openPopup = InstallationPanel(w, popupBottom);
            else if (Releasing)
                openPopup = ReleasePanel(w, popupBottom, sim, round);
            else if (questsExpanded)
            {
                openPopup = new Rect(
                    CozyGui.Margin,
                    bar.yMax + CozyGui.Gap,
                    alignedWidth,
                    40 + 8 + Mathf.Min(QuestListHeight(app, QuestContentWidth(app, alignedWidth, h)), h * .32f)
                );
            }
            if (openPopup.HasValue && DismissOutside(openPopup.Value, Event.current))
            {
                if (!toolsOpen)
                    questsExpanded = false;
                // A skinned product's installation choice is a popup in the middle of the screen: a touch outside closes it.
                else if (installationMenuOpen && CozyGui.Skin != null)
                    installationMenuOpen = false;
            }
            CozyGui.BlockWorldInput(new Rect(0, 0, w, CozyGui.HeaderFrameRect(w, top).yMax + CozyGui.Gap));
            CozyGui.Card(CozyGui.HeaderFrameRect(w, top));
            // Body slot centred on the bar height; only the flapping arms may reach past the card.
            float slot = 52;
            CozyGui.Mole(new Rect(bar.x + 10, bar.center.y - slot * .5f, slot, slot), bar);
            bool tired = sim.Breath <= app.settings.exhaustedThreshold;
            float x = bar.x + 72,
                bw = bar.xMax - 18 - x;
            // The card is as tall as the two tools beside it. A skinned card also has a drawn rim at the bottom, so its
            // two rows sit a little lower to stand in the middle of what is seen.
            float rows = bar.y + (CozyGui.Skin != null ? 15 : 0);
            var breath = new Rect(x, rows + 12, bw - 64, 22);
            CozyGui.Box(breath, CozyGui.Disabled);
            CozyGui.Box(
                new Rect(breath.x, breath.y, Mathf.Max(26, breath.width * Mathf.Clamp01(sim.Breath)), breath.height),
                tired ? CozyGui.Peach : CozyGui.Sun
            );
            CozyGui.Box(
                new Rect(
                    breath.x + breath.width * app.settings.exhaustedThreshold - 2,
                    breath.y - 4,
                    4,
                    breath.height + 8
                ),
                new Color(CozyGui.Ink.r, CozyGui.Ink.g, CozyGui.Ink.b, .35f)
            );
            CozyGui.Numbers(
                new Rect(breath.xMax + 6, rows + 4, 58, 36),
                $"{sim.Breath * 100:F0}%",
                CozyGui.BodySize,
                tired ? CozyGui.PeachDark : CozyGui.InkSoft,
                TextAnchor.MiddleRight,
                true
            );
            float chip = (bw - 16) / 3;
            // How long the hunt has run, written as a time (a bare number of seconds did not read as one).
            int elapsed = Mathf.FloorToInt(round.Elapsed);
            CozyGui.Chip(new Rect(x, rows + 44, chip, 32), CozyIcon.Clock, $"{elapsed / 60}:{elapsed % 60:00}");
            CozyGui.Chip(
                new Rect(x + chip + 8, rows + 44, chip, 32),
                CozyIcon.Flashlight,
                $"{round.LightsRemaining}/{app.settings.flashUses}"
            );
            CozyGui.Chip(
                new Rect(x + (chip + 8) * 2, rows + 44, chip, 32),
                CozyIcon.Obstacle,
                $"{sim.Navigation.Obstacles.Count}/{app.settings.ObstacleLimitForHoles(sim.Navigation.Holes.Count)}"
            );
            FlowHud.DrawToolColumn(app, w, top, app.FlowHud.OpenSettings);
            var depth = app.Tools;

            if (feedbackSimulation != sim)
            {
                // Drawing a new round resets visual feedback only. ToolController owns tool lifetime;
                // the first repaint can occur after a tool was opened and must not resume gameplay.
                feedbackSimulation = sim;
                feedbackDecision = 0;
                feedbackUntil = 0;
                trapPasses = 0;
                trapNoteUntil = 0;
                questsExpanded = false;
            }
            if (feedbackDecision != sim.ObstacleDecisions)
            {
                feedbackDecision = sim.ObstacleDecisions;
                feedbackUntil = Time.unscaledTime + 3;
            }
            // The mole crossed the trap with too much breath: teach the rule once, right when it happens.
            if (trapPasses != sim.TrapPasses)
            {
                trapPasses = sim.TrapPasses;
                trapNoteUntil = Time.unscaledTime + 4;
            }
            // The crosshair is the one aiming tool: flashlight, obstacle placement and debug. During the plain
            // chase there is nothing to aim at, so it stays hidden. Flashlight state goes in the note under the bar.
            bool aiming = round.Phase == RoundPhase.AwaitingLight;
            bool lightInRange = round.IsLightInRange(round.Player);
            if (
                (aiming && lightInRange)
                || (depth.Mode == ToolMode.Placement)
                || Releasing
                || app.boardView.DebugVisible
            )
                CozyGui.Crosshair(new Vector2(w * .5f, h * .5f));
            FlowHud.DrawCrosshairMaterial(app, w, h * .5f);
            // Accepted voice/object reactions share the same central alert. Rejected taps never flash.
            reactionFeedback.Observe(round.Events);
            if (reactionFeedback.Visible(sim.Elapsed) || sim.State == TargetState.Startled)
            {
                float age = Mathf.Max(0, sim.Elapsed - reactionFeedback.At);
                bool lure = reactionFeedback.Kind == RoundEventKind.LureAccepted && sim.State != TargetState.Startled;
                Color reactionColor = lure ? CozyGui.LeafDark : CozyGui.AlertRed;
                float pop = age < .25f ? Mathf.SmoothStep(.4f, 1.15f, age / .25f) : 1 + .04f * Mathf.Sin(age * 10);
                float d = 76 * pop;
                var c = new Vector2(w * .5f, h * .36f);
                CozyGui.Circle(
                    new Rect(c.x - d * .5f - 8, c.y - d * .5f, d + 16, d + 16),
                    lure ? new Color(.05f, .3f, .1f, .3f) : new Color(.4f, .08f, .05f, .3f)
                );
                CozyGui.Circle(new Rect(c.x - d * .5f - 8, c.y - d * .5f - 8, d + 16, d + 16), Color.white);
                CozyGui.Circle(new Rect(c.x - d * .5f, c.y - d * .5f, d, d), reactionColor);
                CozyIcons.Draw(new Rect(c.x - d * .3f, c.y - d * .3f, d * .6f, d * .6f), CozyIcon.Alert, Color.white);
            }

            bool debug = app.boardView.DebugVisible;
            // Debug panel: translucent strip at the bottom, about a quarter of the screen, scrollable.
            float bottom = h - CozyGui.SafeBottom;
            if (debug)
            {
                if (Time.unscaledTime >= refreshAt || debugText == null)
                {
                    RefreshDebug(sim);
                    refreshAt = Time.unscaledTime + Mathf.Max(.05f, app.settings.debugRefreshSeconds);
                }
                var panel = debugPanel;
                CozyGui.Glass(panel);
                var view = new Rect(panel.x + 14, panel.y + 10, panel.width - 28, panel.height - 20);
                float content = CozyGui.TextHeight(debugText, view.width - 20, CozyGui.SmallSize);
                phoneDebugScroll = GUI.BeginScrollView(
                    view,
                    phoneDebugScroll,
                    new Rect(0, 0, view.width - 20, content)
                );
                CozyGui.Text(
                    new Rect(0, 0, view.width - 20, content),
                    debugText,
                    CozyGui.SmallSize,
                    CozyGui.Ink,
                    TextAnchor.UpperLeft
                );
                GUI.EndScrollView();
                bottom = panel.y - 12;
            }

            // Draw the quest control behind the installation overlay and lock it while a tool panel is open.
            float notesTop = DrawQuestToggle(app, bar.yMax + CozyGui.Gap, alignedWidth, h, interactive: !toolsOpen);

            // Bottom: nothing unless needed. Flashlight while the mole is out, or the confirm button while registering
            // (kept above the debug panel when it is open).
            if (round.LightEnabled && lightInRange && app.Ready && !app.Sensors.FreezeGame)
            {
                // Large round button raised into the thumb's resting zone; the remaining count is in the top bar.
                const float light = 168;
                if (
                    CozyGui.CircleButton(
                        new Rect(w * .5f - light * .5f, bottom - light - 150, light, light),
                        CozyIcon.Flashlight,
                        CozyGui.Leaf,
                        CozyGui.LeafDark
                    )
                )
                    app.SubmitButton(HuntInputKind.FlashRequested);
            }
            else if ((depth.Mode == ToolMode.Placement))
            {
                var panel = new Rect(CozyGui.Margin, bottom - 256, w - CozyGui.Margin * 2, 256);
                if (!depth.RegistrationPending && DismissOutside(panel, Event.current))
                {
                    depth.SetMode(ToolMode.Placement, false);
                    return;
                }
                CozyGui.Card(panel, radius: CozyGui.ModalRadius);
                CozyGui.Title(
                    new Rect(panel.x + CozyGui.Padding, panel.y + 14, panel.width - CozyGui.Padding * 2, 32),
                    app.PendingInstallation == InstallationKind.Sensor ? "감지 센서 위치 지정" : "장애물 위치 지정",
                    CozyGui.TitleSize,
                    CozyGui.Ink,
                    TextAnchor.MiddleLeft,
                    true
                );
                CozyGui.Text(
                    new Rect(panel.x + CozyGui.Padding, panel.y + 50, panel.width - CozyGui.Padding * 2, 28),
                    "일시정지 중",
                    CozyGui.HintSize,
                    CozyGui.InkSoft
                );
                string instruction =
                    depth.RegistrationPending ? "등록 결과를 확인하고 있어요."
                    : !depth.CanDeliver ? "게임 진행 중에 등록할 수 있어요."
                    : depth.PlacementHint ?? "화면 중앙을 물체 밑부분에 맞춰 주세요.";
                CozyGui.Text(
                    new Rect(panel.x + CozyGui.Padding, panel.y + 92, panel.width - CozyGui.Padding * 2, 64),
                    instruction.Replace(" · ", "\n"),
                    CozyGui.BodySize,
                    CozyGui.InkSoft,
                    TextAnchor.MiddleLeft
                );
                if (
                    CozyGui.Secondary(
                        new Rect(panel.x + CozyGui.Padding, panel.yMax - 84, 150, 64),
                        "취소",
                        !depth.RegistrationPending,
                        CozyIcon.Back
                    )
                )
                    depth.SetMode(ToolMode.Placement, false);
                if (
                    CozyGui.Primary(
                        new Rect(panel.x + 182, panel.yMax - 84, panel.width - 202, 64),
                        depth.RegistrationPending ? "등록 중" : "이 위치에 등록",
                        depth.CanDeliver && depth.PlacementValid && !depth.RegistrationPending,
                        CozyIcon.Check
                    )
                )
                    depth.CorrectAtCentre();
            }
            else if (round.Phase == RoundPhase.Playing && InventoryOpen && CozyGui.Skin != null)
                DrawInventoryPopup(app, w, h, sim, round);
            else if (round.Phase == RoundPhase.Playing && InventoryOpen)
            {
                CozyGui.BlockWorldInput(new Rect(0, 0, w, h));
                CozyGui.Scrim(w, h, SheetScrim);
                var panel = new Rect(CozyGui.Margin, bottom - 320, w - CozyGui.Margin * 2, 320);
                CozyGui.Card(panel, radius: CozyGui.ModalRadius);
                CozyGui.IconTitle(new Rect(panel.x + 16, panel.y + 16, panel.width - 80, 40), "인벤토리", CozyIcon.Bag);
                if (CozyGui.IconButton(CozyGui.CloseRect(panel), CozyIcon.Close, CozyGui.Cream, CozyGui.CreamEdge))
                    InventoryOpen = false;
                // An empty inventory says so (a product that grants nothing up front starts every hunt like this).
                const string empty = "쓸 수 있는 아이템이 없어요";
                CozyGui.Text(
                    new Rect(panel.x + 16, panel.y + 58, panel.width - 32, round.Inventory.Items.Count == 0 ? 60 : 28),
                    round.Inventory.Items.Count == 0
                        ? (bootstrap.Wording?.Invoke(empty) ?? empty)
                        : "일시정지 중이에요. 아이템을 누르면 사용해요",
                    CozyGui.HintSize
                );
                var viewport = new Rect(panel.x + 16, panel.y + 96, panel.width - 32, 208);
                float rowWidth = viewport.width - 20;
                inventoryScroll = GUI.BeginScrollView(
                    viewport,
                    inventoryScroll,
                    new Rect(0, 0, rowWidth, round.Inventory.Items.Count * 100)
                );
                int index = 0;
                foreach (var item in round.Inventory.Items)
                {
                    float remaining = round.Inventory.Remaining(item, sim);
                    string label = $"{item.Name} ×{round.Inventory.Count(item.Id)}\n{item.Description}";
                    if (remaining > 0)
                        label += $" ({remaining:0.0}초 남음)";
                    if (
                        CozyGui.Secondary(
                            new Rect(0, index++ * 100, rowWidth, 92),
                            label,
                            app.Ready && !app.Sensors.FreezeGame && remaining <= 0 && round.Inventory.Count(item.Id) > 0
                        )
                    )
                    {
                        app.Tools.UseItem(item.Id);
                    }
                }
                GUI.EndScrollView();
            }
            else if (round.Phase == RoundPhase.Playing && installationMenuOpen)
            {
                CozyGui.BlockWorldInput(new Rect(0, 0, w, h));
                CozyGui.Scrim(w, h, SheetScrim);
                var panel = InstallationPanel(w, bottom);
                CozyGui.Card(panel, radius: CozyGui.ModalRadius);
                float tiles = panel.y + 96;
                if (CozyGui.Skin != null)
                {
                    if (SheetHeader(panel, "설치", CozyIcon.Hammer))
                        installationMenuOpen = false;
                    tiles = panel.y + SheetPad + SheetHead;
                }
                else
                {
                    CozyGui.IconTitle(
                        new Rect(
                            panel.x + CozyGui.Padding,
                            panel.y + CozyGui.Padding,
                            panel.width - CozyGui.Padding * 2 - 48,
                            40
                        ),
                        "설치 / 철거",
                        CozyIcon.Hammer,
                        iconSize: 32
                    );
                    if (CozyGui.IconButton(CozyGui.CloseRect(panel), CozyIcon.Close, CozyGui.Cream, CozyGui.CreamEdge))
                        installationMenuOpen = false;
                    CozyGui.Text(
                        new Rect(panel.x + CozyGui.Padding, panel.y + 58, panel.width - CozyGui.Padding * 2, 28),
                        "일시정지 중",
                        CozyGui.HintSize,
                        CozyGui.InkSoft
                    );
                }
                int obstacleLimit = app.settings.ObstacleLimitForHoles(sim.Navigation.Holes.Count);
                var detection = round.Detection;
                int sensorCount = detection?.Count ?? 0,
                    sensorLimit = detection?.Rules.Limit ?? 0;
                float tileWidth = (panel.width - CozyGui.Padding * 2 - CozyGui.Gap) * .5f;
                if (
                    ToolChoice(
                        new Rect(panel.x + CozyGui.Padding, tiles, tileWidth, 144),
                        "장애물",
                        "이동 경로를 막아요",
                        CozyIcon.Obstacle,
                        sim.Navigation.Obstacles.Count,
                        obstacleLimit,
                        depth.CanDeliver && sim.Navigation.Obstacles.Count < obstacleLimit,
                        CozyGui.Sky
                    )
                )
                {
                    installationMenuOpen = false;
                    app.BeginInstallation(InstallationKind.Obstacle);
                }
                if (
                    ToolChoice(
                        new Rect(panel.x + CozyGui.Padding + CozyGui.Gap + tileWidth, tiles, tileWidth, 144),
                        "센서",
                        "주변 움직임을 알려줘요",
                        CozyIcon.Sensor,
                        sensorCount,
                        sensorLimit,
                        depth.CanDeliver && sensorCount < sensorLimit,
                        CozyGui.Leaf
                    )
                )
                {
                    installationMenuOpen = false;
                    app.BeginInstallation(InstallationKind.Sensor);
                }
                if (
                    CozyGui.Secondary(
                        new Rect(panel.x + CozyGui.Padding, tiles + 156, panel.width - CozyGui.Padding * 2, 56),
                        "철거",
                        sim.Navigation.Obstacles.Count > 0 || sensorCount > 0,
                        CozyIcon.Close
                    )
                )
                {
                    installationMenuOpen = false;
                    Releasing = true;
                }
            }
            else if (round.Phase == RoundPhase.Playing && Releasing)
            {
                CozyGui.BlockWorldInput(new Rect(0, 0, w, h));
                bool tracked = app.Desktop || app.arInput.Tracking;
                if (GUIUtility.hotControl == 0)
                    releaseTarget = FindReleaseTarget(app, out releaseSensor, out releaseName);
                var panel = ReleasePanel(w, bottom, sim, round);
                CozyGui.Card(panel, radius: CozyGui.ModalRadius);
                CozyGui.Title(
                    new Rect(panel.x + CozyGui.Padding, panel.y + 14, panel.width - CozyGui.Padding * 2, 32),
                    "철거할 도구를 조준하세요",
                    CozyGui.TitleSize,
                    CozyGui.Ink,
                    TextAnchor.MiddleLeft,
                    true
                );
                CozyGui.Text(
                    new Rect(panel.x + CozyGui.Padding, panel.y + 50, panel.width - CozyGui.Padding * 2, 28),
                    "일시정지 중",
                    CozyGui.HintSize
                );
                string hint =
                    !tracked ? "바닥을 비춰 추적을 회복해 주세요."
                    : releaseTarget < 0 ? "십자선을 설치한 센서나 장애물 밑부분에 맞춰 주세요."
                    : releaseName + (releaseSensor ? "\n철거할 수 있어요." : "\n실제 물건을 치운 뒤 철거해 주세요.");
                CozyGui.Text(
                    new Rect(panel.x + CozyGui.Padding, panel.y + 92, panel.width - CozyGui.Padding * 2, 64),
                    hint,
                    CozyGui.BodySize,
                    releaseTarget >= 0 && tracked ? CozyGui.LeafDark : CozyGui.InkSoft,
                    TextAnchor.MiddleLeft
                );
                if (
                    CozyGui.Secondary(
                        new Rect(panel.x + CozyGui.Padding, panel.yMax - 84, 150, 64),
                        "취소",
                        true,
                        CozyIcon.Back
                    )
                )
                    Releasing = false;
                if (
                    CozyGui.Primary(
                        new Rect(panel.x + 182, panel.yMax - 84, panel.width - 202, 64),
                        "이 도구 철거",
                        tracked && releaseTarget >= 0,
                        CozyIcon.Check
                    )
                )
                {
                    bool removed = releaseSensor
                        ? app.ReleaseSensor(releaseTarget)
                        : app.ReleaseObstacle(releaseTarget);
                    if (removed)
                    {
                        Releasing = false;
                        releaseTarget = -1;
                    }
                }
            }
            else if (round.Phase == RoundPhase.Playing)
            {
                var detection = round.Detection;
                const float toolWidth = 96,
                    toolHeight = 76;
                // Reserve the entire bottom action strip, including the gaps around the buttons.
                CozyGui.BlockWorldInput(new Rect(0, bottom - toolHeight - 16, w, h - bottom + toolHeight + 16));
                if (CozyGui.Skin != null)
                {
                    // A skinned product shows the two tools as one labelled bar (its tab-bar look), not two bare buttons.
                    // The bar stays at the bottom edge whatever is drawn above it (the debug text).
                    float barBottom = h - CozyGui.SafeBottom;
                    CozyGui.BlockWorldInput(
                        new Rect(0, barBottom - toolHeight - 16, w, h - barBottom + toolHeight + 16)
                    );
                    var plank = new Rect(CozyGui.Margin, barBottom - toolHeight, w - CozyGui.Margin * 2, toolHeight);
                    CozyGui.Skin.Plank(plank);
                    float half = (plank.width - 24) * .5f;
                    if (
                        PlankTool(
                            new Rect(plank.x + 12, plank.y + 8, half, plank.height - 22),
                            bootstrap.Wording?.Invoke("인벤토리") ?? "인벤토리",
                            CozyIcon.Bag,
                            depth.CanDeliver
                        )
                    )
                    {
                        InventoryOpen = true;
                        questsExpanded = false;
                    }
                    if (
                        PlankTool(
                            new Rect(plank.x + 12 + half, plank.y + 8, half, plank.height - 22),
                            "설치",
                            CozyIcon.Hammer,
                            depth.CanDeliver
                        )
                    )
                    {
                        installationMenuOpen = true;
                        questsExpanded = false;
                    }
                    // A divider between the two, as between the cells of a tab bar.
                    CozyGui.Box(
                        new Rect(plank.center.x - 1, plank.y + 14, 2, plank.height - 34),
                        new Color(.3f, .2f, .12f, .6f)
                    );
                }
                else
                {
                    if (
                        CozyGui.Button(
                            new Rect(w - CozyGui.Margin - toolWidth, bottom - toolHeight, toolWidth, toolHeight),
                            "",
                            CozyGui.Sky,
                            CozyGui.SkyDark,
                            depth.CanDeliver,
                            icon: CozyIcon.Hammer
                        )
                    )
                    {
                        installationMenuOpen = true;
                        questsExpanded = false;
                    }
                    if (
                        CozyGui.Button(
                            new Rect(CozyGui.Margin, bottom - toolHeight, toolWidth, toolHeight),
                            "",
                            CozyGui.Sky,
                            CozyGui.SkyDark,
                            depth.CanDeliver,
                            icon: CozyIcon.Bag
                        )
                    )
                    {
                        InventoryOpen = true;
                        questsExpanded = false;
                    }
                }
            }
            // One short note at a time, under the status bar; the voice box, when there is one, goes under the note so nothing moves.
            string note = SelectNote(app, sim, round, depth, aiming, out Color accent);
            var sensors = app.Sensors;
            bool matched = Time.realtimeSinceStartupAsDouble - sensors.LastKeywordAt < .7;
            string voice =
                Time.realtimeSinceStartupAsDouble < sensors.VoiceFeedbackUntil ? sensors.VoiceFeedback : null;

            // One message slot: tracking/placement guidance takes priority over recognition feedback.
            string message = (!string.IsNullOrEmpty(note) ? note : voice)?.Replace(" · ", "\n");
            if (
                !string.IsNullOrEmpty(message)
                && !questsExpanded
                && !installationMenuOpen
                && !Releasing
                && !InventoryOpen
            )
            {
                float height = Mathf.Max(48, CozyGui.TextHeight(message, alignedWidth - 40, CozyGui.BodySize) + 16);
                Note(
                    new Rect(CozyGui.Margin, notesTop, alignedWidth, height),
                    message,
                    note != null ? accent : CozyGui.Leaf
                );
            }
        }

        Vector2 questScroll;
        Vector2 phoneDebugScroll;

        static Rect InstallationPanel(float width, float bottom)
        {
            // Under a skin the sheet's header is one line (the pause note stands beside the title), so it is shorter.
            float height = CozyGui.Skin != null ? SheetPad + SheetHead + 212 + 16 : 324;
            return new Rect(CozyGui.Margin, bottom - height, width - CozyGui.Margin * 2, height);
        }

        const float SheetPad = 20,
            SheetHead = 54;

        /// <summary>The wash under a bottom sheet (the bag, installation): one and the same for both. A skinned product's is warmer and darker.</summary>
        static Color SheetScrim => CozyGui.Skin != null ? new Color(.13f, .08f, .05f, .6f) : new Color(0, 0, 0, .18f);

        /// <summary>
        /// The one header of a skinned product's bottom sheets (the bag, installation): the picture, the title, the
        /// quiet note that the hunt is paused right after the title, and the X against the right edge. The same
        /// place on every sheet. Returns true when the X is tapped.
        /// </summary>
        static bool SheetHeader(Rect panel, string title, CozyIcon icon)
        {
            float x = panel.x + SheetPad,
                y = panel.y + SheetPad;
            CozyGui.IconTitle(new Rect(x, y, panel.width - SheetPad * 2 - 44, 40), title, icon, iconSize: 28);
            float words = CozyGui
                .Style(CozyGui.TitleSize, TextAnchor.MiddleLeft, true, true)
                .CalcSize(new GUIContent(title))
                .x;
            CozyGui.Text(
                new Rect(x + 28 + CozyGui.Gap + words + 14, y + 3, 160, 40),
                "일시정지 중",
                CozyGui.HintSize,
                CozyGui.InkSoft,
                TextAnchor.MiddleLeft
            );
            return CozyGui.IconButton(
                new Rect(panel.xMax - SheetPad - 30, y + 5, 30, 30),
                CozyIcon.Close,
                CozyGui.Cream,
                CozyGui.CreamEdge
            );
        }

        string chosenItem,
            itemNote;
        int inventoryFrame = -10;

        /// <summary>
        /// A skinned product's hunt inventory (the product may word it otherwise: a bag): a sheet at the bottom of
        /// the screen. The items are cards in rows of four, as in the product's menu (picture, name, how many); a
        /// tap on one shows under them what it does. The sheet keeps one size whatever is chosen: the place of the
        /// description and the button that uses the item are always there, the button unlit until an item is
        /// chosen. A touch outside the sheet or its X closes it. The hunt is paused meanwhile.
        /// </summary>
        void DrawInventoryPopup(HuntSession app, float w, float h, HuntSimulation sim, HuntRound round)
        {
            CozyGui.BlockWorldInput(new Rect(0, 0, w, h));
            CozyGui.Scrim(w, h, SheetScrim);
            // Opened anew: what was said about the last try is forgotten.
            if (Time.frameCount - inventoryFrame > 2)
                itemNote = null;
            inventoryFrame = Time.frameCount;
            var items = round.Inventory.Items;
            int count = items.Count;
            HuntItemDefinition chosen = null;
            foreach (var item in items)
                if (item.Id == chosenItem && round.Inventory.Count(item.Id) > 0)
                    chosen = item;
            const float cell = 108,
                gap = 8,
                head = SheetHead,
                pad = SheetPad;
            const int columns = 4;
            int rows = Mathf.Clamp((count + columns - 1) / columns, 1, 2);
            const float note = 56,
                foot = 4 + note + 6 + CozyGui.Action;
            float listHeight = rows * (cell + gap) - gap;
            float height = pad + head + listHeight + foot + pad + 6;
            float sheetBottom = app.boardView.DebugVisible
                ? h - CozyGui.SafeBottom - 76 - 12 - Mathf.Min(380, h * .26f) - 12
                : h - CozyGui.SafeBottom;
            var panel = new Rect(CozyGui.Margin, sheetBottom - height, w - CozyGui.Margin * 2, height);
            if (DismissOutside(panel, Event.current))
            {
                InventoryOpen = false;
                return;
            }
            CozyGui.Card(panel, radius: CozyGui.ModalRadius);
            float x = panel.x + pad,
                cw = panel.width - pad * 2,
                y = panel.y + pad;
            if (SheetHeader(panel, bootstrap.Wording?.Invoke("인벤토리") ?? "인벤토리", CozyIcon.Bag))
            {
                InventoryOpen = false;
                return;
            }
            y += head;
            int allRows = Mathf.Max(1, (count + columns - 1) / columns);
            bool scrolls = allRows > rows;
            float rowWidth = cw - (scrolls ? 20 : 0);
            float cellWidth = (rowWidth - gap * (columns - 1)) / columns;
            inventoryScroll = GUI.BeginScrollView(
                new Rect(x, y, cw, listHeight),
                inventoryScroll,
                new Rect(0, 0, rowWidth, allRows * (cell + gap) - gap)
            );
            int index = 0;
            foreach (var item in items)
            {
                var r = new Rect(index % columns * (cellWidth + gap), index / columns * (cell + gap), cellWidth, cell);
                index++;
                bool selected = item == chosen;
                int owned = round.Inventory.Count(item.Id);
                bool tapped = CozyGui.Clickable(r, owned > 0, out _);
                CozyGui.Card(
                    r,
                    false,
                    face: selected ? Color.Lerp(CozyGui.QuestFace, CozyGui.Leaf, .55f) : CozyGui.QuestFace
                );
                // A card as in the bag: the picture on top, the name under it, how many in the corner.
                var picture = new Rect(r.center.x - 24, r.y + 10, 48, 48);
                if (!CozyGui.Skin.DrawItem(picture, item.Id))
                    CozyIcons.Draw(new Rect(picture.x + 8, picture.y + 8, 32, 32), CozyIcon.Box, CozyGui.InkSoft);
                CozyGui.Text(
                    new Rect(r.x + 4, r.yMax - 40, r.width - 8, 26),
                    item.Name,
                    14,
                    owned > 0 ? CozyGui.Ink : CozyGui.InkSoft,
                    TextAnchor.MiddleCenter,
                    true
                );
                var badge = new Rect(r.xMax - 42, r.y + 6, 36, 22);
                CozyGui.Box(badge, CozyGui.Ink, 8);
                CozyGui.Text(badge, "×" + owned, 14, CozyGui.Cream, TextAnchor.MiddleCenter, true);
                if (tapped)
                {
                    chosenItem = selected ? null : item.Id;
                    itemNote = null;
                }
            }
            for (; index < rows * columns; index++)
                CozyGui.Box(
                    new Rect(index % columns * (cellWidth + gap), index / columns * (cell + gap), cellWidth, cell),
                    new Color(CozyGui.Ink.r, CozyGui.Ink.g, CozyGui.Ink.b, .08f),
                    6
                );
            GUI.EndScrollView();
            y += listHeight + 4;
            const string empty = "쓸 수 있는 아이템이 없어요";
            float remaining = chosen != null ? round.Inventory.Remaining(chosen, sim) : 0;
            // Why the item could not be used just now takes the description's place until another is chosen.
            if (chosen != null && itemNote != null)
                CozyGui.Text(
                    new Rect(x, y, cw, note),
                    itemNote,
                    CozyGui.SmallSize,
                    CozyGui.AlertRed,
                    TextAnchor.MiddleCenter,
                    true
                );
            else if (chosen != null)
                CozyGui.Text(
                    new Rect(x, y, cw, note),
                    chosen.Description + (remaining > 0 ? $"\n사용 중 ({remaining:0.0}초 남음)" : ""),
                    CozyGui.SmallSize,
                    CozyGui.Ink,
                    TextAnchor.MiddleCenter
                );
            else
                CozyGui.Text(
                    new Rect(x, y, cw, note),
                    count == 0 ? bootstrap.Wording?.Invoke(empty) ?? empty : "아이템을 누르면 설명이 나와요",
                    CozyGui.SmallSize,
                    CozyGui.InkSoft,
                    TextAnchor.MiddleCenter
                );
            if (
                CozyGui.Primary(
                    new Rect(x, y + note + 6, cw, CozyGui.Action),
                    "사용",
                    chosen != null && app.Ready && !app.Sensors.FreezeGame && remaining <= 0
                )
                && chosen != null
            )
            {
                if (!app.Tools.UseItem(chosen.Id))
                    itemNote = round.Inventory.LastNote;
            }
        }

        int releaseTarget = -1;
        bool releaseSensor;
        string releaseName;

        static Rect ReleasePanel(float width, float bottom, HuntSimulation sim, HuntRound round) =>
            new Rect(CozyGui.Margin, bottom - 256, width - CozyGui.Margin * 2, 256);

        public static int FindReleaseTarget(HuntSession app, out bool sensor, out string name) =>
            app.Tools.FindReleaseTarget(out sensor, out name);

        /// <summary>Consume the down event: dismissal must not also select a background control or touch the field.</summary>
        public static bool DismissOutside(Rect popup, Event input)
        {
            if (
                input == null
                || input.type != EventType.MouseDown
                || input.button != 0
                || popup.Contains(input.mousePosition)
            )
                return false;
            GUIUtility.hotControl = 0;
            input.Use();
            return true;
        }

        /// <summary>One labelled tool on the plank: icon and name side by side, lit while pressed.</summary>
        /// <summary>
        /// A skinned product's wide toggle (the quest list): a dark wooden plate like the tool bar's, so that it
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
                    new Color(1, 1, 1, .14f)
                );
            var face = new Rect(rect.x, rect.y, rect.width, rect.height - 6);
            Color ink = new Color(CozyGui.Cream.r, CozyGui.Cream.g, CozyGui.Cream.b, enabled ? 1 : .45f);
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

        static bool PlankTool(Rect cell, string label, CozyIcon icon, bool enabled)
        {
            bool clicked = CozyGui.Clickable(cell, enabled, out bool hot);
            if (hot)
                CozyGui.Box(cell, new Color(1, 1, 1, .14f));
            Color ink = new Color(CozyGui.Cream.r, CozyGui.Cream.g, CozyGui.Cream.b, enabled ? 1 : .45f);
            const float s = 32;
            float textWidth = CozyGui.Style(20, TextAnchor.MiddleLeft, true, true).CalcSize(new GUIContent(label)).x;
            float start = cell.center.x - (s + 10 + textWidth) * .5f;
            CozyIcons.Draw(new Rect(start, cell.center.y - s * .5f, s, s), icon, ink);
            CozyGui.Title(
                new Rect(start + s + 10, cell.y, textWidth + 6, cell.height),
                label,
                20,
                ink,
                TextAnchor.MiddleLeft,
                true
            );
            return clicked;
        }

        static bool ToolChoice(
            Rect rect,
            string name,
            string description,
            CozyIcon icon,
            int count,
            int limit,
            bool enabled,
            Color color
        )
        {
            bool selected = CozyGui.Button(rect, "", color, color, enabled);
            Color ink =
                !enabled ? CozyGui.InkSoft
                : color.grayscale > .72f ? CozyGui.Ink
                : Color.white;
            Color detail = enabled && color.grayscale <= .72f ? Color.Lerp(Color.white, color, .12f) : CozyGui.InkSoft;
            // Four rows with an eight-unit gap; keep the existing 144-unit card height.
            CozyIcons.Draw(new Rect(rect.center.x - 16, rect.y + 40, 32, 32), icon, ink);
            CozyGui.Title(
                new Rect(rect.x + 8, rect.y + 8, rect.width - 16, 24),
                name,
                CozyGui.BodySize,
                ink,
                TextAnchor.MiddleCenter,
                true
            );
            CozyGui.Text(
                new Rect(rect.x + 8, rect.y + 80, rect.width - 16, 24),
                description,
                CozyGui.SmallSize,
                detail,
                TextAnchor.MiddleCenter
            );
            CozyGui.Text(
                new Rect(rect.x + 8, rect.y + 112, rect.width - 16, 24),
                $"설치 {count}/{limit}",
                CozyGui.SmallSize,
                detail,
                TextAnchor.MiddleCenter
            );
            return selected;
        }

        int trapPasses;
        float trapNoteUntil;
        const string TrapNote = "아직 숨이 남아 덫을 빠져나갔어요";

        /// <summary>
        /// The one note under the status bar, by priority: tracking lost → flashlight aim → the trap lesson → the
        /// hand-registration result → (nothing while the placement card is open) → the obstacle verdict → the quests.
        /// The accent names the kind: green/yellow for the aim, yellow for the lesson, green while placing, sky otherwise.
        /// </summary>
        string SelectNote(
            HuntSession app,
            HuntSimulation sim,
            HuntRound round,
            ToolController depth,
            bool aiming,
            out Color accent
        )
        {
            accent = CozyGui.Sky;
            if (!app.Desktop && !app.arInput.Tracking)
                return "방금 비추던 바닥을 천천히 다시 비춰 주세요";
            if (aiming)
            {
                string aim = AimHint(app, sim, round, out bool hit);
                accent = hit ? CozyGui.Leaf : CozyGui.Sun;
                return aim;
            }
            if (sim.State == TargetState.Exhausted && !sim.Surfaced && sim.Moving)
            {
                accent = CozyGui.Sun;
                return "몰이 대상이 숨이 부족해 위로 올라오려고 해요";
            }
            if (Time.unscaledTime < trapNoteUntil)
            {
                accent = CozyGui.Sun;
                return TrapNote;
            }
            if ((depth.Mode == ToolMode.Placement))
                accent = CozyGui.Leaf;
            if (depth.Feedback != null && Time.realtimeSinceStartupAsDouble < depth.FeedbackUntil)
                return depth.Feedback;
            if ((depth.Mode == ToolMode.Placement))
                return null;
            if (Time.unscaledTime < feedbackUntil)
                return sim.ObstacleFeedback;
            return null;
        }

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
                        ? PlateToggle(toggle, $"퀘스트 {achieved}/{progress.Length}", CozyIcon.Notebook, interactive)
                        : CozyGui.Button(
                            toggle,
                            $"퀘스트 {achieved}/{progress.Length}",
                            CozyGui.Cream,
                            CozyGui.CreamEdge,
                            interactive,
                            18,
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

        static void Note(Rect r, string text, Color accent)
        {
            CozyGui.Card(r);
            CozyGui.Box(new Rect(r.x + 12, r.y + 12, 4, r.height - 24), accent);
            CozyGui.Text(
                new Rect(r.x + 24, r.y, r.width - 40, r.height),
                text,
                CozyGui.BodySize,
                CozyGui.Ink,
                TextAnchor.MiddleLeft
            );
        }

        /// <summary>Flashlight hint: the hit test still uses the central viewport box (flashCentralViewportSize).</summary>
        static string AimHint(HuntSession app, HuntSimulation sim, HuntRound round, out bool hit)
        {
            hit = round.CanHitLight(round.Player);
            return hit ? "지금! 손전등을 비춰 주세요"
                : !round.IsLightInRange(round.Player) ? $"몰이 대상에게 가까이 가세요\n{round.LightRange:0.#}m 이내"
                : "몰이 대상이 나온 굴을 화면 가운데로 맞춰 주세요";
        }
    }
}
