using System;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using MoleHunt.Prototype;

public static class DesktopBugSweep
{
    public static async Task<object> Preview()
    {
        var app = UnityEngine.Object.FindAnyObjectByType<PrototypeBootstrap>();
        app.BeginScanning(); app.Restart(); app.StartRound(); app.Round.Tick(app.settings.confirmationSeconds + .01f);
        app.Sensors.FreezeGame = true; app.hud.PhonePreview = true; app.boardView.SetDebug(false);
        app.UpdateHudVisibility();
        UnityEditor.EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView")).Focus();
        await Task.Delay(500);
        ScreenCapture.CaptureScreenshot("Builds/Reviews/desktop-bug-sweep.png");
        await Task.Delay(500);
        return new { app.hud.enabled, app.Round.Phase, frame = Time.frameCount };
    }
    public static async Task<object> Run()
    {
        var reports = new List<object>();
        var assembly = typeof(MoleHunt.Prototype.Editor.PrototypeVerification).Assembly;
        string[] suites = { "PrototypeVerification.Rules", "BiomeVerification.Run", "BehaviourVerification.Run", "DepthVerification.Run", "EventVerification.Run", "FieldPreparationVerification.Run", "FieldRenderingVerification.Run", "FloorColorVerification.Run", "FloorScanVerification.Run", "HapticVerification.Run", "InstallationVerification.Run", "InteractionVerification.Run", "QuestVerification.Run", "RecordVerification.Run", "RoundVerification.Run", "SensorVerification.Run", "StimulusVerification.Run", "TorchVerification.Run", "VisualSpacingVerification.Run", "VoiceVerification.Run", "PrototypeVerification.Live", "BehaviourVerification.Live", "RoundVerification.Live" };
        foreach (var suite in suites)
        {
            if (suite.EndsWith(".Live") != Application.isPlaying) continue;
            try
            {
                var parts = suite.Split('.');
                var method = assembly.GetType("MoleHunt.Prototype.Editor." + parts[0]).GetMethod(parts[1], BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                // The older round smoke test assumes a three-second countdown; the game now uses ten.
                if (suite == "RoundVerification.Live") { reports.Add(await RestartStress()); continue; }
                object result = method.Invoke(null, null);
                if (result is Task task) { await task; result = task.GetType().GetProperty("Result")?.GetValue(task); }
                reports.Add(new { suite, ok = true, result });
            }
            catch (Exception e) { reports.Add(new { suite, ok = false, error = (e.InnerException ?? e).ToString() }); }
        }
        return reports;
    }

    static async Task<object> RestartStress()
    {
        var app = UnityEngine.Object.FindAnyObjectByType<PrototypeBootstrap>();
        app.BeginScanning(); app.Sensors.FreezeGame = false;
        int checks = 0, baseline = 0;
        for (int round = 0; round < 20; round++)
        {
            app.Restart();
            if (!app.StartRound()) throw new Exception("Restart cannot start: " + round);
            if (round == 0)
            {
                double until = Time.realtimeSinceStartupAsDouble + app.settings.confirmationSeconds + 8;
                while (app.Round.Phase == MoleHunt.Prototype.Core.RoundPhase.Confirming && Time.realtimeSinceStartupAsDouble < until) await Task.Delay(100);
                if (app.Round.Phase != MoleHunt.Prototype.Core.RoundPhase.Playing || !app.audioOutput.Source.isPlaying) throw new Exception("Real countdown did not start movement/audio");
            }
            else app.Round.Tick(app.settings.confirmationSeconds + .01f);
            await Task.Delay(80);
            int count = app.ObjectView.GetComponentsInChildren<Transform>(true).Count(t => !t.GetComponentInParent<ObjectFeedbackLabel>(true));
            if (round == 0) baseline = count;
            if (count != baseline) throw new Exception("Object hierarchy grows on restart: " + baseline + " -> " + count);
            foreach (var state in app.ObjectStates) if (state.Uses != 0) throw new Exception("Object uses survive restart");
            for (int i = 0; i < app.ObjectStates.Count; i++) app.TouchObject(i, Vector2.zero);
            app.Sensors.FreezeGame = true;
            float elapsed = app.Simulation.Elapsed;
            await Task.Delay(80);
            if (app.Simulation.Elapsed != elapsed) throw new Exception("Simulation advances during pause");
            app.Sensors.FreezeGame = false;
            app.Round.Tick(200); await Task.Delay(80);
            if (app.Round.Phase != MoleHunt.Prototype.Core.RoundPhase.Lost || app.audioOutput.Source.isPlaying) throw new Exception("Timeout does not end and silence round");
            checks += 5;
        }
        return new { suite = "RestartStress", ok = true, rounds = 20, checks };
    }
}
