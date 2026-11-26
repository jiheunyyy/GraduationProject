using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Core;
using ArHunt.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

public static class VerifyRuleConnections
{
    public static object Core()
    {
        var checks = new List<string>();
        var owned = new List<Object>();
        void Check(bool ok, string message)
        {
            if (!ok)
                throw new Exception(message);
            checks.Add(message);
        }
        T Own<T>(T value)
            where T : Object
        {
            owned.Add(value);
            return value;
        }
        try
        {
            var builder = new FloorGridBuilder(.1f);
            for (int x = 0; x < 40; x++)
            for (int z = 0; z < 40; z++)
            for (int vote = 0; vote < 3; vote++)
                builder.Observe(
                    new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f),
                    Color.gray,
                    1,
                    1,
                    FloorMaterial.Stone,
                    1
                );
            var grid = builder.Freeze(1);
            var holes = new[]
            {
                new Vector2(.5f, .5f),
                new Vector2(3.5f, .5f),
                new Vector2(.5f, 3.5f),
                new Vector2(3.5f, 3.5f),
            };
            var nav = new HuntNavigation(grid, holes, .4f, .3f);
            var definition = Own(ScriptableObject.CreateInstance<BiomeDefinition>());
            definition.tileColor = new Color(.55f, .55f, .55f);
            var settings = BiomeSettings.Default;
            var provider = new RuleBasedBiomeLayoutProvider();
            var definitions = new[] { definition };
            var unrestricted = provider.Create(grid, nav, definitions, settings, 17);
            Check(unrestricted.Patches.Count > 0, "Similar floor and biome brightness does not prevent placement");
            definition.tileColor = Color.black;
            Check(
                unrestricted.SameAs(provider.Create(grid, nav, definitions, settings, 17)),
                "Tile brightness does not affect generated layout"
            );
            settings.MinimumWidthCells = 40;
            Check(
                provider.Create(grid, nav, definitions, settings, 17).Patches.Count == 0,
                "Generation uses configured minimum width"
            );
            var strip = new List<int>();
            for (int z = 10; z < 12; z++)
            for (int x = 5; x < 25; x++)
                strip.Add(z * grid.Width + x);
            var allowed = Enumerable.Repeat(true, grid.Count).ToArray();
            var empty = new bool[grid.Count];
            Check(
                RuleBasedBiomeLayoutProvider.Open(grid, strip, allowed, empty, empty, 2).Count == strip.Count,
                "Even width two preserves two-cell strip"
            );
            Check(
                RuleBasedBiomeLayoutProvider.Open(grid, strip, allowed, empty, empty, 3).Count == 0,
                "Width three removes two-cell strip"
            );
            Check(
                RuleBasedBiomeLayoutProvider.Open(grid, strip, allowed, empty, empty, 1).Count == strip.Count,
                "Width one preserves all allowed cells"
            );
            settings = BiomeSettings.Default;
            var baseline = provider.Create(grid, nav, definitions, settings, 17);
            Check(
                baseline.SameAs(provider.Create(grid, nav, definitions, settings, 17)),
                "Configured generation is deterministic"
            );
            settings.StretchMinimum = settings.StretchMaximum = 3;
            settings.NoiseStrength = 0;
            Check(
                !baseline.SameAs(provider.Create(grid, nav, definitions, settings, 17)),
                "Authored shape settings affect generated layout"
            );
            var original = AssetDatabase.LoadAssetAtPath<GameSettings>(
                "Assets/_Project/Games/MoleHunt/Settings/GameSettings.asset"
            );
            var config = Own(Object.Instantiate(original));
            config.biomeMinimumWidthCells = 2;
            config.biomeSameTypeDistance = .8f;
            config.biomeStretchMinimum = 1.8f;
            config.biomeStretchMaximum = 2;
            config.biomeNoiseWorldSize = .7f;
            Check(
                config.BiomeRules.MinimumWidthCells == 2
                    && config.BiomeRules.SameBiomeDistance == .8f
                    && config.BiomeRules.StretchMinimum == 1.8f
                    && config.BiomeRules.NoiseWorldSize == .7f,
                "Authoring settings reach biome runtime rules"
            );
            // Use a separate species asset so testing never changes the project configuration.
            var monster = Own(Object.Instantiate(original.huntTarget));
            var profile = Own(Object.Instantiate(original.huntTarget.huntProfile));
            monster.huntProfile = profile;
            config.huntTarget = monster;
            var plainConfig = Own(Object.Instantiate(original));
            plainConfig.huntTarget = monster;
            profile.settings.underfootDistance = .8f;
            profile.settings.playerPassMargin = .2f;
            var rules = plainConfig.CreateHuntRules(4);
            Check(
                rules.UnderfootDistance == .8f && rules.PlayerPassMargin == .2f,
                "Species hunt data reaches escape rules"
            );
            var sim = new HuntSimulation(nav, rules, new HuntInputQueue());
            sim.Player = new PlayerPose(new Vector3(.7f, 1, .5f), Quaternion.identity, true);
            var away = typeof(HuntSimulation).GetMethod("AwayFrom", BindingFlags.Instance | BindingFlags.NonPublic);
            var sound = new Vector2(.7f, .5f);
            var near = (Vector2)away.Invoke(sim, new object[] { sound, true });
            rules.UnderfootDistance = .1f;
            var far = (Vector2)away.Invoke(sim, new object[] { sound, true });
            Check(
                Vector2.Dot(near, Vector2.up) > .99f && Vector2.Dot(far, Vector2.left) > .99f,
                "Underfoot setting changes escape direction calculation"
            );
            var path = new HuntPath(
                1,
                new List<Vector2> { new Vector2(.5f, .5f), new Vector2(.6f, .5f) },
                PathSafety.Normal
            );
            var passes = typeof(HuntSimulation).GetMethod(
                "PassesPlayer",
                BindingFlags.NonPublic | BindingFlags.Instance
            );
            rules.PlayerPassMargin = .01f;
            bool tight = (bool)passes.Invoke(sim, new object[] { path, sound });
            rules.PlayerPassMargin = .2f;
            Check(
                tight && !(bool)passes.Invoke(sim, new object[] { path, sound }),
                "Player pass margin changes route acceptance"
            );
            foreach (QuestKind kind in Enum.GetValues(typeof(QuestKind)))
                Check(QuestConditions.Supports(kind), "Registered quest condition: " + kind);
            bool rejected = false;
            try
            {
                QuestJudge.Evaluate(new Quest((QuestKind)999), new RoundEventLog(), false);
            }
            catch (ArgumentOutOfRangeException)
            {
                rejected = true;
            }
            Check(rejected, "Unknown quest cannot fall through to sensor rewards");
            var quest = Own(ScriptableObject.CreateInstance<QuestDefinition>());
            quest.condition = QuestKind.TrustedMyGut;
            quest.id = "test";
            quest.displayName = "test";
            quest.description = "test";
            Check(
                !QuestConditions
                    .For(quest.condition)
                    .TrySelect(quest, new QuestCapabilities(), new System.Random(1), out _),
                "Sensor condition owns capability filtering"
            );
            Check(
                QuestConditions
                    .For(quest.condition)
                    .TrySelect(quest, new QuestCapabilities { SensorsAllowed = true }, new System.Random(1), out _),
                "Sensor capability admits sensor quest"
            );
            quest.condition = (QuestKind)999;
            rejected = false;
            try
            {
                quest.Validate();
            }
            catch (InvalidOperationException)
            {
                rejected = true;
            }
            Check(rejected, "Quest asset validation rejects unimplemented condition");
            DesktopCommand[] Read(DesktopCommandContext c, params Key[] keys) =>
                DesktopCommands.Read(c, k => keys.Contains(k)).ToArray();
            var playing = new DesktopCommandContext(false, false, false, false, true);
            Check(
                Read(playing, Key.Space, Key.F, Key.E, Key.C, Key.X, Key.V).Length == 6,
                "All hunt actions share keyboard command routing"
            );
            Check(
                Read(new DesktopCommandContext(false, false, false, true, true), Key.Space, Key.R, Key.C).Length == 0,
                "Pause blocks gameplay and restart shortcuts"
            );
            Check(
                Read(new DesktopCommandContext(false, false, true, false, true), Key.Space, Key.R, Key.C).Length == 0,
                "Diagnostics blocks gameplay shortcuts"
            );
            Check(
                Read(new DesktopCommandContext(false, true, false, false, true), Key.Space, Key.R, Key.Enter).Length
                    == 0,
                "Boss input remains isolated"
            );
            Check(
                Read(new DesktopCommandContext(true, false, false, false, false), Key.Enter, Key.Space)
                    .SequenceEqual(new[] { DesktopCommand.BeginScan }),
                "Opening only accepts scan command"
            );
            Check(
                Read(new DesktopCommandContext(true, false, false, true, false), Key.Enter)
                    .SequenceEqual(new[] { DesktopCommand.BeginScan }),
                "Opening start releases the initial manual pause"
            );
            Check(
                Read(playing, Key.R, Key.Space).SequenceEqual(new[] { DesktopCommand.Restart }),
                "Lifecycle command prevents stale-round action in same frame"
            );
            Check(
                Read(playing, Key.F8, Key.Space).SequenceEqual(new[] { DesktopCommand.ToggleDiagnostics }),
                "Diagnostics toggle prevents same-frame hunt action"
            );
            Check(
                Read(new DesktopCommandContext(false, false, false, false, false), Key.C, Key.F).Length == 0,
                "Ready phase cannot send playing-only actions"
            );
            return new { passed = checks.Count, checks };
        }
        finally
        {
            for (int i = owned.Count - 1; i >= 0; i--)
                if (owned[i])
                    Object.DestroyImmediate(owned[i]);
        }
    }

    public static object Regression()
    {
        var results = new Dictionary<string, int>();
        void Run(string name, Func<object> test)
        {
            var result = test();
            results[name] = (int)result.GetType().GetProperty("passed").GetValue(result);
        }
        Run("biomes", BiomeVerification.Run);
        Run("quests", QuestVerification.Run);
        Run("behaviour", BehaviourVerification.Run);
        Run("stimulus", StimulusVerification.Run);
        Run("fieldPreparation", FieldPreparationVerification.Run);
        return results;
    }

    public static Task<object> Runtime() =>
        VerificationScope.RunAsync(async scope =>
        {
            var checks = new List<string>();
            void Check(bool ok, string message)
            {
                if (!ok)
                    throw new Exception(message);
                checks.Add(message);
            }
            var app = Object.FindAnyObjectByType<HuntSession>();
            if (!app || !app.Desktop)
                throw new Exception("Desktop Play mode is required");
            // This case verifies the legacy opening shortcut. A product menu intentionally owns its
            // opening input; Enter must not start a hunt while browsing its inventory or codex.
            var frontEnd = app.FrontEnd;
            scope.Defer(() => app.FrontEnd = frontEnd);
            app.FrontEnd = null;
            // Simulated keys must reach the game even when the editor window is not the OS foreground window:
            // otherwise the Input System disables keyboards and routes input to the editor. Restored in finally.
            var inputBackground = InputSystem.settings.backgroundBehavior;
            var inputRouting = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings
                .EditorInputBehaviorInPlayMode
                .AllDeviceInputAlwaysGoesToGameView;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.EnableDevice(keyboard);
            async Task Press(Key key)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                await Task.Delay(120);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                await Task.Delay(80);
            }
            try
            {
                app.ReturnToOpening();
                int frame = Time.frameCount;
                await Press(Key.Enter);
                Check(
                    Time.frameCount > frame && !app.Opening,
                    "Enter is dispatched from opening while player loop advances"
                );
                app.Restart();
                await Press(Key.Enter);
                Check(
                    app.Round.Phase == RoundPhase.Confirming || app.Round.Phase == RoundPhase.Playing,
                    "Enter starts prepared round through command routing"
                );
                app.Round.Tick(app.settings.confirmationSeconds + 1);
                var before = app.Round;
                app.Pauses.Set(PauseReason.Manual, true);
                float elapsed = app.Simulation.Elapsed;
                await Press(Key.R);
                Check(
                    app.Round == before && app.Simulation.Elapsed == elapsed,
                    "Paused round rejects restart shortcut and remains frozen"
                );
                app.Pauses.Set(PauseReason.Manual, false);
                await Press(Key.R);
                Check(
                    app.Round != before && app.Round.Phase == RoundPhase.Ready,
                    "Unpaused restart reaches application action"
                );
                await Press(Key.F8);
                Check(app.DiagnosticsOpen, "F8 opens diagnostics through command routing");
                before = app.Round;
                await Press(Key.R);
                Check(app.Round == before, "Diagnostics blocks restart shortcut");
                await Press(Key.F8);
                Check(!app.DiagnosticsOpen, "F8 can close diagnostics while diagnostics pause is active");
                return new { passed = checks.Count, checks };
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings.backgroundBehavior = inputBackground;
                InputSystem.settings.editorInputBehaviorInPlayMode = inputRouting;
                app.Pauses.Set(PauseReason.Manual, false);
                app.SetDiagnostics(false);
                app.ReturnToOpening();
            }
        });
}
