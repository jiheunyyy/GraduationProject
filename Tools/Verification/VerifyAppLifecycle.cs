using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Core;
using ArHunt.Editor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class VerifyAppLifecycle
{
    public static object Core()
    {
        var checks = new List<string>();
        void Check(bool ok, string text)
        {
            if (!ok)
                throw new Exception(text);
            checks.Add(text);
        }
        bool tools = false;
        var pauses = new GamePauseState(() => tools);
        pauses.Set(PauseReason.Settings, true);
        pauses.Set(PauseReason.Battle, true);
        pauses.Set(PauseReason.Settings, false);
        Check(
            pauses.Paused && !pauses.SuspendedExcept(PauseReason.Battle),
            "Closing settings preserves battle pause without blocking battle itself"
        );
        pauses.Set(PauseReason.Manual, true);
        pauses.Set(PauseReason.Battle, false);
        Check(pauses.Paused, "Exiting battle preserves a manual pause");
        pauses.Set(PauseReason.Manual, false);
        tools = true;
        Check(pauses.Paused && !pauses.Suspended, "Tool UI pauses time but allows placement queue processing");
        tools = false;
        pauses.Set(PauseReason.Diagnostics, true);
        pauses.Set(PauseReason.MaterialTrial, true);
        pauses.Set(PauseReason.MaterialTrial, false);
        Check(pauses.Paused, "Stopping material trial cannot release diagnostics pause");
        pauses.Set(PauseReason.Diagnostics, false);
        Check(!pauses.Paused, "Last owner releasing its pause resumes gameplay");
        return new { passed = checks.Count, checks };
    }

    public static Task<object> Runtime() =>
        VerificationScope.RunAsync(async scope =>
        {
            if (!Application.isPlaying)
                throw new Exception("Enter Play first");
            var app = scope.App;
            var checks = new List<string>();
            void Check(bool ok, string text)
            {
                if (!ok)
                    throw new Exception(text);
                checks.Add(text);
            }
            var recordsProperty = typeof(HuntSession).GetProperty("Records");
            var originalStore = app.Records;
            bool depth = app.Depth.enabled,
                scanner = app.FloorScanner.enabled;
            string directory = Path.GetFullPath("Temp/ArchitectureRecords/" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.GetDirectoryName(directory));
            // An ordinary file prevents creation of the record directory, without touching user records.
            File.WriteAllText(directory, "intentional save failure fixture");
            var store = new RecordStore(directory);
            int rewards = 0;
            void OnReward(string id, int xp)
            {
                rewards++;
            }
            scope.Defer(() => app.Settlement.ExperienceRewardReady -= OnReward);
            app.Settlement.ExperienceRewardReady += OnReward;
            try
            {
                recordsProperty.SetValue(app, store);
                app.ReturnToOpening();
                app.BeginScanning();
                app.Restart();
                app.FlowHud.OpenSettings();
                app.SetDiagnostics(true);
                app.FlowHud.CloseSettings();
                Check(app.GameplayPaused, "Closing settings cannot undo an active diagnostics pause");
                app.SetDiagnostics(false);
                Check(!app.GameplayPaused, "Closing the last screen resumes gameplay");
                app.Pauses.Set(PauseReason.Manual, true);
                app.FlowHud.OpenSettings();
                app.FlowHud.CloseSettings();
                Check(app.GameplayPaused, "Settings preserves pre-existing manual pause");
                app.Pauses.Set(PauseReason.Manual, false);
                app.SetDiagnostics(true);
                app.TestHaptics(FloorMaterial.Earth);
                app.SetDiagnostics(false);
                Check(!app.GameplayPaused, "Leaving diagnostics releases its haptic test pause");

                app.SetDiagnostics(true);
                app.TestHaptics(FloorMaterial.Earth);
                app.SetDiagnosticGameplay(true);
                Check(
                    app.DiagnosticsOpen && !app.GameplayPaused,
                    "Diagnostic play control releases only diagnostic test pauses"
                );
                app.SetDiagnostics(false);
                app.Preparation.ShowReadyField();
                var preparation = app.Preparation;
                app.FlowHud.enabled = false;
                Check(
                    app.Preparation == preparation && preparation.FieldShown,
                    "Hiding preparation UI preserves preparation progress"
                );
                app.FlowHud.enabled = true;
                preparation.StepBack(2);
                Check(
                    !preparation.FieldShown && preparation.VoiceReview,
                    "Preparation owns back navigation and field visibility"
                );
                preparation.Reset();
                Check(
                    !preparation.ScanConfirmed && !preparation.VoiceReview && !preparation.ShownReady,
                    "New scan clears stale preparation confirmation"
                );
                app.Restart();
                Check(app.StartRound(), "Hunt starts after preparation reset");
                app.Depth.enabled = false;
                app.FloorScanner.enabled = false;
                typeof(HuntRound)
                    .GetMethod("Finish", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(app.Round, new object[] { true });
                await Task.Delay(200);
                app.Boss.SendMessage("OnApplicationFocus", true);
                Check(
                    app.BossActive && store.HasUnsaved && rewards == 1,
                    "Failed capture save still enters battle and settles reward once"
                );
                File.Move(directory, directory + ".blocker");
                await Task.Delay(2300);
                Check(
                    app.BossActive && !store.HasUnsaved && File.Exists(store.Path),
                    "Save retries successfully while battle is still active"
                );
                Check(rewards == 1 && store.Records.Count == 1, "Retry does not duplicate reward or record");
                app.Pauses.Set(PauseReason.Settings, true);
                Check(!app.Boss.Available, "Other pause owners also block battle input");
                app.Boss.Exit(false);
                Check(
                    !app.Depth.enabled && !app.FloorScanner.enabled,
                    "Combat restores disabled scanner states instead of enabling them"
                );
                Check(
                    app.GameplayPaused && !app.Pauses.Contains(PauseReason.Battle),
                    "Combat releases only its own pause reason"
                );
                app.Pauses.Set(PauseReason.Settings, false);
                Check(!app.GameplayPaused, "Last unrelated pause can resume independently after combat");
                return new { passed = checks.Count, checks };
            }
            finally
            {
                if (app.BossActive)
                    app.Boss.Exit(false);
                app.Settlement.ExperienceRewardReady -= OnReward;
                app.Pauses.Set(PauseReason.Settings, false);
                app.Pauses.Set(PauseReason.Manual, false);
                app.SetDiagnostics(false);
                app.FlowHud.enabled = true;
                app.Depth.enabled = depth;
                app.FloorScanner.enabled = scanner;
                app.ReturnToOpening();
                recordsProperty.SetValue(app, originalStore);
            }
        });
}
