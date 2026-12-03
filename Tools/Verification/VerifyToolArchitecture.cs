using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Core;
using ArHunt.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class VerifyToolArchitecture
{
    public static object Core()
    {
        var checks = new List<string>();
        void Check(bool ok, string label)
        {
            if (!ok)
                throw new Exception(label);
            checks.Add(label);
        }
        var settings = VerificationScope.Settings;
        var queue = new HuntInputQueue();
        var fields = new FieldLifecycle(settings, queue);
        fields.Observe(DesktopFloorProvider.Create(settings));
        Check(
            fields.Restart(false, true, false, 123, 123) && fields.Round.CanStart,
            "Desktop lifecycle prepares a playable field"
        );
        var field = fields.Preparer.Prepared;
        var round = fields.Round;
        fields.Confirm(field, 124, true);
        Check(
            ReferenceEquals(fields.Grid, field.Grid) && ReferenceEquals(fields.Round.Grid, field.Grid),
            "Confirmation gives floor and round the same snapshot"
        );
        Check(!ReferenceEquals(round, fields.Round), "Confirmation replaces the ready round");
        var holes = new List<Vector2>(fields.Round.PreparedHoles);
        fields.Restart(true, true, true, 125, 125);
        Check(
            holes.Count == fields.Round.PreparedHoles.Count
                && holes.TrueForAll(p => new List<Vector2>(fields.Round.PreparedHoles).Contains(p)),
            "Confirmed phone retry keeps the exact hole layout"
        );
        round = fields.Round;
        round.Start();
        round.Tick(settings.confirmationSeconds + .01f);
        var point = round.Simulation.Motion.Position;
        var pose = new PlayerPose(new Vector3(point.x, 1, point.y), Quaternion.identity, true);
        var results = new List<HuntInputResult>();
        var input = new HuntInput(HuntInputKind.Stomp, HuntInputSource.Voice, point, pose, 1);
        long first = queue.SubmitTracked(input, results.Add),
            second = queue.SubmitTracked(input, results.Add);
        round.Tick(0);
        Check(
            first != second && results.Count == 2,
            "Same-frame requests receive distinct identities and individual results"
        );
        Check(
            results[0].RequestId == first
                && results[0].Accepted
                && results[1].RequestId == second
                && !results[1].Accepted,
            "First scare accepted, second correctly rejected while already startled"
        );
        Check(
            results[1].Message.Contains("이미 놀라") && results[1].Reason == InputReason.Startled,
            "Each result preserves its own rejection reason, as a trace and as a code"
        );
        Check(results[0].Reason == InputReason.None, "An accepted scare has nothing more to tell");
        // Core gives codes and the screens word them: every code needs its sentence in every product's text.
        UiText text = null;
        foreach (string guid in AssetDatabase.FindAssets("t:UiText"))
        {
            text = AssetDatabase.LoadAssetAtPath<UiText>(AssetDatabase.GUIDToAssetPath(guid));
            foreach (InputReason reason in Enum.GetValues(typeof(InputReason)))
                Check(
                    reason == InputReason.None
                        ? text.inputResult.Reason(reason) == null
                        : !string.IsNullOrWhiteSpace(text.inputResult.Reason(reason, 2)),
                    $"{text.name} words the input reason {reason}"
                );
            Check(
                text.inputResult.Reason(InputReason.SensorLimit, 2).Contains("2")
                    && text.inputResult.Reason(InputReason.SensorDetecting, 2).Contains("2"),
                $"{text.name} says the number a sensor reason speaks of"
            );
        }
        Check(text, "A product text asset exists");
        var twoAreas = new QuestProgress
        {
            Quest = new Quest(QuestKind.AllAsPlanned, new[] { "gone", "missing" }),
            Visited = new[] { true, false },
        };
        Check(
            text.QuestAreas(twoAreas)
                == string.Format(text.hunt.areaVisited, text.records.unknownArea)
                    + "  "
                    + string.Format(text.hunt.areaUnvisited, text.records.unknownArea)
                && text.QuestAreas(default) == null,
            "The text words a quest's areas, entered or not, and an area the data no longer has"
        );
        // A sentence left empty in a product's text is a blank on its screen.
        foreach (string guid in AssetDatabase.FindAssets("t:UiText"))
        {
            var asset = AssetDatabase.LoadAssetAtPath<UiText>(AssetDatabase.GUIDToAssetPath(guid));
            var walk = new SerializedObject(asset).GetIterator();
            while (walk.NextVisible(true))
                if (walk.propertyType == SerializedPropertyType.String && walk.propertyPath != "m_Script")
                    Check(!string.IsNullOrEmpty(walk.stringValue), $"{asset.name} has the text {walk.propertyPath}");
        }
        results.Clear();
        queue.SubmitTracked(input, results.Add);
        queue.SubmitTracked(input, results.Add);
        queue.Clear("tracking lost");
        round.Tick(0);
        queue.Clear();
        Check(
            results.Count == 2 && results.TrueForAll(x => x.Outcome == InputOutcome.Cancelled),
            "Queue discard completes every outstanding request once"
        );
        results.Clear();
        long cancelled = queue.SubmitTracked(input, results.Add),
            kept = queue.SubmitTracked(input, results.Add);
        Check(
            queue.Cancel(cancelled, "individual cancellation") && queue.Count == 1,
            "Cancelling one request preserves the other queued input"
        );
        round.Tick(0);
        Check(
            results.Count == 2
                && results[0].RequestId == cancelled
                && results[0].Outcome == InputOutcome.Cancelled
                && results[1].RequestId == kept,
            "Individual cancellation preserves request identities and remaining delivery"
        );
        results.Clear();
        queue.SubmitTracked(input, results.Add);
        round.Tick(0, true);
        Check(
            results.Count == 1 && results[0].Outcome == InputOutcome.Cancelled,
            "Placement-only tick explicitly cancels a voice input"
        );
        var cameraObject = new GameObject("Placement cache verification");
        try
        {
            var camera = cameraObject.AddComponent<Camera>();
            cameraObject.transform.position = new Vector3(0, 1, 0);
            cameraObject.transform.rotation = Quaternion.Euler(90, 0, 0);
            int measurements = 0;
            double timestamp = 1;
            Vector2[] measured = new[] { Vector2.zero, Vector2.right, Vector2.one };
            var tools = new ToolController(
                () =>
                    new ToolContext(
                        round,
                        new PlayerPose(cameraObject.transform.position, cameraObject.transform.rotation, true),
                        camera,
                        new BoardFrame(Vector3.zero, 0),
                        true,
                        10,
                        .2f,
                        HuntInputSource.Desktop
                    ),
                queue,
                p =>
                {
                    measurements++;
                    return measured;
                },
                (p, o) => { },
                p => { },
                () => timestamp,
                r => queue.Clear(r),
                () => text
            );
            tools.BeginPlacement(InstallationKind.Obstacle);
            Check(tools.PlacementOutline == measured && measurements == 1, "Initial placement measures outline");
            tools.RefreshPlacement(true);
            Check(measurements == 1, "Unchanged frame and aim reuse a valid cached measurement");
            tools.SetMode(ToolMode.Placement, false);
            Check(
                tools.PlacementOutline == null && !tools.HasPlacementPreview,
                "Closing clears visible placement state"
            );
            tools.BeginPlacement(InstallationKind.Obstacle);
            Check(
                tools.PlacementOutline == measured && measurements == 2,
                "Reopening at identical aim and timestamp remeasures outline"
            );
            tools.SetMode(ToolMode.Placement, false);
            tools.BeginPlacement(InstallationKind.Sensor);
            Check(tools.PlacementOutline == measured && measurements == 3, "Sensor reopening also remeasures outline");
            tools.Reset();
            timestamp = double.NegativeInfinity;
            measured = null;
            tools.BeginPlacement(InstallationKind.Obstacle);
            Check(
                measurements == 4 && tools.PlacementOutline == null,
                "First sample runs even at origin without a depth timestamp"
            );
            tools.RefreshPlacement(true);
            Check(measurements == 4, "A measured missing outline is cached without repeated work");
            measured = new[] { Vector2.zero, Vector2.up, Vector2.one };
            timestamp = 2;
            tools.RefreshPlacement(true);
            Check(
                measurements == 5 && tools.PlacementOutline == measured,
                "A new depth frame replaces the missing outline"
            );
            tools.SetMode(ToolMode.Placement, false);
            tools.BeginPlacement(InstallationKind.Obstacle);
            Check(measurements == 6 && tools.PlacementOutline == measured, "Repeated close and reopen remains correct");
        }
        finally
        {
            Object.DestroyImmediate(cameraObject);
        }
        results.Clear();
        queue.SubmitTracked(input, results.Add);
        fields.Restart(true, false, false, 126, 126);
        Check(
            fields.Round == null
                && fields.Preparer.Prepared == null
                && results.Count == 1
                && results[0].Outcome == InputOutcome.Cancelled,
            "Missing board clears round/layout and cancels old requests"
        );
        return new { passed = checks.Count, checks };
    }

    public static Task<object> Runtime() =>
        VerificationScope.RunAsync(async scope =>
        {
            var app = Object.FindAnyObjectByType<HuntSession>();
            bool phonePreview = app.hud.PhonePreview;
            var checks = new List<string>();
            void Check(bool ok, string label)
            {
                if (!ok)
                    throw new Exception(label);
                checks.Add(label);
            }
            app.ReturnToOpening();
            app.BeginScanning();
            app.Restart();
            app.StartRound();
            app.Round.Tick(app.settings.confirmationSeconds + .01f);
            bool depthEnabled = app.Depth.enabled,
                flowEnabled = app.FlowHud.enabled;
            float touchRange = app.settings.objectTouchRange;
            int resets = 0;
            Action resetHandler = () => resets++;
            try
            {
                // Always exercise the phone repaint path, even when no preceding test enabled preview.
                app.hud.PhonePreview = true;
                app.Tools.SetMode(ToolMode.Inventory, true);
                float elapsed = app.Simulation.Elapsed;
                app.hud.enabled = false;
                Check(
                    app.Tools.Mode == ToolMode.Inventory && app.GameplayPaused,
                    "Hiding HUD cannot close inventory or resume game time"
                );
                app.Depth.enabled = false;
                Check(
                    app.Tools.Mode == ToolMode.Inventory && app.GameplayPaused,
                    "Stopping depth acquisition cannot alter tool mode"
                );
                var notice = (ObstacleNotice)
                    typeof(HuntHud)
                        .GetField(
                            "obstacleNotice",
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
                        )
                        .GetValue(app.hud);
                int startFrame = Time.frameCount;
                for (
                    int wait = 0;
                    wait < 100
                        && (
                            !ReferenceEquals(notice.Simulation, app.Simulation)
                            || Time.frameCount <= startFrame + 2
                        );
                    wait++
                )
                    await Task.Delay(20);
                Check(
                    ReferenceEquals(notice.Simulation, app.Simulation)
                        && Time.frameCount > startFrame + 2,
                    "New round phone HUD actually repaints while frames advance"
                );
                Check(
                    app.Tools.Mode == ToolMode.Inventory && app.GameplayPaused && app.Simulation.Elapsed == elapsed,
                    "First phone repaint preserves inventory and paused simulation time"
                );
                app.Depth.enabled = depthEnabled;
                app.Tools.SetMode(ToolMode.Release, true);
                Check(
                    app.Tools.Mode == ToolMode.Release,
                    "Opening another tool replaces the prior mode atomically"
                );
                app.Tools.SetMode(ToolMode.Inventory, false);
                Check(app.Tools.Mode == ToolMode.Release, "A stale close request cannot close another tool");
                app.Pauses.Set(PauseReason.Manual, true);
                app.Tools.SetMode(ToolMode.Release, false);
                Check(app.GameplayPaused, "Closing tools preserves unrelated pause owners");
                app.Pauses.Set(PauseReason.Manual, false);
                Check(!app.GameplayPaused, "Last tool closes without leaving an orphan pause");
                app.Tools.SetMode(ToolMode.Inventory, true);
                var item = app.Round.Inventory.Items[0];
                Check(
                    app.Tools.UseItem(item.Id) && app.Tools.Mode == ToolMode.None,
                    "Successful item use closes inventory through its owner"
                );
                app.Tools.SetMode(ToolMode.Inventory, true);
                Check(
                    !app.Tools.UseItem(item.Id) && app.Tools.Mode == ToolMode.Inventory,
                    "Rejected repeated item use retains inventory"
                );
                app.Tools.Reset();
                int objectIndex = -1;
                for (int i = 0; i < app.ObjectStates.Count; i++)
                    if (app.ObjectActive(i) && app.ObjectStates[i].Status == InteractiveObjectStatus.Ready)
                    {
                        objectIndex = i;
                        break;
                    }
                Check(objectIndex >= 0, "A ready field object exists for cancellation verification");
                app.settings.objectTouchRange = 0;
                var state = app.ObjectStates[objectIndex];
                int uses = state.Uses;
                app.TouchObject(objectIndex, Vector2.zero);
                Check(state.Uses == uses + 1, "Object touch spends one use before delivery");
                app.DiscardInputs("verification discard");
                Check(
                    state.Uses == uses && state.CooldownRemaining == 0,
                    "Cancelled request refunds exactly its own use and cooldown"
                );
                app.TouchObject(objectIndex, Vector2.zero);
                app.Round.Tick(0);
                app.DiscardInputs("after delivery");
                Check(state.Uses == uses + 1, "Delivered stimulus is not refunded by a later queue discard");
                Vector2 spot = default;
                bool found = false;
                for (int i = 0; i < app.Grid.Count; i++)
                    if (app.Simulation.ObstaclePlacementIssue(app.Grid.Centre(i)) == null)
                    {
                        spot = app.Grid.Centre(i);
                        found = true;
                        break;
                    }
                Check(found, "An admissible position exists for pending-tool reset verification");
                var camera = app.desktopInput.playerCamera;
                var position = camera.transform.position;
                var rotation = camera.transform.rotation;
                try
                {
                    var world = app.Frame.ToWorld(spot);
                    camera.transform.position = world + Vector3.up * Mathf.Min(1, app.settings.obstacleScanRange * .5f);
                    camera.transform.LookAt(world, Vector3.forward);
                    app.Tools.BeginPlacement(InstallationKind.Obstacle);
                    app.Tools.RefreshPlacement(true);
                    Check(
                        app.Tools.CorrectAtCentre() && app.Tools.RegistrationPending,
                        "Placement has one outstanding request before reset"
                    );
                    int obstacles = app.Simulation.Navigation.Obstacles.Count;
                    app.Tools.Reset();
                    app.Round.Tick(0);
                    Check(
                        !app.Tools.RegistrationPending
                            && app.Tools.Mode == ToolMode.None
                            && app.Simulation.Navigation.Obstacles.Count == obstacles,
                        "Reset cancels pending placement instead of registering after the card is gone"
                    );
                }
                finally
                {
                    camera.transform.SetPositionAndRotation(position, rotation);
                }
                app.Preparation.ResetOccurred += resetHandler;
                app.FlowHud.enabled = false;
                app.Preparation.Reset();
                Check(
                    resets == 1 && !app.Preparation.ScanConfirmed && !app.Preparation.FieldShown,
                    "Preparation resets independently of HUD rendering"
                );
                app.Tools.SetMode(ToolMode.Menu, true);
                app.Restart();
                Check(
                    app.Tools.Mode == ToolMode.None && !app.GameplayPaused && app.Round.Phase == RoundPhase.Ready,
                    "Restart resets tools and prepares one new round"
                );
                return new { passed = checks.Count, checks };
            }
            finally
            {
                app.Preparation.ResetOccurred -= resetHandler;
                app.settings.objectTouchRange = touchRange;
                app.hud.PhonePreview = phonePreview;
                app.Pauses.Set(PauseReason.Manual, false);
                app.Depth.enabled = depthEnabled;
                app.FlowHud.enabled = flowEnabled;
                app.ReturnToOpening();
            }
        });
}
