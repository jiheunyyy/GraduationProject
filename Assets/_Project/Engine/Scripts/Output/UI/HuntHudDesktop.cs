using System.Collections.Generic;
using System.Text;
using ArHunt;
using ArHunt.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ArHunt
{
    /// <summary>The developer overlay on a PC: status, debug text and the buttons with their keys, in the 1000x700 space of ScaledGui.</summary>
    public sealed partial class HuntHud
    {
        static string Hole(int h) => h < 0 ? "없음" : (h + 1).ToString();

        static string State(TargetState state) =>
            state == TargetState.Normal ? "평소"
            : state == TargetState.Startled ? "놀람·정지"
            : "숨 찬 상태";

        static string Cause(ExhaustionCause cause) =>
            cause == ExhaustionCause.None ? "없음"
            : cause == ExhaustionCause.Natural ? "자연 감소"
            : "놀람";

        void RefreshDebug(HuntSimulation sim)
        {
            var paths = sim.DebugPaths();
            var text = new StringBuilder();
            var p = sim.Motion.Position;
            int cellIndex = bootstrap.Grid.Index(p);
            string rgb =
                cellIndex >= 0 && bootstrap.Grid[cellIndex].Observed
                    ? FloorMaterials.Rgb(bootstrap.Grid[cellIndex].Color)
                    : "미관측";
            text.AppendLine($"위치 ({p.x:F2}, {p.y:F2})m · 재질 {bootstrap.Grid.MaterialAt(p)} · 칸 {rgb}");
            string materialSource =
                cellIndex < 0 ? "미관측 · 소리용 기본 재질"
                : bootstrap.Grid[cellIndex].Source == MaterialSource.Unknown ? "색 미확정 · 소리용 기본 재질"
                : bootstrap.Grid[cellIndex].Source == MaterialSource.Interpolated ? "주변 칸에서 보간"
                : "직접 색 판정";
            text.AppendLine($"재질 근거: {materialSource}");
            // Why scanned cells have no colour: counted over the scan this field was made from.
            var collected = bootstrap.FloorScanner ? bootstrap.FloorScanner.Collected : null;
            if (collected != null)
            {
                var votes = collected.VoteSummary();
                int all = 0;
                foreach (int n in votes)
                    all += n;
                if (all > 0)
                    text.AppendLine(
                        $"바닥 색: 확정 {votes[(int)VoteOutcome.Decided]}/{all}칸 · 유보 = 못 읽음 {votes[(int)VoteOutcome.NoVote]}, 표 부족 {votes[(int)VoteOutcome.FewVotes]}, 확신 부족 {votes[(int)VoteOutcome.Weak]}, 엇갈림 {votes[(int)VoteOutcome.Split]}"
                    );
            }
            text.AppendLine(
                $"목적지 {Hole(sim.Destination)} · 현재/직전 {Hole(sim.CurrentHole)}/{Hole(sim.PreviousHole)}"
            );
            text.AppendLine($"숨 참 원인: {Cause(sim.Cause)}");
            text.AppendLine(
                $"거리 {Vector2.Distance(sim.Player.Ground, p):F2}m / 놀래키기 {bootstrap.settings.stompRange:F1}m"
            );
            text.AppendLine(
                $"공간화 DSP {(bootstrap.audioOutput.SpatializerAttached ? "연결" : "대기/미연결")} · 거리 음량 {bootstrap.audioOutput.DistanceGain:P0}"
            );
            text.AppendLine($"진동 {bootstrap.Haptics.CurrentStrength:P0} (거리 음량 기준)");
            text.AppendLine(
                $"등록용 Raw: {bootstrap.Depth.RawDepthStatus} · 유효 {bootstrap.Depth.Reliable}/{bootstrap.Depth.Sampled}"
            );
            text.AppendLine($"가림용 깊이: {bootstrap.Depth.OcclusionDepthStatus}");
            if (bootstrap.HandForeground)
                text.AppendLine($"손 전경: {bootstrap.HandForeground.Status}");
            text.AppendLine(
                $"음성 시작→인식 {bootstrap.Sensors.RecognitionSeconds:F2}s · 인식 전달→게임 {bootstrap.Sensors.GameResponseMilliseconds:F0}ms (-1: 측정 없음)"
            );
            // Stomps after surfacing never reach the simulation, so the round phase explains them.
            string sound =
                bootstrap.Round.Phase != RoundPhase.Playing && bootstrap.Round.Stomps > 0
                    ? "놀래키기 무시: 몰이 대상이 굴 밖에 있음"
                    : sim.LastSoundResult ?? "아직 소리 없음";
            text.AppendLine(sound);
            text.AppendLine("각 굴까지 경로 거리 (정상 회피 기준)");
            for (int i = 0; i < sim.Navigation.Holes.Count; i++)
            {
                HuntPath path = null;
                foreach (var candidate in paths)
                    if (candidate.Hole == i)
                        path = candidate;
                text.AppendLine(
                    $"  굴 {i + 1}{(i == sim.TrapHole ? " [덫]" : "")} : {(path == null ? "막힘" : path.Length.ToString("F2") + "m")}"
                );
            }
            text.AppendLine($"지금 놀라면 → 굴 {Hole(sim.PreviewScare(sim.Player.Ground)?.Hole ?? -1)}");
            text.AppendLine(
                $"지금 숨 참 → 자연 {Hole(sim.PreviewExhausted(false)?.Hole ?? -1)} / 놀람 {Hole(sim.PreviewExhausted(true)?.Hole ?? -1)}"
            );
            bool trapPath = false;
            foreach (var path in paths)
                if (path.Hole == sim.TrapHole)
                    trapPath = true;
            text.AppendLine($"덫 경로: {(trapPath ? "연결" : "없음")} · 안전장치 {sim.RecoveryCount}회");
            text.AppendLine($"현재 경로 회피: {sim.ActiveSafety}");
            if (sim.RecoveryLog.Count > 0)
                text.AppendLine(sim.RecoveryLog[sim.RecoveryLog.Count - 1]);
            text.AppendLine($"게임판 {bootstrap.Grid.PlayableCellCount}칸 / 이동 {bootstrap.Grid.WalkableCount}칸");
            text.Append(
                "테두리: 초록 관측 / 파랑 이동만 / 회색 제외\n칸 중심: 파랑 물 / 주황갈색 나무 / 초록 풀\n진갈색 흙 / 노랑 모래 / 회색 돌\n진한 중심: 실측 / 연한 중심: 보간 / 빈 중심: 미확정"
            );
            debugText = text.ToString();
        }

        // Before a round exists: what the setup is waiting for, and the start button.
        void DrawDesktopWaiting(HuntSession app, HuntRound round)
        {
            ScaledGui.Label(new Rect(28, 54, Width - 56, 60), app.SetupMessage ?? "준비 중", 18);
            GUI.enabled = round != null && round.CanStart && (app.CanStartHunt?.Invoke(round) ?? true);
            if (GUI.Button(new Rect(Width * .5f - 110, Height - 135, 220, 48), "게임 시작 [Enter]"))
                app.StartRound();
            GUI.enabled = true;
            ScaledGui.Label(
                new Rect(Width * .5f - 245, Height - 70, 490, 50),
                "WASD 이동 · 우클릭 시점 · Space 놀래키기 · F 빛\nE / 바닥 클릭 물건 등록 · Q 디버그 · R 새 판 준비",
                16
            );
        }

        void DrawDesktopCountdown(HuntSimulation sim, HuntRound round)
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

        void DrawDesktopResult(HuntSession app, HuntRound round)
        {
            var result = round.Result.Value;
            string progress = bootstrap.HuntResultText?.Invoke(round.RoundId);
            if (!string.IsNullOrEmpty(progress))
                ScaledGui.Label(new Rect(Width * .5f - 230, 100, 460, 45), progress, 20);
            ScaledGui.Label(new Rect(28, 54, Width - 56, 42), round.Message, 22);
            ScaledGui.Panel(new Rect(Width * .5f - 235, 150, 470, 350));
            ScaledGui.Label(
                new Rect(Width * .5f - 205, 177, 410, 55),
                result.Won ? "성공!" : "몰이 종료 · 다시 도전",
                32,
                result.Won ? new Color(.3f, .95f, .8f) : new Color(1, .65f, .4f)
            );
            ScaledGui.Label(
                new Rect(Width * .5f - 205, 246, 410, 150),
                $"걸린 시간  {result.Seconds:F1}초\n놀래키기  {result.Stomps}회\n놓은 물건  {result.Objects}개\n사용한 빛  {result.Lights}회",
                23
            );
            GUI.enabled = app.CanStartHunt?.Invoke(round) ?? true;
            string retryLabel = GUI.enabled
                ? (app.HuntRetryText?.Invoke() ?? "새 판 준비 [R]")
                : (app.HuntRetryHint?.Invoke() ?? "지금은 시작할 수 없어요");
            if (GUI.Button(new Rect(Width * .5f - 200, 425, 400, 45), retryLabel))
            {
                app.Restart();
                refreshAt = 0;
            }
            GUI.enabled = true;
        }

        void TrackObstacleFeedback(HuntSimulation sim)
        {
            if (feedbackSimulation != sim)
            {
                feedbackSimulation = sim;
                feedbackDecision = 0;
                feedbackUntil = 0;
            }
            if (feedbackDecision != sim.ObstacleDecisions)
            {
                feedbackDecision = sim.ObstacleDecisions;
                feedbackUntil = Time.unscaledTime + 3;
            }
        }

        // The obstacle notice, the status line, the breath bar, the round's message, the "!" of a reaction and the safety note.
        void DrawDesktopStatus(HuntSession app, HuntSimulation sim, HuntRound round, bool debug)
        {
            if (Time.unscaledTime < feedbackUntil)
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
            GUI.color =
                sim.Breath <= app.settings.exhaustedThreshold ? new Color(1, .5f, .2f) : new Color(.3f, .95f, .8f);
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

        void DrawDesktopDebugPanel(HuntSession app, HuntSimulation sim)
        {
            if (Time.unscaledTime >= refreshAt || debugText == null)
            {
                RefreshDebug(sim);
                refreshAt = Time.unscaledTime + Mathf.Max(.05f, app.settings.debugRefreshSeconds);
            }
            ScaledGui.Panel(DebugPanel);
            ScaledGui.Label(new Rect(28, 142, 345, 398), debugText, 15);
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
        void DrawDesktopControls(HuntSession app, HuntSimulation sim, HuntRound round, bool debug)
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
                app.ToggleDebug();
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
                GUI.color = new Color(1, .82f, .15f, .55f + .45f * Mathf.PingPong(Time.unscaledTime * 2, 1));
                GUI.DrawTexture(
                    new Rect(lightRect.x - 4, lightRect.y - 4, lightRect.width + 8, lightRect.height + 8),
                    Texture2D.whiteTexture
                );
                GUI.color = savedColor;
            }
            GUI.enabled = lightReady;
            GUI.backgroundColor = lightReady ? new Color(1, .85f, .3f) : new Color(.4f, .4f, .4f);
            GUI.contentColor = lightReady ? new Color(1, .92f, .4f) : new Color(.6f, .6f, .6f);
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
        void DrawDesktopAimBox(HuntSession app, HuntSimulation sim, HuntRound round)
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
    }
}
