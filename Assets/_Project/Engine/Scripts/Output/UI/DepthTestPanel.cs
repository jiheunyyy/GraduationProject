using ArHunt;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>Diagnostic overlay only: it never labels an unapproved candidate as a game obstacle.</summary>
    public sealed class DepthTestPanel
    {
        bool details = true,
            showPoints = true;
        float scale;

        public void Draw(HuntSession app, PhoneTestHud host)
        {
            var depth = app.Depth;
            if (!depth)
                return;
            scale = Mathf.Min(Screen.width / 1000f, Screen.height / 700f);
            float width = Screen.width / scale;
            ScaledGui.Begin(1000, 700);
            var camera = app.Desktop ? app.desktopRig.GetComponentInChildren<Camera>() : app.arInput.playerCamera;
            if (showPoints)
            {
                DrawPoints(app, camera, depth.Floor, Color.cyan, 150);
                DrawPoints(app, camera, depth.Elevated, Color.yellow, 240);
            }
            foreach (var c in depth.Detector.Candidates)
            {
                Color colour = c.Stable ? Color.green : Color.yellow;
                Vector3 previous = default;
                for (int i = 0; i <= 40; i++)
                {
                    float angle = i * Mathf.PI * 2 / 40;
                    var point = camera.WorldToScreenPoint(
                        app.Frame.ToWorld(
                            c.Ground + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * app.settings.obstacleRadius,
                            .025f
                        )
                    );
                    if (i > 0 && point.z > 0 && previous.z > 0)
                        Line(ScreenPoint(previous), ScreenPoint(point), colour);
                    previous = point;
                }
                var label = camera.WorldToScreenPoint(app.Frame.ToWorld(c.Ground, c.Height));
                if (label.z > 0)
                {
                    var p = ScreenPoint(label);
                    ScaledGui.Label(
                        new Rect(p.x - 70, p.y - 25, 230, 48),
                        $"#{c.Id} {(c.Stable ? "안정 후보" : "관찰 중")}\n높이 {c.Height:F2}m · {c.Samples}점",
                        16,
                        colour
                    );
                }
            }
            ScaledGui.Panel(new Rect(16, 12, 422, 49));
            ScaledGui.Label(new Rect(28, 20, 190, 32), "6단계 깊이 시험", 22, Color.cyan);
            if (GUI.Button(new Rect(228, 20, 90, 32), details ? "패널 숨김" : "패널 표시"))
                details = !details;
            if (GUI.Button(new Rect(328, 20, 98, 32), "진동 시험"))
            {
                host.hapticTab = true;
            }
            if (details)
            {
                ScaledGui.Panel(new Rect(16, 70, 422, 540));
                ScaledGui.Label(
                    new Rect(28, 80, 398, 52),
                    app.Desktop
                        ? "PC 화면 미리보기 · 실제 센서 검증 아님"
                        : "밝은 곳에서 빈 바닥에 기준점을 놓아 주세요.\n물건을 비추며 폰을 천천히 옆으로 움직여 주세요.",
                    17
                );
                ScaledGui.Label(new Rect(28, 137, 398, 66), depth.Status, 17, Color.yellow);
                ScaledGui.Label(
                    new Rect(28, 203, 398, 100),
                    $"{depth.Format}\n새 영상 {depth.Frames} · 유효 {depth.Reliable}/{depth.Sampled}점\n후보 {depth.Detector.Candidates.Count}개 · 처리 {depth.ProcessingMs:F1}ms\n높이 ≥ {app.settings.obstacleMinimumHeight:F2}m · 신뢰도 ≥ {depth.Confidence}/255",
                    17
                );
                if (GUI.Button(new Rect(28, 310, 190, 38), depth.Running ? "인식 중지" : "인식 시작"))
                {
                    depth.Running = !depth.Running;
                    depth.ResetTrial();
                }
                if (GUI.Button(new Rect(230, 310, 196, 38), "인식 횟수 초기화"))
                    depth.ResetTrial();
                if (GUI.Button(new Rect(28, 357, 190, 38), "신뢰도 − 32"))
                {
                    depth.Confidence = Mathf.Max(32, depth.Confidence - 32);
                    depth.ResetTrial();
                }
                if (GUI.Button(new Rect(230, 357, 196, 38), "신뢰도 + 32"))
                {
                    depth.Confidence = Mathf.Min(224, depth.Confidence + 32);
                    depth.ResetTrial();
                }
                if (GUI.Button(new Rect(28, 404, 398, 38), showPoints ? "측정점 숨기기" : "측정점 표시하기"))
                    showPoints = !showPoints;
                if (app.HandForeground)
                    ScaledGui.Label(new Rect(28, 448, 398, 44), app.HandForeground.Status, 16);
                if (
                    GUI.Button(
                        new Rect(28, 498, 398, 38),
                        depth.CorrectionArmed ? "인식 실패 보정 ON → OFF" : "인식 실패 시 터치 보정 켜기"
                    )
                )
                    depth.CorrectionArmed = !depth.CorrectionArmed;
                ScaledGui.Label(
                    new Rect(28, 547, 398, 57),
                    $"반지름은 항상 {app.settings.obstacleRadius:F1}m예요.",
                    16
                );
            }
            float right = 455,
                rw = width - right - 16;
            ScaledGui.Panel(new Rect(right, 12, rw, 100));
            ScaledGui.Label(
                new Rect(right + 12, 20, rw - 24, 86),
                $"추적 {(app.arInput.Tracking ? "정상" : "대기")} · 바닥 기준 {(app.arInput.BoardPlaced ? "배치됨" : "미배치")}\n하늘색: 바닥 ±5cm / 노랑: 높은 점 / 초록: 3회 안정 후보\n바닥 스캔 화면에서 실제 영역 준비 후 검사",
                16
            );
            ScaledGui.Panel(new Rect(right, 120, rw, 200));
            ScaledGui.Label(
                new Rect(right + 12, 126, rw - 24, 190),
                $"등록 기록 · 인식 {(depth.Running ? "실행" : "중지")}\n"
                    + $"제외: 관측 바닥 밖 {depth.OutsideFloorSkips}개 · 플레이어 발밑 {depth.NearPlayerSkips}개\n"
                    + (depth.Log.Count == 0 ? "아직 게임에 보낸 등록 요청이 없어요." : string.Join("\n", depth.Log)),
                15
            );
            ScaledGui.Label(new Rect(width * .5f - 10, 330, 30, 35), "+", 24);
            if (!app.arInput.BoardPlaced)
            {
                GUI.enabled = app.arInput.HasSurface && !app.arInput.Placing;
                if (GUI.Button(new Rect(right, 535, rw, 45), "중앙의 빈 바닥에 기준점 배치"))
                    app.arInput.PlaceBoard();
                GUI.enabled = true;
            }
            else
            {
                if (
                    GUI.Button(
                        new Rect(right, 485, rw * .5f - 6, 42),
                        app.Sensors.FreezeGame ? "게임 진행 켜기" : "게임 진행 정지"
                    )
                )
                {
                    app.ToggleDiagnosticGameplay();
                }
                if (
                    GUI.Button(
                        new Rect(right + rw * .5f + 6, 485, rw * .5f - 6, 42),
                        app.Round?.Phase == RoundPhase.Ready ? "한 판 시작" : "새 판 준비"
                    )
                )
                {
                    if (app.Round?.Phase == RoundPhase.Ready)
                        app.StartRound();
                    else
                        app.Restart();
                }
                GUI.enabled = depth.CorrectionArmed && depth.CanDeliver;
                if (GUI.Button(new Rect(right, 538, rw, 42), "인식 실패 물건의 밑부분을 중앙에 맞추고 보정 등록"))
                    depth.CorrectAtCentre();
                GUI.enabled = true;
            }
            ScaledGui.Panel(new Rect(16, 620, width - 32, 68));
            ScaledGui.Label(
                new Rect(28, 628, width - 56, 52),
                $"{depth.Delivery}\n게임 승인 {app.Simulation?.Navigation.Obstacles.Count ?? 0}개 · {app.Simulation?.LastDecision ?? "게임 시작 전"}",
                17
            );
            ScaledGui.End();
        }

        Vector2 ScreenPoint(Vector3 p) => new Vector2(p.x / scale, (Screen.height - p.y) / scale);

        void DrawPoints(
            HuntSession app,
            Camera camera,
            System.Collections.Generic.IReadOnlyList<Vector3> points,
            Color colour,
            int limit
        )
        {
            Color old = GUI.color;
            GUI.color = colour;
            int step = Mathf.Max(1, Mathf.CeilToInt(points.Count / (float)limit));
            for (int i = 0; i < points.Count; i += step)
            {
                var s = camera.WorldToScreenPoint(app.Frame.ToWorld(points[i]));
                if (s.z <= 0)
                    continue;
                var p = ScreenPoint(s);
                GUI.DrawTexture(new Rect(p.x - 2, p.y - 2, 4, 4), Texture2D.whiteTexture);
            }
            GUI.color = old;
        }

        static void Line(Vector2 a, Vector2 b, Color colour)
        {
            Matrix4x4 oldMatrix = GUI.matrix;
            Color oldColour = GUI.color;
            GUI.color = colour;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg, a);
            GUI.DrawTexture(new Rect(a.x, a.y, Vector2.Distance(a, b), 2), Texture2D.whiteTexture);
            GUI.matrix = oldMatrix;
            GUI.color = oldColour;
        }
    }
}
