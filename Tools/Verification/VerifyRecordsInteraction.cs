using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

public static class VerifyRecordsInteraction
{
    public static async Task<object> Runtime()
    {
        var app = Object.FindAnyObjectByType<HuntSession>();
        if (!Application.isPlaying || !app || !app.Platform.HasPointer)
            throw new Exception("Desktop Play mode required");
        var checks = new List<string>();
        void Check(bool ok, string message)
        {
            if (!ok)
                throw new Exception(message);
            checks.Add(message);
        }
        var oldStore = app.Records;
        var oldSteps = app.settings.holeAreaSteps;
        var panel = app.FlowHud.RecordsPanel;
        // Simulated keys must reach the game even when the editor window is not the OS foreground window:
        // otherwise the Input System disables keyboards and routes input to the editor. Restored in finally.
        var inputBackground = InputSystem.settings.backgroundBehavior;
        var inputRouting = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings
            .EditorInputBehaviorInPlayMode
            .AllDeviceInputAlwaysGoesToGameView;
        var records = typeof(HuntSession).GetProperty("Records");
        var keyboard = InputSystem.AddDevice<Keyboard>();
        InputSystem.EnableDevice(keyboard);
        async Task Press(params Key[] keys)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            await Task.Delay(150);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            await Task.Delay(100);
        }
        try
        {
            panel.Close();
            app.ReturnToOpening();
            var store = new RecordStore(
                System.IO.Path.GetFullPath("Temp/RecordsInteraction/" + Guid.NewGuid().ToString("N"))
            );
            store.Add(
                new RoundRecord
                {
                    roundId = "legacy11",
                    holeCount = 11,
                    won = true,
                    total = 123,
                    scoreRuleVersion = QuestCatalog.ScoreRuleVersion,
                    endedUtc = DateTimeOffset.UtcNow.ToString("o"),
                }
            );
            records.SetValue(app, store);
            app.settings.holeAreaSteps = new[] { 3f, 6f, 9f, 12f, 15f, 18f, 21f };
            var counts = RecordsPanel.HoleCountTabs(app.settings.HoleRule, store.Records);
            Check(
                counts.SequenceEqual(new[] { 0, 3, 4, 5, 6, 7, 8, 9, 11 }),
                "Tabs combine configured 3-9 with historical 11, without gaps or duplicates"
            );
            Check(
                RecordsPanel
                    .HoleCountTabs(
                        new HoleCountRule { AreaSteps = new[] { 3f } },
                        new[]
                        {
                            new RoundRecord { holeCount = 2 },
                            new RoundRecord { holeCount = -1 },
                            new RoundRecord { holeCount = 2 },
                            null,
                        }
                    )
                    .SequenceEqual(new[] { 0, 2, 3 }),
                "Historical positive counts are preserved; invalid counts and duplicates are omitted"
            );
            app.FlowHud.OpenRecords();
            var before = app.Round;
            int frame = Time.frameCount;
            await Press(Key.Enter, Key.R, Key.N, Key.F8, Key.Q);
            Check(
                Time.frameCount > frame && app.Opening && app.Round == before && panel.Open && !app.DiagnosticsOpen,
                "Opening record screen blocks start/restart/shuffle/diagnostics keys while frames advance"
            );
            panel.Show(9);
            await Task.Delay(150);
            Check(panel.SelectedHoleCount == 9, "Configured extended tab survives actual HUD rendering");
            panel.Show(11);
            await Task.Delay(150);
            Check(
                panel.SelectedHoleCount == 11
                    && RecordRanking.Ranking(store.Records, panel.SelectedHoleCount).Single().roundId == "legacy11",
                "Historical tab renders and selects its actual ranking group"
            );
            app.settings.holeAreaSteps = new[] { 3f, 6f };
            await Task.Delay(120);
            Check(
                RecordsPanel.HoleCountTabs(app.settings.HoleRule, store.Records).SequenceEqual(new[] { 0, 3, 4, 11 })
                    && panel.SelectedHoleCount == 11,
                "Shrinking current rules retains historical selection"
            );
            panel.Show(9);
            await Task.Delay(150);
            Check(panel.SelectedHoleCount == 0, "Removed tab with no records falls back to recent");
            app.settings.holeAreaSteps = oldSteps;
            panel.Close();
            await Press(Key.Enter);
            Check(!app.Opening, "Closing records restores opening start shortcut");
            app.Restart();
            panel.Show();
            before = app.Round;
            var camera = app.desktopInput.playerCamera;
            var position = camera.transform.position;
            await Press(Key.Enter, Key.R, Key.N, Key.W, Key.F8);
            Check(
                app.Round == before && app.Round.Phase == RoundPhase.Ready && !app.DiagnosticsOpen,
                "Preparation record screen blocks round and diagnostic shortcuts"
            );
            Check(
                camera.transform.position == position && !app.desktopInput.Looking,
                "Record screen blocks desktop camera movement"
            );
            panel.Close();
            await Press(Key.Enter);
            Check(
                app.Round.Phase == RoundPhase.Confirming || app.Round.Phase == RoundPhase.Playing,
                "Closing records restores round start shortcut"
            );
            app.Round.Tick(app.settings.confirmationSeconds + 1);
            panel.Show();
            before = app.Round;
            int inputs = app.Round.InputCount;
            await Press(Key.Space, Key.F, Key.E, Key.C, Key.X, Key.V, Key.R);
            Check(
                app.Round == before && app.Round.InputCount == inputs,
                "Record screen blocks all desktop hunt actions"
            );
            return new { passed = checks.Count, checks };
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.backgroundBehavior = inputBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = inputRouting;
            panel.Close();
            app.settings.holeAreaSteps = oldSteps;
            app.ReturnToOpening();
            records.SetValue(app, oldStore);
        }
    }
}
