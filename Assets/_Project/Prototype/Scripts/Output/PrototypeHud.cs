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
        Rect TopPanel => new Rect(16, 16, Mathf.Min(Width - 32, 670), 130);
        Rect BottomPanel => new Rect(16, Height - 180, Width - 32, 164);
        public bool PointerOverPanel
        {
            get
            {
                if (Cursor.lockState == CursorLockMode.Locked || Mouse.current == null) return false;
                Vector2 mouse = Mouse.current.position.ReadValue();
                var point = new Vector2(mouse.x / Scale, (Screen.height - mouse.y) / Scale);
                return TopPanel.Contains(point) || BottomPanel.Contains(point);
            }
        }

        void OnGUI()
        {
            var app = bootstrap;
            if (!app || app.Simulation == null) return;
            DemoGui.Begin(1000, 700);
            DemoGui.Panel(TopPanel);
            DemoGui.Label(new Rect(30, 24, 620, 32), "프로토타입 · 1단계 연결 확인", 25, new Color(.3f, .95f, .8f));
            string board = app.Grid != null
                ? $"관측 시험 바닥 {app.Grid.ObservedArea:F2}㎡ · 면적 기준 굴 {app.settings.HoleCountForArea(app.Grid.ObservedArea)}개 (아직 미배치)"
                : "실제 관측 바닥: 아직 미연결 · AR 기준점과 시험 경로만 확인";
            DemoGui.Label(new Rect(30, 62, TopPanel.width - 26, 65), board + "\n고정 시험 경로의 소리를 따라가세요. 행동·승패 규칙은 다음 단계입니다.", 17);

            float top = BottomPanel.y;
            DemoGui.Panel(BottomPanel);
            DemoGui.Label(new Rect(30, top + 9, Width - 60, 30), app.LastInputLabel, 18);
            var sim = app.Simulation;
            DemoGui.Label(new Rect(30, top + 41, Width - 60, 26),
                $"입력 수신: 발 구르기 {sim.StompInputs} / 장애물 {sim.ObstacleInputs} / 빛 {sim.FlashInputs}   (아직 게임 판정 없음)", 16);
            if (GUI.Button(new Rect(30, top + 76, 180, 35), app.boardView.DebugVisible ? "디버그 끄기 [Q]" : "디버그 켜기 [Q]")) app.ToggleDebug();
            GUI.enabled = app.Ready;
            if (GUI.Button(new Rect(222, top + 76, 165, 35), "발 구르기 입력")) app.SubmitButton(PrototypeInputKind.Stomp);
            if (GUI.Button(new Rect(399, top + 76, 165, 35), "빛 입력")) app.SubmitButton(PrototypeInputKind.FlashRequested);
            GUI.enabled = true;
            if (app.Desktop)
                DemoGui.Label(new Rect(30, top + 121, Width - 60, 27), "WASD 이동 · 우클릭 누른 채 시점 · 바닥 좌클릭: 장애물 요청 · Space: 발 구르기 · F: 빛", 16);
            else
            {
                GUI.enabled = app.arInput.HasSurface && !app.arInput.Placing;
                if (GUI.Button(new Rect(576, top + 76, 180, 35), "AR 기준점 배치")) app.arInput.PlaceBoard();
                GUI.enabled = app.Ready && app.arInput.HasSurface;
                if (GUI.Button(new Rect(768, top + 76, 170, 35), "중앙 장애물 요청")) app.SubmitButton(PrototypeInputKind.ObstacleRequested);
                GUI.enabled = true;
                DemoGui.Label(new Rect(30, top + 121, Width - 60, 30), app.arInput.Status, 16);
            }
            if (app.boardView.DebugVisible)
            {
                DemoGui.Panel(new Rect(16, 158, 420, 214));
                Vector2 p = sim.Motion.Position;
                string grid = app.Grid == null ? "AR 관측 격자: 8단계 연결 예정" :
                    $"관측 {app.Grid.ObservedCount}칸 / 이동 가능 {app.Grid.WalkableCount}칸\n초록: 관측 · 파랑: 이동만 가능 · 회색: 제외";
                DemoGui.Label(new Rect(30, 170, 390, 200),
                    $"지하 위치 ({p.x:F2}, {p.y:F2})m\n플레이어 수평 거리 {Vector2.Distance(sim.Player.Ground, p):F2}m\n" +
                    $"재질: 흙 · 속도 {app.settings.normalSpeed:F2}m/s\n{grid}\n" +
                    $"추적: {(app.Ready ? "정상" : "대기")} · 이동 {sim.Motion.Travelled:F2}m\n" +
                    $"Steam Audio 설정: {(app.audioOutput.SpatializerSelected ? "연결" : "확인 필요")}", 17);
            }
            DemoGui.Label(new Rect(Width * .5f - 8, Height * .5f - 17, 30, 35), "+", 24);
            DemoGui.End();
        }
    }
}
