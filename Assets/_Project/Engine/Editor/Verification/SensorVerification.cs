using System;
using System.Collections.Generic;
using ArHunt.Core;
using MoleHunt.Editor;
using UnityEditor;
using UnityEngine;

namespace ArHunt.Editor
{
    /// <summary>Expansion stage 4: detection sensors never touch the mole, ring once per entry, and resync without ghosts.</summary>
    public static class SensorVerification
    {
        static List<string> checks;

        static void Check(bool value, string label)
        {
            if (!value)
                throw new Exception("FAILED: " + label);
            checks.Add(label);
        }

        static GameSettings Settings => AssetDatabase.LoadAssetAtPath<GameSettings>(MoleHuntSceneSetup.SettingsPath);
        static readonly Vector2[] Square =
        {
            new Vector2(-1.5f, -1.5f),
            new Vector2(1.5f, -1.5f),
            new Vector2(1.5f, 1.5f),
            new Vector2(-1.5f, 1.5f),
        };

        static HuntRound Round(out HuntInputQueue queue, int seed = 1)
        {
            var settings = Settings;
            queue = new HuntInputQueue();
            var round = new HuntRound(
                DesktopFloorProvider.Create(settings),
                Square,
                settings.CreateHuntRules(4),
                settings.CreateRoundRules(),
                queue,
                seed
            );
            round.Start();
            round.Tick(settings.confirmationSeconds + .01f);
            return round;
        }

        static PlayerPose At(Vector2 p) => new PlayerPose(new Vector3(p.x, 1.6f, p.y), Quaternion.identity, true);

        static void Place(HuntRound round, HuntInputQueue queue, Vector2 at)
        {
            queue.Submit(new HuntInput(HuntInputKind.SensorRequested, HuntInputSource.Desktop, at, At(at), 0));
            round.Tick(0);
        }

        [MenuItem("AR Hunt/Verify Sensors")]
        public static void FromMenu() => Debug.Log(Run());

