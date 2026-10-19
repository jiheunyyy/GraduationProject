using MoleHunt.Prototype.Core;
using UnityEngine;

namespace MoleHunt.Prototype
{
    /// <summary>
    /// Portrait phone play HUD: only a slim mole status bar at the top (plus tool icons); the round flashlight
    /// button appears at the bottom while the mole is out of its hole. The desktop HUD stays in PrototypeHud.cs.
    /// </summary>
    public sealed partial class PrototypeHud
    {
        /// <summary>Editor: draw the phone HUD on the desktop build for previewing.</summary>
        public bool PhonePreview;
        MoleState lastMoleState;
        float startledAt;

        void DrawPhone(PrototypeBootstrap app)
        {
            var sim = app.Simulation; var round = app.Round;
            if (MolePortrait.Instance) { MolePortrait.Instance.Startled = sim != null && sim.State == MoleState.Startled; MolePortrait.Instance.Calm = true; MolePortrait.Instance.Still = false; MolePortrait.Instance.Moving = sim != null && sim.Moving && !app.GameplayPaused; }
            if (sim == null) return; // preparation screens belong to PrototypeFlowHud
            CozyGui.Begin();
            float w = CozyGui.Width, h = CozyGui.Height;
            if (round.Phase == RoundPhase.Confirming) DrawPhoneConfirm(w, h, sim, round);
            else if (round.Finished) DrawPhoneResult(app, w, h, round);
            else DrawPhonePlay(app, w, h, sim, round);
            if (app.Torch.ScreenAlpha > 0)
            { var saved = GUI.color; GUI.color = new Color(1, 1, .85f, app.Torch.ScreenAlpha); GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture); GUI.color = saved; }
            CozyGui.End();
        }

        void DrawPhoneConfirm(float w, float h, HuntSimulation sim, HuntRound round)
        {
            var card = new Rect(w * .5f - 160, CozyGui.SafeTop, 320, 124);
            CozyGui.Card(card);
            CozyGui.Mole(new Rect(card.x + 20, card.center.y - 42, 84, 84), card);
            CozyGui.Text(new Rect(card.x + 130, card.y + 8, 170, 66), Mathf.CeilToInt(round.Remaining).ToString(), 52, CozyGui.LeafDark, TextAnchor.MiddleCenter, true);
            CozyGui.Text(new Rect(card.x + 130, card.y + 78, 170, 28), "덫 위치 확인", 20, CozyGui.InkSoft, TextAnchor.MiddleCenter);
        }

        void DrawPhoneResult(PrototypeBootstrap app, float w, float h, HuntRound round)
        {
            var result = round.Result.Value;
            var card = new Rect(48, h * .5f - 216, w - 96, 432);
            CozyGui.Card(card);
            float x = card.x + 30, cw = card.width - 60;
            CozyGui.Mole(new Rect(card.center.x - 60, card.y + 24, 120, 120), card);
            CozyGui.Text(new Rect(x, card.y + 164, cw, 48), result.Won ? "포획 성공" : "몰이 종료", 36, result.Won ? CozyGui.LeafDark : CozyGui.PeachDark, TextAnchor.MiddleCenter, true);
            CozyIcon[] icons = { CozyIcon.Clock, CozyIcon.Mic, CozyIcon.Box, CozyIcon.Flashlight };
            string[] values = { $"{result.Seconds:F0}초", $"{result.Stomps}", $"{result.Objects}", $"{result.Lights}" };
            float chip = (cw - 36) / 4;
            for (int i = 0; i < 4; i++) CozyGui.Chip(new Rect(x + i * (chip + 12), card.y + 238, chip, 44), icons[i], values[i]);
            float main = cw - 100;
            if (CozyGui.Primary(new Rect(x, card.y + 324, main, 64), "다시 시작", true, CozyIcon.Play)) { app.Restart(); refreshAt = 0; }
            if (CozyGui.IconButton(new Rect(x + main + 20, card.y + 324, 64, 64), CozyIcon.Refresh, CozyGui.Sky, CozyGui.SkyDark)) { app.NewScan(); refreshAt = 0; }
        }

