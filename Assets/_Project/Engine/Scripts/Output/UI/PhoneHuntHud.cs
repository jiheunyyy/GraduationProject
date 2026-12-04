using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// The play screen on a phone, in portrait: a slim status card at the top with the tool column beside it, one
    /// note under it, and at the bottom the flashlight while the monster is out, or else the tools (ToolPanels).
    /// HuntHud draws it on a phone, and on a PC that shows the phone's screens.
    /// </summary>
    public sealed class PhoneHuntHud
    {
        // The soft disc behind the mark that pops up when an object lures or scares the target.
        static readonly Color LureGlow = new Color(.05f, .3f, .1f, .3f),
            ScareGlow = new Color(.4f, .08f, .05f, .3f);

        readonly HuntDebugReport debugReport;
        readonly ObstacleNotice obstacleNotice;
        readonly ReactionFeedbackState reactionFeedback;
        readonly HuntResultScreen resultScreen;
        readonly QuestPanel quests;
        readonly ToolPanels tools;
        Vector2 debugScroll;
        int trapPasses;
        float trapNoteUntil;

        /// <summary>
        /// The report, the notices, the result screen and the quest panel belong to the hunt screen: the PC overlay,
        /// the map review and the verification read the same ones.
        /// </summary>
        public PhoneHuntHud(
            HuntDebugReport debugReport,
            ObstacleNotice obstacleNotice,
            ReactionFeedbackState reactionFeedback,
            HuntResultScreen resultScreen,
            QuestPanel quests
        )
        {
            this.debugReport = debugReport;
            this.obstacleNotice = obstacleNotice;
            this.reactionFeedback = reactionFeedback;
            this.resultScreen = resultScreen;
            this.quests = quests;
            tools = new ToolPanels(quests);
        }

        public void Draw(HuntSession app)
        {
            var sim = app.Simulation;
            var round = app.Round;
            var portrait = app.Portrait;
            if (portrait)
            {
                portrait.Startled = sim != null && sim.State == TargetState.Startled;
                portrait.Calm = true;
                portrait.Still = false;
                portrait.Moving = sim != null && sim.Moving && !app.GameplayPaused;
            }
            if (sim == null)
                return; // preparation screens belong to FlowHud
            if (app.FlowHud && (app.FlowHud.SettingsOpen || app.FlowHud.RecordsOpen))
                return; // the settings / records screens are drawn by FlowHud
            CozyGui.Begin();
            float w = CozyGui.Width,
                h = CozyGui.Height;
            if (round.Phase == RoundPhase.Confirming)
                DrawConfirm(app, w, round);
            else if (round.Finished)
            {
                if (resultScreen.Draw(app, w, h, round))
                    debugReport.Invalidate();
            }
            else
                DrawPlay(app, w, h, sim, round);
            if (app.Torch.ScreenAlpha > 0)
            {
                var saved = GUI.color;
                GUI.color = CozyGui.Faded(CozyGui.Shades.TorchFlash, app.Torch.ScreenAlpha);
                GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
                GUI.color = saved;
            }
            CozyGui.End();
        }

        void DrawConfirm(HuntSession app, float w, HuntRound round)
        {
            var card = new Rect(w * .5f - 160, CozyGui.SafeTop, 320, 124);
            CozyGui.Card(card);
            CozyGui.Mole(app.Portrait, new Rect(card.x + 20, card.center.y - 42, 84, 84), card);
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
                app.Text.hunt.confirmTitle,
                CozyGui.HintSize,
                CozyGui.InkSoft,
                TextAnchor.MiddleCenter
            );
        }

        void DrawPlay(HuntSession app, float w, float h, HuntSimulation sim, HuntRound round)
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
            float popupBottom = app.BoardView.DebugVisible ? debugPanel.y - 12 : h - CozyGui.SafeBottom;
            var depth = app.Tools;
            bool toolsOpen = depth.Mode != ToolMode.None;
            CloseOnOutsideTouch(app, w, h, bar, alignedWidth, popupBottom);
            DrawStatusHeader(app, w, top, bar, sim, round);

            TrackRoundFeedback(sim);
            // The crosshair is the one aiming tool: flashlight, obstacle placement and debug. During the plain
            // chase there is nothing to aim at, so it stays hidden. Flashlight state goes in the note under the bar.
            bool aiming = round.Phase == RoundPhase.AwaitingLight;
            bool lightInRange = round.IsLightInRange(round.Player);
            DrawCrosshair(app, w, h, depth, aiming, lightInRange);
            DrawReactionAlert(w, h, sim, round);

            bool debug = app.BoardView.DebugVisible;
            // Debug panel: translucent strip at the bottom, about a quarter of the screen, scrollable.
            float bottom = h - CozyGui.SafeBottom;
            if (debug)
                bottom = DrawDebugStrip(app, sim, debugPanel);

            // Draw the quest control behind the installation overlay and lock it while a tool panel is open.
            float notesTop = quests.Draw(app, bar.yMax + CozyGui.Gap, alignedWidth, h, interactive: !toolsOpen);

            // Bottom: the flashlight while the monster is out and near; otherwise the open tool's panel or the tool
            // bar (kept above the debug panel when it is open).
            if (round.LightEnabled && lightInRange && app.Ready && !app.Sensors.FreezeGame)
                DrawFlashlightButton(app, round, w, h, bottom);
            else if (tools.Draw(app, w, h, sim, round, bottom))
                return;
            DrawNoteUnderHeader(app, sim, round, depth, aiming, alignedWidth, notesTop);
        }

        // A touch outside the popup that is open (installation menu, release card or quest list) closes it.
        void CloseOnOutsideTouch(HuntSession app, float w, float h, Rect bar, float alignedWidth, float popupBottom)
        {
            var mode = app.Tools.Mode;
            Rect? openPopup = null;
            if (mode == ToolMode.Menu)
                openPopup = ToolPanels.InstallationPanel(w, popupBottom);
            else if (mode == ToolMode.Release)
                openPopup = ToolPanels.ReleasePanel(w, popupBottom);
            else if (quests.Expanded)
                openPopup = quests.OpenArea(app, bar.yMax + CozyGui.Gap, alignedWidth, h);
            if (openPopup.HasValue && HuntHud.DismissOutside(openPopup.Value, Event.current))
            {
                if (mode == ToolMode.None)
                    quests.Expanded = false;
                // A skinned product's installation choice is a popup in the middle of the screen: a touch outside closes it.
                else if (mode == ToolMode.Menu && CozyGui.Skin != null)
                    app.Tools.SetMode(ToolMode.Menu, false);
            }
        }

        // The card at the top: the hunt target, its breath, the time, lights and obstacles left; the tool column beside it.
        void DrawStatusHeader(HuntSession app, float w, float top, Rect bar, HuntSimulation sim, HuntRound round)
        {
            CozyGui.BlockWorldInput(new Rect(0, 0, w, CozyGui.HeaderFrameRect(w, top).yMax + CozyGui.Gap));
            CozyGui.Card(CozyGui.HeaderFrameRect(w, top));
            // Body slot centred on the bar height; only the flapping arms may reach past the card.
            float slot = 52;
            CozyGui.Mole(app.Portrait, new Rect(bar.x + 10, bar.center.y - slot * .5f, slot, slot), bar);
            bool tired = sim.Breath <= app.settings.exhaustedThreshold;
            float x = bar.x + 72,
                bw = bar.xMax - 18 - x;
            // The card is as tall as the two tools beside it. A skinned card also has a drawn rim at the bottom, so its
            // two rows sit a little lower to stand in the middle of what is seen.
            float rows = bar.y + (CozyGui.Skin != null ? 15 : 0);
            var breath = new Rect(x, rows + 12, bw - 64, 22);
            app.Marks.Set(UiMarks.HuntBreath, new Rect(x, rows + 6, bw, 34));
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
                CozyGui.Faded(CozyGui.Ink, .35f)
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
            app.Marks.Set(UiMarks.HuntLights, new Rect(x + chip + 8, rows + 44, chip, 32));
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
            if (obstacleNotice.Observe(sim))
            {
                // Drawing a new round resets visual feedback only. ToolController owns tool lifetime;
                // the first repaint can occur after a tool was opened and must not resume gameplay.
                trapPasses = 0;
                trapNoteUntil = 0;
                quests.Expanded = false;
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
                || depth.Mode == ToolMode.Placement
                || depth.Mode == ToolMode.Release
                || app.BoardView.DebugVisible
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
                CozyGui.Circle(new Rect(c.x - d * .5f - 8, c.y - d * .5f, d + 16, d + 16), lure ? LureGlow : ScareGlow);
                CozyGui.Circle(new Rect(c.x - d * .5f - 8, c.y - d * .5f - 8, d + 16, d + 16), Color.white);
                CozyGui.Circle(new Rect(c.x - d * .5f, c.y - d * .5f, d, d), reactionColor);
                CozyIcons.Draw(new Rect(c.x - d * .3f, c.y - d * .3f, d * .6f, d * .6f), CozyIcon.Alert, Color.white);
            }
        }

        // The debug text in a scrolling strip. Returns the line everything at the bottom must now stay above.
        float DrawDebugStrip(HuntSession app, HuntSimulation sim, Rect debugPanel)
        {
            string debugText = debugReport.Text(app, sim);
            var panel = debugPanel;
            CozyGui.Glass(panel);
            var view = new Rect(panel.x + 14, panel.y + 10, panel.width - 28, panel.height - 20);
            float content = CozyGui.TextHeight(debugText, view.width - 20, CozyGui.SmallSize);
            debugScroll = GUI.BeginScrollView(view, debugScroll, new Rect(0, 0, view.width - 20, content));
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

        void DrawFlashlightButton(HuntSession app, HuntRound round, float w, float h, float bottom)
        {
            // While the monster is out and near, the light takes the tool bar's place: one wide button on the bottom
            // edge that says what it does (the lights left stay in the top bar). It is lit only while the burrow is
            // in the middle of the screen, so a press cannot miss and waste a light.
            const float tall = 84;
            // A skinned product keeps its bar on the bottom edge whatever is drawn above it; so does this.
            float edge = CozyGui.Skin != null ? h - CozyGui.SafeBottom : bottom;
            var button = new Rect(CozyGui.Margin, edge - tall, w - CozyGui.Margin * 2, tall);
            CozyGui.BlockWorldInput(new Rect(0, button.y - 16, w, h - button.y + 16));
            bool aimed = round.CanHitLight(round.Player);
            if (CozyGui.Button(button, app.Text.hunt.shine, CozyGui.Leaf, aimed, icon: CozyIcon.Flashlight))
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
            string message = !string.IsNullOrEmpty(note) ? note : voice;
            // Nothing is said while the quest list or a tool's panel covers the place; the placement card keeps its note.
            bool covered = quests.Expanded || (depth.Mode != ToolMode.None && depth.Mode != ToolMode.Placement);
            if (!string.IsNullOrEmpty(message) && !covered)
            {
                float height = Mathf.Max(48, CozyGui.TextHeight(message, alignedWidth - 40, CozyGui.BodySize) + 16);
                HuntHud.Note(
                    new Rect(CozyGui.Margin, notesTop, alignedWidth, height),
                    message,
                    note != null ? accent : CozyGui.Leaf
                );
            }
        }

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
            if (!app.Viewer.Tracking)
                return app.Text.common.trackingLost;
            if (aiming)
            {
                string aim = AimHint(app, sim, round, out bool hit);
                accent = hit ? CozyGui.Leaf : CozyGui.Sun;
                return aim;
            }
            if (sim.State == TargetState.Exhausted && !sim.Surfaced && sim.Moving)
            {
                accent = CozyGui.Sun;
                return app.Text.hunt.exhausted;
            }
            if (Time.unscaledTime < trapNoteUntil)
            {
                accent = CozyGui.Sun;
                return app.Text.hunt.trapEscaped;
            }
            if (depth.Mode == ToolMode.Placement)
                accent = CozyGui.Leaf;
            if (depth.Feedback != null && Time.realtimeSinceStartupAsDouble < depth.FeedbackUntil)
                return depth.Feedback;
            if (depth.Mode == ToolMode.Placement)
                return null;
            if (obstacleNotice.Showing)
                return app.Text.inputResult.Reason(sim.LastObstacleReason);
            return null;
        }

        /// <summary>Flashlight hint: the hit test still uses the central viewport box (flashCentralViewportSize).</summary>
        static string AimHint(HuntSession app, HuntSimulation sim, HuntRound round, out bool hit)
        {
            hit = round.CanHitLight(round.Player);
            return hit ? app.Text.hunt.shineNow
                : !round.IsLightInRange(round.Player) ? string.Format(app.Text.hunt.comeCloser, round.LightRange)
                : app.Text.hunt.aimAtHole;
        }
    }
}
