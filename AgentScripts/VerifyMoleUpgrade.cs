using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using MoleHunt.TrackA;
using MoleHunt.Shared;

public static class VerifyMoleUpgrade
{
    static List<string> checks = new List<string>();
    static void Check(bool valid, string text)
    {
        if (!valid) throw new Exception("FAILED: " + text);
        checks.Add(text);
    }

    public static object Rules()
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

    public static object PlayA()
    {
        checks.Clear();
        var game = UnityEngine.Object.FindAnyObjectByType<TrackAGame>();
        Check(game && game.Simulation != null, "Track A running");
        Check(game.moleVisual && game.obstacleMaterial, "Mole visual and obstacle material wired");
        Check(game.beacon.HrtfActive, "Steam Audio spatializer enabled on beacon");
        var audio = game.beacon.GetComponent<AudioSource>();
        Check(audio.isPlaying, "Audio source playing");
        Check(AudioSettings.GetSpatializerPluginName() == "Steam Audio Spatializer", "Steam Audio selected");
        Check(SteamAudio.SteamAudioManager.CurrentHRTF != null, "Steam Audio manager initialized HRTF");
        return new { passed = checks.Count, frame = Time.frameCount, seed = game.SessionSeed, arrivals = game.Simulation.Arrivals, checks };
    }

    public static async Task<object> ExerciseA()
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
        float parameter;
        Check(game.beacon.GetComponent<AudioSource>().GetSpatializerFloat(0, out parameter), "Native spatializer exposes DSP parameters");
        return new { passed = checks.Count, checks = checks.ToArray(), frozenForScreenshot = true };
    }

    public static async Task<object> AudioB()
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
}
