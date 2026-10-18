using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MoleHunt.Prototype.Core;
using UnityEditor;
using UnityEngine;

namespace MoleHunt.Prototype.Editor
{
    public static class PrototypeVerification
    {
        static void Check(bool condition, string description, List<string> checks)
        {
            if (!condition) throw new Exception("FAILED: " + description);
            checks.Add(description);
        }

        [MenuItem("Mole Hunt/Prototype/Verify Foundation Rules")]
        public static void RulesFromMenu() => Debug.Log(Rules().ToString());

        static Task<object> liveTask;
        public static string BeginLive()
        {
            if (liveTask != null && !liveTask.IsCompleted) return "Running";
            liveTask = Live();
            return "Started; query LiveStatus after three seconds.";
        }

        public static object LiveStatus()
        {
            if (liveTask == null) return "Not started";
            if (!liveTask.IsCompleted) return "Running";
            return liveTask.GetAwaiter().GetResult();
        }

        public static object Rules()
        {
            var checks = new List<string>();
            var settings = AssetDatabase.LoadAssetAtPath<PrototypeSettings>(PrototypeSceneSetup.SettingsPath);
            if (!settings) throw new InvalidOperationException("Create the prototype scene first.");
            var grid = DesktopFloorProvider.Create(settings);
            Check(grid.ObservedCount == 3600 && Mathf.Abs(grid.ObservedArea - 36) < .0001f,
                "Default PC floor has exactly 3600 observed cells and 36 square metres", checks);
            Check(grid.WalkableCount > grid.ObservedCount && settings.HoleCountForArea(grid.ObservedArea) == 5,
                "Movement halo does not inflate observed area or hole count", checks);
            Check(settings.HoleCountForArea(2.99f) == 0 && settings.HoleCountForArea(3) == 3
                && settings.HoleCountForArea(6) == 4 && settings.HoleCountForArea(9) == 5,
                "Area table preserves 3 / 6 / 9 boundaries", checks);
            var compact = new FloorGridBuilder(settings.cellSize);
            for (int x = 0; x < 15; x++) for (int z = 0; z < 20; z++)
                compact.Observe(new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f), Color.gray, 1, 1);
            var compactGrid = compact.Freeze(settings.walkableDistance, settings.boundsMargin);
            Check(HoleLayout.TryCreate(compactGrid, 3, settings.holeEdgeMargin,
                settings.HoleSpacingForArea(compactGrid.ObservedArea), settings.otherHoleAvoidanceRadius,
                settings.obstacleRadius, settings.behaviourSeed, settings.placementAttempts) != null,
                "Three connected holes fit in a 1.5 by 2 metre observed floor", checks);

            var builder = new FloorGridBuilder(.1f);
            Check(!builder.Observe(new Vector3(.05f, 0, .05f), Color.red, .2f, 1)
                && !builder.Observe(new Vector3(.05f, 0, .05f), Color.red, 1, .2f)
                && !builder.Observe(new Vector3(.05f, .051f, .05f), Color.red, 1, 1)
                && builder.ObservedCount == 0, "Low confidence and different-height floor remain unobserved", checks);
            Check(builder.Observe(new Vector3(.05f, .04f, .05f), Color.red, 1, 1, FloorMaterial.Brick),
                "Reliable floor within height tolerance is retained", checks);
            var single = builder.Freeze(1);
            Check(single.IsWalkable(new Vector2(.65f, .85f)) && !single.IsWalkable(new Vector2(.85f, .85f)),
                "Halo uses Euclidean distance: (0.6,0.8) allowed; (0.8,0.8) excluded", checks);
            Check(single.MaterialAt(new Vector2(.05f, .05f)) == FloorMaterial.Brick
                && single.MaterialAt(new Vector2(.65f, .85f)) == FloorMaterial.Earth
                && single.MaterialAt(new Vector2(100, 100)) == FloorMaterial.Earth,
                "Unknown and out-of-range material fall back to Earth", checks);
            builder.Observe(new Vector3(2, 0, 2), Color.green, 1, 1);
            Check(single.ObservedCount == 1 && single.Index(new Vector2(2, 2)) == -1,
                "Frozen board does not expand after later observations", checks);
            builder.Observe(new Vector3(.05f, .04f, .05f), Color.red, 1, 1);
            Check(builder.ObservedCount == 2, "Repeated observation is not counted as extra area", checks);
            var negative = new FloorGridBuilder(.1f);
            negative.Observe(new Vector3(-.05f, 0, -.05f), Color.white, 1, 1);
            var negativeGrid = negative.Freeze(0);
            Check(negativeGrid[negativeGrid.Index(new Vector2(-.05f, -.05f))].Observed
                && !negativeGrid[negativeGrid.Index(new Vector2(.05f, .05f))].Observed,
                "Negative coordinates map to the correct cell", checks);

