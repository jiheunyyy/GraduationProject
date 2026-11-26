using System;
using System.Collections.Generic;
using ArHunt.Core;
using MoleHunt.Editor;
using UnityEditor;
using UnityEngine;

namespace ArHunt.Editor
{
    /// <summary>Expansion stage 0: the round event log tells the same story as the counters, with causes, in any tick size.</summary>
    public static class EventVerification
    {
        static List<string> checks;

        static void Check(bool value, string label)
        {
            if (!value)
                throw new Exception("FAILED: " + label);
            checks.Add(label);
        }

        static GameSettings Settings => AssetDatabase.LoadAssetAtPath<GameSettings>(MoleHuntSceneSetup.SettingsPath);

        static HuntRules Rules() =>
            new HuntRules
            {
                HoleRadius = .4f,
                ObstacleRadius = .3f,
                DirectionOverlap = 45,
                EscapeSampleLength = .5f,
                EscapeConeDegrees = 90,
                EscapeTieDegrees = 30,
                Speed = .15f,
                ExhaustedMultiplier = 2,
                BreathSeconds = 40,
                ScareLoss = .2f,
                Threshold = .25f,
                PauseSeconds = 2.5f,
                RetrySeconds = 1,
                RecoverySeconds = 3,
                StompRange = 1.2f,
                ObstacleLimit = 3,
                MinimumEscapeDistance = 1.5f,
                TrapCaptureBreath = .5f,
                ObstacleBlockDegrees = 30,
                HolePlacementExclusionRadius = .5f,
            };

        static FloorGrid Floor(int half = 25)
        {
            var b = new FloorGridBuilder(.1f);
            for (int z = -half; z < half; z++)
            for (int x = -half; x < half; x++)
            for (int v = 0; v < 3; v++)
                b.Observe(new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f), Color.white, 1, 1, FloorMaterial.Stone, 1);
            return b.Freeze(1);
        }

        static HuntSimulation Sim(FloorGrid grid, Vector2[] holes, out HuntInputQueue queue, int seed = 1)
        {
            queue = new HuntInputQueue();
            return new HuntSimulation(new HuntNavigation(grid, holes, .4f, .3f), Rules(), queue, 0, seed);
        }

        static PlayerPose At(Vector2 p) => new PlayerPose(new Vector3(p.x, 1.6f, p.y), Quaternion.identity, true);

        static void Submit(
            HuntInputQueue queue,
            HuntInputKind kind,
            Vector2 at,
            float time,
            float radius = 1,
            float duration = 6,
            HuntInputSource source = HuntInputSource.Object
        ) => queue.Submit(new HuntInput(kind, source, at, At(at), time, radius, duration));

        [MenuItem("AR Hunt/Verify Round Events")]
        public static void FromMenu() => Debug.Log(Run());

        public static object Run()
        {
            checks = new List<string>();
            var grid = Floor();
            var square = new[]
            {
                new Vector2(-1.5f, -1.5f),
                new Vector2(1.5f, -1.5f),
                new Vector2(1.5f, 1.5f),
                new Vector2(-1.5f, 1.5f),
            };
            var line = new[] { Vector2.zero, new Vector2(2, 0), new Vector2(-2, 0) };