        void DrawPhonePlay(PrototypeBootstrap app, float w, float h, HuntSimulation sim, HuntRound round)
        {
            // Slim top bar: mole model, breath, time / lights / objects. Tool icons on the right.
            // The bar spans exactly the two tool buttons on the right (top of the first to bottom of the second).
            const float buttonSize = 64, buttonGap = 8;
            float top = CozyGui.SafeTop;
            var bar = new Rect(20, top, w - 40 - buttonSize - 12, buttonSize * 2 + buttonGap);
            CozyGui.Card(bar);
            // Body slot centred on the bar height; only the flapping arms may reach past the card.
            float slot = 84;
            CozyGui.Mole(new Rect(bar.x + 18, bar.center.y - slot * .5f, slot, slot), bar);
            bool tired = sim.Breath <= app.settings.exhaustedThreshold;
            float x = bar.x + 120, bw = bar.xMax - 18 - x;
            var breath = new Rect(x, bar.y + 25, bw - 64, 16);
            CozyGui.Box(breath, CozyGui.Disabled);
            CozyGui.Box(new Rect(breath.x, breath.y, Mathf.Max(26, breath.width * Mathf.Clamp01(sim.Breath)), breath.height), tired ? CozyGui.Peach : CozyGui.Sun);
            CozyGui.Box(new Rect(breath.x + breath.width * app.settings.exhaustedThreshold - 2, breath.y - 4, 4, breath.height + 8), new Color(CozyGui.Ink.r, CozyGui.Ink.g, CozyGui.Ink.b, .35f));
            CozyGui.Text(new Rect(breath.xMax + 6, bar.y + 12, 58, 40), $"{sim.Breath * 100:F0}%", 20, tired ? CozyGui.PeachDark : CozyGui.InkSoft, TextAnchor.MiddleRight, true);
            float chip = (bw - 16) / 3;
            CozyGui.Chip(new Rect(x, bar.y + 72, chip, 40), CozyIcon.Clock, $"{round.Elapsed:F0}");
            CozyGui.Chip(new Rect(x + chip + 8, bar.y + 72, chip, 40), CozyIcon.Flashlight, $"{round.LightsRemaining}");
            CozyGui.Chip(new Rect(x + (chip + 8) * 2, bar.y + 72, chip, 40), CozyIcon.Box,
                $"{sim.Navigation.Obstacles.Count}/{app.settings.ObstacleLimitForHoles(sim.Navigation.Holes.Count)}");
            if (CozyGui.IconButton(new Rect(w - 20 - buttonSize, top, buttonSize, buttonSize), CozyIcon.Gear, CozyGui.Cream, CozyGui.CreamEdge)) app.SetDiagnostics(true);
            var depth = app.Depth;

            if (feedbackSimulation != sim) { feedbackSimulation = sim; feedbackDecision = 0; feedbackUntil = 0; }
            if (feedbackDecision != sim.ObstacleDecisions) { feedbackDecision = sim.ObstacleDecisions; feedbackUntil = Time.unscaledTime + 3; }
            if (round.Phase == RoundPhase.AwaitingLight) DrawPhoneAim(app, w, h, sim, round);
            CozyGui.Text(new Rect(w * .5f - 20, h * .5f - 30, 40, 60), "+", 40, Color.white, TextAnchor.MiddleCenter, true);
            // Startled: an opaque red alert just above the screen centre, popping in so it is noticed at once.
            if (sim.State == MoleState.Startled)
            {
                if (lastMoleState != MoleState.Startled) startledAt = Time.unscaledTime;
                float age = Time.unscaledTime - startledAt;
                float pop = age < .25f ? Mathf.SmoothStep(.4f, 1.15f, age / .25f) : 1 + .04f * Mathf.Sin(age * 10);
                float d = 76 * pop; var c = new Vector2(w * .5f, h * .36f);
                CozyGui.Circle(new Rect(c.x - d * .5f - 8, c.y - d * .5f, d + 16, d + 16), new Color(.4f, .08f, .05f, .3f));
                CozyGui.Circle(new Rect(c.x - d * .5f - 8, c.y - d * .5f - 8, d + 16, d + 16), Color.white);
                CozyGui.Circle(new Rect(c.x - d * .5f, c.y - d * .5f, d, d), CozyGui.AlertRed);
                CozyIcons.Draw(new Rect(c.x - d * .3f, c.y - d * .3f, d * .6f, d * .6f), CozyIcon.Alert, Color.white);
            }
            lastMoleState = sim.State;

            // Debug toggle: third button in the right-hand column, under settings and object registration.
            bool debug = app.boardView.DebugVisible;
            if (CozyGui.IconButton(new Rect(w - 20 - buttonSize, top + buttonSize + buttonGap, buttonSize, buttonSize), CozyIcon.Bug,
                debug ? CozyGui.Leaf : CozyGui.Cream, debug ? CozyGui.LeafDark : CozyGui.CreamEdge)) app.ToggleDebug();
            // Debug panel: translucent strip at the bottom, about a quarter of the screen, scrollable.
            float bottom = h - CozyGui.SafeBottom;
            if (debug)
            {
                if (Time.unscaledTime >= refreshAt || debugText == null)
                { RefreshDebug(sim); refreshAt = Time.unscaledTime + Mathf.Max(.05f, app.settings.debugRefreshSeconds); }
                var panel = new Rect(16, h - 16 - Mathf.Min(380, h * .26f), w - 32, Mathf.Min(380, h * .26f));
                CozyGui.Glass(panel);
                var view = new Rect(panel.x + 14, panel.y + 10, panel.width - 28, panel.height - 20);
                float content = CozyGui.Style(18).CalcHeight(new GUIContent(debugText), view.width - 20);
                phoneDebugScroll = GUI.BeginScrollView(view, phoneDebugScroll, new Rect(0, 0, view.width - 20, content));
                CozyGui.Text(new Rect(0, 0, view.width - 20, content), debugText, 18, CozyGui.Ink, TextAnchor.UpperLeft);
                GUI.EndScrollView();
                bottom = panel.y - 12;
            }

            // Bottom: nothing unless needed. Flashlight while the mole is out, or the confirm button while registering
            // (kept above the debug panel when it is open).
            if (round.LightEnabled && app.Ready && !app.Sensors.FreezeGame)
            {
                if (CozyGui.Warm(new Rect(w * .5f - 150, bottom - 72, 300, 72), $"손전등 사용 · {round.LightsRemaining}", true, CozyIcon.Flashlight)) app.SubmitButton(PrototypeInputKind.FlashRequested);
            }
            else if (depth.CorrectionArmed)
            {
                var panel = new Rect(20, bottom - 202, w - 40, 202);
                CozyGui.Card(panel);
                CozyGui.Text(new Rect(panel.x + 20, panel.y + 14, panel.width - 40, 32), "장애물 위치 지정 · 일시정지", 25, CozyGui.Ink, TextAnchor.MiddleLeft, true);
                string instruction = depth.RegistrationPending ? "등록 결과를 확인하고 있습니다."
                    : !depth.CanDeliver ? "게임 진행 중에 등록할 수 있습니다."
                    : depth.PlacementHint ?? "화면 중앙을 물체 밑부분에 맞춥니다.";
                CozyGui.Text(new Rect(panel.x + 20, panel.y + 52, panel.width - 40, 56), instruction, 21, CozyGui.InkSoft, TextAnchor.MiddleLeft);
                if (CozyGui.Secondary(new Rect(panel.x + 20, panel.yMax - 84, 150, 64), "취소", !depth.RegistrationPending, CozyIcon.Back)) depth.CancelPlacement();
                if (CozyGui.Primary(new Rect(panel.x + 182, panel.yMax - 84, panel.width - 202, 64), depth.RegistrationPending ? "등록 중" : "이 위치에 등록",
                    depth.CanDeliver && depth.PlacementValid && !depth.RegistrationPending, CozyIcon.Check)) depth.CorrectAtCentre();
            }
            else if (round.Phase == RoundPhase.Playing)
            {
                bool capacity = sim.Navigation.Obstacles.Count < app.settings.ObstacleLimitForHoles(sim.Navigation.Holes.Count);
                if (CozyGui.IconButton(new Rect(w - 84, bottom - 64, 64, 64), CozyIcon.Obstacle, CozyGui.Cream, CozyGui.CreamEdge, depth.CanDeliver && capacity)) depth.BeginPlacement();
            }
            // One short note at a time, under the status bar.
            string note = !app.Desktop && !app.arInput.Tracking ? "위치를 다시 찾는 중입니다"
                : depth.Feedback != null && Time.realtimeSinceStartupAsDouble < depth.FeedbackUntil ? depth.Feedback
                : depth.CorrectionArmed ? null
                : Time.unscaledTime < feedbackUntil ? sim.ObstacleFeedback : null;
            var sensors = app.Sensors;
            bool matched = Time.realtimeSinceStartupAsDouble - sensors.LastKeywordAt < .7;
            string voice = Time.realtimeSinceStartupAsDouble < sensors.VoiceFeedbackUntil ? sensors.VoiceFeedback : null;
            bool showVoice = voice != null && sensors.Mode == StompInputMode.VoiceCall;
            if (!string.IsNullOrEmpty(note)) Note(new Rect(16, bar.yMax + (showVoice ? 80 : 16), bar.width, 64), note, depth.CorrectionArmed ? CozyGui.Leaf : CozyGui.Sky);
            if (voice != null && sensors.Mode == StompInputMode.VoiceCall)
            {
                var voiceRect = new Rect(16, bar.yMax + 16, bar.width, 52);
                CozyGui.Box(voiceRect, matched ? CozyGui.Leaf : CozyGui.Cream);
                Color voiceInk = matched ? Color.white : CozyGui.Ink;
                CozyIcons.Draw(new Rect(voiceRect.x + 10, voiceRect.y + 10, 32, 32), CozyIcon.Mic, voiceInk);
                CozyGui.Text(new Rect(voiceRect.x + 52, voiceRect.y, voiceRect.width - 60, voiceRect.height), voice, 21, voiceInk, TextAnchor.MiddleLeft);
            }
        }

