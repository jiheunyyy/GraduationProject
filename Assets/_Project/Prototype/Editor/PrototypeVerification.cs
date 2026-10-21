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
        static void VerifyPlayArea(List<string> checks)
        {
            void Fill(FloorGridBuilder b, int x0, int z0, int width, int depth)
            {
                for (int x = x0; x < x0 + width; x++) for (int z = z0; z < z0 + depth; z++)
                    b.Observe(new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f), Color.gray, 1, 1);
            }
            var capped = new FloorGridBuilder(.1f);
            Fill(capped, 0, 0, 20, 20);
            capped.LockArea(.3f);
            Fill(capped, 40, 0, 5, 5);                       // far floor scanned after the lock
            capped.Observe(new Vector3(2.15f, 0, 1.05f), Color.gray, 1, 1); // just outside the old edge, within the margin
            var cappedGrid = capped.Freeze(1, .1f);
            Check(capped.AreaLocked && !capped.InPlay(new Vector2Int(42, 2)) && capped.InPlay(new Vector2Int(21, 10))
                && cappedGrid.ObservedCount == 401,
                "Maximum area locks the scanned region; later far floor stays out, edge gaps inside the margin still count", checks);
            // Sparse sampling: single missing cells inside a scanned floor are filled, the open edge is not grown.
            var sparse = new FloorGridBuilder(.1f);
            for (int x = 0; x < 20; x++) for (int z = 0; z < 20; z++)
                if ((x + 2 * z) % 5 != 0) sparse.Observe(new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f), Color.gray, 1, 1, FloorMaterial.Wood);
            var gapFilled = sparse.Freeze(0, .1f);
            Check(gapFilled.ObservedCount > sparse.ObservedCount && gapFilled.ObservedCount <= 400
                && gapFilled.MaterialAt(new Vector2(.35f, .15f)) == FloorMaterial.Wood && !gapFilled.IsWalkable(new Vector2(-.15f, 1)),
                "Gaps inside a scanned floor are filled with the surrounding material, without growing past the edge", checks);
            // Polka dots: single-cell spots merge into the surrounding floor, a large patch keeps its own material.
            var dotted = new FloorGridBuilder(.1f);
            for (int x = 0; x < 30; x++) for (int z = 0; z < 30; z++)
            {
                bool dot = x % 4 == 1 && z % 4 == 1, patch = x >= 20 && z >= 20;
                dotted.Observe(new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f), Color.gray, 1, 1,
                    patch ? FloorMaterial.Wood : dot ? FloorMaterial.Water : FloorMaterial.Stone);
            }
            var smoothed = dotted.Freeze(1, .1f).WithSmoothedMaterials(.25f);
            Check(smoothed.MaterialAt(new Vector2(.55f, .55f)) == FloorMaterial.Stone && smoothed.MaterialAt(new Vector2(2.5f, 2.5f)) == FloorMaterial.Wood,
                "Material majority merges polka-dot spots into the floor and keeps a large patch", checks);
            var boundaryRadius = new Vector2(.1f, .1f).magnitude;
            Check(FloorGridBuilder.CellInsideCircle(new Vector2(.05f, .05f), .1f, Vector2.zero, boundaryRadius)
                && !FloorGridBuilder.CellInsideCircle(new Vector2(.05f, .05f), .1f, Vector2.zero, boundaryRadius - .001f),
                "Circle includes a touching whole cell and rejects a cell crossing the boundary", checks);
            var corner = new FloorGridBuilder(.1f);
            Fill(corner, 0, 0, 15, 19);
            Check(!corner.TrySetAutomaticCentre(3), "Automatic centre waits below three square metres", checks);
            Fill(corner, 0, 19, 15, 1);
            Check(corner.TrySetAutomaticCentre(3) && Vector2.Distance(corner.PlayAreaCentre.Value,
                new Vector2(.75f, 1)) < .0001f, "Exactly three connected square metres set centre away from corner origin", checks);
            var firstCentre = corner.PlayAreaCentre.Value;
            Fill(corner, 15, 0, 40, 20);
            Check(corner.TrySetAutomaticCentre(3) && corner.PlayAreaCentre.Value == firstCentre,
                "Automatic centre remains fixed while new floor is observed", checks);
            corner.SetPlayAreaCentre(new Vector2(20, 20));
            Check(corner.TrySetAutomaticCentre(3) && corner.PlayAreaCentre.Value == new Vector2(20, 20)
                && corner.Freeze(1, .1f, corner.PlayAreaCentre, 2.5f) == null,
                "Manual centre is never overwritten and empty selection returns no board", checks);
            corner.SetPlayAreaCentre(firstCentre);
            Check(corner.Freeze(1, .1f, firstCentre, 2.5f) != null && corner.ObservedCount == 1100,
                "Recentering recovers retained observations", checks);
            var diagonal = new FloorGridBuilder(.1f);
            Fill(diagonal, 0, 0, 10, 15); Fill(diagonal, 10, 15, 10, 15);
            Check(!diagonal.TrySetAutomaticCentre(3), "Diagonal-only contact does not join two small components", checks);
            Fill(diagonal, 40, 0, 15, 20);
            Check(diagonal.TrySetAutomaticCentre(3) && diagonal.PlayAreaCentre.Value.x > 4,
                "Automatic centre uses the largest four-neighbour component", checks);
            var concave = new FloorGridBuilder(.1f);
            Fill(concave, 0, 0, 40, 5); Fill(concave, 0, 5, 5, 35);
            Check(concave.TrySetAutomaticCentre(3) && (concave.PlayAreaCentre.Value.x < .5f
                || concave.PlayAreaCentre.Value.y < .5f), "Outside centroid of an L shape snaps to observed floor", checks);
            var roomy = new FloorGridBuilder(.1f);
            Fill(roomy, -20, -15, 40, 30);
            roomy.SetPlayAreaCentre(Vector2.zero);
            var before = roomy.Freeze(1, .1f, Vector2.zero, 2.5f);
            // An unobserved cell beside the rectangle can still be added after the recommended 12m².
            Fill(roomy, 0, 15, 1, 1);
            var after = roomy.Freeze(1, .1f, Vector2.zero, 2.5f);
            Check(roomy.ObservedArea > 12 && after.ObservedCount == before.ObservedCount + 1
                && before.ObservedCount == 1200, "Twelve square metres never blocks new floor and snapshots stay immutable", checks);
            Check(Enumerable.Range(0, after.Count).All(i => !after[i].Walkable
                || FloorGridBuilder.CellInsideCircle(after.Centre(i), .1f, Vector2.zero, 2.5f)),
                "All observed and halo cells remain wholly inside the circle", checks);
            int boundedCount = after.Count;
            Fill(roomy, 190, 190, 1, 1);
            Check(roomy.Freeze(1, .1f, Vector2.zero, 2.5f).Count == boundedCount,
                "Remote observations do not enlarge the clipped array", checks);
            var gap = new FloorGridBuilder(.1f);
            for (int x = -20; x <= 20; x++) for (int z = -15; z < 15; z++)
                if (Mathf.Abs(x) > 1 || Mathf.Abs(z) > 1) Fill(gap, x, z, 1, 1); // 3x3 hole: too big for gap filling
            var gapped = gap.Freeze(1, .1f, Vector2.zero, 2.5f);
            Fill(gap, 0, 0, 1, 1);
            var filled = gap.Freeze(1, .1f, Vector2.zero, 2.5f);
            Check(gapped.ObservedArea > 12 && !gapped[gapped.Index(new Vector2(.05f, .05f))].Observed
                && filled[filled.Index(new Vector2(.05f, .05f))].Observed,
                "An interior unobserved route cell can be filled after twelve selected square metres", checks);
            var small = new FloorGridBuilder(.1f); Fill(small, 0, 0, 15, 20);
            var compact = HoleLayout.CreatePlayable(small.Freeze(1), 3, .3f, 2, .1f, .4f, .3f, 17, 120);
            Check(compact.ActualCount == 3 && compact.Compact && compact.AppliedSpacing == 1
                && Mathf.Approximately(compact.AppliedEdgeMargin, .1f),
                "Compact layout reports actual one-metre spacing and reduced margin", checks);
            var standard = HoleLayout.CreatePlayable(after, 3, .3f, 2, .1f, .4f, .3f, 17, 120);
            Check(standard.ActualCount == 3 && !standard.Compact && standard.AppliedSpacing == 2,
                "Standard layout reports two-metre spacing without compact label", checks);
            Check(ReferenceEquals(HoleLayout.PreferStandard(compact, standard), standard),
                "Expanded floor upgrades a reduced preview to a full standard layout", checks);
            Check(ReferenceEquals(HoleLayout.PreferStandard(compact, compact), compact)
                && ReferenceEquals(HoleLayout.PreferStandard(compact, new HolePlacementResult(null, 3, 0, 0, false, "")), compact)
                && ReferenceEquals(HoleLayout.PreferStandard(standard, compact), standard),
                "Failed improvement and other reduced candidates cannot move the retained preview", checks);
            Check(HoleLayout.CanRetain(after, standard, 3, .4f, .3f)
                && !HoleLayout.CanRetain(after, standard, 4, .4f, .3f),
                "Valid preview persists until desired hole count changes", checks);
            Check(!HoleLayout.CanRetain(small.Freeze(1), standard, 3, .4f, .3f),
                "A preview outside the newly selected floor must be replaced", checks);
            var reduced = HoleLayout.CreatePlayable(small.Freeze(1), 10, .3f, 2, .1f, .4f, .3f, 17, 120);
            Check(reduced.ActualCount >= 3 && reduced.ActualCount < reduced.DesiredCount && reduced.Summary.Contains("좁은 배치"),
                "Reduced hole count remains visible independently of spacing", checks);
            Check(!string.IsNullOrEmpty(compact.Guidance) && !string.IsNullOrEmpty(reduced.Guidance)
                && string.IsNullOrEmpty(standard.Guidance), "Only reduced layouts suggest more scanning or recentering", checks);
            var same = new HolePlacementResult((Vector2[])standard.Holes.Clone(), standard.DesiredCount,
                standard.AppliedSpacing, standard.AppliedEdgeMargin, false, "updated colour/confidence");
            Check(standard.SameLayoutAs(same), "Fresh metadata does not require confirming an unchanged layout twice", checks);
            var moved = (Vector2[])standard.Holes.Clone(); moved[0] += Vector2.right * .1f;
            Check(!standard.SameLayoutAs(new HolePlacementResult(moved, 3, 2, .3f, false, ""))
                && !standard.SameLayoutAs(new HolePlacementResult(standard.Holes, 3, 1, .3f, true, ""))
                && !standard.SameLayoutAs(new HolePlacementResult(new Vector2[2], 3, 2, .3f, false, ""))
                && !standard.SameLayoutAs(null),
                "Changed positions, spacing, count or missing preview prevent immediate confirmation", checks);
            VerifySnapshotReads(checks);
        }

        static void VerifySnapshotReads(List<string> checks)
        {
            // Inactive objects keep AR and bootstrap lifecycle out of this deterministic editor check.
            var root = new GameObject("Snapshot read verification"); root.SetActive(false);
            var settings = ScriptableObject.CreateInstance<PrototypeSettings>();
            try
            {
                var app = root.AddComponent<PrototypeBootstrap>(); app.settings = settings;
                var scanner = root.AddComponent<ArFloorScanner>();
                const System.Reflection.BindingFlags fields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                typeof(ArFloorScanner).GetField("app", fields).SetValue(scanner, app);
                scanner.ResetScan();
                var builder = (FloorGridBuilder)typeof(ArFloorScanner).GetField("builder", fields).GetValue(scanner);
                var revision = typeof(ArFloorScanner).GetField("observationRevision", fields);
                for (int x = 0; x < 15; x++) for (int z = 0; z < 20; z++)
                    builder.Observe(new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f), Color.gray, 1, 1);
                revision.SetValue(scanner, 1);
                for (int i = 0; i < 100; i++) { _ = scanner.Area; _ = scanner.Status; _ = scanner.Snapshot(); }
                Check(scanner.SnapshotRevision == -1 && !scanner.PlayAreaCentre.HasValue,
                    "Repeated UI reads do not build a grid or search for an automatic centre", checks);
                var original = scanner.RefreshSnapshot();
                Check(original != null && scanner.SnapshotRevision == 1 && ReferenceEquals(original, scanner.RefreshSnapshot()),
                    "Explicit preview refresh builds once and reuses the unchanged snapshot", checks);
                Check(!builder.Observe(new Vector3(.05f, 0, .05f), Color.gray, 1, 1),
                    "Identical observations are not changes", checks);
                Check(builder.Observe(new Vector3(.05f, 0, .05f), Color.red, 1, 1),
                    "Equal-confidence colour changes remain accepted", checks);
                revision.SetValue(scanner, 2);
                for (int i = 0; i < 100; i++) { _ = scanner.Area; _ = scanner.Status; _ = scanner.Snapshot(); }
                Check(ReferenceEquals(original, scanner.Snapshot()) && scanner.SnapshotRevision == 1,
                    "New observations cannot trigger rebuilding through status or rendering reads", checks);
                var refreshed = scanner.RefreshSnapshot();
                Check(!ReferenceEquals(original, refreshed) && scanner.SnapshotRevision == 2
                    && refreshed[refreshed.Index(new Vector2(.05f, .05f))].Color == Color.red,
                    "Scheduled refresh incorporates same-cell updates even when cell count is unchanged", checks);
                scanner.FreezeSnapshot(original);
                revision.SetValue(scanner, 3);
                Check(ReferenceEquals(original, scanner.RefreshSnapshot()) && scanner.Frozen,
                    "Confirmation preserves the displayed snapshot despite newer observations and previews", checks);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); UnityEngine.Object.DestroyImmediate(settings); }
        }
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
            VerifyPlayArea(checks);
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
            Check(builder.Observe(new Vector3(.05f, .04f, .05f), Color.red, 1, 1, FloorMaterial.Wood),
                "Reliable floor within height tolerance is retained", checks);
            var single = builder.Freeze(1);
            Check(single.IsWalkable(new Vector2(.65f, .85f)) && !single.IsWalkable(new Vector2(.85f, .85f)),
                "Halo uses Euclidean distance: (0.6,0.8) allowed; (0.8,0.8) excluded", checks);
            Check(single.MaterialAt(new Vector2(.05f, .05f)) == FloorMaterial.Wood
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
