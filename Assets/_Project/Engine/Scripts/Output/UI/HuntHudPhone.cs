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
            CloseOpenPopupOnOutsideTouch(app, w, h, sim, round, bar, alignedWidth, popupBottom, toolsOpen);
            DrawStatusHeader(app, w, top, bar, sim, round);
            var depth = app.Tools;

            TrackRoundFeedback(sim);
            // The crosshair is the one aiming tool: flashlight, obstacle placement and debug. During the plain
            // chase there is nothing to aim at, so it stays hidden. Flashlight state goes in the note under the bar.
            bool aiming = round.Phase == RoundPhase.AwaitingLight;
            bool lightInRange = round.IsLightInRange(round.Player);
            DrawCrosshair(app, w, h, depth, aiming, lightInRange);
            DrawReactionAlert(w, h, sim, round);

            bool debug = app.boardView.DebugVisible;
            // Debug panel: translucent strip at the bottom, about a quarter of the screen, scrollable.
            float bottom = h - CozyGui.SafeBottom;
            if (debug)
            {
                bottom = DrawDebugStrip(app, sim, debugPanel);
            }

            // Draw the quest control behind the installation overlay and lock it while a tool panel is open.
            float notesTop = DrawQuestToggle(app, bar.yMax + CozyGui.Gap, alignedWidth, h, interactive: !toolsOpen);

            // Bottom: nothing unless needed. Flashlight while the mole is out, or the confirm button while registering
            // (kept above the debug panel when it is open).
            if (round.LightEnabled && lightInRange && app.Ready && !app.Sensors.FreezeGame)
            {
                DrawFlashlightButton(app, w, bottom);
            }
            else if ((depth.Mode == ToolMode.Placement))
            {
                if (DrawPlacementCard(app, w, bottom, depth))
                    return;
            }
            else if (round.Phase == RoundPhase.Playing && InventoryOpen && CozyGui.Skin != null)
                DrawInventoryPopup(app, w, h, sim, round);
            else if (round.Phase == RoundPhase.Playing && InventoryOpen)
            {
                DrawPlainInventory(app, w, h, sim, round, bottom);
            }
            else if (round.Phase == RoundPhase.Playing && installationMenuOpen)
            {
                DrawInstallationMenu(app, w, h, sim, round, bottom, depth);
            }
            else if (round.Phase == RoundPhase.Playing && Releasing)
            {
                DrawReleaseCard(app, w, h, sim, round, bottom);
            }
            else if (round.Phase == RoundPhase.Playing)
            {
                DrawToolBar(app, w, h, round, bottom, depth);
            }
            DrawNoteUnderHeader(app, sim, round, depth, aiming, alignedWidth, notesTop);
        }

        // A touch outside the popup that is open (installation menu, release card or quest list) closes it.
        void CloseOpenPopupOnOutsideTouch(
            HuntSession app,
            float w,
            float h,
            HuntSimulation sim,
            HuntRound round,
            Rect bar,
            float alignedWidth,
            float popupBottom,
            bool toolsOpen
        )
        {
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
        }

        // The card at the top: the hunt target, its breath, the time, lights and obstacles left; the tool column beside it.
        void DrawStatusHeader(HuntSession app, float w, float top, Rect bar, HuntSimulation sim, HuntRound round)
        {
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
        }

        // Notices a new round, a new obstacle decision and a new pass over the trap, and times their notes.
        void TrackRoundFeedback(HuntSimulation sim)
        {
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
        }

        void DrawCrosshair(HuntSession app, float w, float h, ToolController depth, bool aiming, bool lightInRange)
        {
            if (
                (aiming && lightInRange)
                || (depth.Mode == ToolMode.Placement)
                || Releasing
                || app.boardView.DebugVisible
            )
                CozyGui.Crosshair(new Vector2(w * .5f, h * .5f));
            FlowHud.DrawCrosshairMaterial(app, w, h * .5f);
        }

        void DrawReactionAlert(float w, float h, HuntSimulation sim, HuntRound round)
        {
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
        }

        // The debug text in a scrolling strip. Returns the line everything at the bottom must now stay above.
        float DrawDebugStrip(HuntSession app, HuntSimulation sim, Rect debugPanel)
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
            phoneDebugScroll = GUI.BeginScrollView(view, phoneDebugScroll, new Rect(0, 0, view.width - 20, content));
            CozyGui.Text(
                new Rect(0, 0, view.width - 20, content),
                debugText,
                CozyGui.SmallSize,
                CozyGui.Ink,
                TextAnchor.UpperLeft
            );
            GUI.EndScrollView();
            return panel.y - 12;
        }

        void DrawFlashlightButton(HuntSession app, float w, float bottom)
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

        void DrawNoteUnderHeader(
            HuntSession app,
            HuntSimulation sim,
            HuntRound round,
            ToolController depth,
            bool aiming,
            float alignedWidth,
            float notesTop
        )
        {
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

        const float SheetPad = 20,
            SheetHead = 54;

        string chosenItem,
            itemNote;
        int inventoryFrame = -10;

        int releaseTarget = -1;
        bool releaseSensor;
        string releaseName;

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
