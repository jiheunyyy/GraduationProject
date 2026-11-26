using System;
using System.Collections.Generic;
using ArHunt.Core;
using MoleHunt.Editor;
using UnityEditor;
using UnityEngine;

namespace ArHunt.Editor
{
    /// <summary>Expansion stage 1: obstacle ids, manual release, and what release does (and does not) change.</summary>
    public static class InstallationVerification
    {
        static List<string> checks;

        static void Check(bool value, string label)
        {
            if (!value)
                throw new Exception("FAILED: " + label);
            checks.Add(label);
        }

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

        static void Register(HuntSimulation sim, HuntInputQueue queue, Vector2 at)
        {
            queue.Submit(new HuntInput(HuntInputKind.ObstacleRequested, HuntInputSource.Desktop, at, At(at), 0));
            sim.Tick(0);
        }

        static void Release(HuntSimulation sim, HuntInputQueue queue, int id)
        {
            queue.Submit(HuntInput.Release(HuntInputSource.Desktop, id, At(sim.Motion.Position), 0));
            sim.Tick(0);
        }

        [MenuItem("AR Hunt/Verify Installations")]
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

            // 1. Navigation: ids are unique and never reused; removal bumps the revision; unknown ids are refused.
            var nav = new HuntNavigation(grid, square, .4f, .3f);
            int a = nav.AddObstacle(new Vector2(0, 0)),
                b = nav.AddObstacle(new Vector2(.8f, 0));
            Check(
                a == 0 && b == 1 && nav.ObstacleIds[0] == a && nav.ObstacleIds[1] == b && nav.Revision == 2,
                "obstacles get sequential ids aligned with their positions"
            );
            Check(
                nav.RemoveObstacle(a) && nav.Obstacles.Count == 1 && nav.ObstacleIds[0] == b && nav.Revision == 3,
                "removing by id drops that obstacle and bumps the revision"
            );
            Check(!nav.RemoveObstacle(a) && nav.Revision == 3, "removing an unknown id changes nothing");
            int c = nav.AddObstacle(new Vector2(0, 0));
            Check(
                c == 2
                    && nav.Revision == 4
                    && nav.ObstacleById(c).Value.Position == Vector2.zero
                    && nav.ObstacleById(a) == null,
                "a re-registered obstacle at the same spot is a new installation (same count, new id, new revision)"
            );
            Check(
                nav.ObstacleIndex(b) == 0 && nav.ObstacleIndex(c) == 1 && nav.ObstacleIndex(99) < 0,
                "ObstacleIndex maps ids to list positions"
            );

            // 2. Simulation: release frees the floor for later planning, keeps the current plan, startles nobody.
            var sim = Sim(grid, line, out var queue);
            sim.Tick(1);
            int towards = sim.Destination;
            Vector2 ahead = sim.Motion.Position + sim.Motion.Heading * .6f;
            Register(sim, queue, ahead);
            Check(
                sim.LastObstacleAccepted && sim.Navigation.Obstacles.Count == 1 && sim.ObstaclesRegistered == 1,
                "setup: an obstacle on the route is registered"
            );
            int id = sim.Navigation.ObstacleIds[0];
            sim.Tick(3); // past the registration scare
            Check(sim.State == TargetState.Normal, "setup: the mole calmed down");
            int destination = sim.Destination;
            var position = sim.Motion.Position;
            float breath = sim.Breath;
            int scares = sim.ScareCount;
            var routeBefore = new List<Vector2>(sim.Motion.Route);
            Release(sim, queue, id);
            Check(
                sim.ReleaseInputs == 1
                    && sim.ObstacleRemovals == 1
                    && sim.Navigation.Obstacles.Count == 0
                    && sim.ObstaclesRegistered == 1,
                "release removes the obstacle; the cumulative registration count stays"
            );
            Check(
                sim.Destination == destination
                    && sim.Motion.Position == position
                    && sim.Breath == breath
                    && sim.ScareCount == scares
                    && sim.State == TargetState.Normal,
                "release startles nobody and forces no destination change"
            );
            Check(sim.Motion.Route.Count == routeBefore.Count, "release keeps the current (still valid) route");
            Check(
                sim.Events.CountOf(RoundEventKind.ObstacleRemoved) == 1
                    && sim.Events.Last(RoundEventKind.ObstacleRemoved).Value.InstallationId == id,
                "ObstacleRemoved is logged with the installation id"
            );
            Check(
                sim.Events.CountOf(RoundEventKind.RouteChanged) == 1,
                "release itself records no RouteChanged (the earlier registration did)"
            );
            // Planning after the release: the freed spot is walkable again for the next route.
            var through = sim.Navigation.Find(sim.Motion.Position, towards); // the hole the obstacle had blocked
            bool crosses = false;
            for (int i = 1; i < through.Points.Count; i++)
                if (HuntNavigation.DistanceToSegment(ahead, through.Points[i - 1], through.Points[i]) < .3f)
                    crosses = true;
            Check(through != null && crosses, "after the release a new route may pass where the obstacle stood");
            Release(sim, queue, id);
            Check(
                sim.ReleaseInputs == 2
                    && sim.ObstacleRemovals == 1
                    && sim.Events.CountOf(RoundEventKind.ObstacleRemoved) == 1
                    && sim.LastReleaseResult.Contains("무시"),
                "releasing the same id twice is refused without an event"
            );
            // The limit counts current obstacles: release then register again works within the same limit.
            var full = Sim(grid, square, out var qFull);
            full.Tick(1);
            Register(full, qFull, new Vector2(0, -.9f));
            Register(full, qFull, new Vector2(0, .9f));
            Register(full, qFull, new Vector2(.9f, 0));
            Check(
                full.Navigation.Obstacles.Count == 3 && full.ObstaclePlacementIssue(new Vector2(-.9f, 0)) != null,
                "setup: the obstacle limit (3) is reached"
            );
            Release(full, qFull, full.Navigation.ObstacleIds[0]);
            Check(
                full.ObstaclePlacementIssue(new Vector2(-.9f, 0)) == null,
                "a release frees a slot for another obstacle"
            );
            Register(full, qFull, new Vector2(-.9f, 0));
            Check(
                full.Navigation.Obstacles.Count == 3
                    && full.ObstaclesRegistered == 4
                    && full.Navigation.ObstacleIds[2] == 3,
                "re-registering after a release uses a new id and counts cumulatively (4 registered, 3 current)"
            );