            // 1. A scripted round: scares (voice/object, accepted and out of range), lures, an obstacle. Same script, one tick vs many.
            Action<HuntSimulation, HuntInputQueue, Action<float>> script = (sim, queue, tick) =>
            {
                tick(2);
                Submit(queue, HuntInputKind.ScareAt, sim.Motion.Position + new Vector2(0, 3), 0, 1); // object, out of range
                Submit(
                    queue,
                    HuntInputKind.Stomp,
                    sim.Motion.Position + new Vector2(0, 3),
                    0,
                    0,
                    0,
                    HuntInputSource.Desktop
                ); // voice, out of range
                tick(.5f);
                Submit(queue, HuntInputKind.LureAt, sim.Motion.Position, 0, 5, 4); // lure accepted
                tick(1);
                Submit(queue, HuntInputKind.ScareAt, sim.Motion.Position, 0, 1); // object scare accepted, cancels lure
                tick(.1f);
                Submit(queue, HuntInputKind.ScareAt, sim.Motion.Position, 0, 1); // ignored: startled
                tick(4);
                Submit(queue, HuntInputKind.LureAt, sim.Motion.Position, 0, 5, 1); // lure accepted, expires after 1 s
                tick(3);
            };
            var one = Sim(grid, square, out var qOne, 3);
            var many = Sim(grid, square, out var qMany, 3);
            script(one, qOne, s => one.Tick(s));
            script(many, qMany, s =>
            {
                int n = Mathf.CeilToInt(s / .05f);
                for (int i = 0; i < n; i++)
                    many.Tick(s / n);
            });
            var log = one.Events;
            Check(log.Count >= 7, $"the script produced events ({log.Count})");
            bool monotone = true;
            for (int i = 1; i < log.Count; i++)
                if (log.Events[i].Sequence != i || log.Events[i].Time + .0000001f < log.Events[i - 1].Time)
                    monotone = false;
            Check(monotone, "sequence numbers are dense and times never go backwards");
            Check(
                log.CountOf(RoundEventKind.ScareAccepted) == one.ScareCount,
                $"ScareAccepted = ScareCount ({one.ScareCount})"
            );
            Check(
                log.CountOf(RoundEventKind.LureAccepted) == one.LureCount,
                $"LureAccepted = LureCount ({one.LureCount})"
            );
            Check(
                log.CountOf(RoundEventKind.ScareIgnored, RoundEventSource.Object) == 2
                    && log.CountOf(RoundEventKind.ScareIgnored, RoundEventSource.Voice) == 1,
                "ignored scares carry their source (object ×2, voice ×1)"
            );
            var ignored = log.Where(e => e.Kind == RoundEventKind.ScareIgnored);
            Check(
                ignored[0].Detail == RoundEventLog.DistanceReason
                    && ignored[1].Detail == RoundEventLog.DistanceReason
                    && ignored[2].Detail == "startled",
                "ignored scares carry their reason (distance, distance, startled)"
            );
            Check(
                log.CountOf(RoundEventKind.LureExpired) == 2
                    && log.Last(RoundEventKind.LureExpired).Value.Time
                        > log.Last(RoundEventKind.LureAccepted).Value.Time,
                "the second lure expired after it was accepted"
            );
            Check(
                log.StimulusCount() == 2 + 2 + 1,
                "stimulus count = accepted (1 scare + 2 lures) + out-of-range (2); the startled rejection is not counted"
            );
            Check(
                RoundEventLog.SameStory(one.Events, many.Events, .001f, out string diff),
                "one long tick and many short ticks record the same events, order, causes and times (±0.001 s): " + diff
            );
            Check(one.Events.CountOf(RoundEventKind.Exhausted) == 0, "setup: nobody got tired in the script");

