using ArHunt;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>Landscape phone laboratory: counters continue after a game ends.</summary>
    public sealed class PhoneTestHud : MonoBehaviour
    {
        public HuntSession app;
        public bool scanTab;
        readonly FloorScanPanel scanPanel = new FloorScanPanel();
        public bool torchTab = true;
        public bool depthTab = true;
        public bool hapticTab = true;
        public bool lightingTab;
        readonly HapticTestPanel hapticPanel = new HapticTestPanel();
        readonly DepthTestPanel depthPanel = new DepthTestPanel();
        readonly LightingDebugPanel lightingPanel = new LightingDebugPanel();
        public LightingDebugPanel Lighting => lightingPanel;

        public void RecordFloorProbe(ArFloorScanner scan)
        {
            if (!Lighting.Log.Recording)
                return;
            Color.RGBToHSV(scan.ProbeCorrected, out float h, out float sat, out float v);
            var cell = scan.Collected.TopVotes(scan.ProbeKey);
            var raw = scan.ProbeColor;
            var corrected = scan.ProbeCorrected;
            Lighting.Log.Write(
                scan.GrayWorldEnabled,
                scan.Brightness.Level.ToString(),
                raw.r,
                raw.g,
                raw.b,
                corrected.r,
                corrected.g,
                corrected.b,
                h * 360,
                sat,
                v,
                scan.ProbeVerdict.Material?.ToString() ?? "Unknown",
                scan.ProbeVerdict.Confidence,
                scan.ProbeLegacy.ToString(),
                cell.first?.ToString() ?? "",
                cell.firstShare,
                "",
                "",
                "",
                "",
                0,
                $"votes={cell.votes}"
            );
        }

        void OnDestroy()
        {
            if (app && app.FloorScanner)
                app.FloorScanner.ProbeObserved -= RecordFloorProbe;
        }

        void DrawTorch()
        {
            var torch = app.Torch;
            ScaledGui.Label(
                new Rect(30, 70, 422, 50),
                "AR 카메라가 움직이는 상태에서 시험해 주세요.\n진단 버튼은 게임의 빛 횟수를 소비하지 않아요.",
                17
            );
            if (GUI.Button(new Rect(30, 132, 202, 44), "짧은 점등 시험"))
                torch.TestPulse(false);
            if (GUI.Button(new Rect(244, 132, 208, 44), "2초 점등 시험"))
                torch.TestPulse(true);
            if (GUI.Button(new Rect(30, 188, 202, 44), "즉시 끄기 / 재시도"))
                torch.Stop("사용자 소등");
            if (GUI.Button(new Rect(244, 188, 208, 44), "화면 번쩍임 시험"))
                torch.FlashScreen();
            if (
                GUI.Button(
                    new Rect(30, 244, 422, 44),
                    torch.ScreenOnly
                        ? "현재 화면 효과만 · 실제 LED 시험으로 전환"
                        : "현재 실제 LED 시험 · 화면 효과만으로 전환"
                )
            )
            {
                torch.Stop("출력 방식 전환");
                torch.ScreenOnly = !torch.ScreenOnly;
            }
            string permission = "PC 미리보기";
#if UNITY_ANDROID && !UNITY_EDITOR
            permission = UnityEngine.Android.Permission.HasUserAuthorizedPermission(
                UnityEngine.Android.Permission.Camera
            )
                ? "허용"
                : "미허용";
#endif
            ScaledGui.Label(
                new Rect(30, 305, 422, 156),
                $"CAMERA 권한: {permission}\nAR 세션: {UnityEngine.XR.ARFoundation.ARSession.state}\n카메라 실행: {torch.CameraAvailable} · provider: {torch.ProviderSupported}\n현재 지원: {torch.TorchSupported} · 요청 {torch.Requested} / API {torch.Current}\n상태 {torch.Pulse.State}\n확인 지연: On {torch.Pulse.OnLatency:F3}s / Off {torch.Pulse.OffLatency:F3}s",
                18
            );
            ScaledGui.Label(new Rect(30, 464, 422, 74), torch.Pulse.Message, 18, Color.yellow);
            ScaledGui.Label(new Rect(30, 540, 422, 42), "마지막 소등: " + torch.Pulse.LastOffReason, 16);
            if (
                GUI.Button(
                    new Rect(30, 588, 422, 42),
                    app.Sensors.FreezeGame ? "게임 진행 켜기" : "게임 정지 · 출력만 시험"
                )
            )
            {
                app.ToggleDiagnosticGameplay();
            }
            ScaledGui.Label(new Rect(30, 640, 422, 38), "API 상태와 실제 후면 LED를 함께 확인해 주세요.", 16);
        }

        void OnGUI()
        {
            if (!app || !app.Sensors)
                return;
            if (GUI.Button(new Rect(Screen.width - 115, Screen.height - 32, 110, 28), "바닥 스캔"))
            {
                scanTab = true;
                lightingTab = false;
            }
            if (GUI.Button(new Rect(Screen.width - 235, Screen.height - 32, 110, 28), "조명·색 진단"))
            {
                lightingTab = true;
                scanTab = false;
            }
            if (lightingTab)
            {
                lightingPanel.Draw(app, this);
                return;
            }
            if (scanTab)
            {
                scanPanel.Draw(app, this);
                return;
            }
            if (hapticTab)
            {
                hapticPanel.Draw(app, this);
                return;
            }
            if (depthTab)
            {
                depthPanel.Draw(app, this);
                return;
            }
            float scale = ScaledGui.Scale;
            float width = Screen.width / scale;
            var input = app.Sensors;
            ScaledGui.Begin();
            ScaledGui.Panel(new Rect(16, 12, 452, 675));
            ScaledGui.Label(new Rect(30, 22, 160, 35), "휴대폰 시험", 23, Color.cyan);
            if (GUI.Button(new Rect(194, 22, 96, 36), "진동 시험"))
                hapticTab = true;
            if (GUI.Button(new Rect(300, 22, 152, 36), torchTab ? "입력 시험 보기" : "깊이 시험 보기"))
            {
                if (torchTab)
                    torchTab = false;
                else
                    depthTab = true;
            }
            if (torchTab)
                DrawTorch();
            else
            {
                ScaledGui.Label(
                    new Rect(30, 65, 425, 47),
                    "등록한 단어를 말해 음성 인식을 시험해요.\n소리는 파일로 저장하지 않아요.",
                    17
                );
                if (
                    GUI.Button(new Rect(30, 249, 202, 40), input.Running ? "음성 인식 중지" : "음성 인식 시작 / 재시도")
                )
                {
                    if (input.Running)
                        input.StopSensors();
                    else
                        input.StartSensors();
                }
                if (GUI.Button(new Rect(244, 249, 208, 40), "시험 횟수 초기화"))
                    input.ResetTrial();
                ScaledGui.Label(new Rect(30, 300, 425, 44), input.Status, 17);
                ScaledGui.Label(
                    new Rect(30, 347, 425, 136),
                    $"키워드 “{input.Keyword.Keyword}” · {(input.SpeechOnDevice ? "기기 내 인식" : "시스템 인식")}\n들은 말: {input.Keyword.LastHeard}\n인정 {input.Keyword.Events}회 / 게임 전달 {input.Delivered}회",
                    19
                );
                ScaledGui.Label(new Rect(30, 490, 425, 47), input.Delivery, 16);
                if (
                    GUI.Button(
                        new Rect(30, 548, 422, 43),
                        input.FreezeGame ? "게임 진행 켜기 (현재 센서만 시험)" : "게임 정지 · 센서만 시험"
                    )
                )
                {
                    app.ToggleDiagnosticGameplay();
                }
            }

            float x = 485,
                w = width - x - 16;
            ScaledGui.Panel(new Rect(x, 12, w, 115));
            ScaledGui.Label(new Rect(x + 12, 21, w - 24, 32), "AR 위치 시험 · 실제 관측 게임판", 21, Color.yellow);
            ScaledGui.Label(
                new Rect(x + 12, 60, w - 24, 60),
                $"바닥 스캔 화면에서 면적을 준비해 주세요.\n추적: {(app.arInput.Tracking ? "정상" : "대기/끊김")} · {app.arInput.Status}",
                16
            );
            if (!app.arInput.BoardPlaced)
            {
                GUI.enabled = app.arInput.HasSurface && !app.arInput.Placing;
                if (GUI.Button(new Rect(x + 12, 140, w - 24, 50), "화면 중앙 바닥에 기준점 배치"))
                    app.arInput.PlaceBoard();
                GUI.enabled = true;
            }
            else
            {
                if (
                    GUI.Button(
                        new Rect(x + 12, 140, w - 24, 45),
                        app.BoardView.DebugVisible ? "굴·경로 표시 끄기" : "굴·경로 표시 켜기"
                    )
                )
                    app.BoardView.ToggleDebug();
                var round = app.Round;
                if (round != null)
                {
                    var roundButton = new Rect(x + 12, 195, w - 24, 45);
                    if (round.Phase == RoundPhase.Ready)
                    {
                        if (GUI.Button(roundButton, "굴 표시 / 한 판 시작"))
                            app.StartRound();
                    }
                    else if (round.Finished)
                    {
                        if (GUI.Button(roundButton, "새 판 준비"))
                            app.Restart();
                    }
                    ScaledGui.Label(
                        new Rect(x + 12, 250, w - 24, 75),
                        $"{round.Message}\n숨 {app.Simulation?.Breath ?? 1:P0} · 놀람 {app.Simulation?.ScareCount ?? 0}회",
                        19
                    );
                    if (app.Simulation != null && app.Simulation.State == TargetState.Startled)
                        ScaledGui.Label(new Rect(width * .5f - 15, 128, 50, 60), "!", 42, Color.yellow);
                    if (round.Result.HasValue)
                    {
                        var result = round.Result.Value;
                        ScaledGui.Label(
                            new Rect(x + 12, 390, w - 24, 90),
                            $"{(result.Won ? "성공" : "실패")} · {result.Seconds:F1}초\n놀래키기 {result.Stomps}회 · 물건 {result.Objects}개 · 빛 {result.Lights}회",
                            19
                        );
                    }
                    GUI.enabled = round.LightEnabled && !input.FreezeGame;
                    if (GUI.Button(new Rect(width - 196, 530, 168, 48), $"빛 사용 · {round.LightsRemaining}회"))
                        app.SubmitButton(HuntInputKind.FlashRequested);
                    GUI.enabled = true;
                }
            }
            ScaledGui.Panel(new Rect(x, 595, w, 92));
            ScaledGui.Label(
                new Rect(x + 12, 607, w - 24, 74),
                "위치 시험: 게임은 정지하고 굴 표시를 켜 주세요.\n굴 옆 바닥에 기준을 정한 뒤 옆 방에 다녀와 주세요.\n추적이 돌아왔을 때 표시가 얼마나 어긋났는지 확인해 주세요.",
                17
            );
            ScaledGui.Label(new Rect(width * .5f - 10, 330, 30, 40), "+", 24);
            if (app.Round != null && app.Round.Phase == RoundPhase.AwaitingLight)
            {
                var size = app.settings.flashCentralViewportSize;
                var box = new Rect(
                    width * (.5f - size.x * .5f),
                    ScaledGui.ReferenceHeight * (.5f - size.y * .5f),
                    width * size.x,
                    ScaledGui.ReferenceHeight * size.y
                );
                Color previous = GUI.color;
                GUI.color = app.Round.CanHitLight(app.Round.Player) ? Color.green : Color.yellow;
                GUI.DrawTexture(new Rect(box.x, box.y, box.width, 2), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(box.x, box.yMax - 2, box.width, 2), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(box.x, box.y, 2, box.height), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(box.xMax - 2, box.y, 2, box.height), Texture2D.whiteTexture);
                GUI.color = previous;
            }
            if (app.Torch.ScreenAlpha > 0)
            {
                Color previous = GUI.color;
                GUI.color = CozyGui.Faded(CozyGui.Shades.TestTorchFlash, app.Torch.ScreenAlpha);
                GUI.DrawTexture(new Rect(0, 0, width, ScaledGui.ReferenceHeight), Texture2D.whiteTexture);
                GUI.color = previous;
            }
            ScaledGui.End();
        }
    }
}
