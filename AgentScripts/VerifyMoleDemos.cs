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

public static class VerifyMoleDemos
{
    static readonly List<string> checks = new List<string>();
    static void Check(bool condition, string description)
    {
        if (!condition) throw new Exception("FAILED: " + description);
        checks.Add(description);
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
        var positions = new[] { Vector3.zero, new Vector3(2, 0, 0), new Vector3(1, 0, 2) };
        var model = new MoleSimulation(positions, 25, 1, 0.1f);
        model.Tick(0.15f);
        Check(model.Moving && model.Position != positions[0], "Mole leaves initial hole");
        model.PlaceTrap(model.Destination);
        int destination = model.Destination;
        for (int i = 0; i < 300 && model.Captures == 0; i++) model.Tick(0.02f);
        Check(model.Captures == 1 && model.CurrentHole == destination, "Trap catches mole on destination arrival");
        Check(model.TrapHole == -1 && model.TrapRemaining == 0, "Catch consumes trap");
        model.PlaceTrap(model.CurrentHole);
        Check(model.Captures == 1, "Placing on occupied hole does not catch immediately");
        model.Reset(); model.PlaceTrap(1, 0.05f); model.Tick(0.06f);
        Check(model.TrapHole == -1 && model.Captures == 0, "Expired trap cannot catch");
        model.PlaceTrap(0); model.PlaceTrap(2);
        Check(model.TrapHole == 2, "Trap relocation replaces previous trap");
        model.Reset();
        Check(model.Captures == 0 && model.Arrivals == 0 && model.TrapHole == -1 && model.Position == positions[0], "Reset clears round state");
        model.Tick(60);
        Check(model.Arrivals > 5, "Mole continues moving across multiple arrivals");
        var second = new MoleSimulation(positions, 25, 1, 0.1f);
        for (int i = 0; i < 3000; i++) second.Tick(0.02f);
        Check(second.Arrivals > 5, "Frame-sized updates advance simulation");
        bool invalid = false;
        try { model.PlaceTrap(4); } catch (ArgumentOutOfRangeException) { invalid = true; }
        Check(invalid, "Out-of-range hole rejected");
        return new { passed = checks.Count, checks = checks.ToArray() };
    }

    public static object Scenes()
    {
        checks.Clear();
        if (EditorApplication.isPlaying) throw new Exception("Stop Play mode for scene verification.");
        var original = SceneManager.GetActiveScene();
        foreach (var path in new[] { MoleHunt.Editor.DemoBuildMenu.TrackA, MoleHunt.Editor.DemoBuildMenu.TrackB })
        {
            var existing = SceneManager.GetSceneByPath(path);
            bool opened = !existing.IsValid() || !existing.isLoaded;
            var scene = opened ? EditorSceneManager.OpenScene(path, OpenSceneMode.Additive) : existing;
            try
            {
                var components = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<Component>(true)).ToArray();
                Check(!components.Any(x => x == null), path + ": no missing scripts");
                Check(components.OfType<AudioListener>().Count(x => x.enabled && x.gameObject.activeInHierarchy) == 1, path + ": one active listener");
                if (path == MoleHunt.Editor.DemoBuildMenu.TrackA)
                {
                    var game = components.OfType<TrackAGame>().Single();
                    Check(game.holes.Length == 6 && game.holes.All(x => x != null), "Track A six hole references");
                    Check(game.playerCamera && game.beacon && game.trapMarker && game.debugMarker, "Track A camera, sound and marker references");
                    Check(!game.debugMarker.gameObject.activeSelf && !game.trapMarker.gameObject.activeSelf, "Track A starts with hidden debug/trap markers");
                    Check(!components.OfType<ARSession>().Any(), "Track A has no AR session");
                }
                else
                {
                    var demo = components.OfType<ARSoundDemo>().Single();
                    Check(demo.arCamera && demo.raycasts && demo.planes && demo.anchors && demo.markerMaterial, "Track B AR references");
                    Check(demo.planes.requestedDetectionMode == UnityEngine.XR.ARSubsystems.PlaneDetectionMode.Horizontal, "Track B horizontal plane setting persisted");
                    Check(components.OfType<ARSession>().Single().gameObject.activeInHierarchy, "Track B AR session enabled");
                    Check(!components.OfType<Canvas>().Any(x => x.gameObject.activeInHierarchy), "Track B template UI disabled");
                    Check(!components.OfType<TrackAGame>().Any(), "Track B contains no game logic");
                }
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }
        SceneManager.SetActiveScene(original);
        return new { passed = checks.Count, checks = checks.ToArray() };
    }

    public static object PlayA()
    {
        checks.Clear();
        Check(EditorApplication.isPlaying, "Play mode active");
        var game = UnityEngine.Object.FindAnyObjectByType<TrackAGame>();
        Check(game != null && game.Simulation != null, "Track A initialized");
        Check(game.Simulation.Arrivals > 0, "Mole arrived at another hole during live Play");
        Check(Vector3.Distance(game.beacon.transform.position, game.Simulation.Position) < 0.1f, "Audio source follows moving mole");
        var source = game.beacon.GetComponent<AudioSource>();
        Check(source.isPlaying && source.clip.channels == 1 && source.spatialBlend == 1, "Mono beacon playing in 3D");
        Check(!game.debugMarker.gameObject.activeSelf, "Mole remains hidden in normal play");
        return new { passed = checks.Count, frame = Time.frameCount, arrivals = game.Simulation.Arrivals, checks = checks.ToArray() };
    }

    public static object PlayB()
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
}
