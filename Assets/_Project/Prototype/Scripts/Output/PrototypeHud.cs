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
            DemoGui.Label(new Rect(28, 18, 670, 30), "프로토타입 · 2단계 행동 시험", 23, new Color(.3f, .95f, .8f));
            if (sim == null)
            { DemoGui.Label(new Rect(28, 54, Width - 56, 60), app.SetupMessage ?? "준비 중", 18); DemoGui.End(); return; }
            DemoGui.Label(new Rect(28, 52, Width - 56, 28),
                $"{State(sim.State)} · 숨 {sim.Breath:P0} · 덫 굴 {sim.TrapHole + 1} · 물건 {sim.Navigation.Obstacles.Count}/{app.settings.ObstacleLimitForHoles(sim.Navigation.Holes.Count)} · {sim.Elapsed:F1}초", 18);
            var bar = new Rect(28, 87, 340, 15); GUI.Box(bar, GUIContent.none);
            Color previous = GUI.color; GUI.color = sim.Breath <= app.settings.exhaustedThreshold ? new Color(1, .5f, .2f) : new Color(.3f, .95f, .8f);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * sim.Breath, bar.height), Texture2D.whiteTexture);
            GUI.color = Color.yellow;
            GUI.DrawTexture(new Rect(bar.x + bar.width * app.settings.exhaustedThreshold, bar.y - 2, 2, bar.height + 4), Texture2D.whiteTexture); GUI.color = previous;
            DemoGui.Label(new Rect(390, 82, Width - 420, 28), sim.Surfaced ? "굴 도착 · 2단계 시험 완료 (R로 다시 시험)" : sim.LastDecision, 16);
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
            DemoGui.Label(new Rect(28, top + 32, Width - 56, 24), $"발 구르기 {sim.StompInputs}회 / 놀람 인정 {sim.ScareCount}회 · {sim.LastDecision}", 15);
            if (GUI.Button(new Rect(28, top + 61, 175, 30), app.boardView.DebugVisible ? "디버그 끄기 [Q]" : "디버그 켜기 [Q]")) app.ToggleDebug();
            if (GUI.Button(new Rect(215, top + 61, 160, 30), "발 구르기 [Space]")) app.SubmitButton(PrototypeInputKind.Stomp);
            if (GUI.Button(new Rect(387, top + 61, 160, 30), "다시 시험 [R]")) { app.Restart(); refreshAt = 0; }
            DemoGui.Label(new Rect(28, top + 98, Width - 56, 25), "WASD 이동 · 우클릭 누른 채 시점 · 바닥 좌클릭: 물건 등록 · 승패/빛은 3단계", 15);
            DemoGui.Label(new Rect(Width * .5f - 8, Height * .5f - 17, 30, 35), "+", 24); DemoGui.End();
        }
    }
}
