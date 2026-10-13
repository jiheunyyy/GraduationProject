using System.Text;
using MoleHunt.Prototype.Core;
using MoleHunt.Shared;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MoleHunt.Prototype
{
    public sealed class PrototypeHud : MonoBehaviour
    {
        public PrototypeBootstrap bootstrap;
        float Scale => Mathf.Max(.1f, Mathf.Min(Screen.width / 1000f, Screen.height / 700f));
        float Width => Screen.width / Scale;
        float Height => Screen.height / Scale;
        Rect TopPanel => new Rect(16, 12, Width - 32, 112);
        Rect BottomPanel => new Rect(16, Height - 142, Width - 32, 130);
        Rect DebugPanel => new Rect(16, 134, 365, 374);
        float refreshAt;
        string debugText;
        public bool PointerOverPanel
        {
            get
            {
                if (Cursor.lockState == CursorLockMode.Locked || Mouse.current == null) return false;
                if (bootstrap.Round == null || bootstrap.Round.Phase == RoundPhase.Ready || bootstrap.Round.Finished) return true;
                Vector2 mouse = Mouse.current.position.ReadValue();
                var point = new Vector2(mouse.x / Scale, (Screen.height - mouse.y) / Scale);
                return TopPanel.Contains(point) || BottomPanel.Contains(point)
                    || bootstrap.boardView.DebugVisible && DebugPanel.Contains(point);
            }
        }
        static string Hole(int h) => h < 0 ? "없음" : (h + 1).ToString();
        static string State(MoleState state) => state == MoleState.Normal ? "평소" : state == MoleState.Startled ? "놀람·정지" : "숨 찬 상태";
        static string Cause(ExhaustionCause cause) => cause == ExhaustionCause.None ? "없음" : cause == ExhaustionCause.Natural ? "자연 감소" : "놀람";

        void RefreshDebug(HuntSimulation sim)
        {
            var paths = sim.DebugPaths();
            var text = new StringBuilder(); var p = sim.Motion.Position;
            text.AppendLine($"위치 ({p.x:F2}, {p.y:F2})m · 재질 흙");
            text.AppendLine($"목적지 {Hole(sim.Destination)} · 현재/직전 {Hole(sim.CurrentHole)}/{Hole(sim.PreviousHole)}");
            text.AppendLine($"숨 참 원인: {Cause(sim.Cause)}");
            text.AppendLine($"거리 {Vector2.Distance(sim.Player.Ground, p):F2}m / 발 구르기 {bootstrap.settings.stompRange:F1}m");
            text.AppendLine("각 굴까지 경로 거리 (정상 회피 기준)");
            for (int i = 0; i < sim.Navigation.Holes.Count; i++)
            {
                HuntPath path = null; foreach (var candidate in paths) if (candidate.Hole == i) path = candidate;
                text.AppendLine($"  굴 {i + 1}{(i == sim.TrapHole ? " [덫]" : "")} : {(path == null ? "막힘" : path.Length.ToString("F2") + "m")}");
            }
            text.AppendLine($"지금 놀라면 → 굴 {Hole(sim.PreviewScare(sim.Player.Ground)?.Hole ?? -1)}");
            text.AppendLine($"지금 숨 참 → 자연 {Hole(sim.PreviewExhausted(false)?.Hole ?? -1)} / 놀람 {Hole(sim.PreviewExhausted(true)?.Hole ?? -1)}");
            bool trapPath = false; foreach (var path in paths) if (path.Hole == sim.TrapHole) trapPath = true;
            text.AppendLine($"덫 경로: {(trapPath ? "연결" : "없음")} · 안전장치 {sim.RecoveryCount}회");
            text.AppendLine($"현재 경로 회피: {sim.ActiveSafety}");
            if (sim.RecoveryLog.Count > 0) text.AppendLine(sim.RecoveryLog[sim.RecoveryLog.Count - 1]);
            text.AppendLine($"관측 {bootstrap.Grid.ObservedCount}칸 / 이동 {bootstrap.Grid.WalkableCount}칸");
            text.Append("초록: 관측 · 파랑: 이동만 · 회색: 제외"); debugText = text.ToString();
        }
        void OnGUI()
        {
            var app = bootstrap; if (!app) return;
            DemoGui.Begin(1000, 700); DemoGui.Panel(TopPanel);
            var sim = app.Simulation;
            var round = app.Round;
            DemoGui.Label(new Rect(28, 18, 670, 30), "소리로 찾는 두더지 · 한 판 플레이", 23, new Color(.3f, .95f, .8f));
            if (sim == null)
            {
                DemoGui.Label(new Rect(28, 54, Width - 56, 60), app.SetupMessage ?? "준비 중", 18);
                DemoGui.Panel(new Rect(Width * .5f - 260, 175, 520, 250));
                DemoGui.Label(new Rect(Width * .5f - 238, 198, 476, 125),
                    "이어폰을 착용하세요.\n두더지를 소리로 찾아 발 구르기와 물건으로 몰아주세요.\n놀라서 숨이 찼을 때 금색 덫 굴로 나오면 성공!\n다른 굴로 나오면 중앙에 맞추고 빛으로 만회할 수 있어요.", 18);
                GUI.enabled = round != null && round.CanStart;
                if (GUI.Button(new Rect(Width * .5f - 110, 340, 220, 48), "시작 [Enter]")) app.StartRound();
                GUI.enabled = true;
                DemoGui.Label(new Rect(Width * .5f - 245, 435, 490, 50), "WASD 이동 · 우클릭 시점 · Space 발 구르기 · F 빛\n바닥 클릭 물건 등록 · Q 디버그 · R 새 판 준비", 16);
                DemoGui.End(); return;
            }
            if (round.Phase == RoundPhase.Confirming)
            {
                DemoGui.Label(new Rect(28, 54, Width - 56, 40), $"굴 {sim.Navigation.Holes.Count}개 · 금색 덫 굴 {sim.TrapHole + 1}번을 확인하세요", 21);
                DemoGui.Panel(new Rect(Width * .5f - 150, 175, 300, 130));
                DemoGui.Label(new Rect(Width * .5f - 125, 193, 250, 55), $"{Mathf.CeilToInt(round.Remaining)}초 후 시작", 34);
                DemoGui.Label(new Rect(Width * .5f - 125, 258, 250, 30), "이동안 소리와 숨은 멈춰 있습니다", 15);
                DemoGui.End(); return;
            }
            if (round.Finished)
            {
                var result = round.Result.Value;
                DemoGui.Label(new Rect(28, 54, Width - 56, 42), round.Message, 22);
                DemoGui.Panel(new Rect(Width * .5f - 235, 150, 470, 350));
                DemoGui.Label(new Rect(Width * .5f - 205, 177, 410, 55), result.Won ? "성공!" : "아쉬워요 · 다시 도전", 32,
                    result.Won ? new Color(.3f, .95f, .8f) : new Color(1, .65f, .4f));
                DemoGui.Label(new Rect(Width * .5f - 205, 246, 410, 150),
                    $"걸린 시간  {result.Seconds:F1}초\n발 구르기  {result.Stomps}회\n놓은 물건  {result.Objects}개\n사용한 빛  {result.Lights}회", 23);
                if (GUI.Button(new Rect(Width * .5f - 120, 425, 240, 45), "새 판 준비 [R]")) { app.Restart(); refreshAt = 0; }
                DemoGui.End(); return;
            }
            DemoGui.Label(new Rect(28, 52, Width - 56, 28),
                $"{State(sim.State)} · 숨 {sim.Breath:P0} · 덫 굴 {sim.TrapHole + 1} · 빛 {round.LightsRemaining}회 · 물건 {sim.Navigation.Obstacles.Count}/{app.settings.ObstacleLimitForHoles(sim.Navigation.Holes.Count)} · {round.Elapsed:F1}초", 18);
            var bar = new Rect(28, 87, 340, 15); GUI.Box(bar, GUIContent.none);
            Color previous = GUI.color; GUI.color = sim.Breath <= app.settings.exhaustedThreshold ? new Color(1, .5f, .2f) : new Color(.3f, .95f, .8f);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * sim.Breath, bar.height), Texture2D.whiteTexture);
            GUI.color = Color.yellow;
            GUI.DrawTexture(new Rect(bar.x + bar.width * app.settings.exhaustedThreshold, bar.y - 2, 2, bar.height + 4), Texture2D.whiteTexture); GUI.color = previous;
            DemoGui.Label(new Rect(390, 82, Width - 420, 28), round.Phase == RoundPhase.AwaitingLight
                ? $"빛 만회 남은 시간 {round.Remaining:F1}초" : round.Message, 16);
            if (sim.State == MoleState.Startled) DemoGui.Label(new Rect(Width * .5f - 30, 122, 100, 65), "!", 46, Color.yellow);
            if (sim.RecoveryCount > 0) DemoGui.Label(new Rect(Width - 400, 134, 380, 55), $"경로 안전장치 발동 {sim.RecoveryCount}회\n{sim.ActiveSafety}", 18, Color.yellow);
            if (app.boardView.DebugVisible)
            {
                if (Time.unscaledTime >= refreshAt || debugText == null)
                { RefreshDebug(sim); refreshAt = Time.unscaledTime + Mathf.Max(.05f, app.settings.debugRefreshSeconds); }
                DemoGui.Panel(DebugPanel); DemoGui.Label(new Rect(28, 142, 345, 360), debugText, 15);
                for (int i = 0; i < sim.Navigation.Holes.Count; i++)
                {
                    var cam = app.Desktop ? app.desktopInput.playerCamera : app.arInput.playerCamera;
                    Vector3 screen = cam.WorldToScreenPoint(app.Frame.ToWorld(sim.Navigation.Holes[i], .05f));
                    if (screen.z > 0) DemoGui.Label(new Rect(screen.x / Scale - 25, (Screen.height - screen.y) / Scale - 15, 90, 28),
                        $"{i + 1}{(i == sim.TrapHole ? " [덫]" : "")}", 17, Color.white);
                }
            }
            float top = BottomPanel.y; DemoGui.Panel(BottomPanel);
            DemoGui.Label(new Rect(28, top + 7, Width - 56, 24), app.LastInputLabel, 16);
            DemoGui.Label(new Rect(28, top + 32, Width - 56, 24), $"발 구르기 {round.Stomps}회 / 놀람 인정 {sim.ScareCount}회 · {sim.LastDecision}", 15);
            if (GUI.Button(new Rect(28, top + 61, 175, 30), app.boardView.DebugVisible ? "디버그 끄기 [Q]" : "디버그 켜기 [Q]")) app.ToggleDebug();
            if (GUI.Button(new Rect(215, top + 61, 160, 30), "발 구르기 [Space]")) app.SubmitButton(PrototypeInputKind.Stomp);
            GUI.enabled = round.LightEnabled;
            if (GUI.Button(new Rect(387, top + 61, 160, 30), $"빛 [F] · {round.LightsRemaining}회")) app.SubmitButton(PrototypeInputKind.FlashRequested);
            GUI.enabled = true;
            DemoGui.Label(new Rect(28, top + 98, Width - 56, 25), "WASD 이동 · 우클릭 시점 · 바닥 클릭 물건 등록 · 빛은 누를 때마다 1회 소비 · R 새 판", 15);
            if (round.Phase == RoundPhase.AwaitingLight)
            {
                Vector2 size = app.settings.flashCentralViewportSize;
                var box = new Rect(Width * (.5f - size.x * .5f), Height * (.5f - size.y * .5f), Width * size.x, Height * size.y);
                Color saved = GUI.color; GUI.color = round.CanHitLight(round.Player) ? Color.green : Color.yellow;
                GUI.DrawTexture(new Rect(box.x, box.y, box.width, 2), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(box.x, box.yMax - 2, box.width, 2), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(box.x, box.y, 2, box.height), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(box.xMax - 2, box.y, 2, box.height), Texture2D.whiteTexture);
                GUI.color = saved;
                DemoGui.Label(new Rect(box.x, box.y - 30, box.width + 150, 28), "나온 굴을 중앙에 · 가까이서 빛 [F]", 18);
            }
            if (app.audioOutput.FlashPulse > 0)
            { Color saved = GUI.color; GUI.color = new Color(1, 1, .8f, app.audioOutput.FlashPulse); GUI.DrawTexture(new Rect(0, 0, Width, Height), Texture2D.whiteTexture); GUI.color = saved; }
            DemoGui.Label(new Rect(Width * .5f - 8, Height * .5f - 17, 30, 35), "+", 24); DemoGui.End();
        }
    }
}
