using System;
using System.Collections.Generic;
using MoleHunt.Prototype;
using MoleHunt.Prototype.Core;
using UnityEditor;
using UnityEngine;
using System.Threading.Tasks;

public static class VerifyDeviceFeedback
{
    static readonly List<string> checks = new List<string>();
    static void Check(bool value, string name) { if (!value) throw new Exception(name); checks.Add(name); }
    static List<Vector3> Patch(float height, bool diagonal = false, int points = 4)
    {
        var result = new List<Vector3>();
        for (int x = 0; x < 3; x++) for (int j = 0; j < points; j++)
            result.Add(new Vector3(x * .1f + .02f + j * .01f, height, (diagonal ? x * .1f : 0) + .02f));
        return result;
    }
    static DepthHeightMap Baseline(bool diagonal = false)
    {
        var map = new DepthHeightMap { ReferenceFrames = 5, MinimumPoints = 4 };
        for (int i = 0; i < 5; i++) map.ObserveFrame(Patch(0, diagonal), i * .15);
        map.Learning = false; return map;
    }
    public static object Run()
    {
        checks.Clear();
        var map = Baseline();
        for (int i = 0; i < 9; i++) map.ObserveFrame(Patch(.25f), 1 + i * .15);
        Check(map.FindChanges(2.2).Count == 1, "Stable new object is still accepted");
        map.ObserveFrame(Patch(0), 2.35);
        Check(map.FindChanges(2.35).Count == 0, "Current empty floor overrides historical high majority");
        map = Baseline();
        for (int i = 0; i < 5; i++) map.ObserveFrame(Patch(.25f), 1 + i * .15);
        for (int i = 0; i < 4; i++) map.ObserveFrame(Patch(.25f), 2.2 + i * .15);
        Check(map.FindChanges(2.65).Count == 0, "Unobserved gap does not count as persistent height");
        map = Baseline();
        for (int i = 0; i < 9; i++) map.ObserveFrame(Patch(.25f), 1 + i * .15);
        map.ObserveFrame(new Vector3[0], 2.35);
        Check(map.FindChanges(2.35).Count == 0, "Old cells cannot be registered in an empty frame");
        map = Baseline(true);
        for (int i = 0; i < 9; i++) map.ObserveFrame(Patch(.25f, true), 1 + i * .15);
        Check(map.FindChanges(2.2).Count == 0, "Diagonal noise does not join into an object");
        map = new DepthHeightMap { ReferenceFrames = 5, MinimumPoints = 4 };
        for (int i = 0; i < 8; i++) map.ObserveFrame(Patch(i % 2 == 0 ? 0 : .25f), i * .15);
        Check(map.KnownCells == 0, "Unstable reference heights are not trusted");
        map = Baseline();
        for (int i = 0; i < 9; i++) map.ObserveFrame(Patch(.25f, false, 2), 1 + i * .15);
        Check(map.FindChanges(2.2).Count == 0, "Sparse depth noise is not accepted");
        map = Baseline();
        var noisy = Patch(0);
        for (int i = 3; i < noisy.Count; i += 4) noisy[i] += Vector3.up * .3f;
        for (int i = 0; i < 9; i++) map.ObserveFrame(noisy, 1 + i * .15);
        Check(map.FindChanges(2.2).Count == 0, "One raised outlier per cell cannot lift an empty floor");
        Check(PrototypeAudioOutput.GroundGain(.2f, .2f, 3) == 1 && PrototypeAudioOutput.GroundGain(3, .2f, 3) == 0, "Distance volume endpoints");
        Check(Mathf.Abs(PrototypeAudioOutput.GroundGain(1.6f, .2f, 3) - .25f) < .0001f, "Midrange audio gain is a quarter");
        Check(PrototypeHapticOutput.GainStrength(0, .85f) == 0, "Zero distance gain gives zero vibration");
        Check(Mathf.Abs(PrototypeHapticOutput.GainStrength(.5f, .85f) - .425f) < .0001f, "Half distance gain gives half strength");
        Check(PrototypeHapticOutput.GainStrength(1.4f, .85f) == .85f && Mathf.Abs(PrototypeHapticOutput.GainStrength(1, .85f, .5f) - .425f) < .0001f, "Strength is capped; optional envelope scales it");
        Check(PrototypeHapticOutput.GainStrength(float.NaN, .85f) == 0, "Invalid gain is silent");
        return new { passed = checks.Count, checks = checks.ToArray() };
    }
    public static object Configure()
    {
        var settings = AssetDatabase.LoadAssetAtPath<PrototypeSettings>("Assets/_Project/Prototype/Settings/PrototypeSettings.asset");
        settings.audioFarDistance = 3;
        settings.obstacleReferenceFrames = 5;
        EditorUtility.SetDirty(settings); AssetDatabase.SaveAssets();
        return new { settings.audioFarDistance, settings.obstacleReferenceFrames, settings.automaticObstacleRegistration };
    }
    sealed class Device : IHapticDevice
    {
        public bool Available => true;
        public bool AmplitudeControl => true;
        public string Status => "test";
        public int calls;
        public bool Play(HapticPattern p) { calls++; return !p.Silent; }
        public void Stop() { }
        public void Dispose() { }
    }
    public static async Task<object> Live()
    {
        if (!Application.isPlaying) throw new Exception("Enter Play first");
        checks.Clear();
        int before = Time.frameCount;
        var app = UnityEngine.Object.FindAnyObjectByType<PrototypeBootstrap>();
        app.Sensors.FreezeGame = true; app.audioOutput.Silence(); app.Haptics.Stop("verification");
        var go = new GameObject("Feedback verification disposable");
        var settings = UnityEngine.Object.Instantiate(app.settings);
        settings.audioCrossfadeSeconds = .001f;
        try
        {
            var audio = go.AddComponent<PrototypeAudioOutput>(); audio.Initialize(settings);
            audio.Listener = app.desktopInput.playerCamera.transform;
            var haptics = go.AddComponent<PrototypeHapticOutput>(); var device = new Device();
            haptics.Initialize(settings, device); haptics.MovementAudio = audio;
            var frame = new BoardFrame(audio.Listener.position - Vector3.up * 1.2f, 0);
            for (int i = 0; i < 20; i++)
            { audio.Present(frame, new Vector2(0, .2f), true, true); await Task.Delay(25); }
            haptics.PresentDistance(FloorMaterial.Earth, .2f, Time.realtimeSinceStartupAsDouble);
            float near = audio.DistanceGain, strength = haptics.CurrentStrength;
            Check(Time.frameCount > before + 3, "Play frames advance");
            Check(audio.SpatializerAttached, "Native Steam Audio DSP is attached during playback");
            Check(near > 0 && strength > 0 && device.calls > 0, $"Playing movement sound drives vibration requests (gain={near}, strength={strength}, calls={device.calls}, source={audio.Source.volume}, playing={audio.Source.isPlaying}, movement={audio.MovementPlaying}, message={haptics.Message})");
            audio.Present(frame, new Vector2(0, 1.6f), true, true);
            await Task.Delay(500);
            haptics.PresentDistance(FloorMaterial.Earth, 1.6f, Time.realtimeSinceStartupAsDouble);
            float far = audio.DistanceGain;
            Check(far < near && haptics.CurrentStrength < strength, "Farther sound lowers distance gain and vibration strength");
            audio.StopMovement();
            haptics.PresentDistance(FloorMaterial.Earth, 1.6f, Time.realtimeSinceStartupAsDouble);
            Check(!haptics.Playing && haptics.CurrentStrength == 0, "Stopping movement immediately stops vibration");
            return new { passed = checks.Count, checks = checks.ToArray(), nearGain = near, farGain = far };
        }
        finally { UnityEngine.Object.Destroy(go); UnityEngine.Object.Destroy(settings); }
    }
    public static object Preview()
    {
        var app = UnityEngine.Object.FindAnyObjectByType<PrototypeBootstrap>();
        app.BeginScanning(); app.StartRound(); app.Round.Tick(app.settings.confirmationSeconds + .01f);
        app.Sensors.FreezeGame = true; app.hud.PhonePreview = true;
        app.boardView.SetDebug(true);
        return new { frame = Time.frameCount, app.Round.Phase };
    }
    public static async Task<object> CapturePortrait()
    {
        var assembly = typeof(UnityEditor.Editor).Assembly;
        var flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.FlattenHierarchy;
        var sizesType = assembly.GetType("UnityEditor.GameViewSizes");
        var sizes = sizesType.GetProperty("instance", flags).GetValue(null);
        var group = sizesType.GetProperty("currentGroup", flags).GetValue(sizes);
        var groupType = group.GetType();
        var sizeType = assembly.GetType("UnityEditor.GameViewSize");
        var modeType = assembly.GetType("UnityEditor.GameViewSizeType");
        var size = Activator.CreateInstance(sizeType, Enum.Parse(modeType, "FixedResolution"), 720, 1280, "Feedback verification");
        int index = (int)groupType.GetMethod("GetTotalCount").Invoke(group, null);
        groupType.GetMethod("AddCustomSize").Invoke(group, new[] { size });
        var viewType = assembly.GetType("UnityEditor.GameView");
        var view = EditorWindow.GetWindow(viewType);
        var selected = viewType.GetProperty("selectedSizeIndex", flags);
        int previous = (int)selected.GetValue(view);
        try
        {
            selected.SetValue(view, index); view.Repaint();
            await Task.Delay(600);
            UnityEngine.Object.FindAnyObjectByType<PrototypeBootstrap>().boardView.SetDebug(true);
            await Task.Delay(100);
            string path = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "Logs", "feedback-phone-portrait.png");
            ScreenCapture.CaptureScreenshot(path);
            await Task.Delay(600);
            return new { path, width = Screen.width, height = Screen.height };
        }
        finally
        {
            selected.SetValue(view, previous);
            groupType.GetMethod("RemoveCustomSize").Invoke(group, new object[] { index });
        }
    }
}
