using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Editor;
using UnityEngine;

public static class DesktopBugSweep
{
    public static Task<object> Preview() =>
        VerificationScope.RunAsync(async scope =>
        {
            var app = UnityEngine.Object.FindAnyObjectByType<HuntSession>();
            app.BeginScanning();
            app.Restart();
            app.StartRound();
            app.Round.Tick(app.settings.confirmationSeconds + .01f);
            app.Sensors.FreezeGame = true;
            app.Hud.PhonePreview = true;
            app.BoardView.SetDebug(false);
            app.UpdateHudVisibility();
            UnityEditor
                .EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView"))
                .Focus();
            await Task.Delay(500);
            await VerificationScope.Capture(VerificationScope.ReviewDirectory + "/desktop-bug-sweep.png");
            return new
            {
                app.Hud.enabled,
                app.Round.Phase,
                frame = Time.frameCount,
            };
        });

    public static Task<object> Run() =>
        VerificationScope.RunAsync(
            () => Application.isPlaying ? VerificationScope.Runtime() : new VerificationScope(),
            async scope =>
            {
                var reports = new List<object>();
                var failures = new List<Exception>();
                var assembly = typeof(ArHunt.Editor.FoundationVerification).Assembly;
                string[] suites =
                {
                    "FoundationVerification.Rules",
                    "BiomeVerification.Run",
                    "BehaviourVerification.Run",
                    "DepthVerification.Run",
                    "EventVerification.Run",
                    "FieldPreparationVerification.Run",
                    "FieldRenderingVerification.Run",
                    "FloorColorVerification.Run",
                    "FloorScanVerification.Run",
                    "HapticVerification.Run",
                    "InstallationVerification.Run",
                    "InteractionVerification.Run",
                    "QuestVerification.Run",
                    "RecordVerification.Run",
                    "RoundVerification.Run",
                    "SensorVerification.Run",
                    "StimulusVerification.Run",
                    "TorchVerification.Run",
                    "VisualSpacingVerification.Run",
                    "VoiceVerification.Run",
                    "FoundationVerification.Live",
                    "BehaviourVerification.Live",
                    "RoundVerification.Live",
                    "InteractionVerification.Live",
                    "InteractionVerification.FeedbackAndOutlineLive",
                };
                foreach (var suite in suites)
                {
                    // Play-mode checks are the ones named ...Live (Live, FeedbackAndOutlineLive); the rest run in edit mode.
                    if (suite.EndsWith("Live") != Application.isPlaying)
                        continue;
                    try
                    {
                        var parts = suite.Split('.');
                        var method = assembly
                            .GetType("ArHunt.Editor." + parts[0])
                            .GetMethod(parts[1], BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                        // The older round smoke test assumes a three-second countdown; the game now uses ten.
                        if (suite == "RoundVerification.Live")
                        {
                            reports.Add(await RestartStress());
                            continue;
                        }
                        object result = method.Invoke(null, null);
                        if (result is Task task)
                        {
                            await task;
                            result = task.GetType().GetProperty("Result")?.GetValue(task);
                        }
                        reports.Add(
                            new
                            {
                                suite,
                                ok = true,
                                result,
                            }
                        );
                    }
                    catch (Exception e)
                    {
                        reports.Add(
                            new
                            {
                                suite,
                                ok = false,
                                error = (e.InnerException ?? e).ToString(),
                            }
                        );
                        failures.Add(new Exception(suite, e.InnerException ?? e));
                    }
                }
                if (failures.Count > 0)
                    throw new AggregateException(
                        "Desktop sweep failed: "
                            + string.Join("; ", failures.Select(e => e.Message + ": " + e.InnerException?.Message)),
                        failures
                    );
                return reports;
            }
        );

    static async Task<object> RestartStress()
    {
        var app = UnityEngine.Object.FindAnyObjectByType<HuntSession>();
        app.BeginScanning();
        app.Sensors.FreezeGame = false;
        int checks = 0;
        for (int round = 0; round < 20; round++)
        {
            var previousRoots = app.ObjectView.transform.Cast<Transform>().ToArray();
            app.Restart();
            if (!app.StartRound())
                throw new Exception("Restart cannot start: " + round);
            if (round == 0)
            {
                double until = Time.realtimeSinceStartupAsDouble + app.settings.confirmationSeconds + 8;
                while (
                    app.Round.Phase == ArHunt.Core.RoundPhase.Confirming && Time.realtimeSinceStartupAsDouble < until
                )
                    await Task.Delay(100);
                if (app.Round.Phase != ArHunt.Core.RoundPhase.Playing || !app.audioOutput.Source.isPlaying)
                    throw new Exception("Real countdown did not start movement/audio");
            }
            else
                app.Round.Tick(app.settings.confirmationSeconds + .01f);
            await Task.Delay(80);
            // Random layouts can contain different models/stock counts. Check actual ownership, not equal hierarchy size.
            if (previousRoots.Any(t => t))
                throw new Exception("Previous object hierarchy survives restart: " + round);
            if (app.ObjectView.Count != app.Objects.Objects.Count)
                throw new Exception("Object view no longer matches the new layout: " + round);
            foreach (var state in app.ObjectStates)
                if (state.Uses != 0)
                    throw new Exception("Object uses survive restart");
            for (int i = 0; i < app.ObjectStates.Count; i++)
                app.TouchObject(i, Vector2.zero);
            app.Sensors.FreezeGame = true;
            float elapsed = app.Simulation.Elapsed;
            await Task.Delay(80);
            if (app.Simulation.Elapsed != elapsed)
                throw new Exception("Simulation advances during pause");
            app.Sensors.FreezeGame = false;
            app.Round.Tick(200);
            await Task.Delay(80);
            if (app.Round.Phase != ArHunt.Core.RoundPhase.Lost || app.audioOutput.Source.isPlaying)
                throw new Exception("Timeout does not end and silence round");
            checks += 5;
        }
        return new
        {
            suite = "RestartStress",
            ok = true,
            rounds = 20,
            checks,
        };
    }
}
