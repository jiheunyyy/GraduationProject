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

public static class VerifyTrackAGame
{
    static readonly List<string> checks = new List<string>();
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("FAILED: " + message);
        checks.Add(message);
    }

    public static object Rules() => new
    {
        captures = CaptureRules(),
        navigation = NavigationRules(),
        redirection = RedirectRules(),
        pacing = PacingRules()
    };

    public static object PacingRules()
    {
        checks.Clear();
        var model = new MoleSimulation(new[] { Vector3.zero, Vector3.right * 2 }, 25);
        for (int i = 0; i < 600 && !model.Moving; i++) model.Tick(0.01f);
        Check(model.Moving, "Default session starts moving");
        Vector3 before = model.Position;
        model.Tick(0.1f);
        Check(Mathf.Abs(Vector3.Distance(before, model.Position) - 0.05f) < 0.001f, "Default speed is 0.5 metres per second");
        for (int i = 0; i < 600 && model.Arrivals == 0; i++) model.Tick(0.01f);
        Check(model.Arrivals == 1, "Arrives at destination");
        model.Tick(0.6f);
        Check(model.SurfaceProgress < 0.25f && model.Emergence > 0.45f && model.Emergence < 0.55f, "Rising motion remains visible for 1.2 seconds");
        model.Tick(0.61f);
        Check(model.Emergence > 0.99f, "Fully surfaced after rising");
        model.Tick(2.38f);
        Check(model.Emergence > 0.99f && !model.Moving, "Rests above ground for 2.4 seconds");
        model.Tick(0.61f);
        Check(model.SurfaceProgress > 0.75f && model.Emergence > 0.45f && model.Emergence < 0.55f, "Descending motion remains visible for 1.2 seconds");
        model.Tick(0.61f);
        Check(model.Moving && model.Emergence == 0, "Returns underground after the full 4.8 second cycle");
        return new { passed = checks.Count, checks = checks.ToArray() };
    }

    public static object CaptureRules()
    {
        checks.Clear();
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

    public static object NavigationRules()
    {
        checks.Clear();
        for (int seed = 0; seed < 100; seed++)
        {
            var holes = BurrowNavigation.RandomHoles(6, seed);
            for (int i = 0; i < holes.Length; i++)
            {
                Check(Mathf.Abs(holes[i].x) <= 3 && Mathf.Abs(holes[i].z) <= 3, "Layout in bounds");
                for (int j = 0; j < i; j++) Check(Vector3.Distance(holes[i], holes[j]) >= 1.5f, "No overlapping holes");
            }
        }
        Check(BurrowNavigation.RandomHoles(6, 25).SequenceEqual(BurrowNavigation.RandomHoles(6, 25)), "Same seed reproduces layout");
        Check(!BurrowNavigation.RandomHoles(6, 25).SequenceEqual(BurrowNavigation.RandomHoles(6, 26)), "Different seeds change layout");
        var grid = new BurrowNavigation();
        var from = new Vector3(-2, -0.095f, 0);
        var to = new Vector3(2, -0.095f, 0);
        grid.SetObstacle(BurrowNavigation.Cell(Vector3.zero), true);
        var path = grid.FindPath(from, to);
        Check(path != null && path.Any(p => Mathf.Abs(p.z) >= 1), "Route detours around obstacle");
        Vector3 previous = from;
        foreach (var p in path) { Check(grid.SegmentClear(previous, p), "Every route segment clears obstacle"); previous = p; }
        var model = new MoleSimulation(new[] { from, to }, 25, 1, 0.2f, grid);
        model.Tick(1.3f);
        Check(model.Moving, "Mole moving on detour");
        grid.SetObstacle(BurrowNavigation.Cell(from), true);
        grid.SetObstacle(BurrowNavigation.Cell(to), true);
        model.Tick(0.02f);
        Check(model.Blocked && !model.Moving && model.ReachableHoles == 0, "No alternative burrow stops mole");
        var stopped = model.Position;
        model.Tick(1);
        Check(model.Position == stopped, "Blocked mole does not cross obstacle");
        grid.Clear(); model.Tick(0.02f);
        Check(model.Moving && !model.Blocked, "Removing wall resumes navigation");
        bool surfaced = false;
        for (int i = 0; i < 400; i++) { model.Tick(0.02f); surfaced |= model.Emergence > 0.8f; }
        Check(surfaced, "Mole emerges at arrival");
        for (int i = 0; i < 200 && !model.Moving; i++) model.Tick(0.02f);
        Check(model.Moving && model.Emergence == 0, "Mole hidden during underground travel");
        return new { passed = checks.Count, scenarios = checks.Distinct().ToArray() };
    }

    public static object RedirectRules()
    {
        checks.Clear();
        for (int seed = 0; seed < 20; seed++)
        {
            var grid = new BurrowNavigation();
            var holes = new[] { new Vector3(-3, 0, 0), new Vector3(3, 0, 0), new Vector3(0, 0, 3) };
            var model = new MoleSimulation(holes, seed, 1, 0.1f, grid);
            model.Tick(1);
            int original = model.Destination;
            Vector3 obstruction = model.Path[(model.Waypoint + model.Path.Count - 1) / 2];
            grid.SetObstacle(BurrowNavigation.Cell(obstruction), true);
            Check(grid.FindPath(model.Position, holes[original]) != null, "Old destination still reachable by detour");
            Vector3 before = model.Position;
            model.Tick(0.01f);
            Check(model.Moving && model.Destination != original, "Obstructed route chooses a different burrow despite available detour");
            Check(Vector3.Distance(before, model.Position) <= 0.0101f, "Redirection preserves position and speed");
            Vector3 previous = model.Position;
            for (int i = model.Waypoint; i < model.Path.Count; i++)
            { Check(grid.SegmentClear(previous, model.Path[i]), "New route avoids obstacle"); previous = model.Path[i]; }
            int redirected = model.Destination;
            grid.SetObstacle(BurrowNavigation.Cell(new Vector3(-4, 0, -4)), true);
            model.Tick(0.01f);
            Check(model.Destination == redirected, "Unrelated obstacle does not change target");
            grid.SetObstacle(BurrowNavigation.Cell(obstruction), false);
            model.Tick(0.01f);
            Check(model.Destination == redirected, "Removing obstacle does not undo target choice");
        }
        return new { passed = checks.Count, scenarios = checks.Distinct().ToArray() };
    }

    public static object Scenes()
    {
        checks.Clear();
        if (EditorApplication.isPlaying) throw new Exception("Stop Play mode for scene verification.");
        var original = SceneManager.GetActiveScene();
        string path = MoleHunt.Editor.DemoBuildMenu.TrackA;
        var existing = SceneManager.GetSceneByPath(path);
        bool opened = !existing.IsValid() || !existing.isLoaded;
        var scene = opened ? EditorSceneManager.OpenScene(path, OpenSceneMode.Additive) : existing;
        try
        {
            var components = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<Component>(true)).ToArray();
            Check(!components.Any(x => x == null), path + ": no missing scripts");
            Check(components.OfType<AudioListener>().Count(x => x.enabled && x.gameObject.activeInHierarchy) == 1, path + ": one active listener");
                var game = components.OfType<TrackAGame>().Single();
                Check(game.holes.Length == 6 && game.holes.All(x => x != null), "Track A six hole references");
                Check(game.playerCamera && game.beacon && game.trapMarker && game.debugMarker, "Track A camera, sound and marker references");
                Check(!game.debugMarker.gameObject.activeSelf && !game.trapMarker.gameObject.activeSelf, "Track A starts with hidden debug/trap markers");
                Check(!components.OfType<ARSession>().Any(), "Track A has no AR session");
            return new { passed = checks.Count, checks = checks.ToArray() };
        }
        finally
        {
            if (opened) EditorSceneManager.CloseScene(scene, true);
            if (original.IsValid() && original.isLoaded) SceneManager.SetActiveScene(original);
        }
    }

    public static object Live()
    {
        checks.Clear();
        Check(EditorApplication.isPlaying, "Play mode active");
        var game = UnityEngine.Object.FindAnyObjectByType<TrackAGame>();
        Check(game != null && game.Simulation != null, "Track A initialized");
        Check(game.Simulation.Arrivals > 0, "Mole arrived at another hole during live Play");
        Check(game.moleVisual && game.obstacleMaterial, "Mole visual and obstacle material wired");
        Check(!game.debugMarker.gameObject.activeSelf, "Mole remains hidden in normal play");
        return new { passed = checks.Count, frame = Time.frameCount, arrivals = game.Simulation.Arrivals, checks = checks.ToArray() };
    }

    public static async Task<object> LiveRedirect()
    {
        var game = UnityEngine.Object.FindAnyObjectByType<TrackAGame>();
        game.Restart(25);
        var start = DateTime.UtcNow;
        while (!game.Simulation.Moving && (DateTime.UtcNow - start).TotalSeconds < 8) await Task.Delay(50);
        if (!game.Simulation.Moving) throw new Exception("Mole did not start moving.");
        int before = game.Simulation.Destination;
        bool placed = false;
        var route = game.Simulation.Path.ToArray();
        for (int i = game.Simulation.Waypoint; i < route.Length; i++)
            if (game.ToggleObstacle(route[i])) { placed = true; break; }
        if (!placed) throw new Exception("No valid obstacle placement on live route.");
        await Task.Delay(150);
        int after = game.Simulation.Destination;
        // Returning to the departure burrow may finish immediately if the obstacle is placed just after departure.
        if (before == after || game.Simulation.Blocked) throw new Exception($"Live obstacle did not redirect mole: {before} -> {after}, blocked={game.Simulation.Blocked}.");
        return new { beforeHole = before + 1, afterHole = after + 1, arrivals = game.Simulation.Arrivals, obstacles = game.Navigation.ObstacleCount, frame = Time.frameCount };
    }

    public static async Task<object> Exercise()
    {
        checks.Clear();
        var game = UnityEngine.Object.FindAnyObjectByType<TrackAGame>();
        game.Restart(25);
        Vector3[] oldLayout = game.holes.Select(h => h.position).ToArray();
        game.Restart(26);
        Check(!oldLayout.SequenceEqual(game.holes.Select(h => h.position)), "Restart changes live hole transforms");
        bool placed = false;
        Vector3 obstaclePoint = Vector3.zero;
        for (int z = -4; z <= 4 && !placed; z++)
        for (int x = -4; x <= 4 && !placed; x++)
        {
            obstaclePoint = new Vector3(x * 0.5f, 0, z * 0.5f);
            placed = game.ToggleObstacle(obstaclePoint);
        }
        Check(placed && game.Navigation.ObstacleCount == 1, "Live obstacle placement updates planner");
        Check(game.ToggleObstacle(obstaclePoint) && game.Navigation.ObstacleCount == 0, "Live obstacle removal updates planner");
        var started = DateTime.UtcNow;
        while (!game.Simulation.Moving && (DateTime.UtcNow - started).TotalSeconds < 10) await Task.Delay(50);
        Check(game.Simulation.Moving, "Live simulation leaves starting hole");
        game.Simulation.PlaceTrap(game.Simulation.Destination);
        bool surfaced = false, captured = false;
        while ((DateTime.UtcNow - started).TotalSeconds < 28)
        {
            await Task.Delay(30);
            captured |= game.Simulation.Captures > 0;
            if (game.Simulation.Emergence > 0.9f && game.moleVisual.gameObject.activeSelf)
            {
                surfaced = true;
                game.playerCamera.GetComponent<DesktopExplorer>().enabled = false;
                game.playerCamera.transform.position = game.moleVisual.position + new Vector3(0, 1.5f, -2.7f);
                game.playerCamera.transform.LookAt(game.moleVisual.position);
                Time.timeScale = 0;
                break;
            }
        }
        Check(surfaced, "Mole visual emerges during live arrival");
        Check(captured, "Trap capture preserved with navigation");
        return new { passed = checks.Count, checks = checks.ToArray(), frozenForScreenshot = true };
    }

}
