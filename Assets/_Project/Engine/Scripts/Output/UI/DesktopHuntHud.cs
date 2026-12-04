using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// The developer overlay on a PC: status, debug text and the buttons with their keys, in the 1000x700 space of
    /// ScaledGui. HuntHud draws it when the session runs on a PC without the phone screens.
    /// </summary>
    public sealed class DesktopHuntHud
    {
        // The PC screen's own colours: good news and the breath bar, a lost round, a tired target, and the light
        // button when it is ready (its pulsing frame, face and label) and while it recharges.
        static readonly Color Good = new Color(.3f, .95f, .8f),
            Lost = new Color(1, .65f, .4f),
            Tired = new Color(1, .5f, .2f),
            LightPulse = new Color(1, .82f, .15f),
            LightReadyFace = new Color(1, .85f, .3f),
            LightReadyInk = new Color(1, .92f, .4f),
            LightWaitingFace = new Color(.4f, .4f, .4f),
            LightWaitingInk = new Color(.6f, .6f, .6f);

        readonly HuntDebugReport report;
        readonly ObstacleNotice obstacleNotice;
        readonly ReactionFeedbackState reactionFeedback;

        /// <summary>The report and the two notices belong to the hunt screen: both views of a round read the same ones.</summary>
        public DesktopHuntHud(
            HuntDebugReport report,
            ObstacleNotice obstacleNotice,
            ReactionFeedbackState reactionFeedback
        )
        {
            this.report = report;
            this.obstacleNotice = obstacleNotice;
            this.reactionFeedback = reactionFeedback;
        }

        static float Scale => Mathf.Max(.1f, ScaledGui.Scale);
        static float Width => Screen.width / Scale;
        static float Height => Screen.height / Scale;
        static Rect TopPanel => new Rect(16, 12, Width - 32, 112);
        static Rect BottomPanel => new Rect(16, Height - 142, Width - 32, 130);
        static Rect DebugPanel => new Rect(16, 134, 365, 410);

        /// <summary>Whether the mouse (screen pixels, origin at the bottom left) is over one of the overlay's panels.</summary>
        public static bool Covers(Vector2 mouse, bool debugVisible)
        {
            var point = new Vector2(mouse.x / Scale, (Screen.height - mouse.y) / Scale);
            return TopPanel.Contains(point)
                || BottomPanel.Contains(point)
                || debugVisible && DebugPanel.Contains(point);
        }

        public void Draw(HuntSession app)
        {
            ScaledGui.Begin();
            ScaledGui.Panel(TopPanel);
            var sim = app.Simulation;
            var round = app.Round;
            ScaledGui.Label(
                new Rect(28, 18, 670, 30),
                $"소리로 찾는 {app.ActiveHuntMonster.displayName} · 한 판 플레이",
                23,
                Good
            );
            if (sim == null)
            {
                DrawWaiting(app, round);
                ScaledGui.End();
                return;
            }
            if (round.Phase == RoundPhase.Confirming)
            {
                DrawCountdown(sim, round);
                ScaledGui.End();
                return;
            }
            if (round.Finished)
            {
                DrawResult(app, round);
                ScaledGui.End();
                return;
            }
            bool debug = app.boardView.DebugVisible;
            obstacleNotice.Observe(sim);
            DrawStatus(app, sim, round, debug);
            if (debug)
                DrawDebugPanel(app, sim);
            DrawControls(app, sim, round, debug);
            if (round.Phase == RoundPhase.AwaitingLight)
                DrawAimBox(app, sim, round);
            if (app.Torch.ScreenAlpha > 0)
            {
                Color saved = GUI.color;
                GUI.color = CozyGui.Faded(CozyGui.Shades.TestTorchFlash, app.Torch.ScreenAlpha);
                GUI.DrawTexture(new Rect(0, 0, Width, Height), Texture2D.whiteTexture);
                GUI.color = saved;
            }
            ScaledGui.Label(new Rect(Width * .5f - 8, Height * .5f - 17, 30, 35), "+", 24);
            ScaledGui.End();
        }

        static string State(TargetState state) =>
            state == TargetState.Normal ? "평소"
            : state == TargetState.Startled ? "놀람·정지"
            : "숨 찬 상태";

        // Before a round exists: what the setup is waiting for, and the start button.
        void DrawWaiting(HuntSession app, HuntRound round)
        {
            ScaledGui.Label(new Rect(28, 54, Width - 56, 60), app.SetupMessage ?? "준비 중", 18);
            GUI.enabled = round != null && round.CanStart && app.Rules.CanStartHunt(round);
            if (GUI.Button(new Rect(Width * .5f - 110, Height - 135, 220, 48), "게임 시작 [Enter]"))
                app.StartRound();
            GUI.enabled = true;
            ScaledGui.Label(
                new Rect(Width * .5f - 245, Height - 70, 490, 50),
                "WASD 이동 · 우클릭 시점 · Space 놀래키기 · F 빛\nE / 바닥 클릭 물건 등록 · Q 디버그 · R 새 판 준비",
                16
            );
        }

        void DrawCountdown(HuntSimulation sim, HuntRound round)
        {
            ScaledGui.Label(
                new Rect(28, 54, Width - 56, 40),
                $"굴 {sim.Navigation.Holes.Count}개 · 덫이 놓인 굴 {sim.TrapHole + 1}번을 확인해 주세요",
                21
            );
            ScaledGui.Panel(new Rect(Width * .5f - 150, 175, 300, 130));
            ScaledGui.Label(
                new Rect(Width * .5f - 125, 193, 250, 55),
                $"{Mathf.CeilToInt(round.Remaining)}초 후 시작",
                34
            );
            ScaledGui.Label(new Rect(Width * .5f - 125, 258, 250, 30), "이 동안 소리와 숨은 멈춰 있어요", 15);
        }

        void DrawResult(HuntSession app, HuntRound round)
        {
            var result = round.Result.Value;
            string progress = app.Rules.HuntResultText(round.RoundId);
            if (!string.IsNullOrEmpty(progress))
                ScaledGui.Label(new Rect(Width * .5f - 230, 100, 460, 45), progress, 20);
            ScaledGui.Label(new Rect(28, 54, Width - 56, 42), round.Message, 22);
            ScaledGui.Panel(new Rect(Width * .5f - 235, 150, 470, 350));
            ScaledGui.Label(
                new Rect(Width * .5f - 205, 177, 410, 55),
                result.Won ? "성공!" : "몰이 종료 · 다시 도전",
                32,
                result.Won ? Good : Lost
            );
            ScaledGui.Label(
                new Rect(Width * .5f - 205, 246, 410, 150),
                $"걸린 시간  {result.Seconds:F1}초\n놀래키기  {result.Stomps}회\n놓은 물건  {result.Objects}개\n사용한 빛  {result.Lights}회",
                23
            );
            GUI.enabled = app.Rules.CanStartHunt(round);
            string retryLabel = GUI.enabled
                ? (app.Rules.HuntRetryText ?? "새 판 준비 [R]")
                : (app.Rules.HuntRetryHint ?? app.Text.common.cannotStart);
            if (GUI.Button(new Rect(Width * .5f - 200, 425, 400, 45), retryLabel))
            {
                app.Restart();
                report.Invalidate();
            }
            GUI.enabled = true;
        }

        // The obstacle notice, the status line, the breath bar, the round's message, the "!" of a reaction and the safety note.
        void DrawStatus(HuntSession app, HuntSimulation sim, HuntRound round, bool debug)
        {
            if (obstacleNotice.Showing)
            {
                var notice = new Rect(Width * .5f - 245, 195, 490, 70);
                ScaledGui.Panel(notice);
                ScaledGui.Label(
                    new Rect(notice.x + 12, notice.y + 12, 466, 50),
                    sim.ObstacleFeedback,
                    23,
                    Color.yellow
                );
            }
            ScaledGui.Label(
                new Rect(28, 52, Width - 56, 28),
                $"{(debug ? State(sim.State) + " · " : "")}숨 {sim.Breath:P0} · 덫 굴 {sim.TrapHole + 1} · 빛 {round.LightsRemaining}회 · 물건 {sim.Navigation.Obstacles.Count}/{app.settings.ObstacleLimitForHoles(sim.Navigation.Holes.Count)} · {round.Elapsed:F1}초",
                18
            );
            var bar = new Rect(28, 87, 340, 15);
            GUI.Box(bar, GUIContent.none);
            Color previous = GUI.color;
            GUI.color = sim.Breath <= app.settings.exhaustedThreshold ? Tired : Good;
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * sim.Breath, bar.height), Texture2D.whiteTexture);
            GUI.color = Color.yellow;
            GUI.DrawTexture(
                new Rect(bar.x + bar.width * app.settings.exhaustedThreshold, bar.y - 2, 2, bar.height + 4),
                Texture2D.whiteTexture
            );
            GUI.color = previous;
            ScaledGui.Label(
                new Rect(390, 82, Width - 420, 28),
                round.Phase == RoundPhase.AwaitingLight ? $"빛 만회 남은 시간 {round.Remaining:F1}초" : round.Message,
                16
            );
            reactionFeedback.Observe(round.Events);
            if (reactionFeedback.Visible(sim.Elapsed) || sim.State == TargetState.Startled)
                ScaledGui.Label(
                    new Rect(Width * .5f - 30, ScaledGui.ReferenceHeight * .36f, 100, 65),
                    "!",
                    46,
                    reactionFeedback.Kind == RoundEventKind.LureAccepted && sim.State != TargetState.Startled
                        ? CozyGui.LeafDark
                        : CozyGui.AlertRed
                );
            if (sim.RecoveryCount > 0)
                ScaledGui.Label(
                    new Rect(Width - 400, 134, 380, 55),
                    $"경로 안전장치 발동 {sim.RecoveryCount}회\n{sim.ActiveSafety}",
                    18,
                    Color.yellow
                );
        }

        void DrawDebugPanel(HuntSession app, HuntSimulation sim)
        {
            ScaledGui.Panel(DebugPanel);
            ScaledGui.Label(new Rect(28, 142, 345, 398), report.Text(app, sim), 15);
            for (int i = 0; i < sim.Navigation.Holes.Count; i++)
            {
                var cam = app.desktopInput.playerCamera;
                Vector3 screen = cam.WorldToScreenPoint(app.Frame.ToWorld(sim.Navigation.Holes[i], .05f));
                if (screen.z > 0)
                    ScaledGui.Label(
                        new Rect(screen.x / Scale - 25, (Screen.height - screen.y) / Scale - 15, 90, 28),
                        $"{i + 1}{(i == sim.TrapHole ? " [덫]" : "")}",
                        17,
                        Color.white
                    );
            }
        }

        // The bottom panel: the last input, the counters and the buttons with their keys.
        void DrawControls(HuntSession app, HuntSimulation sim, HuntRound round, bool debug)
        {
            float top = BottomPanel.y;
            ScaledGui.Panel(BottomPanel);
            ScaledGui.Label(new Rect(28, top + 7, Width - 56, 24), app.LastInputLabel, 16);
            ScaledGui.Label(
                new Rect(28, top + 32, Width - 56, 24),
                debug
                    ? $"놀래키기 {round.Stomps}회 / 놀람 인정 {sim.ScareCount}회 · {sim.LastDecision}"
                    : $"놀래키기 {round.Stomps}회{(sim.ObstacleFeedback == null ? "" : " · " + sim.ObstacleFeedback)}",
                15
            );
            if (
                GUI.Button(
                    new Rect(28, top + 61, 175, 30),
                    app.boardView.DebugVisible ? "디버그 끄기 [Q]" : "디버그 켜기 [Q]"
                )
            )
                app.boardView.ToggleDebug();
            if (GUI.Button(new Rect(215, top + 61, 160, 30), "놀래키기 [Space]"))
                app.SubmitButton(HuntInputKind.Stomp);
            // Grey while unusable; lights up (gently pulsing yellow) only during the rescue window.
            bool lightReady = round.LightEnabled && app.Ready && !app.Sensors.FreezeGame;
            var lightRect = new Rect(387, top + 61, 160, 30);
            Color savedColor = GUI.color,
                savedBackground = GUI.backgroundColor,
                savedContent = GUI.contentColor;
            if (lightReady)
            {
                // Pulsing yellow frame behind the button: the dark button skin hides a plain background tint.
                GUI.color = CozyGui.Faded(LightPulse, .55f + .45f * Mathf.PingPong(Time.unscaledTime * 2, 1));
                GUI.DrawTexture(
                    new Rect(lightRect.x - 4, lightRect.y - 4, lightRect.width + 8, lightRect.height + 8),
                    Texture2D.whiteTexture
                );
                GUI.color = savedColor;
            }
            GUI.enabled = lightReady;
            GUI.backgroundColor = lightReady ? LightReadyFace : LightWaitingFace;
            GUI.contentColor = lightReady ? LightReadyInk : LightWaitingInk;
            if (
                GUI.Button(
                    lightRect,
                    lightReady ? $"빛 비추기! · {round.LightsRemaining}회" : $"빛 · {round.LightsRemaining}회"
                )
            )
                app.SubmitButton(HuntInputKind.FlashRequested);
            GUI.backgroundColor = savedBackground;
            GUI.contentColor = savedContent;
            GUI.enabled = true;
            GUI.enabled = round.Phase == RoundPhase.Playing && !app.Sensors.FreezeGame;
            if (GUI.Button(new Rect(560, top + 61, 190, 30), "물건 놓기 [E]"))
                app.SubmitButton(HuntInputKind.ObstacleRequested);
            GUI.enabled = true;
            ScaledGui.Label(new Rect(760, top + 61, Width - 788, 30), "중앙 + 아래 바닥에 배치", 15);
            if (app.desktopInput.PlacementHint != null)
                ScaledGui.Label(
                    new Rect(Width * .5f - 220, Height * .5f + 26, 440, 30),
                    app.desktopInput.PlacementHint,
                    18,
                    Color.yellow
                );
            ScaledGui.Label(
                new Rect(28, top + 98, Width - 56, 25),
                "WASD 이동 · 우클릭 시점 · E / 바닥 클릭 물건 등록 · 빛은 몰이 대상이 나왔을 때만 · R 새 판",
                15
            );
        }

        // While the target waits for the light: the box to aim into and how far the burrow is.
        void DrawAimBox(HuntSession app, HuntSimulation sim, HuntRound round)
        {
            Vector2 size = app.settings.flashCentralViewportSize;
            var box = new Rect(
                Width * (.5f - size.x * .5f),
                Height * (.5f - size.y * .5f),
                Width * size.x,
                Height * size.y
            );
            Color saved = GUI.color;
            GUI.color = round.CanHitLight(round.Player) ? Color.green : Color.yellow;
            GUI.DrawTexture(new Rect(box.x, box.y, box.width, 2), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(box.x, box.yMax - 2, box.width, 2), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(box.x, box.y, 2, box.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(box.xMax - 2, box.y, 2, box.height), Texture2D.whiteTexture);
            GUI.color = saved;
            var ground = sim.Navigation.Holes[sim.CurrentHole];
            float distance = Vector3.Distance(round.Player.Position, new Vector3(ground.x, 0, ground.y));
            string aim =
                round.CanHitLight(round.Player) ? "준비 완료 · F / 빛 버튼"
                : distance > app.settings.flashRange ? "더 가까이 이동해 주세요"
                : "나온 굴을 화면 중앙에 맞춰 주세요";
            ScaledGui.Label(
                new Rect(box.x, box.y - 55, box.width + 250, 52),
                $"{aim}\n굴까지 {distance:F2}m / {app.settings.flashRange:F1}m 이내 (높이 포함)",
                18
            );
        }

        /// <summary>
        /// PC test shown with the phone screens: a phone prepares a hunt by scanning the floor, which a PC has no
        /// camera for. This card stands in for those steps: it starts the round on the test floor.
        /// </summary>
        public static void DrawStart(HuntSession app)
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
            bool ready = round != null && round.CanStart && app.Rules.CanStartHunt(round);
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
    }
}
