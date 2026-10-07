using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.ARFoundation;
using MoleHunt.Shared;
using MoleHunt.TrackA;
using MoleHunt.TrackB;
using System.Threading.Tasks;
using System.IO;
using System.Xml.Linq;

public static class VerifyAudioHaptics
{
    static readonly List<string> checks = new List<string>();
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("FAILED: " + message);
        checks.Add(message);
    }

    public static object Rules()
    {
        checks.Clear();
        float front = DirectionalBeacon.DirectionGain(Vector3.forward, Vector3.forward, 4);
        float side = DirectionalBeacon.DirectionGain(Vector3.forward, Vector3.right, 4);
        float back = DirectionalBeacon.DirectionGain(Vector3.forward, Vector3.back, 4);
        Check(front > side && side > back, "Direction gain: front > side > back");
        Check(Mathf.Approximately(front, 1) && Mathf.Approximately(back, 0.12f), "Direction endpoint levels");
        Check(Mathf.Approximately(front, DirectionalBeacon.DirectionGain(new Vector3(0, -1, 1), new Vector3(0, -2, 1), 4)), "Pitch does not change horizontal bearing gain");
        Check(DirectionalBeacon.DirectionGain(Vector3.forward, Vector3.zero, 4) == 1, "Source directly below is finite and audible");
        Check(DistanceHaptics.TapMilliseconds == 35, "A knock is a single short 35 ms tap");
        Check(DistanceHaptics.FallbackInterval(0.1f) > 1.4f && DistanceHaptics.FallbackInterval(1) < 0.3f,
            "Unsupported amplitude control falls back to slow distant and fast nearby taps");
        Check(DistanceHaptics.StereoRms(new float[4], new float[4]) == 0, "Silence gives zero vibration envelope");
        float leftOnly = DistanceHaptics.StereoRms(new[] { 1f, -1f }, new float[2]);
        float rightOnly = DistanceHaptics.StereoRms(new float[2], new[] { 1f, -1f });
        Check(Mathf.Abs(leftOnly - rightOnly) < 0.0001f && leftOnly > 0,
            "HRTF energy from either ear contributes equally");
        Check(DistanceHaptics.StereoRms(new[] { float.NaN }, new[] { 1f }) == 0,
            "Invalid audio samples do not vibrate");
        string path = Path.Combine(Application.temporaryCachePath, "haptics-manifest-test.xml");
        File.WriteAllText(path, "<manifest xmlns:android=\"http://schemas.android.com/apk/res/android\" package=\"test.app\"><uses-permission android:name=\"android.permission.CAMERA\"/><application/></manifest>");
        try
        {
            MoleHunt.Editor.VibrationPermission.AddToManifest(path);
            MoleHunt.Editor.VibrationPermission.AddToManifest(path);
            var xml = XDocument.Load(path);
            XNamespace android = "http://schemas.android.com/apk/res/android";
            Check(xml.Root.Elements("uses-permission").Count(e => (string)e.Attribute(android + "name") == "android.permission.VIBRATE") == 1,
                "Permission is inserted once across incremental builds");
            Check(xml.Root.Elements("uses-permission").Any(e => (string)e.Attribute(android + "name") == "android.permission.CAMERA")
                && xml.Root.Element("application") != null, "AR camera permission and application are preserved");
        }
        finally { File.Delete(path); }
        return new { passed = checks.Count, checks = checks.ToArray(), stereoEnvelopeVerified = true, permissionVerified = true };
    }

    public static object Scenes()
    {
        checks.Clear();
        if (EditorApplication.isPlaying) throw new Exception("Stop Play mode for scene verification.");
        var original = SceneManager.GetActiveScene();
        string path = MoleHunt.Editor.DemoBuildMenu.TrackB;
        var existing = SceneManager.GetSceneByPath(path);
        bool opened = !existing.IsValid() || !existing.isLoaded;
        var scene = opened ? EditorSceneManager.OpenScene(path, OpenSceneMode.Additive) : existing;
        try
        {
            var components = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<Component>(true)).ToArray();
            Check(!components.Any(x => x == null), path + ": no missing scripts");
            Check(components.OfType<AudioListener>().Count(x => x.enabled && x.gameObject.activeInHierarchy) == 1, path + ": one active listener");
                var demo = components.OfType<ARSoundDemo>().Single();
                Check(demo.arCamera && demo.raycasts && demo.planes && demo.anchors && demo.markerMaterial, "Track B AR references");
                Check(demo.planes.requestedDetectionMode == UnityEngine.XR.ARSubsystems.PlaneDetectionMode.Horizontal, "Track B horizontal plane setting persisted");
                Check(components.OfType<ARSession>().Single().gameObject.activeInHierarchy, "Track B AR session enabled");
                Check(!components.OfType<Canvas>().Any(x => x.gameObject.activeInHierarchy), "Track B template UI disabled");
                Check(!components.OfType<TrackAGame>().Any(), "Track B contains no game logic");
            return new { passed = checks.Count, checks = checks.ToArray() };
        }
        finally
        {
            if (opened) EditorSceneManager.CloseScene(scene, true);
            if (original.IsValid() && original.isLoaded) SceneManager.SetActiveScene(original);
        }
    }

    public static object TrackAPlayback()
    {
        checks.Clear();
        var game = UnityEngine.Object.FindAnyObjectByType<TrackAGame>();
        Check(game && game.Simulation != null, "Track A running");
        Check(game.beacon.HrtfActive, "Steam Audio spatializer enabled on beacon");
        var audio = game.beacon.GetComponent<AudioSource>();
        Check(audio.isPlaying, "Audio source playing");
        Check(AudioSettings.GetSpatializerPluginName() == "Steam Audio Spatializer", "Steam Audio selected");
        Check(SteamAudio.SteamAudioManager.CurrentHRTF != null, "Steam Audio manager initialized HRTF");
        Check(Vector3.Distance(game.beacon.transform.position, game.Simulation.Position) < 0.1f, "Audio source follows moving mole");
        var source = game.beacon.GetComponent<AudioSource>();
        Check(source.isPlaying && source.clip.channels == 1 && source.spatialBlend == 1, "Mono beacon playing in 3D");
        float parameter;
        Check(game.beacon.GetComponent<AudioSource>().GetSpatializerFloat(0, out parameter), "Native spatializer exposes DSP parameters");
        return new { passed = checks.Count, frame = Time.frameCount, seed = game.SessionSeed, arrivals = game.Simulation.Arrivals, checks };
    }

    public static object TrackBPlacement()
    {
        checks.Clear();
        var demo = UnityEngine.Object.FindAnyObjectByType<ARSoundDemo>();
        Check(EditorApplication.isPlaying && demo, "Track B running");
        Check(ARSession.state == UnityEngine.XR.ARFoundation.ARSessionState.SessionTracking, "XR Simulation session tracking");
        Check(demo.planes.trackables.count > 0 && demo.HasSurface, "Detected plane hit by centre ray");
        Check(demo.Beacon != null, "Sound placed on detected surface");
        Check(demo.Beacon.GetComponentInParent<ARAnchor>() != null, "Sound parented to AR anchor");
        Check(demo.Beacon.signalEnabled && demo.Beacon.GetComponent<AudioSource>().isPlaying, "Tracked anchor produces playing signal");
        Check(demo.Beacon.listener == demo.arCamera.transform, "Sound uses AR camera pose");
        return new { passed = checks.Count, checks = checks.ToArray() };
    }

    public static async Task<object> TrackBModeSwitches()
    {
        checks.Clear();
        var demo = UnityEngine.Object.FindAnyObjectByType<MoleHunt.TrackB.ARSoundDemo>();
        Check(demo && demo.Beacon, "AR anchored beacon placed");
        Check(SteamAudio.SteamAudioManager.CurrentHRTF != null, "Steam Audio manager initialized HRTF");
        var source = demo.Beacon.GetComponent<AudioSource>();
        demo.audioMode = DetectionAudioMode.SpatialOnly; demo.useHrtf = true;
        await Task.Delay(200);
        float parameter;
        Check(source.spatialize && source.GetSpatializerFloat(0, out parameter), "HRTF DSP active in spatial mode");
        var samples = new float[4096];
        float maximum = 0;
        for (int i = 0; i < 20; i++)
        {
            AudioListener.GetOutputData(samples, 0);
            maximum = Mathf.Max(maximum, samples.Max(x => Mathf.Abs(x)));
            await Task.Delay(50);
        }
        Check(maximum > 0.00001f, "HRTF mode produces nonzero mixed audio");
        demo.useHrtf = false;
        await Task.Delay(200);
        Check(!source.spatialize && source.spatialBlend == 1, "HRTF OFF keeps standard Unity 3D audio");
        demo.useHrtf = true; demo.audioMode = DetectionAudioMode.DirectionalOnly;
        await Task.Delay(200);
        Check(!source.spatialize && source.spatialBlend == 0, "Mono mode bypasses HRTF");
        demo.audioMode = DetectionAudioMode.SpatialAndDirectional;
        await Task.Delay(200);
        Check(source.spatialize && source.spatialBlend == 1, "Combined mode restores HRTF");
        return new { passed = checks.Count, outputPeak = maximum, checks = checks.ToArray() };
    }

    public struct Levels
    {
        public float strength, rms, tapPeak;
        public int active, silent;
    }

    static async Task<Levels> Observe(DistanceHaptics haptics)
    {
        var levels = new Levels();
        haptics.Stop();
        for (int i = 0; i < 45; i++)
        {
            await Task.Delay(10);
            levels.strength = Mathf.Max(levels.strength, haptics.CurrentStrength);
            levels.rms = Mathf.Max(levels.rms, haptics.OutputRms);
            levels.tapPeak = Mathf.Max(levels.tapPeak, haptics.LastPulseStrength);
            if (haptics.CurrentStrength > 0.005f) levels.active++; else levels.silent++;
        }
        return levels;
    }

    public static async Task<object> LiveHaptics()
    {
        checks.Clear();
        if (!Application.isPlaying) throw new Exception("Enter Play mode first.");
        var listener = UnityEngine.Object.FindAnyObjectByType<AudioListener>();
        Check(listener, "A live audio listener exists");
        var viewer = listener.transform;
        var originalRotation = viewer.rotation;
        var sources = UnityEngine.Object.FindObjectsByType<AudioSource>();
        var muteStates = sources.Select(s => s.mute).ToArray();
        foreach (var source in sources) source.mute = true;
        var explorer = viewer.GetComponent<MoleHunt.TrackA.DesktopExplorer>();
        bool explorerEnabled = explorer && explorer.enabled;
        if (explorer) explorer.enabled = false;
        var target = new GameObject("HRTF haptics test sound");
        bool oldListenerPause = AudioListener.pause;
        float oldListenerVolume = AudioListener.volume;
        try
        {
            AudioListener.pause = false;
            AudioListener.volume = 1;
            viewer.rotation = Quaternion.identity;
            target.transform.position = viewer.position + Vector3.forward;
            var beacon = target.AddComponent<DirectionalBeacon>();
            beacon.listener = viewer;
            beacon.mode = DetectionAudioMode.SpatialAndDirectional;
            beacon.useHrtf = true;
            var haptics = target.AddComponent<DistanceHaptics>();
            haptics.SendMessage("OnApplicationFocus", true);
            await Task.Delay(300);
            int frames = Time.frameCount;
            var front = await Observe(haptics);
            Check(Time.frameCount > frames, "Actual player and audio loops advance");
            Check(beacon.HrtfActive, "Steam Audio HRTF is active during envelope measurements");
            Check(front.strength > 0.05f && front.rms > 0.001f, "HRTF output drives nonzero vibration");
            Check(front.active > 0 && front.silent > 0, "Vibration follows audible pulse and silence windows");

            viewer.rotation = Quaternion.Euler(0, 180, 0);
            await Task.Delay(180);
            var behind = await Observe(haptics);
            Check(behind.rms < front.rms * 0.5f && behind.strength < front.strength * 0.5f,
                "Turning away attenuates both final audio and vibration");
            viewer.rotation = Quaternion.identity;
            beacon.masterVolume = 0.225f;
            await Task.Delay(180);
            var halfVolume = await Observe(haptics);
            Check(halfVolume.strength < front.strength * 0.7f && halfVolume.strength > front.strength * 0.3f,
                "Halving sound volume also halves the vibration envelope");

            beacon.masterVolume = 0.45f;
            target.transform.position = viewer.position + Vector3.forward * 10;
            await Task.Delay(180);
            var far = await Observe(haptics);
            Check(far.strength > 0 && far.strength < front.strength * 0.35f,
                "Vibration follows the same distance rolloff as the sound");
            target.transform.position = viewer.position + Vector3.forward;
            beacon.mode = DetectionAudioMode.SpatialOnly;
            viewer.rotation = Quaternion.Euler(0, 180, 0);
            await Task.Delay(180);
            var spatialOnly = await Observe(haptics);
            Check(spatialOnly.strength > behind.strength * 2,
                "Removing directional attenuation changes sound and vibration together");

            beacon.groundProximity = true;
            beacon.nearDistance = 0.2f;
            beacon.farDistance = 3f;
            beacon.nearFieldRadius = 0.35f;
            beacon.mode = DetectionAudioMode.SpatialAndDirectional;
            viewer.rotation = Quaternion.identity;
            target.transform.position = viewer.position + new Vector3(0, -1.5f, 2);
            await Task.Delay(200);
            var approaching = await Observe(haptics);
            target.transform.position = viewer.position + new Vector3(0, -1.5f, 1);
            await Task.Delay(200);
            var oneMetre = await Observe(haptics);
            Check(oneMetre.rms > approaching.rms * 2.5f && oneMetre.tapPeak > approaching.tapPeak * 2,
                "One metre is distinctly stronger than two metres in audio and submitted motor amplitude");
            target.transform.position = viewer.position + new Vector3(0, -1.5f, 0.6f);
            await Task.Delay(200);
            var close = await Observe(haptics);
            target.transform.position = viewer.position + Vector3.down * 1.5f;
            viewer.rotation = Quaternion.Euler(65, 180, 0);
            await Task.Delay(200);
            var atTarget = await Observe(haptics);
            Check(atTarget.rms >= close.rms * 0.95f && atTarget.rms > approaching.rms,
                "Floor target is loudest directly above it regardless of camera bearing and height");
            Check(atTarget.strength >= close.strength * 0.95f,
                "Vibration does not drop at the target");
            Check(atTarget.tapPeak > approaching.tapPeak * 5 && haptics.LastPulseDurationMs == 35,
                "Target gives a short strong knock; distant motor amplitude is at least five times smaller");
            target.transform.position = viewer.position + new Vector3(0, -1.5f, -0.2f);
            await Task.Delay(200);
            var crossed = await Observe(haptics);
            Check(crossed.rms >= atTarget.rms * 0.95f,
                "Crossing the floor target does not abruptly silence its near field");
            int firstPulse = haptics.RequestedPulses;
            double began = AudioSettings.dspTime;
            await Task.Delay(1050);
            int requests = haptics.RequestedPulses - firstPulse;
            double elapsed = AudioSettings.dspTime - began;
            Check(requests >= 2 && requests <= Mathf.CeilToInt((float)elapsed * DirectionalBeacon.PulsesPerSecond) + 1,
                "Only one hardware waveform is submitted per sound pulse");

            beacon.signalEnabled = false;
            await Task.Delay(80);
            int stoppedAt = haptics.RequestedPulses;
            await Task.Delay(100);
            Check(haptics.CurrentStrength == 0 && haptics.RequestedPulses == stoppedAt,
                "Tracking loss cancels output immediately");
            beacon.signalEnabled = true;
            haptics.vibrationEnabled = false;
            await Task.Delay(80);
            Check(haptics.CurrentStrength == 0, "Vibration switch suppresses feedback");
            haptics.vibrationEnabled = true;
            beacon.masterVolume = 0;
            await Task.Delay(80);
            Check(haptics.CurrentStrength == 0, "Muting sound suppresses vibration");
            beacon.masterVolume = 0.45f;
            target.GetComponent<AudioSource>().Pause();
            await Task.Delay(80);
            Check(haptics.CurrentStrength == 0, "Paused sound suppresses vibration");
            target.GetComponent<AudioSource>().UnPause();
            haptics.SendMessage("OnApplicationPause", true);
            await Task.Delay(80);
            Check(haptics.CurrentStrength == 0, "Backgrounding cancels vibration");
            haptics.enabled = false;
            Check(haptics.CurrentStrength == 0, "Disabling source cancels vibration immediately");
            return new { front, behind, halfVolume, far, spatialOnly, approaching, oneMetre, close, atTarget, crossed, requests, elapsed };
        }
        finally
        {
            UnityEngine.Object.Destroy(target);
            for (int i = 0; i < sources.Length; i++) if (sources[i]) sources[i].mute = muteStates[i];
            viewer.rotation = originalRotation;
            if (explorer) explorer.enabled = explorerEnabled;
            AudioListener.pause = oldListenerPause;
            AudioListener.volume = oldListenerVolume;
        }
    }
}
