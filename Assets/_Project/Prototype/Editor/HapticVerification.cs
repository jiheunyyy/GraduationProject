using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MoleHunt.Prototype.Core;
using UnityEditor;
using UnityEngine;

namespace MoleHunt.Prototype.Editor
{
    public static class HapticVerification
    {
        static PrototypeSettings Load() => AssetDatabase.LoadAssetAtPath<PrototypeSettings>(PrototypeSceneSetup.SettingsPath);
        static List<string> checks;
        static void Check(bool value, string text) { if (!value) throw new Exception("FAILED: " + text); checks.Add(text); }
        static bool Reject(Action code) { try { code(); return false; } catch (ArgumentException) { return true; } }
        public static object Run()
        {
            checks = new List<string>(); var settings = Load();
            Check(Mathf.Abs(HapticPattern.DistanceStrength(.2f, .2f, 3, .85f) - .85f) < .0001f, "near distance reaches configured maximum");
            Check(Mathf.Abs(HapticPattern.DistanceStrength(1.6f, .2f, 3, .85f) - .425f) < .0001f, "midpoint halves amplitude");
            Check(HapticPattern.DistanceStrength(3, .2f, 3, .85f) == 0 && HapticPattern.DistanceStrength(4, .2f, 3, .85f) == 0, "far distance silences vibration");
            Check(Reject(() => HapticPattern.DistanceStrength(float.NaN, .2f, 3, .85f)), "invalid distance rejected");
            Check(Reject(() => HapticPattern.DistanceStrength(1, 3, 3, .85f)), "zero distance interval rejected");
            var durations = new[] { 25, 70, 25 }; var levels = new[] { 1f, 0, .5f };
            var pattern = new HapticPattern(durations, levels, .4f);
            Check(pattern.Amplitude(0) == 102 && pattern.Amplitude(1) == 0 && pattern.Amplitude(2) == 51 && Math.Abs(pattern.Seconds - .12) < .0001,
                "waveform preserves timings and scales amplitudes");
            durations[0] = 999; levels[0] = 0;
            var copy = pattern.Timings(); copy[0] = 777;
            Check(pattern.Duration(0) == 25 && pattern.Amplitude(0) == 102, "snapshot owns copies of settings and JNI arrays");
            var fallback = pattern.Amplitudes(false);
            Check(fallback[0] == -1 && fallback[1] == 0 && fallback[2] == -1, "no-amplitude device preserves silent segments with default-strength pulses");
            Check(new HapticPattern(new[] { 20 }, new[] { 1f }, 0).Silent, "zero strength does not request a waveform");
            Check(Reject(() => new HapticPattern(new[] { 20, 20 }, new[] { 1f }, 1)), "mismatched arrays rejected");
            Check(Reject(() => new HapticPattern(new[] { -1 }, new[] { 1f }, 1)), "negative duration rejected");
            Check(Reject(() => new HapticPattern(new[] { 0 }, new[] { 1f }, 1)), "empty-duration waveform rejected");
            Check(Reject(() => new HapticPattern(new[] { 10001 }, new[] { 1f }, 1)), "unbounded cycle rejected");
            Check(Reject(() => new HapticPattern(new[] { 20 }, new[] { 1.5f }, 1)), "invalid segment amplitude rejected");
            foreach (FloorMaterial m in Enum.GetValues(typeof(FloorMaterial)))
            {
                var f = settings.Feedback(m); var p = new HapticPattern(f.vibrationMilliseconds, f.vibrationAmplitudes, settings.maximumHapticAmplitude);
                Check(!p.Silent && p.Seconds > 0 && p.Seconds < 1, "configured material waveform valid " + m);
            }
            return new { passed = checks.Count, checks = checks.ToArray() };
        }
        sealed class Device : IHapticDevice
        {
            public bool Available => true;
            public bool AmplitudeControl => true;
            public string Status => "verification fake";
            public int calls, stops;
            public bool Play(HapticPattern p) { if (p.Silent) return false; calls++; return true; }
            public void Stop() { stops++; }
            public void Dispose() { }
        }
        public static object Live()
        {
            if (!Application.isPlaying) throw new Exception("Enter Play first");
            checks = new List<string>(); var device = new Device(); var go = new GameObject("Haptic verification disposable");
            try
            {
                var output = go.AddComponent<PrototypeHapticOutput>(); var settings = Load(); output.Initialize(settings, device);
                output.TestDistance = .2f; output.WithSound = true; output.Test(FloorMaterial.Stone);
                Check(device.calls == 1 && output.Playing && output.TestAudio.isPlaying, "one diagnostic starts audio and vibration together");
                output.TestDistance = 3;
                Check(output.Pattern.Strength == settings.maximumHapticAmplitude && device.calls == 1, "slider does not rewrite current waveform");
                output.Test(FloorMaterial.Brick);
                Check(output.Pattern.Silent && device.calls == 1, "next pattern snapshots zero far-distance strength");
                output.Stop("stop"); Check(!output.Playing && !output.TestAudio.isPlaying && device.stops >= 3, "explicit Stop cancels sound and vibration");
                var q = new PrototypeInputQueue();
                var round = new HuntRound(DesktopFloorProvider.Create(settings), new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) }, settings.CreateHuntRules(4), settings.CreateRoundRules(), q, 1);
                round.Start(); round.Tick(3.1f);
                var mole = round.Simulation.Motion.Position;
                round.Player = new PlayerPose(new Vector3(mole.x, 20, mole.y), Quaternion.identity, true);
                output.Present(round, DesktopFloorProvider.Create(settings), true, false, 10);
                Check(output.Playing && output.Pattern.Strength == settings.maximumHapticAmplitude, "game uses horizontal distance despite camera height");
                output.Present(round, DesktopFloorProvider.Create(settings), false, false, 10.01);
                Check(!output.Playing, "tracking loss immediately cancels current pattern");
                output.Present(round, DesktopFloorProvider.Create(settings), true, true, 11);
                Check(!output.Playing, "frozen game cannot start vibration");
                output.TestDistance = .2f; output.Test(FloorMaterial.Earth); output.enabled = false;
                Check(!output.Playing && !output.TestAudio.isPlaying, "disabled component cancels diagnostic outputs");
                return new { passed = checks.Count, checks = checks.ToArray() };
            }
            finally { UnityEngine.Object.Destroy(go); }
        }
        public static string PreviewStatus { get; private set; }
        public static string BeginPreview() { PreviewStatus = "running"; _ = Preview(); return PreviewStatus; }
        static async Task Preview()
        {
            try
            {
                int before = Time.frameCount; await Task.Delay(1200);
                if (Time.frameCount <= before + 3) throw new Exception("No advancing frames");
                var app = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
                app.hud.enabled = false; var ui = app.GetComponent<PhoneTestHud>(); if (!ui) ui = app.gameObject.AddComponent<PhoneTestHud>();
                ui.app = app; ui.hapticTab = true;
                app.Haptics.TestDistance = 1.6f; app.Haptics.Test(FloorMaterial.Stone);
                PreviewStatus = $"passed=1; frame advance={Time.frameCount - before}; PC preview only";
            }
            catch (Exception e) { PreviewStatus = "failed: " + e; Debug.LogException(e); }
        }
    }
}