        public static object Run()
        {
            checks = new List<string>();
            var localRules = Settings.CreateRoundRules().Sensors;
            Check(
                Mathf.Abs(localRules.EnterRadius - .35f) < .001f && Mathf.Abs(localRules.ExitRadius - .45f) < .001f,
                "saved sensor settings detect within 35 cm and release beyond 45 cm"
            );
            var local = new DetectionSensor(
                100,
                Vector2.zero,
                localRules.EnterRadius,
                localRules.ExitRadius,
                Vector2.right
            );
            Check(
                !local.Observe(Vector2.right, new Vector2(.5f, 0), 0)
                    && local.Observe(new Vector2(.5f, 0), new Vector2(.3f, 0), 1),
                "50 cm away stays silent; 30 cm away detects"
            );
            // 1. The sensor itself: hysteresis, pass-through in one segment, initial inside.
            var s = new DetectionSensor(100, Vector2.zero, .5f, .7f, new Vector2(3, 0));
            Check(!s.Inside && !s.Observe(new Vector2(3, 0), new Vector2(1, 0), 0), "far away: nothing");
            Check(
                s.Observe(new Vector2(1, 0), new Vector2(.4f, 0), 1) && s.Inside && s.Detections == 1,
                "crossing the enter radius rings once"
            );
            Check(
                !s.Observe(new Vector2(.4f, 0), new Vector2(.6f, 0), 2) && s.Inside,
                "drifting to 0.6 (past enter, inside exit) does not leave"
            );
            Check(
                !s.Observe(new Vector2(.6f, 0), new Vector2(.45f, 0), 3) && s.Detections == 1,
                "coming back in while still inside does not ring again"
            );
            Check(
                !s.Observe(new Vector2(.45f, 0), new Vector2(.8f, 0), 4) && !s.Inside,
                "past the exit radius it is outside again"
            );
            Check(
                s.Observe(new Vector2(.8f, 0), new Vector2(.3f, 0), 5) && s.Detections == 2,
                "re-entry after a real exit rings again"
            );
            var through = new DetectionSensor(101, Vector2.zero, .5f, .7f, new Vector2(3, 3));
            Check(
                through.Observe(new Vector2(-2, 0), new Vector2(2, 0), 0) && !through.Inside && through.Detections == 1,
                "one long segment straight through: rings once and ends outside"
            );
            var bent = new DetectionSensor(102, new Vector2(1, 1), .5f, .7f, new Vector2(3, 3));
            Check(
                !bent.Observe(new Vector2(0, 0), new Vector2(0, 2), 0)
                    && !bent.Observe(new Vector2(0, 2), new Vector2(2, 2), 0),
                "a bent route whose corner stays 1 m away never rings, though its chord would pass through"
            );
            var onTop = new DetectionSensor(103, Vector2.zero, .5f, .7f, new Vector2(.2f, 0));
            Check(
                onTop.Inside && onTop.Detections == 0 && !onTop.Observe(new Vector2(.2f, 0), new Vector2(.3f, 0), 0),
                "placed over the mole: inside from the start, no event"
            );
            Check(
                !onTop.Observe(new Vector2(.3f, 0), new Vector2(1, 0), 1)
                    && onTop.Observe(new Vector2(1, 0), new Vector2(.2f, 0), 2),
                "…it rings only after leaving and coming back"
            );
            var synced = new DetectionSensor(104, Vector2.zero, .5f, .7f, new Vector2(3, 0));
            synced.Sync(new Vector2(.1f, 0));
            Check(synced.Inside && synced.Detections == 0, "Sync adopts the mole's side without an event");
            // Review fix: between the enter and exit radii a Sync keeps the previous state (hysteresis survives a pause).
            var edge = new DetectionSensor(105, Vector2.zero, .5f, .7f, new Vector2(3, 0));
            Check(
                edge.Observe(new Vector2(3, 0), new Vector2(.4f, 0), 0) && edge.Detections == 1,
                "setup: detected once"
            );
            Check(
                !edge.Observe(new Vector2(.4f, 0), new Vector2(.6f, 0), 1) && edge.Inside,
                "setup: drifted to 0.6 m, still inside"
            );
            edge.Sync(new Vector2(.6f, 0));
            Check(
                edge.Inside && edge.Detections == 0 + 1,
                "a pause at 0.6 m (between the radii) keeps Inside; no event"
            );
            Check(
                !edge.Observe(new Vector2(.6f, 0), new Vector2(.4f, 0), 2) && edge.Detections == 1,
                "…so drifting back in after the pause does not ring again"
            );
            edge.Sync(new Vector2(.8f, 0));
            Check(!edge.Inside && edge.Detections == 1, "a pause past the exit radius sets outside, still no event");
            Check(
                edge.Observe(new Vector2(.8f, 0), new Vector2(.3f, 0), 3) && edge.Detections == 2,
                "…and a real re-entry after that rings again"
            );
            var neverIn = new DetectionSensor(106, Vector2.zero, .5f, .7f, new Vector2(3, 0));
            neverIn.Sync(new Vector2(.6f, 0));
            Check(
                !neverIn.Inside,
                "a sensor that never saw the mole inside stays outside when synced between the radii"
            );

            // 2. The field: limit, spacing, ids apart from obstacles, removal.
            var field = new SensorField(SensorRules.Default);
            var grid = DesktopFloorProvider.Create(Settings);
            Check(field.PlacementIssue(new Vector2(0, 0), grid) == null, "a sensor may go on walkable floor");
            var a = field.Add(new Vector2(0, 0), new Vector2(3, 3));
            var b = field.Add(new Vector2(1, 0), new Vector2(3, 3));
            Check(
                a.Id == SensorField.FirstId && b.Id == SensorField.FirstId + 1 && field.Count == 2,
                "sensor ids start at 100, apart from obstacle ids"
            );
            Check(
                field.PlacementIssue(new Vector2(2, 0), grid) != null
                    && field.PlacementIssue(new Vector2(2, 0), grid).Contains("2개"),
                "a third sensor is refused by the limit"
            );
            Check(
                field.Remove(a.Id) && field.PlacementIssue(new Vector2(2, 0), grid) == null && !field.Remove(a.Id),
                "removing one frees a slot; removing it twice fails"
            );
            Check(field.PlacementIssue(new Vector2(1.1f, 0), grid) != null, "too close to an existing sensor");
            var c = field.Add(new Vector2(2, 0), new Vector2(3, 3));
            Check(
                c.Id == SensorField.FirstId + 2 && field.Placed == 3 && field.Count == 2,
                "ids are never reused; Placed counts cumulatively"
            );
            Check(field.PlacementIssue(new Vector2(99, 99), grid) != null, "off the board is refused");