            var frame = new BoardFrame(new Vector3(7, 1.2f, -3), 71);
            var p = new Vector3(-.72f, 1.6f, .85f);
            Check(Vector3.Distance(frame.ToLocal(frame.ToWorld(p)), p) < .00001f,
                "Translated and rotated board round-trips player position", checks);
            Vector2 a = new Vector2(-1, .3f), b = new Vector2(.6f, .9f);
            Check(Mathf.Abs(Vector2.Distance(a, b) - Vector2.Distance(frame.GroundPoint(frame.ToWorld(a, 2)), frame.GroundPoint(frame.ToWorld(b, .1f)))) < .00001f,
                "Horizontal distance ignores player height and AR anchor pose", checks);

            var route = new[] { new Vector2(1, 0), new Vector2(1, 1) };
            var motor = new RouteMotion(Vector2.zero); motor.Follow(route); motor.Tick(1.5f, 1);
            Check(Vector2.Distance(motor.Position, new Vector2(1, .5f)) < .00001f,
                "Movement budget crosses a waypoint without teleporting or pausing", checks);
            var before = motor.Position; motor.Follow(new[] { new Vector2(0, 1) });
            Check(motor.Position == before, "Replacing a route preserves the exact current position", checks);
            var oneStep = new RouteMotion(Vector2.zero); oneStep.Follow(route); oneStep.Tick(1.5f, 1);
            var manySteps = new RouteMotion(Vector2.zero); manySteps.Follow(route);
            for (int i = 0; i < 150; i++) manySteps.Tick(.01f, 1);
            Check(Vector2.Distance(oneStep.Position, manySteps.Position) < .0001f,
                "Movement is stable across frame partitions", checks);