            Check(
                log.Where(e => e.Kind == RoundEventKind.LureExpired && e.Detail == "scared").Count == 1,
                "Scare cancels an active lure exactly once"
            );
            var replaced = Sim(grid, square, out var qReplace);
            replaced.Tick(1);
            Submit(qReplace, HuntInputKind.LureAt, replaced.Motion.Position, 0, 5, 0);
            replaced.Tick(0);
            Submit(qReplace, HuntInputKind.LureAt, new Vector2(100, 100), 0, 1, 0);
            replaced.Tick(0);
            Check(
                replaced.Events.CountOf(RoundEventKind.LureExpired) == 0,
                "Rejected replacement preserves active lure"
            );
            Submit(qReplace, HuntInputKind.LureAt, replaced.Motion.Position, 0, 5, 0);
            replaced.Tick(0);
            Check(
                replaced.Events.CountOf(RoundEventKind.LureExpired) == 1
                    && replaced.Events.Last(RoundEventKind.LureExpired).Value.Detail == "replaced",
                "Accepted replacement ends old lure exactly once"
            );
            var shortBreath = Rules();
            shortBreath.BreathSeconds = 1;
            var qExhaust = new HuntInputQueue();
            var exhaustedLure = new HuntSimulation(
                new HuntNavigation(grid, square, .4f, .3f),
                shortBreath,
                qExhaust,
                0,
                1
            );
            qExhaust.Submit(
                new HuntInput(
                    HuntInputKind.LureAt,
                    HuntInputSource.Object,
                    new Vector2(1, 0),
                    At(exhaustedLure.Motion.Position),
                    0,
                    5,
                    0,
                    -1,
                    100
                )
            );
            exhaustedLure.Tick(1);
            Check(
                exhaustedLure.Events.Where(e => e.Kind == RoundEventKind.LureExpired && e.Detail == "exhausted").Count
                    == 1,
                "Exhaustion ends travelling lure exactly once"
            );
            var detour = Sim(grid, square, out var qDetour);
            detour.Tick(0);
            Vector2 lureGoal = new Vector2(1.5f, -.8f);
            Submit(qDetour, HuntInputKind.LureAt, lureGoal, 0, 10, 0);
            detour.Tick(0);
            Vector2 blocker = Vector2.Lerp(detour.Motion.Position, lureGoal, .65f);
            Check(
                Vector2.Distance(blocker, detour.Motion.Position) > Rules().StompRange,
                "Detour obstacle is outside scare range"
            );
            Check(detour.RegisterObstacle(blocker), "Detour obstacle accepted");
            Check(
                detour.LureTravelling && detour.Events.CountOf(RoundEventKind.LureExpired) == 0,
                "Lure survives obstacle when a detour exists"
            );

            // 2. Obstacles: one on the route changes the plan (RouteChanged with the obstacle's id); one far away does not.
            var ob = Sim(grid, line, out var qOb, 1);
            ob.Tick(1);
            Vector2 ahead = ob.Motion.Position + ob.Motion.Heading * .6f;
            Submit(qOb, HuntInputKind.ObstacleRequested, ahead, 0, 0, 0, HuntInputSource.Desktop);
            ob.Tick(0);
            Check(ob.LastObstacleAccepted, "setup: the obstacle on the route was accepted");
            var registered = ob.Events.Last(RoundEventKind.ObstacleRegistered);
            var changed = ob.Events.Last(RoundEventKind.RouteChanged);
            Check(
                registered.HasValue
                    && changed.HasValue
                    && changed.Value.InstallationId == registered.Value.InstallationId
                    && changed.Value.Sequence > registered.Value.Sequence,
                $"an obstacle on the route: ObstacleRegistered then RouteChanged with the same id ({changed?.Detail})"
            );
            Check(
                ob.Events.CountOf(RoundEventKind.ScareAccepted, RoundEventSource.Obstacle)
                    + ob.Events.CountOf(RoundEventKind.ScareIgnored, RoundEventSource.Obstacle)
                    == 1,
                "the registration scare is logged with source Obstacle"
            );
            Check(ob.Events.StimulusCount() == 0, "an obstacle's scare does not count as a voice/object stimulus");
            var far = Sim(grid, square, out var qFar, 1);
            far.Tick(1);
            Vector2 away = far.Motion.Position + new Vector2(0, 1.2f);
            Submit(qFar, HuntInputKind.ObstacleRequested, away, 0, 0, 0, HuntInputSource.Desktop);
            far.Tick(0);
            Check(
                far.LastObstacleAccepted && far.Events.CountOf(RoundEventKind.ObstacleRegistered) == 1,
                $"setup: the far obstacle was accepted ({far.ObstacleDecision})"
            );
            Check(
                far.Events.CountOf(RoundEventKind.RouteChanged) == 0,
                "an obstacle off the route (route re-found identical) records no RouteChanged"
            );
            var rejected = Sim(grid, square, out var qRej, 1);
            rejected.Tick(1);
            Submit(qRej, HuntInputKind.ObstacleRequested, new Vector2(-1.5f, -1.5f), 0, 0, 0, HuntInputSource.Desktop);
            rejected.Tick(0);
            Check(
                !rejected.LastObstacleAccepted && rejected.Events.Count == 0,
                "a rejected obstacle (too close to a burrow) records nothing"
            );

