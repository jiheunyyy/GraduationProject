using ArHunt;
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// Diagnostics tab for the lighting / colour / biome / object work (plan 2-4). Stage 0 is the skeleton:
    /// the four sections exist with their toggles and the CSV recorder; each later stage fills its section in.
    /// Toggles here change runtime state only; the settings asset is never written from this panel.
    /// </summary>
    public sealed class LightingDebugPanel
    {
        public readonly DiagnosticsLog Log = new DiagnosticsLog();
        string labelField = "";

        public void Draw(HuntSession app, PhoneTestHud host)
        {
            float scale = ScaledGui.Scale,
                width = Screen.width / scale;
            ScaledGui.Begin();
            ScaledGui.Panel(new Rect(16, 12, width - 32, 675));
            ScaledGui.Label(new Rect(30, 23, 450, 40), "조명 · 색 · 바이옴 · 오브젝트 진단", 24, Color.cyan);
            if (GUI.Button(new Rect(width - 152, 23, 120, 38), "다른 시험"))
                host.lightingTab = false;

            float leftWidth = Mathf.Min(470, width * .46f),
                x = 30 + leftWidth + 32,
                rightWidth = width - x - 30;

            // Left column: lighting + colour. Values arrive in stages 1 and 2.
            ScaledGui.Label(new Rect(30, 78, leftWidth, 30), "조명 (1단계)", 20, Color.yellow);
            var lighting = app.Lighting;
            if (lighting)
            {
                string estimate =
                    $"{lighting.EstimateSource} · 지원 {lighting.AmbientSupported} · {lighting.MeasurementSummary}";
                var d = lighting.AppliedDirection;
                ScaledGui.Label(
                    new Rect(30, 110, leftWidth, 80),
                    $"상태: {lighting.MeasurementStatus} · 수신면 {(lighting.ShadowReceiverVisible ? "표시" : "숨김")}\n추정: {estimate}\n적용: 방향 {d.x:F2},{d.y:F2},{d.z:F2} · 세기 {lighting.AppliedIntensity:F2} · 그림자 {lighting.ShadowStrength:F1}",
                    15
                );
                if (
                    GUI.Button(
                        new Rect(30, 194, leftWidth * .5f - 4, 40),
                        lighting.Enabled ? "조명 ON → OFF" : "조명 OFF → ON"
                    )
                )
                    lighting.Enabled = !lighting.Enabled;
                if (
                    GUI.Button(
                        new Rect(30 + leftWidth * .5f + 4, 194, leftWidth * .5f - 4, 40),
                        $"그림자 진하기 {lighting.ShadowStrength:F1} → 다음"
                    )
                )
                    lighting.ShadowStrength = lighting.ShadowStrength >= .85f ? .3f : lighting.ShadowStrength + .3f;
            }
            else
                ScaledGui.Label(new Rect(30, 110, leftWidth, 80), "필드 조명 없음", 17);

            ScaledGui.Label(new Rect(30, 250, leftWidth, 30), "색 판정 (2단계)", 20, Color.yellow);
            var scan = app.FloorScanner;
            string probe = "프로브 없음 (스캔 중에만)";
            if (scan != null && scan.HasProbe)
            {
                Color.RGBToHSV(scan.ProbeCorrected, out float h, out float sat, out float v);
                var cell = scan.Collected != null ? scan.Collected.TopVotes(scan.ProbeKey) : default;
                string votes = cell.first.HasValue
                    ? $"{cell.first} {cell.firstShare:P0}{(cell.second.HasValue ? $" / {cell.second} {cell.secondShare:P0}" : "")} ({cell.votes}표)"
                    : "표 없음";
                probe =
                    $"원본 {Core.FloorMaterials.Rgb(scan.ProbeColor)} → 보정 {Core.FloorMaterials.Rgb(scan.ProbeCorrected)} · H{h * 360:F0}° S{sat:F2} V{v:F2}\n즉시: {(scan.ProbeVerdict.Known ? $"{scan.ProbeVerdict.Material} {scan.ProbeVerdict.Confidence:F2}" : "판정 불가")} · 기존 규칙: {scan.ProbeLegacy}\n칸 투표: {votes}";
            }
            string gains =
                scan != null
                    ? $"{scan.GrayWorld.Gains.x:F2},{scan.GrayWorld.Gains.y:F2},{scan.GrayWorld.Gains.z:F2}"
                    : "-";
            ScaledGui.Label(
                new Rect(30, 282, leftWidth, 110),
                $"휘도 {(scan != null ? scan.Brightness.Luminance : float.NaN):F2} · 단계 {(scan != null ? scan.Brightness.Level.ToString() : "-")} · Gray-world {(scan != null && scan.GrayWorldEnabled ? "ON" : "OFF")} 배율 {gains}{(scan != null && scan.ColorSettingsPending ? " · 다음 스캔부터 적용" : "")}\n{probe}",
                14
            );
            GUI.enabled = scan != null;
            if (
                GUI.Button(
                    new Rect(30, 396, leftWidth * .5f - 4, 40),
                    scan != null && scan.GrayWorldEnabled ? "화이트밸런스 ON → OFF" : "화이트밸런스 OFF → ON"
                )
            )
                scan.GrayWorldEnabled = !scan.GrayWorldEnabled;
            if (
                GUI.Button(
                    new Rect(30 + leftWidth * .5f + 4, 396, leftWidth * .5f - 4, 40),
                    scan != null && scan.BrightnessAdaptation
                        ? "밝기 신뢰도 보정 ON → OFF"
                        : "밝기 신뢰도 보정 OFF → ON"
                )
            )
                scan.BrightnessAdaptation = !scan.BrightnessAdaptation;
            GUI.enabled = true;

            // Right column: biome + objects + recorder. Values arrive in stages 3 and 4.
            ScaledGui.Label(new Rect(x, 78, rightWidth, 30), "바이옴 (3단계)", 20, Color.yellow);
            var biomes = app.Biomes;
            string moleBiome = "-";
            if (app.Simulation != null && app.Grid != null)
            {
                var def = biomes?.DefinitionAt(app.Grid, app.Simulation.Motion.Position);
                moleBiome = def ? def.Id : "없음";
            }
            string slotName =
                app.Grid != null
                    ? Core.MovementSoundResolver.Name(
                        app.SoundSlot < 0 ? (int)Core.FloorMaterial.Earth : app.SoundSlot,
                        biomes
                    )
                    : "-";
            ScaledGui.Label(
                new Rect(x, 110, rightWidth, 80),
                biomes == null
                    ? $"기능 {(app.BiomesEnabled ? "ON" : "OFF")} · 배치 없음 (필드 확정 뒤 생성)"
                    : $"기능 {(app.BiomesEnabled ? "ON" : "OFF")} · 시드 {biomes.Seed} · 영역 {biomes.RegionCount}(후보 {biomes.CandidateRegionCount}) · 패치 {biomes.Patches.Count} (표시 {app.BiomeView.DrawnPatches})\n두더지 칸: {moleBiome} · 재생 슬롯: {slotName} · 속도 ×{(app.Simulation != null ? app.Simulation.ScaleAt(app.Simulation.Motion.Position) : 1):F2} = {(app.Simulation != null ? app.Simulation.Speed : 0):F2}m/s · 피치 {app.audioOutput.MovementPitch:F2} · 준비 프레임 {app.PreparationTiming.FrameMs:F1}ms (최대 {app.PreparationTiming.MaxFrameMs:F1} · 8ms 초과 {app.PreparationTiming.SlowFrames}/{app.PreparationTiming.Frames})\n{biomes.Summary}",
                14
            );
            if (
                GUI.Button(
                    new Rect(x, 194, rightWidth * .5f - 4, 40),
                    app.BiomesEnabled ? "바이옴 기능 ON → OFF" : "바이옴 기능 OFF → ON"
                )
            )
                app.BiomesEnabled = !app.BiomesEnabled;
            GUI.enabled = app.Grid != null && app.Placement?.Holes != null;
            if (GUI.Button(new Rect(x + rightWidth * .5f + 4, 194, rightWidth * .25f - 4, 40), "같은 시드"))
                app.RegenerateBiomes(true);
            if (GUI.Button(new Rect(x + rightWidth * .75f + 2, 194, rightWidth * .25f - 4, 40), "새 시드"))
                app.RegenerateBiomes(false);
            GUI.enabled = true;

            ScaledGui.Label(new Rect(x, 250, rightWidth, 30), "터치 오브젝트 (4단계)", 20, Color.yellow);
            var objects = app.Objects;
            var states = app.ObjectStates;
            var sim = app.Simulation;
            string objectText;
            if (objects == null)
                objectText = $"기능 {(app.ObjectsEnabled ? "ON" : "OFF")} · 배치 없음 · 시작 가능 {app.InputReady}";
            else
            {
                int ready = 0,
                    cooldown = 0,
                    depleted = 0,
                    blocked = 0;
                foreach (var st in states)
                {
                    switch (st.Status)
                    {
                        case Core.InteractiveObjectStatus.Ready:
                            ready++;
                            break;
                        case Core.InteractiveObjectStatus.Cooldown:
                            cooldown++;
                            break;
                        case Core.InteractiveObjectStatus.Depleted:
                            depleted++;
                            break;
                        default:
                            blocked++;
                            break;
                    }
                }
                objectText =
                    $"기능 {(app.ObjectsEnabled ? "ON" : "OFF")} · 시드 {objects.Seed} · {objects.Objects.Count}개 (쫓기 {objects.Count(Core.InteractiveEffect.Scare)} 끌기 {objects.Count(Core.InteractiveEffect.Lure)}) · Usable {objects.Usable}\n"
                    + $"Ready {ready} · Cooldown {cooldown} · Depleted {depleted} · Blocked {blocked} · 시작 가능 {app.InputReady}\n"
                    + $"마지막 탭: {app.Touch.LastTap} · {app.LastObjectEvent}\n"
                    + (
                        sim != null
                            ? $"쫓기 {sim.LastSoundResult ?? "-"} · 끌기 {sim.LastLureResult ?? "-"} · 끌기 남은 {sim.LureRemaining:F1}s (굴 {(sim.LureHole < 0 ? "-" : (sim.LureHole + 1).ToString())})"
                            : ""
                    );
            }
            ScaledGui.Label(new Rect(x, 282, rightWidth, 110), objectText, 13);
            if (
                GUI.Button(
                    new Rect(x, 396, rightWidth * .5f - 4, 40),
                    app.ObjectsEnabled ? "오브젝트 기능 ON → OFF" : "오브젝트 기능 OFF → ON"
                )
            )
                app.ObjectsEnabled = !app.ObjectsEnabled;
            if (
                GUI.Button(
                    new Rect(x + rightWidth * .5f + 4, 396, rightWidth * .5f - 4, 40),
                    app.boardView.DebugVisible ? "디버그 격자 표시 끄기" : "디버그 격자 표시 켜기"
                )
            )
                app.boardView.ToggleDebug();

            // Recorder: live from stage 0.
            ScaledGui.Label(new Rect(30, 460, width - 60, 30), "CSV 기록", 20, Color.yellow);
            ScaledGui.Label(new Rect(30, 494, 120, 36), "테스트 라벨", 17);
            labelField = GUI.TextField(new Rect(150, 494, leftWidth - 120, 36), labelField, 40);
            Log.Label = labelField;
            if (GUI.Button(new Rect(x, 494, rightWidth * .5f - 4, 40), Log.Recording ? "기록 종료" : "기록 시작"))
            {
                if (Log.Recording)
                    Log.End();
                else
                    Log.Begin(GameIdentity.StorageOf(app.gameIdentity));
            }
            if (GUI.Button(new Rect(x + rightWidth * .5f + 4, 494, rightWidth * .5f - 4, 40), "시험 행 쓰기"))
                Log.Write(
                    false,
                    "Normal",
                    0f,
                    0f,
                    0f,
                    0f,
                    0f,
                    0f,
                    0f,
                    0f,
                    0f,
                    "",
                    0f,
                    "",
                    "",
                    0f,
                    "",
                    "",
                    "",
                    "",
                    0,
                    "manual test row"
                );
            string status = Log.Recording
                ? $"기록 중 · {Log.Rows}행 · {Log.Path}"
                : $"대기 · 저장 폴더 {GameIdentity.StorageOf(app.gameIdentity)}";
            if (!string.IsNullOrEmpty(Log.LastError))
                status += "\n오류: " + Log.LastError;
            ScaledGui.Label(new Rect(30, 544, width - 60, 60), status, 15);
            ScaledGui.Label(
                new Rect(30, 612, width - 60, 60),
                "각 단계가 구현되면 해당 칸의 값과 버튼이 켜져요. 토글은 재시작 없이 바로 적용돼요.",
                16
            );
            ScaledGui.End();
        }
    }
}
