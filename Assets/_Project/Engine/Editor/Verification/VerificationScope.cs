using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading.Tasks;
using ArHunt.Core;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ArHunt.Editor
{
    /// <summary>Editor-only ownership for verification tools. Runtime cases end at Opening, not the previous round.</summary>
    public sealed class VerificationScope : IDisposable
    {
        readonly Stack<Action> cleanup = new Stack<Action>();
        Action stop;
        bool disposed;
        public HuntSession App { get; private set; }
        public static GameSettings Settings
        {
            get
            {
                var session = Object.FindAnyObjectByType<HuntSession>();
                if (session && session.settings && EditorUtility.IsPersistent(session.settings))
                    return session.settings;
                if (session && !string.IsNullOrEmpty(session.gameObject.scene.path))
                {
                    foreach (var path in AssetDatabase.GetDependencies(session.gameObject.scene.path, false))
                        if (AssetDatabase.GetMainAssetTypeAtPath(path) == typeof(GameSettings))
                            return AssetDatabase.LoadAssetAtPath<GameSettings>(path);
                }
                // No session is open: the settings of the game the project builds.
                foreach (var scene in EditorBuildSettings.scenes)
                    if (scene.enabled)
                        foreach (var path in AssetDatabase.GetDependencies(scene.path, false))
                            if (AssetDatabase.GetMainAssetTypeAtPath(path) == typeof(GameSettings))
                                return AssetDatabase.LoadAssetAtPath<GameSettings>(path);
                return null;
            }
        }

        public const string ReviewDirectory = "Docs/Images/Reviews";

        public void Defer(Action action) => cleanup.Push(action);

        public T Own<T>(T value)
            where T : Object
        {
            Defer(() =>
            {
                if (value)
                    Object.DestroyImmediate(value);
            });
            return value;
        }

        public MonsterDefinition CopyMonster(MonsterDefinition source)
        {
            var copy = Own(source.CreateRuntimeCopy());
            if (copy.combatProfile)
                Own(copy.combatProfile);
            if (copy.huntProfile)
                Own(copy.huntProfile);
            return copy;
        }

        /// <summary>Puts an override in front of the game's rules until the scope ends (see GameRulesOverride).</summary>
        public GameRulesOverride OverrideRules()
        {
            var app = App;
            var previous = app.Rules;
            var fixedRules = new GameRulesOverride(previous);
            app.Rules = fixedRules;
            Defer(() => app.Rules = previous);
            return fixedRules;
        }

        /// <summary>Test-only hook: runs inside Runtime() after restoration is registered, before the fixture is normalised.</summary>
        public static Action<VerificationScope> SetupProbe;

        public static VerificationScope Runtime(bool isolateRecords = true)
        {
            var app = Object.FindAnyObjectByType<HuntSession>();
            if (!Application.isPlaying || !app)
                throw new InvalidOperationException("Play mode with HuntSession is required.");
            var scope = new VerificationScope { App = app };
            try
            {
                var product = app.FrontEnd as IVerifiableFrontEnd;
                if (product != null)
                {
                    bool previous = product.VerificationMode;
                    product.VerificationMode = true;
                    // The guide would stand in front of what a verification drives, also where it turns the
                    // saved hunter back on.
                    bool guided = product.GuidesEnabled;
                    product.GuidesEnabled = false;
                    scope.Defer(() =>
                    {
                        // A front end is a scene object: it may be gone when the scope ends.
                        if (!(product is Object component) || component)
                        {
                            product.VerificationMode = previous;
                            product.GuidesEnabled = guided;
                        }
                    });
                }
                // Tests select copies of catalog monsters (same IDs, edited profiles) as the hunt target. With
                // VerificationMode on, nothing reselects, so the session would keep that copy for later tests.
                var fallback = product != null ? product.FallbackMonster : null;
                if (fallback)
                    scope.Defer(() =>
                    {
                        if (app && fallback)
                            app.RestoreHuntTarget(fallback);
                    });
                bool preview = app.hud.PhonePreview,
                    frozen = app.Sensors.FreezeGame;
                int previewStep = app.FlowHud.PreviewStep;
                bool debug = app.boardView.DebugVisible;
                float timeScale = Time.timeScale;
                var inputType = typeof(DesktopInputAdapter);
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var yaw = inputType.GetField("yaw", flags).GetValue(app.desktopInput);
                var pitch = inputType.GetField("pitch", flags).GetValue(app.desktopInput);
                var boss = app.settings.testBoss;
                var battleType = typeof(BossBattleController);
                bool battlePaused = (bool)battleType.GetField("paused", flags).GetValue(app.Boss);
                bool battleFocused = (bool)battleType.GetField("focused", flags).GetValue(app.Boss);
                var camera = app.Viewer.Camera;
                var position = camera.transform.position;
                var rotation = camera.transform.rotation;
                var pauses = ((PauseReason[])Enum.GetValues(typeof(PauseReason))).Where(app.Pauses.Contains).ToArray();
                var records = app.Records;
                // Register restoration before any mutation or allocation that may fail.
                scope.Defer(() =>
                {
                    app.settings.testBoss = boss;
                    battleType.GetField("paused", flags).SetValue(app.Boss, battlePaused);
                    battleType.GetField("focused", flags).SetValue(app.Boss, battleFocused);
                    typeof(HuntSession).GetProperty("Records").SetValue(app, records);
                    app.hud.PhonePreview = preview;
                    app.FlowHud.PreviewStep = previewStep;
                    app.Sensors.FreezeGame = frozen;
                    Time.timeScale = timeScale;
                    app.boardView.SetDebug(debug);
                    inputType.GetField("yaw", flags).SetValue(app.desktopInput, yaw);
                    inputType.GetField("pitch", flags).SetValue(app.desktopInput, pitch);
                    foreach (PauseReason reason in Enum.GetValues(typeof(PauseReason)))
                        app.Pauses.Set(reason, pauses.Contains(reason));
                    if (camera && app.Platform.HasPointer)
                        camera.transform.SetPositionAndRotation(position, rotation);
                });
                SetupProbe?.Invoke(scope);
                scope.stop = () =>
                {
                    if (app.BossActive)
                        app.Boss.Exit();
                    app.Tools.Reset();
                    app.ReturnToOpening();
                    app.audioOutput.PauseOutputs();
                };
                scope.stop();
                app.Sensors.FreezeGame = false;
                app.FlowHud.PreviewStep = -1;
                foreach (PauseReason reason in Enum.GetValues(typeof(PauseReason)))
                    app.Pauses.Set(reason, false);
                var directory = Path.GetFullPath(
                    Path.Combine("Temp", "VerificationRecords", Guid.NewGuid().ToString("N"))
                );
                if (isolateRecords)
                    typeof(HuntSession).GetProperty("Records").SetValue(app, new RecordStore(directory));
                return scope;
            }
            catch (Exception setup)
            {
                // Setup failed: restore what was already changed, and never let a failing restore hide the setup failure.
                try
                {
                    scope.Dispose();
                }
                catch (Exception cleanup)
                {
                    throw new AggregateException(
                        "Verification setup failed and cleanup failed. The first inner exception is the setup failure.",
                        setup,
                        cleanup
                    );
                }
                throw;
            }
        }

        /// <summary>
        /// Common runner: the verification failure and a cleanup failure are reported together. A plain
        /// <c>using</c> would let a failing Dispose replace the original failure, hiding the actual cause.
        /// </summary>
        public static object Run(Func<VerificationScope, object> body) => Run(() => Runtime(), body);

        public static object Run(Func<VerificationScope> open, Func<VerificationScope, object> body)
        {
            var scope = open();
            object result = null;
            Exception failure = null;
            try
            {
                result = body(scope);
            }
            catch (Exception e)
            {
                failure = e;
            }
            return Finish(scope, result, failure);
        }

        public static Task<object> RunAsync(Func<VerificationScope, Task<object>> body) =>
            RunAsync(() => Runtime(), body);

        public static async Task<object> RunAsync(
            Func<VerificationScope> open,
            Func<VerificationScope, Task<object>> body
        )
        {
            var scope = open();
            object result = null;
            Exception failure = null;
            try
            {
                result = await body(scope);
            }
            catch (Exception e)
            {
                failure = e;
            }
            return Finish(scope, result, failure);
        }

        static object Finish(VerificationScope scope, object result, Exception failure)
        {
            Exception cleanup = null;
            try
            {
                scope.Dispose();
            }
            catch (Exception e)
            {
                cleanup = e;
            }
            if (failure == null && cleanup == null)
                return result;
            if (failure != null && cleanup != null)
                throw new AggregateException(
                    "Verification failed and cleanup failed. The first inner exception is the verification failure.",
                    failure,
                    cleanup
                );
            ExceptionDispatchInfo.Capture(failure ?? cleanup).Throw();
            return null;
        }

        public void StartHunt()
        {
            App.BeginScanning();
            App.Restart();
            if (!App.StartRound())
                throw new InvalidOperationException("Verification round did not start.");
        }

        public static async Task Capture(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView")).Focus();
            int frame = Time.frameCount;
            await Task.Delay(300);
            if (Time.frameCount <= frame)
                throw new InvalidOperationException("Player loop stopped before screenshot.");
            ScreenCapture.CaptureScreenshot(path);
            await Task.Delay(300);
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            var failures = new List<Exception>();
            try
            {
                stop?.Invoke();
            }
            catch (Exception e)
            {
                failures.Add(e);
            }
            while (cleanup.Count > 0)
                try
                {
                    cleanup.Pop()();
                }
                catch (Exception e)
                {
                    failures.Add(e);
                }
            if (failures.Count > 0)
                throw new AggregateException("Verification cleanup failed.", failures);
        }
    }
}
