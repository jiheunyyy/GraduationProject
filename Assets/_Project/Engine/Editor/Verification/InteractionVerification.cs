using System;
using System.Collections.Generic;
using System.Reflection;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt.Editor
{
    public static class InteractionVerification
    {
        static List<string> checks;

        static void Check(bool value, string message)
        {
            if (!value)
                throw new Exception(message);
            checks.Add(message);
        }

        static readonly Vector2[] holes =
        {
            new Vector2(-1, -1),
            new Vector2(1, -1),
            new Vector2(-1, 1),
            new Vector2(1, 1),
        };

        static HuntRules Rules() =>
            VerificationScope.Settings.CreateHuntRules(4);

        static FloorGrid Floor(bool gap = false)
        {
            var b = new FloorGridBuilder(.1f);
            for (int x = -30; x < 30; x++)
            for (int z = -30; z < 30; z++)
                if (!gap || x < -4 || x >= 4)
                    b.Observe(new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f), Color.white, 1, 1);
            return b.Freeze(1);
        }

        public static object Run()
        {
            checks = new List<string>();
            var grid = Floor();
            var rules = Rules();
            var popup = new Rect(20, 200, 300, 200);
            var outside = new Event
            {
                type = EventType.MouseDown,
                button = 0,
                mousePosition = new Vector2(10, 100),
            };
            Check(
                HuntHud.DismissOutside(popup, outside) && outside.type == EventType.Used,
                "Outside press closes popup and is consumed before background/world input"
            );
            var inside = new Event
            {
                type = EventType.MouseDown,
                button = 0,
                mousePosition = popup.center,
            };
            Check(
                !HuntHud.DismissOutside(popup, inside) && inside.type == EventType.MouseDown,
                "Inside press remains available to popup choices"
            );
            var release = new Event
            {
                type = EventType.MouseUp,
                button = 0,
                mousePosition = Vector2.zero,
            };
            Check(
                !HuntHud.DismissOutside(popup, release),
                "Release after opening a popup does not immediately close it"
            );
            var sim = new HuntSimulation(
                new HuntNavigation(grid, holes, rules.HoleRadius, rules.ObstacleRadius),
                rules,
                new HuntInputQueue()
            );
            int revision = sim.Navigation.Revision,
                destination = sim.Destination;
            float breath = sim.Breath;
            Check(sim.ObstaclePlacementIssue(Vector2.zero) == null, "Open floor accepts a preview");
            Check(
                sim.Navigation.Obstacles.Count == 0
                    && sim.Navigation.Revision == revision
                    && sim.ObstacleDecisions == 0
                    && sim.Destination == destination
                    && sim.Breath == breath,
                "Preview does not mutate navigation, decisions or behaviour"
            );
            Check(
                sim.ObstaclePlacementIssue(holes[0]) != null && !sim.RegisterObstacle(holes[0]),
                "Preview and admission reject the same protected hole"
            );
            Check(
                sim.RegisterObstacle(Vector2.zero) && sim.Navigation.Obstacles.Count == 1,
                "Valid preview is accepted at the exact centre"
            );
            Check(sim.ObstaclePlacementIssue(Vector2.zero) != null, "Preview rejects duplicate objects");
            float full = HoleLayout.PlayCoverage(grid, holes, .2f, .1f, .3f, out _);
            Check(full == 1, "Fully observed footprints and routes have complete coverage");
            var sparse = Floor(true);
            float coverage = HoleLayout.PlayCoverage(sparse, holes, .2f, .1f, .3f, out var missing);
            int index = sparse.Index(missing);
            float required = VerificationScope.Settings
                .requiredRouteCoverage;
            Check(
                coverage < required && (index < 0 || !sparse[index].Observed),
                "Walkable but unobserved route gap blocks confirmation and supplies a real missing point"
            );
            Check(
                HoleLayout.PlayCoverage(grid, null, .2f, .1f, .3f, out _) == 0,
                "No prepared layout cannot pass coverage"
            );
            var selection = typeof(HuntSimulation).GetMethod(
                "SelectEscape",
                BindingFlags.NonPublic | BindingFlags.Instance
            );
            var escapeHoles = new[] { Vector2.zero, new Vector2(.6f, .1f), new Vector2(.3f, 1), new Vector2(-2, 1) };
            rules.MinimumEscapeDistance = 100;
            rules.EscapeConeDegrees = 90;
            var escape = new HuntSimulation(
                new HuntNavigation(grid, escapeHoles, .1f, .3f),
                rules,
                new HuntInputQueue()
            );
            var paths = new List<HuntPath>();
            for (int i = 1; i < escapeHoles.Length; i++)
                paths.Add(new HuntPath(i, new List<Vector2> { Vector2.zero, escapeHoles[i] }, PathSafety.Normal));
            var chosen = (HuntPath)selection.Invoke(escape, new object[] { paths, new Vector2(-1, 0), true });
            Check(chosen.Hole == 1, "Minimum distance relaxes before direction, with best-aligned ranking");
            // A route that first heads away but then runs past the player (the sound) counts as blocked.
            var detour = new List<HuntPath>
            {
                new HuntPath(
                    1,
                    new List<Vector2> { Vector2.zero, new Vector2(.5f, 0), new Vector2(-1, -.1f), escapeHoles[1] },
                    PathSafety.Normal
                ),
                paths[1],
            };
            chosen = (HuntPath)selection.Invoke(escape, new object[] { detour, new Vector2(-1, 0), true });
            Check(chosen.Hole == 2, "A route running past the player is blocked for escapes");
            // Player - mole - hole - trap in a line: the nearer hole must not hide the trap beyond it.
            var lineHoles = new[] { Vector2.zero, new Vector2(.6f, .05f), new Vector2(2, .3f), new Vector2(-1, 0) };
            rules.MinimumEscapeDistance = 0;
            rules.EscapeTieDegrees = 30;
            var line = new HuntSimulation(new HuntNavigation(grid, lineHoles, .1f, .3f), rules, new HuntInputQueue());
            var linePaths = new List<HuntPath>();
            for (int i = 1; i < lineHoles.Length; i++)
                linePaths.Add(new HuntPath(i, new List<Vector2> { Vector2.zero, lineHoles[i] }, PathSafety.Normal));
            chosen = (HuntPath)selection.Invoke(line, new object[] { linePaths, new Vector2(-.5f, 0), true });
            Check(
                chosen.Hole == 2,
                "Within the tie angle the farther hole wins, so a near hole does not hide the trap behind it"
            );
            // Scared underfoot the mole flees the way the player faces.
            line.Player = new PlayerPose(Vector3.zero, Quaternion.LookRotation(Vector3.left), true);
            chosen = (HuntPath)selection.Invoke(line, new object[] { linePaths, new Vector2(0, -.1f), true });
            Check(chosen.Hole == 3, "A mole scared underfoot flees in the player's facing direction");
            var backOnly = new List<HuntPath>
            {
                new HuntPath(1, new List<Vector2> { Vector2.zero, Vector2.left, escapeHoles[1] }, PathSafety.Normal),
                new HuntPath(3, new List<Vector2> { Vector2.zero, escapeHoles[3] }, PathSafety.Normal),
            };
            chosen = (HuntPath)selection.Invoke(escape, new object[] { backOnly, new Vector2(-1, 0), true });
            // Hole 1 is farther from the sound than hole 3 even though the latter has the longer path.
            Check(chosen.Hole == 1, "When all initial directions are blocked, the fallback still picks a destination");
            var trapSim = new HuntSimulation(new HuntNavigation(grid, holes, .1f, .3f), Rules(), new HuntInputQueue());
            Vector2 awayFromTrap = (holes[0] - holes[trapSim.TrapHole]).normalized;
            Check(
                trapSim.PreviewScare(holes[0] + awayFromTrap * .5f)?.Hole == trapSim.TrapHole,
                "A reachable sound position can herd into the trap without trap priority"
            );
            return new { passed = checks.Count, checks = checks.ToArray() };
        }

        public static object Live()
        {
            checks = new List<string>();
            var app = UnityEngine.Object.FindAnyObjectByType<HuntSession>();
            if (!Application.isPlaying || !app)
                throw new Exception("Enter prototype Play mode first");
            app.BeginScanning();
            app.Restart();
            // A hunt the rules refuse (a saved hunter out of charges, outside a verification scope) leaves no round to check.
            Check(app.StartRound(), "A round starts for the checks");
            app.Round.Tick(app.settings.confirmationSeconds + .01f);
            app.Sensors.FreezeGame = false;
            var camera = app.desktopInput.playerCamera;
            Vector3 originalPosition = camera.transform.position;
            Quaternion originalRotation = camera.transform.rotation;
            try
            {
                Vector2 target = Vector2.zero;
                bool found = false;
                for (int i = 0; i < app.Grid.Count; i++)
                    if (app.Grid[i].Observed && app.Simulation.ObstaclePlacementIssue(app.Grid.Centre(i)) == null)
                    {
                        target = app.Grid.Centre(i);
                        found = true;
                        break;
                    }
                Check(found, "Board has a legal manual placement");
                camera.transform.position = app.Frame.ToWorld(target) + Vector3.up;
                camera.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
                app.Depth.CorrectionArmed = true;
                app.Depth.RefreshPlacement(true);
                Check(
                    app.Depth.PlacementValid && Vector2.Distance(target, app.Depth.PlacementPoint) < .001f,
                    "Depth-free preview intersects the board at the visible centre"
                );
                Check(
                    app.Depth.CorrectAtCentre() && !app.Depth.CorrectAtCentre(),
                    "Confirmation sends one request while pending"
                );
                app.Round.Tick(0);
                Check(
                    app.Simulation.Navigation.Obstacles.Count == 1
                        && Vector2.Distance(app.Simulation.LastObstaclePoint, target) < .001f,
                    "Without raw depth, manual confirmation registers the preview point"
                );
                // Placement mode pauses play (and withholds voice) until the admission is read back in Update; leave it like Update would.
                app.Depth.CorrectionArmed = false;
                var sensors = app.Sensors;
                sensors.StartSensors();
                sensors.SetKeyword("워이");
                sensors.Poll();
                sensors.SimulateHeard("워이");
                Check(
                    sensors.LastKeywordAt > 0 && sensors.VoiceFeedback.Contains("인식"),
                    "Recognition has immediate feedback before game delivery"
                );
                sensors.Poll();
                app.Round.Tick(0);
                Check(
                    sensors.GameResponseMilliseconds >= 0 && sensors.VoiceFeedback != app.Text.inputResult.heard,
                    "Game response feedback is separate and timed"
                );
            }
            finally
            {
                camera.transform.SetPositionAndRotation(originalPosition, originalRotation);
                app.Depth.CorrectionArmed = false;
                app.Sensors.FreezeGame = true;
            }
            return new { passed = checks.Count, checks = checks.ToArray() };
        }

        public static object FeedbackAndOutlineLive()
        {
            checks = new List<string>();
            var app = UnityEngine.Object.FindAnyObjectByType<HuntSession>();
            if (!Application.isPlaying || !app)
                throw new Exception("Enter prototype Play mode first");
            app.BeginScanning();
            app.Restart();
            // A hunt the rules refuse (a saved hunter out of charges, outside a verification scope) leaves no round to check.
            Check(app.StartRound(), "A round starts for the checks");
            app.Round.Tick(app.settings.confirmationSeconds + .01f);
            app.Sensors.FreezeGame = false;
            var sensors = app.Sensors;
            sensors.StartSensors();
            sensors.SetKeyword("워이");
            sensors.Poll();
            string previous = sensors.VoiceFeedback;
            double until = sensors.VoiceFeedbackUntil;
            sensors.SimulateHeard("오늘 날씨가 좋습니다");
            sensors.Poll();
            Check(
                sensors.VoiceFeedback == previous && sensors.VoiceFeedbackUntil == until,
                "Unrelated speech does not create or extend a play notification"
            );
            sensors.SimulateHeard("워이");
            Check(sensors.VoiceFeedback == app.Text.inputResult.heard, "Registered keyword still receives feedback");
            var camera = app.desktopInput.playerCamera;
            var position = camera.transform.position;
            var rotation = camera.transform.rotation;
            try
            {
                Vector2 target = Vector2.zero;
                bool found = false;
                for (int i = 0; i < app.Grid.Count; i++)
                    if (app.Grid[i].Observed && app.Simulation.ObstaclePlacementIssue(app.Grid.Centre(i)) == null)
                    {
                        target = app.Grid.Centre(i);
                        found = true;
                        break;
                    }
                Check(found, "A legal registration point exists");
                var samples =
                    (List<(Vector3 point, double time)>)
                        typeof(PhoneDepthInput)
                            .GetField("recentRaised", BindingFlags.Instance | BindingFlags.NonPublic)
                            .GetValue(app.Depth);
                double now = Time.realtimeSinceStartupAsDouble;
                for (int x = -3; x <= 3; x++)
                for (int z = -2; z <= 2; z++)
                    samples.Add((new Vector3(target.x + x * .02f, .06f, target.y + z * .02f), now));
                // The floor around the object, as the depth camera also sees it: the outline measures the rise against it.
                for (int x = -10; x <= 10; x++)
                for (int z = -10; z <= 10; z++)
                    if (Mathf.Abs(x) > 4 || Mathf.Abs(z) > 3)
                        samples.Add((new Vector3(target.x + x * .02f, 0, target.y + z * .02f), now));
                camera.transform.SetPositionAndRotation(
                    app.Frame.ToWorld(target) + Vector3.up,
                    Quaternion.LookRotation(Vector3.down, Vector3.forward)
                );
                app.Depth.CorrectionArmed = true;
                app.Depth.RefreshPlacement(true);
                var outline = app.Depth.PlacementOutline;
                // A rounded box fitted to the raised samples (12 cm by 8 cm around the target), not the rule circle.
                float reach = 0;
                if (outline != null)
                    foreach (var vertex in outline)
                        reach = Mathf.Max(reach, Vector2.Distance(vertex, target));
                Check(
                    outline != null
                        && outline.Length >= 4
                        && Vector2.Distance(ObjectFootprint.Centre(outline), target) < .01f
                        && reach > .04f
                        && reach < .1f,
                    "Rectangular depth samples produce a rectangular preview"
                );
                // The session draws the preview from the tool's state once a frame: draw it as that frame does.
                var present = typeof(HuntSession).GetMethod(
                    "PreviewPlacement",
                    BindingFlags.Instance | BindingFlags.NonPublic
                );
                present.Invoke(app, null);
                var line = app.boardView.transform.Find("Object placement preview").GetComponent<LineRenderer>();
                Check(
                    line.gameObject.activeSelf && line.loop && line.positionCount == outline.Length,
                    "Preview renders measured vertices instead of the rule circle"
                );
                int requests = app.Depth.Requests;
                app.Depth.CancelPlacement();
                present.Invoke(app, null);
                Check(
                    !app.Depth.CorrectionArmed && !line.gameObject.activeSelf && app.Depth.Requests == requests,
                    "Cancel closes the preview without registering an obstacle"
                );
                app.Depth.BeginPlacement();
                outline = app.Depth.PlacementOutline;
                Check(app.Depth.CorrectAtCentre(), "Measured outline can be registered");
                app.Round.Tick(0);
                Check(
                    app.Depth.OutlineAt(target) == outline
                        && Vector2.Distance(app.Simulation.LastObstaclePoint, target) < .001f,
                    "Registration preserves both contour and chosen centre"
                );
                app.boardView.ShowPlacementPreview(target, .3f, true, true, null);
                Check(
                    !line.loop && line.positionCount == 6,
                    "Missing depth displays a position marker, not a fabricated outline"
                );
            }
            finally
            {
                camera.transform.SetPositionAndRotation(position, rotation);
                app.Depth.CorrectionArmed = false;
                app.Sensors.FreezeGame = true;
            }
            return new { passed = checks.Count, checks = checks.ToArray() };
        }
    }
}