            // 3. Exhaustion, emergence and capture.
            var tired = Sim(grid, square, out var qT, 1);
            tired.Tick(60);
            Check(
                tired.Events.CountOf(RoundEventKind.Exhausted) == 1
                    && tired.Events.CountOf(RoundEventKind.Emerged) == 1
                    && tired.Surfaced,
                "running out of breath: Exhausted then Emerged (surfaced at a hole)"
            );
            Check(
                tired.Events.Last(RoundEventKind.Emerged).Value.Detail == "hole:" + tired.CurrentHole,
                "Emerged names the hole"
            );
            var caught = Sim(grid, line, out var qC, 1);
            caught.Tick(1);
            // Scare it towards the trap repeatedly until it is tired enough to be caught there.
            for (int i = 0; i < 12 && !caught.Surfaced; i++)
            {
                Vector2 awayFromTrap =
                    caught.Motion.Position
                    - (caught.Navigation.Holes[caught.TrapHole] - caught.Motion.Position).normalized * .3f;
                caught.Player = new PlayerPose(
                    new Vector3(awayFromTrap.x, 1.6f, awayFromTrap.y),
                    Quaternion.LookRotation(
                        new Vector3(
                            caught.Navigation.Holes[caught.TrapHole].x - awayFromTrap.x,
                            0,
                            caught.Navigation.Holes[caught.TrapHole].y - awayFromTrap.y
                        )
                    ),
                    true
                );
                qC.Submit(new HuntInput(HuntInputKind.Stomp, HuntInputSource.Desktop, awayFromTrap, caught.Player, 0));
                caught.Tick(0);
                caught.Tick(6);
            }
            Check(
                caught.Surfaced
                    && caught.CurrentHole == caught.TrapHole
                    && caught.Events.CountOf(RoundEventKind.Captured) == 1,
                $"driven into the trap: one Captured event (hole {caught.CurrentHole + 1}, trap {caught.TrapHole + 1})"
            );
            Check(
                caught.Events.CountOf(RoundEventKind.ScareAccepted, RoundEventSource.Voice) == caught.ScareCount
                    && caught.Events.StimulusCount() >= caught.ScareCount,
                "voice scares all logged; stimulus count covers them"
            );