        Vector2 phoneDebugScroll;

        static void Note(Rect r, string text, Color accent)
        {
            CozyGui.Card(r); CozyGui.Box(new Rect(r.x + 16, r.y + 16, 8, r.height - 32), accent);
            CozyGui.Text(new Rect(r.x + 36, r.y, r.width - 48, r.height), text, 24, CozyGui.Ink, TextAnchor.MiddleLeft, true);
        }

        void DrawPhoneAim(PrototypeBootstrap app, float w, float h, HuntSimulation sim, HuntRound round)
        {
            // Corner brackets only, so the hole stays visible.
            Vector2 size = app.settings.flashCentralViewportSize;
            var box = new Rect(w * (.5f - size.x * .5f), h * (.5f - size.y * .5f), w * size.x, h * size.y);
            bool hit = round.CanHitLight(round.Player);
            Color edge = hit ? CozyGui.Leaf : CozyGui.Sun;
            const float t = 10, l = 60;
            foreach (var corner in new[] { new Vector2(box.x, box.y), new Vector2(box.xMax - l, box.y), new Vector2(box.x, box.yMax - t), new Vector2(box.xMax - l, box.yMax - t) })
                CozyGui.Box(new Rect(corner.x, corner.y, l, t), edge);
            foreach (var corner in new[] { new Vector2(box.x, box.y), new Vector2(box.xMax - t, box.y), new Vector2(box.x, box.yMax - l), new Vector2(box.xMax - t, box.yMax - l) })
                CozyGui.Box(new Rect(corner.x, corner.y, t, l), edge);
            var ground = sim.Navigation.Holes[sim.CurrentHole];
            float distance = Vector3.Distance(round.Player.Position, new Vector3(ground.x, 0, ground.y));
            string aim = hit ? "지금! 빛 비추기" : distance > app.settings.flashRange ? $"더 가까이 ({distance:F1}m)" : "굴을 가운데로";
            var tag = new Rect(w * .5f - 160, box.y - 66, 320, 54);
            CozyGui.Box(tag, new Color(1, .97f, .88f, .92f));
            CozyGui.Text(tag, aim, 26, hit ? CozyGui.LeafDark : CozyGui.Ink, TextAnchor.MiddleCenter, true);
        }
    }
}
