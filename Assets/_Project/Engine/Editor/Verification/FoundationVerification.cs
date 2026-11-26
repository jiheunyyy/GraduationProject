using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ArHunt.Core;
using MoleHunt.Editor;
using UnityEditor;
using UnityEngine;

namespace ArHunt.Editor
{
    public static class FoundationVerification
    {
        static void Check(bool condition, string description, List<string> checks)
        {
            if (!condition)
                throw new Exception("FAILED: " + description);
            checks.Add(description);
        }

        [MenuItem("AR Hunt/Verify Foundation Rules")]
        public static void RulesFromMenu() => Debug.Log(Rules().ToString());

        static Task<object> liveTask;

        static void VerifyPlayArea(List<string> checks)
        {
            void Fill(FloorGridBuilder b, int x0, int z0, int width, int depth)
            {
                for (int x = x0; x < x0 + width; x++)
                for (int z = z0; z < z0 + depth; z++)
                    b.Observe(new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f), Color.gray, 1, 1);
            }
            var capped = new FloorGridBuilder(.1f);
            Fill(capped, 0, 0, 20, 20);
            capped.LockArea(.3f);
            Fill(capped, 40, 0, 5, 5); // far floor scanned after the lock
            capped.Observe(new Vector3(2.15f, 0, 1.05f), Color.gray, 1, 1); // just outside the old edge, within the margin
            var cappedGrid = capped.Freeze(1, .1f);
            Check(
                capped.AreaLocked
                    && !capped.InPlay(new Vector2Int(42, 2))
                    && capped.InPlay(new Vector2Int(21, 10))
                    && cappedGrid.PlayableCellCount == 401,
                "Maximum area locks the scanned region; later far floor stays out, edge gaps inside the margin still count",
                checks
            );
            // Sparse sampling: single missing cells inside a scanned floor are filled, the open edge is not grown.
            var sparse = new FloorGridBuilder(.1f);
            for (int x = 0; x < 20; x++)
            for (int z = 0; z < 20; z++)
                if ((x + 2 * z) % 5 != 0)
                    // Stage 2: a material is confirmed by the vote window, so the reading arrives three times per cell.
                    for (int vote = 0; vote < 3; vote++)
                        sparse.Observe(
                            new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f),
                            Color.gray,
                            1,
                            1,
                            FloorMaterial.Wood
                        );
            var gapFilled = sparse.Freeze(0, .1f);
            Check(
                gapFilled.PlayableCellCount > sparse.ObservedCount
                    && gapFilled.PlayableCellCount <= 400
                    && gapFilled.MaterialAt(new Vector2(.35f, .15f)) == FloorMaterial.Wood
                    && !gapFilled.IsWalkable(new Vector2(-.15f, 1)),
                "Gaps inside a scanned floor are filled with the surrounding material, without growing past the edge",
                checks
            );
            // Polka dots: single-cell spots merge into the surrounding floor, a large patch keeps its own material.
            var dotted = new FloorGridBuilder(.1f);
            for (int x = 0; x < 30; x++)
            for (int z = 0; z < 30; z++)
            {
                bool dot = x % 4 == 1 && z % 4 == 1,
                    patch = x >= 20 && z >= 20;
                for (int vote = 0; vote < 3; vote++) // stage 2: three readings confirm a cell's material
                    dotted.Observe(
                        new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f),
                        Color.gray,
                        1,
                        1,
                        patch ? FloorMaterial.Wood
                            : dot ? FloorMaterial.Water
                            : FloorMaterial.Stone
                    );
            }
            var smoothed = dotted.Freeze(1, .1f).WithSmoothedMaterials(.25f);
            Check(
                smoothed.MaterialAt(new Vector2(.55f, .55f)) == FloorMaterial.Water
                    && smoothed.MaterialAt(new Vector2(2.5f, 2.5f)) == FloorMaterial.Wood,
                "Interpolation preserves both directly measured small spots and large patches",
                checks
            );
            var roomy = new FloorGridBuilder(.1f);
            Fill(roomy, -20, -15, 40, 30);
            var before = roomy.Freeze(1, .1f);
            // An unobserved cell beside the rectangle can still be added after the recommended 12m².
            Fill(roomy, 0, 15, 1, 1);
            var after = roomy.Freeze(1, .1f);
            Check(
                roomy.ObservedArea > 12
                    && after.PlayableCellCount == before.PlayableCellCount + 1
                    && before.PlayableCellCount == 1200,
                "Twelve square metres never blocks new floor and snapshots stay immutable",
                checks
            );
            var gap = new FloorGridBuilder(.1f);
            for (int x = -20; x <= 20; x++)
            for (int z = -15; z < 15; z++)
                if (Mathf.Abs(x) > 1 || Mathf.Abs(z) > 1)
                    Fill(gap, x, z, 1, 1); // 3x3 hole: too big for gap filling
            var gapped = gap.Freeze(1, .1f);
            Fill(gap, 0, 0, 1, 1);
            var filled = gap.Freeze(1, .1f);
            Check(
                gapped.PlayableArea > 12
                    && !gapped[gapped.Index(new Vector2(.05f, .05f))].Observed
                    && filled[filled.Index(new Vector2(.05f, .05f))].Observed,
                "An interior unobserved route cell can be filled after twelve square metres",
                checks
            );
            var small = new FloorGridBuilder(.1f);
            Fill(small, 0, 0, 15, 20);
            var compact = HoleLayout.CreatePlayable(small.Freeze(1), 3, .3f, 2, .1f, .4f, .3f, 17, 120);
            Check(
                compact.ActualCount == 3
                    && compact.Compact
                    && compact.AppliedSpacing == 1
                    && Mathf.Approximately(compact.AppliedEdgeMargin, .1f),
                "Compact layout reports actual one-metre spacing and reduced margin",
                checks
            );
            var standard = HoleLayout.CreatePlayable(after, 3, .3f, 2, .1f, .4f, .3f, 17, 120);
            Check(
                standard.ActualCount == 3 && !standard.Compact && standard.AppliedSpacing == 2,
                "Standard layout reports two-metre spacing without compact label",
                checks
            );
            Check(
                ReferenceEquals(HoleLayout.PreferStandard(compact, standard), standard),
                "Expanded floor upgrades a reduced preview to a full standard layout",
                checks
            );
            Check(
                ReferenceEquals(HoleLayout.PreferStandard(compact, compact), compact)
                    && ReferenceEquals(
                        HoleLayout.PreferStandard(compact, new HolePlacementResult(null, 3, 0, 0, false, "")),
                        compact
                    )
                    && ReferenceEquals(HoleLayout.PreferStandard(standard, compact), standard),
                "Failed improvement and other reduced candidates cannot move the retained preview",
                checks
            );
            Check(
                HoleLayout.CanRetain(after, standard, 3, .4f, .3f)
                    && !HoleLayout.CanRetain(after, standard, 4, .4f, .3f),
                "Valid preview persists until desired hole count changes",
                checks
            );
            Check(
                !HoleLayout.CanRetain(small.Freeze(1), standard, 3, .4f, .3f),
                "A preview outside the newly selected floor must be replaced",
                checks
            );
            var reduced = HoleLayout.CreatePlayable(small.Freeze(1), 10, .3f, 2, .1f, .4f, .3f, 17, 120);
            Check(
                reduced.ActualCount >= 3
                    && reduced.ActualCount < reduced.DesiredCount
                    && reduced.Summary.Contains("좁은 배치"),
                "Reduced hole count remains visible independently of spacing",
                checks
            );
            Check(
                !string.IsNullOrEmpty(compact.Guidance)
                    && !string.IsNullOrEmpty(reduced.Guidance)
                    && string.IsNullOrEmpty(standard.Guidance),
                "Only reduced layouts suggest more scanning or recentering",
                checks
            );
            var same = new HolePlacementResult(
                (Vector2[])standard.Holes.Clone(),
                standard.DesiredCount,
                standard.AppliedSpacing,
                standard.AppliedEdgeMargin,
                false,
                "updated colour/confidence"
            );
            Check(
                standard.SameLayoutAs(same),
                "Fresh metadata does not require confirming an unchanged layout twice",
                checks
            );
            var moved = (Vector2[])standard.Holes.Clone();
            moved[0] += Vector2.right * .1f;
            Check(
                !standard.SameLayoutAs(new HolePlacementResult(moved, 3, 2, .3f, false, ""))
                    && !standard.SameLayoutAs(new HolePlacementResult(standard.Holes, 3, 1, .3f, true, ""))
                    && !standard.SameLayoutAs(new HolePlacementResult(new Vector2[2], 3, 2, .3f, false, ""))
                    && !standard.SameLayoutAs(null),
                "Changed positions, spacing, count or missing preview prevent immediate confirmation",
                checks
            );
            VerifySnapshotReads(checks);
        }

        static void VerifySnapshotReads(List<string> checks)
        {
            // Inactive objects keep AR and bootstrap lifecycle out of this deterministic editor check.
            var root = new GameObject("Snapshot read verification");
            root.SetActive(false);
            var settings = ScriptableObject.CreateInstance<GameSettings>();
            try
            {
                var app = root.AddComponent<HuntSession>();
                app.settings = settings;
                var scanner = root.AddComponent<ArFloorScanner>();
                const System.Reflection.BindingFlags fields =
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                typeof(HuntSession).GetProperty("Desktop").SetValue(app, true);
                scanner.Initialize(app);
                var builder = (FloorGridBuilder)typeof(ArFloorScanner).GetField("builder", fields).GetValue(scanner);
                var revision = typeof(ArFloorScanner).GetField("observationRevision", fields);
                for (int x = 0; x < 15; x++)
                for (int z = 0; z < 20; z++)
                    builder.Observe(new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f), Color.gray, 1, 1);
                revision.SetValue(scanner, 1);
                for (int i = 0; i < 100; i++)
                {
                    _ = scanner.Area;
                    _ = scanner.Status;
                    _ = scanner.Snapshot();
                }
                Check(scanner.SnapshotRevision == -1, "Repeated UI reads do not build a grid", checks);
                var original = scanner.RefreshSnapshot();
                Check(
                    original != null
                        && scanner.SnapshotRevision == 1
                        && ReferenceEquals(original, scanner.RefreshSnapshot()),
                    "Explicit preview refresh builds once and reuses the unchanged snapshot",
                    checks
                );
                Check(
                    !builder.Observe(new Vector3(.05f, 0, .05f), Color.gray, 1, 1),
                    "Identical observations are not changes",
                    checks
                );
                Check(
                    builder.Observe(new Vector3(.05f, 0, .05f), Color.red, 1, 1),
                    "Equal-confidence colour changes remain accepted",
                    checks
                );
                revision.SetValue(scanner, 2);
                for (int i = 0; i < 100; i++)
                {
                    _ = scanner.Area;
                    _ = scanner.Status;
                    _ = scanner.Snapshot();
                }
                Check(
                    ReferenceEquals(original, scanner.Snapshot()) && scanner.SnapshotRevision == 1,
                    "New observations cannot trigger rebuilding through status or rendering reads",
                    checks
                );
                var refreshed = scanner.RefreshSnapshot();
                Check(
                    !ReferenceEquals(original, refreshed)
                        && scanner.SnapshotRevision == 2
                        && refreshed[refreshed.Index(new Vector2(.05f, .05f))].Color == Color.red,
                    "Scheduled refresh incorporates same-cell updates even when cell count is unchanged",
                    checks
                );
                scanner.FreezeSnapshot(original);
                revision.SetValue(scanner, 3);
                Check(
                    ReferenceEquals(original, scanner.RefreshSnapshot()) && scanner.Frozen,
                    "Confirmation preserves the displayed snapshot despite newer observations and previews",
                    checks
                );
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                UnityEngine.Object.DestroyImmediate(settings);
            }
        }

        public static string BeginLive()
        {
            if (liveTask != null && !liveTask.IsCompleted)
                return "Running";
            liveTask = Live();
            return "Started; query LiveStatus after three seconds.";
        }

        public static object LiveStatus()
        {
            if (liveTask == null)
                return "Not started";
            if (!liveTask.IsCompleted)
                return "Running";
            return liveTask.GetAwaiter().GetResult();
        }

        public static object Rules()
        {
            var checks = new List<string>();
            VerifyPlayArea(checks);
            var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(MoleHuntSceneSetup.SettingsPath);
            if (!settings)
                throw new InvalidOperationException("Create the prototype scene first.");
            var grid = DesktopFloorProvider.Create(settings);
            Check(
                grid.PlayableCellCount == 3600 && Mathf.Abs(grid.PlayableArea - 36) < .0001f,
                "Default PC floor has exactly 3600 observed cells and 36 square metres",
                checks
            );
            Check(
                grid.WalkableCount > grid.PlayableCellCount
                    && settings.HoleCountForArea(grid.PlayableArea) == settings.HoleRule.MaximumCount
                    && settings.HoleCountForArea(grid.WalkableCount * settings.cellSize * settings.cellSize)
                        == settings.HoleRule.MaximumCount,
                "Movement halo does not inflate observed area; 36 ㎡ reaches the rule's maximum count (7)",
                checks
            );
            Check(
                settings.HoleCountForArea(2.99f) == 0
                    && settings.HoleCountForArea(3) == 3
                    && settings.HoleCountForArea(6) == 4
                    && settings.HoleCountForArea(9) == 5
                    && settings.HoleCountForArea(12) == 6
                    && settings.HoleCountForArea(15) == 7
                    && settings.HoleCountForArea(18) == 7,
                "Area table: 3 / 6 / 9 / 12 / 15 ㎡ boundaries → 3…7 burrows",
                checks
            );
            var compact = new FloorGridBuilder(settings.cellSize);
            for (int x = 0; x < 15; x++)
            for (int z = 0; z < 20; z++)
                compact.Observe(new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f), Color.gray, 1, 1);
            var compactGrid = compact.Freeze(settings.walkableDistance, settings.boundsMargin);
            const int compactLayoutSeed = 17; // Reproducible verification, independent of runtime settings.
            Check(
                HoleLayout.TryCreate(
                    compactGrid,
                    3,
                    settings.holeEdgeMargin,
                    settings.HoleSpacingForArea(compactGrid.PlayableArea),
                    settings.otherHoleAvoidanceRadius,
                    settings.obstacleRadius,
                    compactLayoutSeed,
                    settings.holeSampleAttempts
                ) != null,
                "Three connected holes fit in a 1.5 by 2 metre observed floor",
                checks
            );

            var builder = new FloorGridBuilder(.1f);
            // Stage 2: colour uniformity no longer gates the floor (see FloorColorVerification); depth confidence and height still do.
            Check(
                !builder.Observe(new Vector3(.05f, 0, .05f), Color.red, .2f, 1)
                    && !builder.Observe(new Vector3(.05f, .051f, .05f), Color.red, 1, 1)
                    && builder.ObservedCount == 0,
                "Low depth confidence and different-height floor remain unobserved",
                checks
            );
            Check(
                builder.Observe(new Vector3(.05f, .04f, .05f), Color.red, 1, 1, FloorMaterial.Wood),
                "Reliable floor within height tolerance is retained",
                checks
            );
            // Stage 2: two more identical readings confirm the material through the vote window.
            builder.Observe(new Vector3(.05f, .04f, .05f), Color.red, 1, 1, FloorMaterial.Wood);
            builder.Observe(new Vector3(.05f, .04f, .05f), Color.red, 1, 1, FloorMaterial.Wood);
            var single = builder.Freeze(1);
            Check(
                single.IsWalkable(new Vector2(.65f, .85f)) && !single.IsWalkable(new Vector2(.85f, .85f)),
                "Halo uses Euclidean distance: (0.6,0.8) allowed; (0.8,0.8) excluded",
                checks
            );
            Check(
                single.MaterialAt(new Vector2(.05f, .05f)) == FloorMaterial.Wood
                    && single.MaterialAt(new Vector2(.65f, .85f)) == FloorMaterial.Earth
                    && single.MaterialAt(new Vector2(100, 100)) == FloorMaterial.Earth,
                "Unknown and out-of-range material fall back to Earth",
                checks
            );
            builder.Observe(new Vector3(2, 0, 2), Color.green, 1, 1);
            Check(
                single.PlayableCellCount == 1 && single.Index(new Vector2(2, 2)) == -1,
                "Frozen board does not expand after later observations",
                checks
            );
            builder.Observe(new Vector3(.05f, .04f, .05f), Color.red, 1, 1);
            Check(builder.ObservedCount == 2, "Repeated observation is not counted as extra area", checks);
            var negative = new FloorGridBuilder(.1f);
            negative.Observe(new Vector3(-.05f, 0, -.05f), Color.white, 1, 1);
            var negativeGrid = negative.Freeze(0);
            Check(
                negativeGrid[negativeGrid.Index(new Vector2(-.05f, -.05f))].Observed
                    && !negativeGrid[negativeGrid.Index(new Vector2(.05f, .05f))].Observed,
                "Negative coordinates map to the correct cell",
                checks
            );

            var frame = new BoardFrame(new Vector3(7, 1.2f, -3), 71);
            var p = new Vector3(-.72f, 1.6f, .85f);
            Check(
                Vector3.Distance(frame.ToLocal(frame.ToWorld(p)), p) < .00001f,
                "Translated and rotated board round-trips player position",
                checks
            );
            Vector2 a = new Vector2(-1, .3f),
                b = new Vector2(.6f, .9f);
            Check(
                Mathf.Abs(
                    Vector2.Distance(a, b)
                        - Vector2.Distance(
                            frame.GroundPoint(frame.ToWorld(a, 2)),
                            frame.GroundPoint(frame.ToWorld(b, .1f))
                        )
                ) < .00001f,
                "Horizontal distance ignores player height and AR anchor pose",
                checks
            );

            var route = new[] { new Vector2(1, 0), new Vector2(1, 1) };
            var motor = new RouteMotion(Vector2.zero);
            motor.Follow(route);
            motor.Tick(1.5f, 1);
            Check(
                Vector2.Distance(motor.Position, new Vector2(1, .5f)) < .00001f,
                "Movement budget crosses a waypoint without teleporting or pausing",
                checks
            );
            var before = motor.Position;
            motor.Follow(new[] { new Vector2(0, 1) });
            Check(motor.Position == before, "Replacing a route preserves the exact current position", checks);
            var oneStep = new RouteMotion(Vector2.zero);
            oneStep.Follow(route);
            oneStep.Tick(1.5f, 1);
            var manySteps = new RouteMotion(Vector2.zero);
            manySteps.Follow(route);
            for (int i = 0; i < 150; i++)
                manySteps.Tick(.01f, 1);
            Check(
                Vector2.Distance(oneStep.Position, manySteps.Position) < .0001f,
                "Movement is stable across frame partitions",
                checks
            );

            var pcQueue = new HuntInputQueue();
            var phoneQueue = new HuntInputQueue();
            var holes = new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) };
            var pc = new HuntSimulation(
                new HuntNavigation(grid, holes, .4f, .3f),
                settings.CreateHuntRules(4),
                pcQueue
            );
            var phone = new HuntSimulation(
                new HuntNavigation(grid, holes, .4f, .3f),
                settings.CreateHuntRules(4),
                phoneQueue
            );
            var pose = new PlayerPose(p, Quaternion.identity, true);
            foreach (HuntInputKind kind in Enum.GetValues(typeof(HuntInputKind)))
            {
                pcQueue.Submit(new HuntInput(kind, HuntInputSource.Desktop, pose.Ground, pose, 1));
                phoneQueue.Submit(new HuntInput(kind, HuntInputSource.PhoneButton, pose.Ground, pose, 1));
            }
            pc.Tick(1);
            phone.Tick(1);
            Check(
                pc.InputCount == Enum.GetValues(typeof(HuntInputKind)).Length
                    && pc.StompInputs == phone.StompInputs
                    && pc.ObstacleInputs == phone.ObstacleInputs
                    && pc.FlashInputs == phone.FlashInputs
                    && pc.Motion.Position == phone.Motion.Position,
                "PC and phone event sources use the same simulation",
                checks
            );
            Check(
                pcQueue.Count == 0 && (int)pc.LastInput.Kind == Enum.GetValues(typeof(HuntInputKind)).Length - 1,
                "Input order is stable and events are consumed once",
                checks
            );
            pc.Tick(0);
            Check(
                pc.InputCount == Enum.GetValues(typeof(HuntInputKind)).Length,
                "Paused tick does not replay consumed events",
                checks
            );
            return new { passed = checks.Count, checks };
        }

        public static object Scene()
        {
            var checks = new List<string>();
            var app = UnityEngine.Object.FindAnyObjectByType<HuntSession>();
            Check(app && app.gameObject.scene.path == MoleHuntSceneSetup.ScenePath, "Mole Hunt scene is open", checks);
            Check(
                app.settings
                    && app.boardRoot
                    && app.desktopInput
                    && app.arInput
                    && app.audioOutput
                    && app.boardView
                    && app.hud,
                "Scene references are wired",
                checks
            );
            Check(
                app.arInput.playerCamera && app.arInput.anchors && app.arInput.raycasts && app.arSession,
                "AR input references exist even while PC adapter is active",
                checks
            );
            var all = app
                .gameObject.scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Component>(true))
                .ToArray();
            Check(all.All(component => component != null), "No missing scripts in the scene", checks);
            Check(
                all.OfType<AudioListener>().Count(listener => listener.enabled && listener.gameObject.activeInHierarchy)
                    == 1,
                "Exactly one active audio listener",
                checks
            );
            Check(app.boardRoot.lossyScale == Vector3.one, "Board scale is one metre per unit", checks);
            return new { passed = checks.Count, checks };
        }

        /// <summary>Play mode: show the phone play HUD with debug on, frozen, for screenshots on the desktop.</summary>
        public static object PhonePlayPreview()
        {
            var app = UnityEngine.Object.FindAnyObjectByType<HuntSession>();
            if (!Application.isPlaying || !app)
                throw new Exception("Enter Play first");
            app.BeginScanning();
            app.StartRound();
            app.Round.Tick(app.settings.confirmationSeconds + .01f);
            app.Sensors.FreezeGame = true;
            app.hud.PhonePreview = true;
            app.boardView.SetDebug(true);
            return new { frame = Time.frameCount, app.Round.Phase };
        }

        public static async Task<object> Live()
        {
            if (!EditorApplication.isPlaying)
                throw new InvalidOperationException("Enter Play first.");
            var app = UnityEngine.Object.FindAnyObjectByType<HuntSession>();
            var checks = new List<string>();
            // Independent of the opening setting and of earlier tests that leave the game frozen.
            if (app.Opening)
                app.BeginScanning();
            app.Sensors.FreezeGame = false;
            app.Restart();
            app.StartRound();
            app.Round.Tick(app.settings.confirmationSeconds);
            int firstFrame = Time.frameCount;
            float firstTravel = app.Simulation.Motion.Travelled;
            float firstTime = app.Simulation.Elapsed;
            await Task.Delay(1800);
            Check(Time.frameCount > firstFrame, "Unity player frames advance while unfocused", checks);
            float elapsed = app.Simulation.Elapsed - firstTime;
            Check(
                elapsed > .1f
                    && Mathf.Abs(app.Simulation.Motion.Travelled - firstTravel - elapsed * app.settings.normalSpeed)
                        < .002f,
                "Live preview moves at configured metres per second",
                checks
            );
            Check(
                Vector3.Distance(
                    app.audioOutput.transform.position,
                    app.Frame.ToWorld(app.Simulation.Motion.Position, app.settings.undergroundAudioHeight)
                ) < .001f,
                "Audio source follows the shared simulation",
                checks
            );
            var source = app.audioOutput.Source;
            Check(
                source.isPlaying && source.clip.channels == 1 && source.spatialBlend == 1 && source.spatialize,
                "Mono clip plays as a spatialized 3D source",
                checks
            );
            Check(source.GetSpatializerFloat(0, out _), "Native spatializer DSP is attached", checks);
            int stomps = app.Simulation.StompInputs,
                flashes = app.Round.LightsUsed;
            app.SubmitButton(HuntInputKind.Stomp);
            app.SubmitButton(HuntInputKind.FlashRequested);
            await Task.Delay(150);
            // The flashlight only counts while the mole is out (rescue window); during roaming it is ignored.
            Check(
                app.Simulation.StompInputs == stomps + 1 && app.Round.LightsUsed == flashes,
                "HUD input reaches the same core queue; light outside the rescue window is not spent",
                checks
            );
            bool initialDebug = app.boardView.DebugVisible;
            int inputCount = app.Simulation.InputCount;
            app.ToggleDebug();
            await Task.Delay(150);
            Check(
                app.boardView.DebugVisible != initialDebug && app.Simulation.InputCount == inputCount,
                "Debug toggle does not alter input",
                checks
            );
            app.ToggleDebug();
            return new
            {
                passed = checks.Count,
                checks,
                frame = Time.frameCount,
                area = app.Grid.PlayableArea,
            };
        }
    }
}
