using ArHunt;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    public sealed class FloorScanPanel
    {
        // A cell of the map that can be walked on but has not been seen by the camera yet.
        static readonly Color WalkableCell = new Color(.2f, .55f, .7f);

        bool compact;

        public void Draw(HuntSession app, PhoneTestHud hud)
        {
            var scan = app.FloorScanner;
            var trial = app.MaterialTrial;
            if (compact && GUI.Button(new Rect(Screen.width - 225, 0, 220, 32), "스캔 패널 표시"))
                compact = false;
            if (compact)
            {
                if (scan.Image)
                {
                    var rect = new Rect(Screen.width - 250, 40, 240, 240f * scan.Image.height / scan.Image.width);
                    GUI.DrawTexture(rect, scan.Image);
                    if (scan.HasProbe)
                        GUI.Box(
                            new Rect(
                                rect.x + scan.ProbeUv.x * rect.width - 7,
                                rect.y + (1 - scan.ProbeUv.y) * rect.height - 7,
                                14,
                                14
                            ),
                            ""
                        );
                }
                if (app.Platform.ScansFloor && app.arInput.Tracking)
                {
                    for (int i = 0; i < scan.Points.Count; i++)
                        Mark(app, scan.Points[i], scan.Colors[i], 4);
                    if (scan.HasProbe)
                        Mark(app, scan.ProbePoint, Color.white, 16);
                }
                return;
            }
            float scale = ScaledGui.Scale,
                width = Screen.width / scale;
            ScaledGui.Begin();
            ScaledGui.Panel(new Rect(12, 12, 440, 676));
            ScaledGui.Label(new Rect(26, 22, 280, 34), "바닥 스캔 · 좌표 대응 시험", 23, Color.cyan);
            if (GUI.Button(new Rect(330, 22, 108, 34), "다른 시험"))
            {
                trial.Stop();
                hud.scanTab = false;
            }
            ScaledGui.Label(
                new Rect(26, 66, 410, 62),
                !app.Platform.ScansFloor
                    ? "PC 미리보기 · 실제 AR 관측 없음\n가상 구역 이동으로 소리 전환을 시험할 수 있어요."
                    : $"추적: {(app.arInput.Tracking ? "정상" : "대기/끊김")}\n기준점: {(app.arInput.BoardPlaced ? "배치됨" : "바닥 중앙을 비춰 주세요")}",
                18
            );
            GUI.enabled = app.Platform.ScansFloor && app.arInput.HasSurface && !app.arInput.BoardPlaced && !app.arInput.Placing;
            if (GUI.Button(new Rect(26, 132, 410, 42), "중앙 바닥에 기준점 배치"))
                app.arInput.PlaceBoard();
            GUI.enabled = true;
            ScaledGui.Label(
                new Rect(26, 184, 410, 64),
                $"영역 안 {scan.Area:F2}㎡ · 전체 수집 {scan.CollectedArea:F2}㎡\n면적 기준 굴 {app.settings.HoleCountForArea(scan.Area)}개 · 최소 {app.settings.minimumArea:F1}㎡",
                21
            );
            ScaledGui.Label(
                new Rect(26, 256, 410, 70),
                app.Round != null && app.Round.Phase != RoundPhase.Ready
                    ? $"{app.Round.Message}\n숨 {app.Simulation?.Breath ?? 1:P0} · 빛 {app.Round.LightsRemaining}회"
                    : scan.Status,
                17
            );
            GUI.enabled = app.Platform.ScansFloor && app.arInput.Tracking && !scan.Frozen && scan.Area >= app.settings.minimumArea;
            if (GUI.Button(new Rect(26, 334, 410, 42), "스캔 면적으로 굴 배치 검사"))
                app.PrepareScannedBoard();
            GUI.enabled = true;
            ScaledGui.Label(new Rect(26, 384, 410, 58), app.SetupMessage ?? "", 17, Color.yellow);
            GUI.enabled =
                app.Round?.Phase == RoundPhase.Ready && app.Round.CanStart && app.Viewer.Tracking;
            if (GUI.Button(new Rect(26, 448, 198, 42), "게임 시작 / 범위 고정"))
            {
                trial.Stop();
                app.SetDiagnosticGameplay(true);
                if (app.Platform.ScansFloor)
                    app.PrepareScannedBoard();
                app.StartRound();
            }
            GUI.enabled = app.Platform.ScansFloor;
            if (GUI.Button(new Rect(238, 448, 198, 42), "처음부터 다시 스캔"))
            {
                trial.Stop();
                app.NewScan();
            }
            GUI.enabled = true;
            if (
                GUI.Button(
                    new Rect(26, 502, 410, 42),
                    trial.Running ? "가상 재질 이동 시험 중지" : "가상 6구역 이동 시험 (소리 + 진동)"
                )
            )
            {
                if (trial.Running)
                    trial.Stop();
                else
                    trial.Begin();
            }
            ScaledGui.Label(
                new Rect(26, 554, 410, 56),
                $"가상 재질: {trial.Material} · 진동: {trial.HapticMaterial}\n소리 {app.settings.audioCrossfadeSeconds:F2}초 전환 / 진동은 다음 패턴부터",
                17
            );
            if (GUI.Button(new Rect(26, 620, 198, 42), "굴·경로 표시 전환"))
                app.boardView.ToggleDebug();
            if (GUI.Button(new Rect(238, 620, 198, 42), app.Sensors.FreezeGame ? "게임 진행 켜기" : "게임 일시 정지"))
            {
                trial.Stop();
                app.ToggleDiagnosticGameplay();
            }
            float rx = 470,
                rw = width - rx - 14;
            ScaledGui.Panel(new Rect(rx, 12, rw, 676));
            ScaledGui.Label(
                new Rect(rx + 12, 22, rw - 24, 54),
                "원본 카메라 픽셀 ↔ 바닥 위치 비교\n카메라 RGB → HSV 색 규칙 분류 · 실제 재질 인식 아님",
                18,
                Color.yellow
            );
            var imageRect = new Rect(rx + 12, 84, Mathf.Min(320, rw - 24), 240);
            if (scan.Image)
            {
                imageRect.height = imageRect.width * scan.Image.height / scan.Image.width;
                GUI.DrawTexture(imageRect, scan.Image, ScaleMode.StretchToFill);
                if (scan.HasProbe)
                {
                    float px = imageRect.x + scan.ProbeUv.x * imageRect.width;
                    float py = imageRect.y + (1 - scan.ProbeUv.y) * imageRect.height;
                    GUI.Box(new Rect(px - 7, py - 7, 14, 14), "");
                }
            }
            else
                ScaledGui.Label(imageRect, "카메라 CPU 영상 대기\nPC에서는 실제 영상이 없어요.", 18);
            var color = scan.ProbeColor;
            string verdict =
                !scan.HasProbe ? "없음"
                : scan.ProbeVerdict.Known ? $"{scan.ProbeVerdict.Material} {scan.ProbeVerdict.Confidence:F2}"
                : "판정 불가";
            ScaledGui.Label(
                new Rect(rx + 12, 334, rw - 24, 90),
                $"표본 {verdict} (기존 규칙 {(scan.HasProbe ? scan.ProbeLegacy.ToString() : "-")}) · {FloorMaterials.Rgb(color)} · 밝기 {scan.Brightness.Level}\n{scan.ProbeReason}{(scan.DarkWarning != null ? "\n" + scan.DarkWarning : "")}\n원본 UV {scan.ProbeUv.x:F3}, {scan.ProbeUv.y:F3} · 깊이 UV {scan.ProbeDepthUv.x:F3}, {scan.ProbeDepthUv.y:F3} · 시각 차 {scan.ImageDepthDelta * 1000:F0}ms\n바닥 좌표 {scan.ProbePoint.x:F2}, {scan.ProbePoint.z:F2}m · 거리 {scan.ProbeDistance:F2}m",
                14
            );
            ScaledGui.Label(
                new Rect(rx + 12, 430, rw - 24, 50),
                "작은 점: 방금 확인한 바닥 / 흰 상자: 비교할 표본\n지도 테두리: 초록 관측 / 하늘 이동 / 회색 제외 · 중심: 재질",
                17
            );
            DrawMap(app.Grid, new Rect(rx + 12, 486, rw - 24, 120));
            GUI.enabled = app.Round != null && app.Round.LightEnabled && !app.Sensors.FreezeGame;
            if (GUI.Button(new Rect(rx + 12, 616, rw - 24, 40), "손전등 / 빛 만회"))
                app.SubmitButton(HuntInputKind.FlashRequested);
            GUI.enabled = true;
            ScaledGui.End();
            if (GUI.Button(new Rect(Screen.width - 225, 0, 220, 32), "패널 숨기고 실제 바닥 비교"))
                compact = true;
            if (app.Platform.ScansFloor && app.arInput.Tracking)
            {
                for (int i = 0; i < scan.Points.Count; i++)
                    Mark(app, scan.Points[i], scan.Colors[i], 4);
                if (scan.HasProbe)
                    Mark(app, scan.ProbePoint, Color.white, 16);
            }
        }

        static void Mark(HuntSession app, Vector3 point, Color color, float size)
        {
            var p = app.arInput.playerCamera.WorldToScreenPoint(app.Frame.ToWorld(point));
            if (p.z <= 0)
                return;
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(
                new Rect(p.x - size / 2, Screen.height - p.y - size / 2, size, size),
                Texture2D.whiteTexture
            );
            GUI.color = previous;
        }

        static void DrawMap(FloorGrid grid, Rect rect)
        {
            if (grid == null)
            {
                ScaledGui.Label(rect, "굴 배치 검사 후 관측/이동 범위 지도 표시", 16);
                return;
            }
            float size = Mathf.Min(rect.width / grid.Width, rect.height / grid.Depth);
            var previous = GUI.color;
            for (int i = 0; i < grid.Count; i++)
            {
                GUI.color =
                    grid[i].Observed ? Color.green
                    : grid[i].Walkable ? WalkableCell
                    : Color.gray;
                var cell = new Rect(
                    rect.x + i % grid.Width * size,
                    rect.yMax - (i / grid.Width + 1) * size,
                    size,
                    size
                );
                GUI.DrawTexture(cell, Texture2D.whiteTexture);
                if (grid[i].Walkable)
                {
                    GUI.color = FloorMaterials.Tint(grid[i].Material);
                    GUI.DrawTexture(
                        new Rect(cell.x + size * .22f, cell.y + size * .22f, size * .56f, size * .56f),
                        Texture2D.whiteTexture
                    );
                }
            }
            GUI.color = previous;
        }
    }
}