            var pcQueue = new PrototypeInputQueue(); var phoneQueue = new PrototypeInputQueue();
            var holes = new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) };
            var pc = new HuntSimulation(new HuntNavigation(grid, holes, .4f, .3f), settings.CreateHuntRules(4), pcQueue);
            var phone = new HuntSimulation(new HuntNavigation(grid, holes, .4f, .3f), settings.CreateHuntRules(4), phoneQueue);
            var pose = new PlayerPose(p, Quaternion.identity, true);
            foreach (PrototypeInputKind kind in Enum.GetValues(typeof(PrototypeInputKind)))
            {
                pcQueue.Submit(new PrototypeInput(kind, PrototypeInputSource.Desktop, pose.Ground, pose, 1));
                phoneQueue.Submit(new PrototypeInput(kind, PrototypeInputSource.PhoneButton, pose.Ground, pose, 1));
            }
            pc.Tick(1); phone.Tick(1);
            Check(pc.InputCount == 3 && pc.StompInputs == phone.StompInputs && pc.ObstacleInputs == phone.ObstacleInputs
                && pc.FlashInputs == phone.FlashInputs && pc.Motion.Position == phone.Motion.Position,
                "PC and phone event sources use the same simulation", checks);
            Check(pcQueue.Count == 0 && pc.LastInput.Kind == PrototypeInputKind.FlashRequested,
                "Input order is stable and events are consumed once", checks);
            pc.Tick(0);
            Check(pc.InputCount == 3, "Paused tick does not replay consumed events", checks);
            return new { passed = checks.Count, checks };
        }

        public static object Scene()
        {
            var checks = new List<string>();
            var app = UnityEngine.Object.FindAnyObjectByType<PrototypeBootstrap>();
            Check(app && app.gameObject.scene.path == PrototypeSceneSetup.ScenePath, "Prototype scene is open", checks);
            Check(app.settings && app.boardRoot && app.desktopInput && app.arInput && app.audioOutput && app.boardView && app.hud,
                "Scene references are wired", checks);
            Check(app.arInput.playerCamera && app.arInput.anchors && app.arInput.raycasts && app.arSession,
                "AR input references exist even while PC adapter is active", checks);
            var all = app.gameObject.scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Component>(true)).ToArray();
            Check(all.All(component => component != null), "No missing scripts in the scene", checks);
            Check(!all.OfType<MonoBehaviour>().Any(component => (component.GetType().Namespace ?? "").StartsWith("MoleHunt.Track")),
                "Scene contains no Track A or Track B game components", checks);
            Check(all.OfType<AudioListener>().Count(listener => listener.enabled && listener.gameObject.activeInHierarchy) == 1,
                "Exactly one active audio listener", checks);
            Check(app.boardRoot.lossyScale == Vector3.one, "Board scale is one metre per unit", checks);
            return new { passed = checks.Count, checks };
        }

        /// <summary>Play mode: show the phone play HUD with debug on, frozen, for screenshots on the desktop.</summary>
        public static object PhonePlayPreview()
        {
            var app = UnityEngine.Object.FindAnyObjectByType<PrototypeBootstrap>();
            if (!Application.isPlaying || !app) throw new Exception("Enter Play first");
            app.BeginScanning(); app.StartRound(); app.Round.Tick(app.settings.confirmationSeconds + .01f);
            app.Sensors.FreezeGame = true; app.hud.PhonePreview = true;
            app.boardView.SetDebug(true);
            return new { frame = Time.frameCount, app.Round.Phase };
        }

        public static async Task<object> Live()
        {
            if (!EditorApplication.isPlaying) throw new InvalidOperationException("Enter Play first.");
            var app = UnityEngine.Object.FindAnyObjectByType<PrototypeBootstrap>();
            var checks = new List<string>();
            // Independent of the opening setting and of earlier tests that leave the game frozen.
            if (app.Opening) app.BeginScanning();
            app.Sensors.FreezeGame = false;
            app.Restart();
            app.StartRound(); app.Round.Tick(app.settings.confirmationSeconds);
            int firstFrame = Time.frameCount;
            float firstTravel = app.Simulation.Motion.Travelled;
            float firstTime = app.Simulation.Elapsed;
            await Task.Delay(1800);
            Check(Time.frameCount > firstFrame, "Unity player frames advance while unfocused", checks);
            float elapsed = app.Simulation.Elapsed - firstTime;
            Check(elapsed > .1f && Mathf.Abs(app.Simulation.Motion.Travelled - firstTravel - elapsed * app.settings.normalSpeed) < .002f,
                "Live preview moves at configured metres per second", checks);
            Check(Vector3.Distance(app.audioOutput.transform.position, app.Frame.ToWorld(app.Simulation.Motion.Position, app.settings.undergroundAudioHeight)) < .001f,
                "Audio source follows the shared simulation", checks);
            var source = app.audioOutput.Source;
            Check(source.isPlaying && source.clip.channels == 1 && source.spatialBlend == 1 && source.spatialize,
                "Mono clip plays as a spatialized 3D source", checks);
            Check(source.GetSpatializerFloat(0, out _), "Native spatializer DSP is attached", checks);
            int stomps = app.Simulation.StompInputs, flashes = app.Round.LightsUsed;
            app.SubmitButton(PrototypeInputKind.Stomp); app.SubmitButton(PrototypeInputKind.FlashRequested);
            await Task.Delay(150);
            // The flashlight only counts while the mole is out (rescue window); during roaming it is ignored.
            Check(app.Simulation.StompInputs == stomps + 1 && app.Round.LightsUsed == flashes,
                "HUD input reaches the same core queue; light outside the rescue window is not spent", checks);
            bool initialDebug = app.boardView.DebugVisible;
            int inputCount = app.Simulation.InputCount;
            app.ToggleDebug();
            await Task.Delay(150);
            Check(app.boardView.DebugVisible != initialDebug && app.Simulation.InputCount == inputCount,
                "Debug toggle does not alter input", checks);
            app.ToggleDebug();
            return new { passed = checks.Count, checks, frame = Time.frameCount, area = app.Grid.ObservedArea };
        }
    }
}
