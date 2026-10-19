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
            if (MolePortrait.Instance) { MolePortrait.Instance.Startled = sim != null && sim.State == MoleState.Startled; MolePortrait.Instance.Calm = true; MolePortrait.Instance.Moving = sim != null && sim.Moving; }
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
            var card = new Rect(w * .5f - 170, 24, 340, 150);
            CozyGui.Card(card);
            CozyGui.Mole(new Rect(card.x + 16, card.y + 28, 116, 116));
            CozyGui.Text(new Rect(card.x + 150, card.y + 10, 170, 90), Mathf.CeilToInt(round.Remaining).ToString(), 72, CozyGui.SunDark, TextAnchor.MiddleCenter, true);
            CozyGui.Text(new Rect(card.x + 150, card.y + 96, 170, 40), "덫 굴 확인!", 22, CozyGui.Ink, TextAnchor.MiddleCenter, true);
        }

        void DrawPhoneResult(PrototypeBootstrap app, float w, float h, HuntRound round)
        {
            var result = round.Result.Value;
            var card = new Rect(48, h * .5f - 300, w - 96, 560);
            CozyGui.Card(card);
            float x = card.x + 30, cw = card.width - 60;
            CozyGui.Mole(new Rect(card.center.x - 90, card.y + 40, 180, 180));
            CozyGui.Text(new Rect(x, card.y + 226, cw, 64), result.Won ? "잡았다!" : "아쉬워요…", 50, result.Won ? CozyGui.LeafDark : CozyGui.PeachDark, TextAnchor.MiddleCenter, true);
            CozyIcon[] icons = { CozyIcon.Clock, CozyIcon.Mic, CozyIcon.Box, CozyIcon.Flashlight };
            string[] values = { $"{result.Seconds:F0}초", $"{result.Stomps}", $"{result.Objects}", $"{result.Lights}" };
            float chip = (cw - 36) / 4;
            for (int i = 0; i < 4; i++) CozyGui.Chip(new Rect(x + i * (chip + 12), card.y + 310, chip, 60), icons[i], values[i]);
            float main = cw - 100;
            if (CozyGui.Primary(new Rect(x, card.y + 410, main, 100), "한 판 더", true, CozyIcon.Play)) { app.Restart(); refreshAt = 0; }
            if (CozyGui.IconButton(new Rect(x + main + 16, card.y + 412, 84, 84), CozyIcon.Refresh, CozyGui.Sky, CozyGui.SkyDark)) { app.NewScan(); refreshAt = 0; }
        }

        void DrawPhonePlay(PrototypeBootstrap app, float w, float h, HuntSimulation sim, HuntRound round)
        {
            // Slim top bar: mole model, breath, time / lights / objects. Tool icons on the right.
            // The bar spans exactly the two tool buttons on the right (top of the first to bottom of the second).
            const float buttonSize = 72, buttonGap = 14, top = 20;
            var bar = new Rect(16, top, w - 32 - buttonSize - 16, buttonSize * 2 + buttonGap + 6);
            CozyGui.Card(bar);
            // Body slot centred on the bar height; only the flapping arms may reach past the card.
            float slot = bar.height - 48;
            CozyGui.Mole(new Rect(bar.x + 18, bar.center.y - slot * .5f, slot, slot));
            bool tired = sim.Breath <= app.settings.exhaustedThreshold;
            float x = bar.x + bar.height + 4, bw = bar.xMax - 18 - x;
            var breath = new Rect(x, bar.y + 30, bw - 76, 26);
            CozyGui.Box(breath, new Color32(236, 224, 196, 255));
            CozyGui.Box(new Rect(breath.x, breath.y, Mathf.Max(26, breath.width * Mathf.Clamp01(sim.Breath)), breath.height), tired ? CozyGui.Peach : CozyGui.Sun);
            CozyGui.Box(new Rect(breath.x + breath.width * app.settings.exhaustedThreshold - 2, breath.y - 4, 4, breath.height + 8), new Color(CozyGui.Ink.r, CozyGui.Ink.g, CozyGui.Ink.b, .35f));
            CozyGui.Text(new Rect(breath.xMax + 6, bar.y + 20, 70, 44), $"{sim.Breath * 100:F0}%", 22, tired ? CozyGui.PeachDark : CozyGui.InkSoft, TextAnchor.MiddleRight, true);
            float chip = (bw - 16) / 3;
            CozyGui.Chip(new Rect(x, bar.y + 92, chip, 48), CozyIcon.Clock, $"{round.Elapsed:F0}");
            CozyGui.Chip(new Rect(x + chip + 8, bar.y + 92, chip, 48), CozyIcon.Flashlight, $"{round.LightsRemaining}");
            CozyGui.Chip(new Rect(x + (chip + 8) * 2, bar.y + 92, chip, 48), CozyIcon.Box,
                $"{sim.Navigation.Obstacles.Count}/{app.settings.ObstacleLimitForHoles(sim.Navigation.Holes.Count)}");
            if (CozyGui.IconButton(new Rect(w - 16 - buttonSize, top, buttonSize, buttonSize), CozyIcon.Gear, CozyGui.Disabled, CozyGui.DisabledDark)) app.SetDiagnostics(true);
            var depth = app.Depth;
            if (CozyGui.IconButton(new Rect(w - 16 - buttonSize, top + buttonSize + buttonGap, buttonSize, buttonSize), CozyIcon.Box, depth.CorrectionArmed ? CozyGui.Leaf : CozyGui.Sky,
                depth.CorrectionArmed ? CozyGui.LeafDark : CozyGui.SkyDark, depth.CanDeliver))
                depth.CorrectionArmed = !depth.CorrectionArmed;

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
                float d = 170 * pop; var c = new Vector2(w * .5f, h * .36f);
                CozyGui.Circle(new Rect(c.x - d * .5f - 8, c.y - d * .5f, d + 16, d + 16), new Color(.4f, .08f, .05f, .3f));
                CozyGui.Circle(new Rect(c.x - d * .5f - 8, c.y - d * .5f - 8, d + 16, d + 16), Color.white);
                CozyGui.Circle(new Rect(c.x - d * .5f, c.y - d * .5f, d, d), CozyGui.AlertRed);
                CozyIcons.Draw(new Rect(c.x - d * .3f, c.y - d * .3f, d * .6f, d * .6f), CozyIcon.Alert, Color.white);
            }
            lastMoleState = sim.State;

            // Debug toggle: third button in the right-hand column, under settings and object registration.
            bool debug = app.boardView.DebugVisible;
            if (CozyGui.IconButton(new Rect(w - 16 - buttonSize, top + (buttonSize + buttonGap) * 2, buttonSize, buttonSize), CozyIcon.Bug,
                debug ? CozyGui.Leaf : CozyGui.Disabled, debug ? CozyGui.LeafDark : CozyGui.DisabledDark)) app.ToggleDebug();
            // Debug panel: translucent strip at the bottom, about a quarter of the screen, scrollable.
            float bottom = h - 16;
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
                float d = 190, pulse = .5f + .5f * Mathf.PingPong(Time.unscaledTime * 2, 1);
                var light = new Rect(w * .5f - d * .5f, Mathf.Min(h - d - 60, bottom - d - 24), d, d);
                CozyGui.Circle(new Rect(light.x - 18, light.y - 18, d + 36, d + 36), new Color(1, .85f, .3f, .35f + .4f * pulse));
                if (CozyGui.IconButton(light, CozyIcon.Flashlight, CozyGui.Sun, CozyGui.SunDark)) app.SubmitButton(PrototypeInputKind.FlashRequested);
                var badge = new Rect(light.xMax - 54, light.y - 4, 56, 56);
                CozyGui.Circle(badge, CozyGui.Peach);
                CozyGui.Text(badge, round.LightsRemaining.ToString(), 28, Color.white, TextAnchor.MiddleCenter, true);
            }
            else if (depth.CorrectionArmed)
            {
                float d = 150;
                if (CozyGui.IconButton(new Rect(w * .5f - d * .5f, Mathf.Min(h - d - 70, bottom - d - 24), d, d), CozyIcon.Check, CozyGui.Leaf, CozyGui.LeafDark,
                    depth.CanDeliver && depth.PlacementValid && !depth.RegistrationPending)) depth.CorrectAtCentre();
            }
            // One short note at a time, under the status bar.
            string note = !app.Desktop && !app.arInput.Tracking ? "위치를 다시 찾는 중이에요"
                : depth.Feedback != null && Time.realtimeSinceStartupAsDouble < depth.FeedbackUntil ? depth.Feedback
                : depth.CorrectionArmed ? depth.PlacementHint ?? "놓은 물건 밑부분을 + 에 맞춰 주세요"
                : Time.unscaledTime < feedbackUntil ? sim.ObstacleFeedback : null;
            if (!string.IsNullOrEmpty(note)) Note(new Rect(16, bar.yMax + 16, bar.width, 64), note, depth.CorrectionArmed ? CozyGui.Leaf : CozyGui.Sky);
            var sensors = app.Sensors;
            bool matched = Time.realtimeSinceStartupAsDouble - sensors.LastKeywordAt < .7;
            string voice = Time.realtimeSinceStartupAsDouble < sensors.VoiceFeedbackUntil ? sensors.VoiceFeedback
                : sensors.SpeechActive ? "듣고 있어요…" : sensors.RecentlyMissed ? "잘 못 들었어요 · 한 번 더 외쳐 주세요" : null;
            if (voice != null && sensors.Mode == StompInputMode.VoiceCall)
            {
                var voiceRect = new Rect(16, bar.yMax + 90, bar.width, 52);
                CozyGui.Box(voiceRect, matched ? CozyGui.Leaf : CozyGui.Cream);
                CozyIcons.Draw(new Rect(voiceRect.x + 10, voiceRect.y + 10, 32, 32), CozyIcon.Mic, CozyGui.Ink);
                CozyGui.Text(new Rect(voiceRect.x + 52, voiceRect.y, voiceRect.width - 60, voiceRect.height), voice, 22, CozyGui.Ink, TextAnchor.MiddleLeft);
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