            // 4. Round level: id, light use (miss), loss, and a fresh log per Start.
            var settings = Settings;
            var rr = settings.CreateRoundRules();
            rr.LightUses = 1;
            var queue = new HuntInputQueue();
            var round = new HuntRound(
                DesktopFloorProvider.Create(settings),
                square,
                settings.CreateHuntRules(4),
                rr,
                queue,
                1
            );
            Check(round.RoundId == "" && round.Events.Count == 0, "before Start: no round id, empty log");
            round.Start();
            string firstId = round.RoundId;
            round.Tick(settings.confirmationSeconds + .01f);
            Check(
                firstId.Length == 32 && round.Events.RoundId == firstId && round.Simulation.Events == round.Events,
                "Start assigns a round id and the simulation shares the round's log"
            );
            // The light only works once the mole has surfaced: aim away while inside its range.
            for (int i = 0; i < 2400 && round.Phase != RoundPhase.AwaitingLight && !round.Finished; i++)
                round.Tick(.05f);
            Check(
                round.Phase == RoundPhase.AwaitingLight && round.Events.CountOf(RoundEventKind.Emerged) == 1,
                $"setup: the mole surfaced and waits for the light ({round.Phase})"
            );
            var hole = round.Simulation.Navigation.Holes[round.Simulation.CurrentHole];
            var aimedAway = new PlayerPose(new Vector3(hole.x, 1, hole.y), Quaternion.LookRotation(Vector3.up), true);
            queue.Submit(
                new HuntInput(HuntInputKind.FlashRequested, HuntInputSource.Desktop, Vector2.zero, aimedAway, 0)
            );
            round.Tick(0);
            Check(
                round.LightsUsed == 1
                    && round.Events.CountOf(RoundEventKind.FlashUsed) == 1
                    && round.Events.Last(RoundEventKind.FlashUsed).Value.Detail == "miss",
                "a wasted light is logged as FlashUsed miss"
            );
            Check(
                round.Finished
                    && round.Events.CountOf(RoundEventKind.RoundLost) == 1
                    && round.Events.Last(RoundEventKind.RoundLost).Value.RoundId == firstId,
                "the last light missed: RoundLost closes the log"
            );
            // Review fix: a sensor entry earlier in the tick is published before the exhaustion/emergence recorded by the
            // simulation during the same tick, so one 30 s tick and 300 × 0.1 s tell the same story (BreathSeconds 12, sensor 1 m ahead).
            var fast = settings.CreateHuntRules(4);
            fast.BreathSeconds = 12;
            HuntRound Build(out HuntInputQueue q)
            {
                q = new HuntInputQueue();
                var r = new HuntRound(
                    DesktopFloorProvider.Create(settings),
                    square,
                    fast,
                    settings.CreateRoundRules(),
                    q,
                    1
                );
                r.Start();
                r.Tick(settings.confirmationSeconds + .01f);
                return r;
            }
            var rOne = Build(out var rqOne);
            var rMany = Build(out var rqMany);
            Vector2 spot = rOne.Simulation.Motion.Position + rOne.Simulation.Motion.Heading * 1f;
            foreach (var (r, q) in new[] { (rOne, rqOne), (rMany, rqMany) })
            {
                q.Submit(new HuntInput(HuntInputKind.SensorRequested, HuntInputSource.Desktop, spot, At(spot), 0));
                r.Tick(0);
            }
            rOne.Tick(30);
            for (int i = 0; i < 300; i++)
                rMany.Tick(.1f);
            Check(
                rOne.Events.CountOf(RoundEventKind.SensorEntered) >= 1
                    && rOne.Events.CountOf(RoundEventKind.Exhausted) == 1,
                "setup: the sensor rang and the mole got tired within 30 s"
            );
            bool ordered = true;
            for (int i = 1; i < rOne.Events.Count; i++)
                if (rOne.Events.Events[i].Time + .0000001f < rOne.Events.Events[i - 1].Time)
                    ordered = false;
            Check(ordered, "in one 30 s tick the published events are in time order (sensor before exhaustion)");
            Check(
                RoundEventLog.SameStory(rOne.Events, rMany.Events, .001f, out string storyDiff),
                "one 30 s tick and 300 × 0.1 s publish the same story with trackers involved: " + storyDiff
            );
            Check(
                RoundEventLog.Priority(RoundEventKind.SensorEntered) < RoundEventLog.Priority(RoundEventKind.Exhausted)
                    && RoundEventLog.Priority(RoundEventKind.Exhausted)
                        < RoundEventLog.Priority(RoundEventKind.ScareAccepted),
                "same-instant priority: passed (sensor/biome) < became (tired/out/caught) < the rest"
            );
            var again = new HuntRound(
                DesktopFloorProvider.Create(settings),
                square,
                settings.CreateHuntRules(4),
                rr,
                queue,
                1
            );
            again.Start();
            Check(again.RoundId != firstId && again.Events.Count == 0, "a new round gets a new id and an empty log");
            return new { passed = checks.Count, checks = checks.ToArray() };
        }
    }
}
