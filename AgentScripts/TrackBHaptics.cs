using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using MoleHunt.Shared;
using MoleHunt.TrackB;

public static class TrackBHaptics
{
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        Debug.Log("HAPTICS PASS: " + message);
    }

    public static object Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Stop Play first.");
        var original = SceneManager.GetActiveScene();
        var scene = SceneManager.GetSceneByPath(MoleHunt.Editor.DemoBuildMenu.TrackB);
        bool opened = !scene.IsValid() || !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(MoleHunt.Editor.DemoBuildMenu.TrackB, OpenSceneMode.Additive);
        if (scene.isDirty) throw new Exception("Save the current Track B edits first.");
        try
        {
            var demo = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ARSoundDemo>(true)).Single();
            Undo.RecordObject(demo, "Enable distance vibration");
            demo.useVibration = true;
            demo.vibrationStrength = 0.85f;
            EditorUtility.SetDirty(demo);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return new { scene = scene.path, demo.useVibration, demo.vibrationStrength, followsFinalAudio = true };
        }
        finally
        {
            if (opened) EditorSceneManager.CloseScene(scene, true);
            SceneManager.SetActiveScene(original);
        }
    }

    public static object Rules()
    {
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
        return new { stereoEnvelopeVerified = true, permissionVerified = true };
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

    public static async Task<object> Live()
    {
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

    public static object Build()
    {
        MoleHunt.Editor.DemoBuildMenu.BuildAndroid();
        return new { apk = "Builds/Android/TrackB_ARSound.apk", result = File.ReadAllText("Builds/Android/build-result.txt") };
    }
}
