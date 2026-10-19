using MoleHunt.Prototype.Core;
using MoleHunt.Shared;
using UnityEngine;

namespace MoleHunt.Prototype
{
    /// <summary>Landscape phone laboratory: counters continue after a game ends.</summary>
    public sealed class PhoneTestHud : MonoBehaviour
    {
        public PrototypeBootstrap app;
        public bool scanTab;
        readonly FloorScanPanel scanPanel = new FloorScanPanel();
        public bool torchTab = true;
        public bool depthTab = true;
        public bool hapticTab = true;
        readonly HapticTestPanel hapticPanel = new HapticTestPanel();
        readonly DepthTestPanel depthPanel = new DepthTestPanel();
        void DrawTorch()
        {
            var torch = app.Torch;
            DemoGui.Label(new Rect(30, 70, 422, 50), "AR 카메라가 움직이는 상태에서 시험하십시오.\n진단 버튼은 게임의 빛 횟수를 소비하지 않습니다.", 17);
            if (GUI.Button(new Rect(30, 132, 202, 44), "짧은 점등 시험")) torch.TestPulse(false);
            if (GUI.Button(new Rect(244, 132, 208, 44), "2초 점등 시험")) torch.TestPulse(true);
            if (GUI.Button(new Rect(30, 188, 202, 44), "즉시 끄기 / 재시도")) torch.Stop("사용자 소등");
            if (GUI.Button(new Rect(244, 188, 208, 44), "화면 번쩍임 시험")) torch.FlashScreen();
            if (GUI.Button(new Rect(30, 244, 422, 44), torch.ScreenOnly ? "현재 화면 효과만 · 실제 LED 시험으로 전환" : "현재 실제 LED 시험 · 화면 효과만으로 전환"))
            { torch.Stop("출력 방식 전환"); torch.ScreenOnly = !torch.ScreenOnly; }
            string permission = "PC 미리보기";
#if UNITY_ANDROID && !UNITY_EDITOR
            permission = UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera) ? "허용" : "미허용";
#endif
            DemoGui.Label(new Rect(30, 305, 422, 156),
                $"CAMERA 권한: {permission}\nAR 세션: {UnityEngine.XR.ARFoundation.ARSession.state}\n카메라 실행: {torch.CameraAvailable} · provider: {torch.ProviderSupported}\n현재 지원: {torch.TorchSupported} · 요청 {torch.Requested} / API {torch.Current}\n상태 {torch.Pulse.State}\n확인 지연: On {torch.Pulse.OnLatency:F3}s / Off {torch.Pulse.OffLatency:F3}s", 18);
            DemoGui.Label(new Rect(30, 464, 422, 74), torch.Pulse.Message, 18, Color.yellow);
            DemoGui.Label(new Rect(30, 540, 422, 42), "마지막 소등: " + torch.Pulse.LastOffReason, 16);
            if (GUI.Button(new Rect(30, 588, 422, 42), app.Sensors.FreezeGame ? "게임 진행 켜기" : "게임 정지 · 출력만 시험"))
            { app.Sensors.FreezeGame = !app.Sensors.FreezeGame; app.Inputs.Clear(); }
            DemoGui.Label(new Rect(30, 640, 422, 38), "API 상태와 실제 후면 LED를 함께 확인하십시오.", 16);
        }
        void OnGUI()
        {
            if (!app || !app.Sensors) return;
            if (GUI.Button(new Rect(Screen.width - 115, Screen.height - 32, 110, 28), "바닥 스캔")) scanTab = true;
            if (scanTab) { scanPanel.Draw(app, this); return; }
            if (hapticTab) { hapticPanel.Draw(app, this); return; }
            if (depthTab) { depthPanel.Draw(app, this); return; }
            float scale = Mathf.Min(Screen.width / 1000f, Screen.height / 700f);
            float width = Screen.width / scale;
            var input = app.Sensors; var detector = input.Detector;
            DemoGui.Begin(1000, 700);
            DemoGui.Panel(new Rect(16, 12, 452, 675));
            DemoGui.Label(new Rect(30, 22, 160, 35), "휴대폰 시험", 23, Color.cyan);
            if (GUI.Button(new Rect(194, 22, 96, 36), "진동 시험")) hapticTab = true;
            if (GUI.Button(new Rect(300, 22, 152, 36), torchTab ? "입력 시험 보기" : "깊이 시험 보기"))
            { if (torchTab) torchTab = false; else depthTab = true; }
            if (torchTab) DrawTorch();
            else
            {
            DemoGui.Label(new Rect(30, 65, 425, 47), "폰을 가볍게 잡으십시오. 먼저 1초간 조용히.\n입력 방식·민감도 변경 시 횟수가 초기화됩니다.", 17);
            if (GUI.Button(new Rect(30, 118, 202, 40), input.Mode == StompInputMode.VoiceCall ? "● 음성 키워드" : "음성 키워드"))
                input.Configure(StompInputMode.VoiceCall, input.Sensitivity, input.RequiredImpacts);
            if (GUI.Button(new Rect(244, 118, 208, 40), input.Mode == StompInputMode.BackDoubleTap ? "● 뒷면 톡톡" : "뒷면 톡톡"))
                input.Configure(StompInputMode.BackDoubleTap, input.Sensitivity, input.RequiredImpacts);
            DemoGui.Label(new Rect(30, 167, 425, 30), $"민감도 {input.Sensitivity:F2} · 높을수록 쉽게 인정", 18);
            if (GUI.Button(new Rect(30, 203, 90, 36), "− 0.25")) input.Configure(input.Mode, input.Sensitivity - .25f, input.RequiredImpacts);
            if (GUI.Button(new Rect(132, 203, 90, 36), "+ 0.25")) input.Configure(input.Mode, input.Sensitivity + .25f, input.RequiredImpacts);
            if (GUI.Button(new Rect(234, 203, 218, 36), $"발 구르기 {input.RequiredImpacts}번 조건"))
                input.Configure(input.Mode, input.Sensitivity, input.RequiredImpacts == 1 ? 2 : 1);
            if (GUI.Button(new Rect(30, 249, 202, 40), input.Running ? "센서 중지" : "센서 시작 / 재시도"))
            { if (input.Running) input.StopSensors(); else input.StartSensors(); }
            if (GUI.Button(new Rect(244, 249, 208, 40), "시험 횟수 초기화")) input.ResetTrial();
            DemoGui.Label(new Rect(30, 300, 425, 44), input.Status, 17);
            DemoGui.Label(new Rect(30, 347, 425, 136),
                input.Mode == StompInputMode.VoiceCall
                ? $"키워드 “{input.Keyword.Keyword}” · {(input.SpeechOnDevice ? "기기 내 인식" : "시스템 인식")}\n들은 말: {input.Keyword.LastHeard}\n인정 {input.Keyword.Events}회 / 게임 전달 {input.Delivered}회"
                : $"마이크 RMS {detector.Rms:F4} / 주변 {detector.Ambient:F4}\n인정 기준 {detector.Threshold:F4} · 흔들림 {detector.Motion:F3} g (평소 {detector.MotionBaseline:F3})\n충격음 {detector.MicImpacts}회 / 톡 {detector.BackImpacts}회\n센서 인정 {input.Accepted}회 / 게임 전달 {input.Delivered}회\n{detector.Decision}", 19);
            DemoGui.Label(new Rect(30, 490, 425, 47), input.Delivery, 16);
            if (GUI.Button(new Rect(30, 548, 422, 43), input.FreezeGame ? "게임 진행 켜기 (현재 센서만 시험)" : "게임 정지 · 센서만 시험"))
            { input.FreezeGame = !input.FreezeGame; app.Inputs.Clear(); }
            // Last judgement with its sound/motion values; the full history is in the device log ([Stomp]).
            DemoGui.Label(new Rect(30, 598, 425, 80), input.Records.Count == 0
                ? "마이크 소리는 파일로 저장하지 않습니다.\n발 구르기는 소리 + 휴대폰 흔들림이 함께 있어야 인정합니다.\n뒷면 톡톡은 항상 두 번, 0.5초 이내입니다."
                : "최근 판정: " + input.Records[input.Records.Count - 1], 13);
            }

            float x = 485, w = width - x - 16;
            DemoGui.Panel(new Rect(x, 12, w, 115));
            DemoGui.Label(new Rect(x + 12, 21, w - 24, 32), "AR 위치 시험 · 실제 관측 게임판", 21, Color.yellow);
            DemoGui.Label(new Rect(x + 12, 60, w - 24, 60),
                $"바닥 스캔 화면에서 면적을 준비하십시오.\n추적: {(app.arInput.Tracking ? "정상" : "대기/끊김")} · {app.arInput.Status}", 16);
            if (!app.arInput.BoardPlaced)
            {
                GUI.enabled = app.arInput.HasSurface && !app.arInput.Placing;
                if (GUI.Button(new Rect(x + 12, 140, w - 24, 50), "화면 중앙 바닥에 기준점 배치")) app.arInput.PlaceBoard();
                GUI.enabled = true;
            }
            else
            {
                if (GUI.Button(new Rect(x + 12, 140, w - 24, 45), app.boardView.DebugVisible ? "굴·경로 표시 끄기" : "굴·경로 표시 켜기")) app.ToggleDebug();
                var round = app.Round;
                if (round != null)
                {
                    if (round.Phase == RoundPhase.Ready)
                    { if (GUI.Button(new Rect(x + 12, 195, w - 24, 45), "굴 표시 / 한 판 시작")) app.StartRound(); }
                    else if (round.Finished)
                    { if (GUI.Button(new Rect(x + 12, 195, w - 24, 45), "새 판 준비")) app.Restart(); }
                    DemoGui.Label(new Rect(x + 12, 250, w - 24, 75),
                        $"{round.Message}\n숨 {app.Simulation?.Breath ?? 1:P0} · 놀람 {app.Simulation?.ScareCount ?? 0}회", 19);
                    if (app.Simulation != null && app.Simulation.State == MoleState.Startled)
                        DemoGui.Label(new Rect(width * .5f - 15, 128, 50, 60), "!", 42, Color.yellow);
                    if (round.Result.HasValue)
                    {
                        var result = round.Result.Value;
                        DemoGui.Label(new Rect(x + 12, 390, w - 24, 90),
                            $"{(result.Won ? "성공" : "실패")} · {result.Seconds:F1}초\n발 구르기 {result.Stomps}회 · 물건 {result.Objects}개 · 빛 {result.Lights}회", 19);
                    }
                    GUI.enabled = round.LightEnabled && !input.FreezeGame;
                    if (GUI.Button(new Rect(width - 196, 530, 168, 48), $"빛 사용 · {round.LightsRemaining}회")) app.SubmitButton(PrototypeInputKind.FlashRequested);
                    GUI.enabled = true;
                }
            }
            DemoGui.Panel(new Rect(x, 595, w, 92));
            DemoGui.Label(new Rect(x + 12, 607, w - 24, 74), "위치 시험: 게임은 정지하고 굴 표시를 켜십시오.\n굴 옆 바닥에 기준을 정한 뒤 옆 방에 다녀오십시오.\n추적이 돌아왔을 때 표시가 얼마나 어긋났는지 확인하십시오.", 17);
            DemoGui.Label(new Rect(width * .5f - 10, 330, 30, 40), "+", 24);
            if (app.Round != null && app.Round.Phase == RoundPhase.AwaitingLight)
            {
                var size = app.settings.flashCentralViewportSize;
                var box = new Rect(width * (.5f - size.x * .5f), 700 * (.5f - size.y * .5f), width * size.x, 700 * size.y);
                Color previous = GUI.color; GUI.color = app.Round.CanHitLight(app.Round.Player) ? Color.green : Color.yellow;
                GUI.DrawTexture(new Rect(box.x, box.y, box.width, 2), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(box.x, box.yMax - 2, box.width, 2), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(box.x, box.y, 2, box.height), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(box.xMax - 2, box.y, 2, box.height), Texture2D.whiteTexture);
                GUI.color = previous;
            }
            if (app.Torch.ScreenAlpha > 0)
            { Color previous = GUI.color; GUI.color = new Color(1, 1, .8f, app.Torch.ScreenAlpha); GUI.DrawTexture(new Rect(0, 0, width, 700), Texture2D.whiteTexture); GUI.color = previous; }
            DemoGui.End();
        }
    }
}
