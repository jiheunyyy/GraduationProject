using System;
using System.Collections.Generic;
using System.Linq;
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
                // Each check is named by its method, so one that is renamed or removed fails the build, not the sweep.
                var rules = new (string name, Func<object> run)[]
                {
                    ("FoundationVerification.Rules", FoundationVerification.Rules),
                    ("BiomeVerification.Run", BiomeVerification.Run),
                    ("BehaviourVerification.Run", BehaviourVerification.Run),
                    ("DepthVerification.Run", DepthVerification.Run),
                    ("EventVerification.Run", EventVerification.Run),
                    ("FieldPreparationVerification.Run", FieldPreparationVerification.Run),
                    ("FieldRenderingVerification.Run", FieldRenderingVerification.Run),
                    ("FloorColorVerification.Run", FloorColorVerification.Run),
                    ("FloorScanVerification.Run", FloorScanVerification.Run),
                    ("HapticVerification.Run", HapticVerification.Run),
                    ("InstallationVerification.Run", InstallationVerification.Run),
                    ("InteractionVerification.Run", InteractionVerification.Run),
                    ("QuestVerification.Run", QuestVerification.Run),
                    ("RecordVerification.Run", RecordVerification.Run),
                    ("RoundVerification.Run", RoundVerification.Run),
                    ("SensorVerification.Run", SensorVerification.Run),
                    ("StimulusVerification.Run", StimulusVerification.Run),
                    ("TorchVerification.Run", TorchVerification.Run),
                    ("VisualSpacingVerification.Run", VisualSpacingVerification.Run),
                    ("VoiceVerification.Run", VoiceVerification.Run),
                };
                var live = new (string name, Func<Task<object>> run)[]
                {
                    ("FoundationVerification.Live", FoundationVerification.Live),
                    ("BehaviourVerification.Live", BehaviourVerification.Live),
                    // In place of RoundVerification.Live: that older smoke test assumes a three-second countdown; the game now uses ten.
                    ("RestartStress", RestartStress),
                    ("InteractionVerification.Live", () => Task.FromResult(InteractionVerification.Live())),
                    (
                        "InteractionVerification.FeedbackAndOutlineLive",
                        () => Task.FromResult(InteractionVerification.FeedbackAndOutlineLive())
                    ),
                };
                async Task Sweep(string suite, Func<Task<object>> run)
                {
                    try
                    {
                        object result = await run();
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
                                error = e.ToString(),
                            }
                        );
                        failures.Add(new Exception(suite, e));
                    }
                }
                // The live checks need a running game; the rule checks run in edit mode.
                if (Application.isPlaying)
                    foreach (var (suite, run) in live)
                        await Sweep(suite, run);
                else
                    foreach (var (suite, run) in rules)
                        await Sweep(suite, () => Task.FromResult(run()));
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
