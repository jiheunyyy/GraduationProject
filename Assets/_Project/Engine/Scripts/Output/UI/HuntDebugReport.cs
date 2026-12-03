using System.Text;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// The developer's text about the running hunt: where the target is and heads, what the floor under it was read
    /// as, how the sensors and the outputs stand. Both the PC overlay and the phone's debug strip show it; it is
    /// rebuilt at the debug refresh interval, not every repaint.
    /// </summary>
    public sealed class HuntDebugReport
    {
        float refreshAt;
        string text;

        public string Text(HuntSession app, HuntSimulation sim)
        {
            if (Time.unscaledTime >= refreshAt || text == null)
            {
                text = Build(app, sim);
                refreshAt = Time.unscaledTime + Mathf.Max(.05f, app.settings.debugRefreshSeconds);
            }
            return text;
        }

        /// <summary>The next request rebuilds the text (a new round began).</summary>
        public void Invalidate() => refreshAt = 0;

        static string Hole(int h) => h < 0 ? "없음" : (h + 1).ToString();

        static string Cause(ExhaustionCause cause) =>
            cause == ExhaustionCause.None ? "없음"
            : cause == ExhaustionCause.Natural ? "자연 감소"
            : "놀람";

        static string Build(HuntSession app, HuntSimulation sim)
        {
            var paths = sim.DebugPaths();
            var text = new StringBuilder();
            var p = sim.Motion.Position;
            int cellIndex = app.Grid.Index(p);
            string rgb =
                cellIndex >= 0 && app.Grid[cellIndex].Observed
                    ? FloorMaterials.Rgb(app.Grid[cellIndex].Color)
                    : "미관측";
            text.AppendLine($"위치 ({p.x:F2}, {p.y:F2})m · 재질 {app.Grid.MaterialAt(p)} · 칸 {rgb}");
            string materialSource =
                cellIndex < 0 ? "미관측 · 소리용 기본 재질"
                : app.Grid[cellIndex].Source == MaterialSource.Unknown ? "색 미확정 · 소리용 기본 재질"
                : app.Grid[cellIndex].Source == MaterialSource.Interpolated ? "주변 칸에서 보간"
                : "직접 색 판정";
            text.AppendLine($"재질 근거: {materialSource}");
            // Why scanned cells have no colour: counted over the scan this field was made from.
            var collected = app.FloorScanner ? app.FloorScanner.Collected : null;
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
                $"거리 {Vector2.Distance(sim.Player.Ground, p):F2}m / 놀래키기 {app.settings.stompRange:F1}m"
            );
            text.AppendLine(
                $"공간화 DSP {(app.audioOutput.SpatializerAttached ? "연결" : "대기/미연결")} · 거리 음량 {app.audioOutput.DistanceGain:P0}"
            );
            text.AppendLine($"진동 {app.Haptics.CurrentStrength:P0} (거리 음량 기준)");
            text.AppendLine(
                $"등록용 Raw: {app.Depth.RawDepthStatus} · 유효 {app.Depth.Reliable}/{app.Depth.Sampled}"
            );
            text.AppendLine($"가림용 깊이: {app.Depth.OcclusionDepthStatus}");
            if (app.HandForeground)
                text.AppendLine($"손 전경: {app.HandForeground.Status}");
            text.AppendLine(
                $"음성 시작→인식 {app.Sensors.RecognitionSeconds:F2}s · 인식 전달→게임 {app.Sensors.GameResponseMilliseconds:F0}ms (-1: 측정 없음)"
            );
            // Stomps after surfacing never reach the simulation, so the round phase explains them.
            string sound =
                app.Round.Phase != RoundPhase.Playing && app.Round.Stomps > 0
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
            text.AppendLine($"게임판 {app.Grid.PlayableCellCount}칸 / 이동 {app.Grid.WalkableCount}칸");
            text.Append(
                "테두리: 초록 관측 / 파랑 이동만 / 회색 제외\n칸 중심: 파랑 물 / 주황갈색 나무 / 초록 풀\n진갈색 흙 / 노랑 모래 / 회색 돌\n진한 중심: 실측 / 연한 중심: 보간 / 빈 중심: 미확정"
            );
            return text.ToString();
        }
    }
}
