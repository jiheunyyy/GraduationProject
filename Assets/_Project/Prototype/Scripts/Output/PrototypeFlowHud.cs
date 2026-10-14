using MoleHunt.Prototype.Core;
using MoleHunt.Shared;
using UnityEngine;

namespace MoleHunt.Prototype
{
    /// <summary>Opening and scan presentation; the shared round remains the owner of gameplay.</summary>
    public sealed class PrototypeFlowHud : MonoBehaviour
    {
        public PrototypeBootstrap app;
#if UNITY_EDITOR
        public bool PreviewPhoneScan;
#endif
        int checkedCells = -1;
        float nextCheck;
        public const string OpeningText = "이어폰을 착용해주세요.\n\n소리 = 방향 · 진동 = 거리\n\n여러 방을 사용할 때는 바닥을 이어서 스캔해주세요.\n이동할 때 놓은 물건과 문턱에 걸리지 않게 발밑을 살펴주세요.\n놓은 물건은 게임이 끝날 때까지 그대로 두세요.";
        void Update()
        {
            if (!app || app.Opening || app.Desktop || app.DiagnosticsOpen || app.FloorScanner.Frozen || !app.arInput.Tracking) return;
            int count = app.FloorScanner.ObservedCount;
            if (count == 0) { checkedCells = -1; return; }
            if (count == checkedCells || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 1;
            if (app.FloorScanner.Area < app.settings.minimumArea) return;
            checkedCells = count; app.PrepareScannedBoard();
        }
        public bool StartFromScan()
        {
            if (app.Opening || app.DiagnosticsOpen || (!app.Desktop && !app.arInput.Tracking)) return false;
            if (!app.Desktop) app.PrepareScannedBoard();
            return app.StartRound();
        }
        void OnGUI()
        {
            if (!app) return;
            GUI.depth = -100;
            float scale = Mathf.Min(Screen.width / 1000f, Screen.height / 700f);
            float width = Screen.width / scale, height = Screen.height / scale;
            DemoGui.Begin(1000, 700);
            if (app.Opening)
            {
                var old = GUI.color; GUI.color = new Color(.035f, .07f, .09f, 1);
                GUI.DrawTexture(new Rect(0, 0, width, height), Texture2D.whiteTexture); GUI.color = old;
                float x = width * .5f - 380, y = height * .5f - 250;
                DemoGui.Label(new Rect(x, y, 760, 58), "소리로 찾는 두더지", 36, new Color(.3f, .95f, .8f));
                DemoGui.Label(new Rect(x, y + 86, 760, 300), OpeningText, 24);
                DemoGui.Label(new Rect(x, y + 410, 760, 55), app.Desktop ? "화면을 클릭하거나 Enter를 눌러 시작하세요" : "화면을 터치하면 바닥 스캔을 시작합니다", 22, Color.yellow);
                if (Event.current.type == EventType.MouseUp && Event.current.button == 0)
                { Event.current.Use(); app.BeginScanning(); }
                DemoGui.End(); return;
            }
            if (app.DiagnosticsOpen)
            {
                if (GUI.Button(new Rect(16, height - 40, 200, 34), "플레이 화면으로 돌아가기")) app.SetDiagnostics(false);
                DemoGui.End(); return;
            }
            if (GUI.Button(new Rect(width - 190, 20, 170, 36), "시험 화면 / 일시 정지")) app.SetDiagnostics(true);
#if UNITY_EDITOR
            if (PreviewPhoneScan) DrawScan(width, height);
            else
#endif
            if (!app.Desktop && app.Simulation == null) DrawScan(width, height);
            DemoGui.End();
        }
        void DrawScan(float width, float height)
        {
            float x = 24, w = Mathf.Min(620, width - 48);
            DemoGui.Panel(new Rect(x, 78, w, height - 110));
            DemoGui.Label(new Rect(x + 20, 94, w - 40, 42), "바닥을 천천히 이어서 스캔해주세요", 25, Color.cyan);
            float area = app.FloorScanner.Area;
            DemoGui.Label(new Rect(x + 20, 146, w - 40, 44), $"관측된 바닥 {area:F2}㎡ · 굴 {app.settings.HoleCountForArea(area)}개", 27);
            DemoGui.Label(new Rect(x + 20, 204, w - 40, 54), $"최소 {app.settings.minimumArea:F1}㎡가 필요합니다.\n굴 간격과 연결 경로까지 확인되면 시작할 수 있습니다.", 19);
            if (!app.arInput.BoardPlaced)
            {
                GUI.enabled = app.arInput.HasSurface && !app.arInput.Placing;
                if (GUI.Button(new Rect(x + 20, 274, w - 40, 48), app.arInput.Placing ? "바닥 기준을 잡는 중…" : "화면 중앙의 바닥에서 스캔 시작")) app.arInput.PlaceBoard();
                GUI.enabled = true;
            }
            else DemoGui.Label(new Rect(x + 20, 274, w - 40, 52), app.arInput.Tracking ? "바닥 기준을 잡았습니다. 주변과 옆 방을 이어서 비춰주세요." : "위치를 다시 찾는 중입니다. 전에 비춘 바닥을 천천히 비춰주세요.", 19);
            DemoGui.Label(new Rect(x + 20, 340, w - 40, 72), app.Desktop ? "PC 화면 미리보기 · 실제 바닥 관측은 폰에서 확인합니다." : app.SetupMessage ?? "", 18, Color.yellow);
            DemoGui.Label(new Rect(x + 20, 422, w - 40, 46), app.Sensors.Status, 18);
            if (GUI.Button(new Rect(x + 20, 474, (w - 50) / 2, 40), "센서 / 마이크 재시도")) app.Sensors.StartSensors();
            if (GUI.Button(new Rect(x + 30 + (w - 50) / 2, 474, (w - 50) / 2, 40), app.Sensors.Mode == StompInputMode.BackDoubleTap ? "발 구르기로 전환" : "조용한 뒷면 톡톡으로 전환"))
            { app.Sensors.Configure(app.Sensors.Mode == StompInputMode.BackDoubleTap ? StompInputMode.MicrophoneWithMotion : StompInputMode.BackDoubleTap, app.Sensors.Sensitivity, app.Sensors.RequiredImpacts); if (!app.Sensors.Running) app.Sensors.StartSensors(); }
            GUI.enabled = app.arInput.Tracking && app.Round != null && app.Round.CanStart;
            if (GUI.Button(new Rect(x + 20, 540, w - 40, 56), "게임 시작")) StartFromScan();
            GUI.enabled = true;
            if (GUI.Button(new Rect(x + 20, 608, w - 40, 36), "바닥 스캔 다시 하기")) { app.NewScan(); checkedCells = -1; }
            DemoGui.Label(new Rect(width * .5f - 12, height * .5f - 20, 30, 40), "+", 24);
        }
    }
}