            var presence = new SensorField(SensorRules.Default);
            var initial = presence.Add(Vector2.zero, Vector2.zero);
            var presenceEvents = new RoundEventLog();
            presence.DetectInitialPresence(initial, 2, presenceEvents);
            Check(
                initial.Detections == 1 && presence.Detections == 1 && initial.LastDetectionTime == 2,
                "installation inside range detects immediately once"
            );
            presence.DetectInitialPresence(initial, 3, presenceEvents);
            presence.Sync(Vector2.zero);
            Check(
                initial.Detections == 1 && presence.Detections == 1,
                "repeated initialization and sync do not duplicate detection"
            );

            // 3. In a round: placing, detecting along the mole's real segments, removing; no effect on the mole.
            var round = Round(out var queue);
            var sim = round.Simulation;
            var twin = Round(out var twinQueue); // same seed, no sensors
            Vector2 ahead = sim.Motion.Position + sim.Motion.Heading * (round.Detection.Rules.EnterRadius + .3f);
            Place(round, queue, ahead);
            Check(
                round.Detection.Count == 1
                    && round.Events.CountOf(RoundEventKind.SensorPlaced) == 1
                    && round.LastSensorResult.Contains("설치"),
                "a sensor request during play places a sensor and logs it"
            );
            // Review fix: the phone's placement card waits on SensorInputs / LastSensorPoint / LastSensorAccepted (sensors never touch ObstacleDecisions).
            Check(
                round.SensorInputs == 1
                    && round.LastSensorAccepted
                    && (round.LastSensorPoint - ahead).sqrMagnitude < .000001f
                    && sim.ObstacleDecisions == 0,
                "the round reports the handled sensor request (point, accepted) without an obstacle decision"
            );
            Place(round, queue, ahead);
            Check(
                round.SensorInputs == 2
                    && !round.LastSensorAccepted
                    && round.Detection.Count == 1
                    && (round.LastSensorPoint - ahead).sqrMagnitude < .000001f,
                "a refused request (same spot) is reported as handled but not accepted"
            );
            int before = sim.Events.Count;
            round.Tick(12);
            twin.Tick(12);
            Check(
                round.Detection.Detections >= 1
                    && round.Events.CountOf(RoundEventKind.SensorEntered) == round.Detection.Detections,
                $"the mole walking into the sensor rings it ({round.Detection.Detections})"
            );
            Check(
                (sim.Motion.Position - twin.Simulation.Motion.Position).magnitude < .0001f
                    && sim.Destination == twin.Simulation.Destination
                    && Mathf.Abs(sim.Breath - twin.Simulation.Breath) < .0001f
                    && sim.State == twin.Simulation.State,
                "a round with a sensor moves the mole exactly like one without (position, destination, breath, state)"
            );
            Check(
                sim.Navigation.Obstacles.Count == 0 && sim.Events.StimulusCount() == 0 && sim.ScareCount == 0,
                "the sensor is not an obstacle and not a stimulus"
            );
            int id = round.Detection.Sensors[0].Id;
            queue.Submit(HuntInput.ReleaseSensor(HuntInputSource.Desktop, id, At(Vector2.zero), 0));
            round.Tick(0);
            Check(
                round.Detection.Count == 0 && round.Events.CountOf(RoundEventKind.SensorRemoved) == 1,
                "release removes the sensor and logs it"
            );
            Check(
                round.Detection.Placed == 1 && round.Events.CountOf(RoundEventKind.SensorEntered) >= 1,
                "the detections already made stay in the log after the release"
            );
            // Placement outside play is refused; resync after a 'pause' makes no event.
            var fresh = new HuntRound(
                DesktopFloorProvider.Create(Settings),
                Square,
                Settings.CreateHuntRules(4),
                Settings.CreateRoundRules(),
                new HuntInputQueue(),
                1
            );
            Check(fresh.SensorPlacementIssue(Vector2.zero) != null, "before Start no sensor can be placed");
            var r2 = Round(out var q2);
            var mole = r2.Simulation.Motion.Position;
            Place(r2, q2, mole + r2.Simulation.Motion.Heading * 2.5f); // far ahead on the route
            r2.ResyncTrackers();
            Check(
                r2.Events.CountOf(RoundEventKind.SensorEntered) == 0,
                "a resync while the mole is outside records nothing"
            );
            // Same seed, same sensor: one 12 s tick and 240 small ticks ring the same number of times.
            var one = Round(out var qo, 7);
            var many = Round(out var qm, 7);
            Vector2 spot =
                one.Simulation.Motion.Position
                + one.Simulation.Motion.Heading * (one.Detection.Rules.EnterRadius + .3f);
            Place(one, qo, spot);
            Place(many, qm, spot);
            one.Tick(12);
            for (int i = 0; i < 240; i++)
                many.Tick(.05f);
            Check(
                one.Detection.Detections == many.Detection.Detections && one.Detection.Detections >= 1,
                $"one tick and many ticks ring the same number of times ({one.Detection.Detections})"
            );
            // Review fix 7: entry time is the crossing time, whatever the tick size; several sensors ring in passing order.
            var oneTick = new DetectionSensor(200, Vector2.zero, .5f, .7f, new Vector2(-3, 0));
            var manyTicks = new DetectionSensor(201, Vector2.zero, .5f, .7f, new Vector2(-3, 0));
            oneTick.Observe(new MoveSegment(new Vector2(-1, 0), new Vector2(1, 0), 10, 12), out float tOne);
            float tMany = -1;
            for (int i = 0; i < 20; i++)
            {
                float sa = -1 + i * .1f,
                    sb = sa + .1f;
                if (
                    manyTicks.Observe(
                        new MoveSegment(new Vector2(sa, 0), new Vector2(sb, 0), 10 + i * .1f, 10 + (i + 1) * .1f),
                        out float t
                    )
                )
                    tMany = t;
            }
            Check(
                Mathf.Abs(tOne - 10.5f) < .001f && Mathf.Abs(tMany - 10.5f) < .001f,
                $"a 2 s pass through a 0.5 m sensor enters at 0.5 s in one tick ({tOne:F4}) and in twenty ({tMany:F4})"
            );
            var two = new SensorField(SensorRules.Default);
            var early = two.Add(new Vector2(.5f, 0), new Vector2(-3, 0));
            var late = two.Add(new Vector2(1.5f, 0), new Vector2(-3, 0));
            var orderLog = new RoundEventLog("o");
            two.Observe(new[] { new MoveSegment(new Vector2(-1, 0), new Vector2(2, 0), 0, 3) }, orderLog);
            Check(
                orderLog.Count == 2
                    && orderLog.Events[0].InstallationId == early.Id
                    && orderLog.Events[1].InstallationId == late.Id
                    && orderLog.Events[0].Time < orderLog.Events[1].Time
                    && Mathf.Abs(orderLog.Events[0].Time - 1.15f) < .001f
                    && Mathf.Abs(orderLog.Events[1].Time - 2.15f) < .001f,
                "two 35 cm sensors on one segment ring in passing order at their own times (1.15 s, 2.15 s)"
            );
            // Sensors off: limit 0 refuses.
            var off = Settings.CreateRoundRules();
            off.Sensors.Limit = 0;
            var offRound = new HuntRound(
                DesktopFloorProvider.Create(Settings),
                Square,
                Settings.CreateHuntRules(4),
                off,
                new HuntInputQueue(),
                1
            );
            offRound.Start();
            offRound.Tick(Settings.confirmationSeconds + .01f);
            Check(offRound.SensorPlacementIssue(Vector2.zero) != null, "with sensors disabled no sensor can be placed");
            return new { passed = checks.Count, checks = checks.ToArray() };
        }
    }
}