            // 3. Object states around blocking: no refill, cooldown keeps running, status restored by what is left.
            var def = ScriptableObject.CreateInstance<InteractiveObjectDefinition>();
            def.id = "bell";
            def.usesPerRound = 2;
            def.cooldownSeconds = 8;
            def.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var ready = new InteractiveObjectState(def);
                ready.Block();
                ready.Unblock();
                Check(
                    ready.Status == InteractiveObjectStatus.Ready && ready.UsesLeft == 2,
                    "block → unblock on a fresh object: Ready, uses untouched"
                );
                var cooling = new InteractiveObjectState(def);
                cooling.Touch(0, .25f);
                cooling.Block();
                cooling.Tick(3);
                cooling.Unblock();
                Check(
                    cooling.Status == InteractiveObjectStatus.Cooldown
                        && Mathf.Abs(cooling.CooldownRemaining - 5) < .0001f
                        && cooling.UsesLeft == 1,
                    "blocked while cooling: the cooldown kept running, unblock returns to Cooldown with the rest (5 s), no refill"
                );
                cooling.Tick(5.1f);
                Check(cooling.Status == InteractiveObjectStatus.Ready, "…and becomes Ready when it runs out");
                var expired = new InteractiveObjectState(def);
                expired.Touch(0, .25f);
                expired.Block();
                expired.Tick(9);
                expired.Unblock();
                Check(
                    expired.Status == InteractiveObjectStatus.Ready && expired.UsesLeft == 1,
                    "blocked past the whole cooldown: Ready on unblock, still one use"
                );
                var spent = new InteractiveObjectState(def);
                spent.Touch(0, .25f);
                spent.Tick(9);
                spent.Touch(20, .25f);
                spent.Block();
                spent.Unblock();
                Check(
                    spent.Status == InteractiveObjectStatus.Depleted && spent.UsesLeft == 0,
                    "a depleted object stays depleted through block/unblock"
                );
                var still = new InteractiveObjectState(def);
                still.Touch(0, .25f);
                Check(!still.Touch(1, .25f), "setup: touching during cooldown is refused");
                still.Block();
                Check(
                    !still.Touch(2, .25f) && still.Status == InteractiveObjectStatus.Blocked,
                    "a blocked object cannot be used"
                );
                var notBlocked = new InteractiveObjectState(def);
                notBlocked.Unblock();
                Check(notBlocked.Status == InteractiveObjectStatus.Ready, "Unblock on an unblocked object is a no-op");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(def);
            }

            // 4. Round result: current vs cumulative, and the release input only works while playing.
            var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(MoleHuntSceneSetup.SettingsPath);
            var rq = new HuntInputQueue();
            var rr = settings.CreateRoundRules();
            rr.LightUses = 1;
            var round = new HuntRound(
                DesktopFloorProvider.Create(settings),
                square,
                settings.CreateHuntRules(4),
                rr,
                rq,
                1
            );
            round.Start();
            rq.Submit(HuntInput.Release(HuntInputSource.Desktop, 0, At(Vector2.zero), 0));
            round.Tick(0);
            Check(round.Simulation.ReleaseInputs == 0, "a release request before Playing (Confirming) is dropped");
            round.Tick(settings.confirmationSeconds + .01f);
            round.Tick(1);
            var p0 = round.Simulation.Motion.Position + round.Simulation.Motion.Heading * .6f;
            rq.Submit(new HuntInput(HuntInputKind.ObstacleRequested, HuntInputSource.Desktop, p0, At(p0), 0));
            round.Tick(0);
            int rid =
                round.Simulation.Navigation.ObstacleIds.Count > 0 ? round.Simulation.Navigation.ObstacleIds[0] : -1;
            Check(rid >= 0, "setup: the round registered an obstacle");
            rq.Submit(HuntInput.Release(HuntInputSource.Desktop, rid, At(Vector2.zero), 0));
            round.Tick(0);
            Check(
                round.Simulation.ReleaseInputs == 1 && round.Simulation.Navigation.Obstacles.Count == 0,
                "the round forwards a release request while Playing"
            );
            for (int i = 0; i < 4000 && !round.Finished; i++)
                round.Tick(.05f);
            Check(
                round.Finished && round.Result.Value.Objects == 0 && round.Result.Value.ObjectsRegistered == 1,
                "the result separates current (0) from registered (1) obstacles"
            );
            return new { passed = checks.Count, checks = checks.ToArray() };
        }
    }
}
