using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using MoleHunt.Prototype.Core;
using UnityEditor;
using UnityEngine;

namespace MoleHunt.Prototype.Editor
{
    public static class BehaviourVerification
    {
        static void Check(bool value, string description, List<string> checks)
        { if (!value) throw new Exception("FAILED: " + description); checks.Add(description); }
        static readonly Vector2[] Square = { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) };
        static HuntRules Rules(float speed = .15f) => new HuntRules {
            HoleRadius = .4f, ObstacleRadius = .3f, DirectionOverlap = 45, EscapeSampleLength = .5f,
            Speed = speed, ExhaustedMultiplier = 2, BreathSeconds = 40, ScareLoss = .2f, Threshold = .25f,
            PauseSeconds = 2.5f, RetrySeconds = 1, RecoverySeconds = 3, StompRange = 1.2f, ObstacleLimit = 3
        };
        static FloorGrid Floor()
        {
            var builder = new FloorGridBuilder(.1f);
            for (int z = -15; z < 15; z++) for (int x = -15; x < 15; x++)
                builder.Observe(new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f), Color.white, 1, 1);
            return builder.Freeze(1);
        }
        static HuntSimulation Sim(FloorGrid grid, out PrototypeInputQueue queue, HuntRules rules = null)
        { queue = new PrototypeInputQueue(); return new HuntSimulation(new HuntNavigation(grid, Square, .4f, .3f), rules ?? Rules(), queue); }
        static void Stomp(HuntSimulation sim, PrototypeInputQueue queue, Vector2? at = null)
        {
            Vector2 p = at ?? sim.Motion.Position;
            queue.Submit(new PrototypeInput(PrototypeInputKind.Stomp, PrototypeInputSource.Desktop, p,
                new PlayerPose(new Vector3(p.x, 1.6f, p.y), Quaternion.identity, true), sim.Elapsed));
            sim.Tick(0);
        }
        // Editor-only fault injection exercises recovery that legal obstacle admission prevents.
        static void InjectObstacle(HuntNavigation nav, Vector2 position) => typeof(HuntNavigation)
            .GetMethod("AddObstacle", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(nav, new object[] { position });

        [MenuItem("Mole Hunt/Prototype/Verify Stage 2 Behaviour")]
        public static void FromMenu() => Debug.Log(Run());


        public static object Run()
        {
            var checks = new List<string>(); var grid = Floor(); var nav = new HuntNavigation(grid, Square, .4f, .3f);
            var escapeRules = Rules(); escapeRules.MinimumEscapeDistance = 1.5f;
            var escapeNav = new HuntNavigation(grid, new[] { Vector2.zero, new Vector2(.8f, 0),
                new Vector2(2, 1), new Vector2(-2, 0) }, .4f, .3f);
            var longEscape = new HuntSimulation(escapeNav, escapeRules, new PrototypeInputQueue());
            Check(longEscape.PreviewScare(new Vector2(-1, 0)).Hole == 2 && longEscape.TrapHole == 2,
                "Scare prefers the hole farthest from the sound over a nearby hole, and that may be the trap", checks);
            Check(longEscape.PreviewExhausted(true).Hole == 0,
                "Minimum escape length does not change exhausted nearest-hole selection", checks);
            // User decision 2026-10-19: inside the escape cone the hole farthest from the sound wins over the best-aligned one.
            var coneNav = new HuntNavigation(grid, new[] { new Vector2(-1.4f, 0), new Vector2(.2f, 0),
                new Vector2(1.4f, 1.2f), new Vector2(-1.4f, -1.4f) }, .4f, .3f);
            var cone = new HuntSimulation(coneNav, escapeRules, new PrototypeInputQueue());
            Check(cone.PreviewScare(new Vector2(-2.4f, 0)).Hole == 2,
                "Scare flees to the hole farthest from the sound inside the escape cone, not the best-aligned nearer one", checks);
            // The trap no longer wins just by lying ahead: a near trap loses to a hole farther from the sound.
            var trapCone = new HuntSimulation(new HuntNavigation(grid, new[] { new Vector2(-2.4f, .4f), new Vector2(.8f, 0),
                new Vector2(-1.6f, 1.6f) }, .4f, .3f), escapeRules, new PrototypeInputQueue());
            trapCone.Motion.Follow(new[] { new Vector2(2, 0) }); trapCone.Motion.Tick(100, 1);
            Check(trapCone.TrapHole == 1 && trapCone.PreviewScare(new Vector2(3, 0)).Hole == 0,
                "A trap 1.2m straight ahead has no priority over the hole farthest from the sound", checks);
            // Distance is measured from the sound, not along the route: a longer detour does not beat a farther hole.
            var measured = new HuntSimulation(new HuntNavigation(grid, new[] { Vector2.zero, new Vector2(1.6f, -.2f),
                new Vector2(.1f, 2) }, .4f, .3f), escapeRules, new PrototypeInputQueue());
            Check(measured.PreviewScare(new Vector2(-1, 0)).Hole == 1,
                "Escape compares straight distance from the sound, not route length", checks);
            var shortEscape = new HuntSimulation(new HuntNavigation(grid, new[] { Vector2.zero,
                new Vector2(.8f, 0), new Vector2(-.8f, 0) }, .4f, .3f), escapeRules, new PrototypeInputQueue());
            Check(shortEscape.PreviewScare(new Vector2(-1, 0)).Hole == 1,
                "Short away route remains available when no long away route exists", checks);
            var direct = nav.Find(Square[0], 1);
            Check(direct != null && direct.Points.Count == 2 && Mathf.Abs(direct.Length - 2) < .0001f,
                "Clear A* route smooths to one exact segment", checks);
            Check(!nav.SegmentClear(new Vector2(-.7f, -1), new Vector2(-.8f, -1), 1, 0, PathSafety.Normal)
                && nav.SegmentClear(Square[0], new Vector2(-.5f, -1), 1, 0, PathSafety.Normal),
                "Departure hole exception allows exit but forbids moving back inside", checks);
            var detour = new HuntNavigation(grid, new[] { new Vector2(-1, 0), new Vector2(1, 0), Vector2.zero }, .4f, .3f);
            var aroundHole = detour.Find(new Vector2(-1, 0), 1);
            Check(aroundHole != null && aroundHole.Length > 2 && aroundHole.Points.Count > 2,
                "Other-hole radius forces a real detour", checks);
            for (int i = 1; i < aroundHole.Points.Count; i++)
                Check(HuntNavigation.DistanceToSegment(Vector2.zero, aroundHole.Points[i - 1], aroundHole.Points[i]) >= .3999f,
                    "Smoothed segment preserves hole clearance " + i, checks);
            var obstacleNav = new HuntNavigation(grid, new[] { new Vector2(-1, 0), new Vector2(1, 0) }, .4f, .3f, new[] { Vector2.zero });
            var aroundObject = obstacleNav.Find(new Vector2(-1, 0), 1);
            Check(aroundObject != null && aroundObject.Length > 2 && aroundObject.Points.Skip(1).Select((p, i) =>
                HuntNavigation.DistanceToSegment(Vector2.zero, aroundObject.Points[i], p)).All(d => d >= .2999f),
                "Shortcutting does not cut through circular obstacles", checks);
            var cornerBuilder = new FloorGridBuilder(1);
            cornerBuilder.Observe(new Vector3(.5f, 0, .5f), Color.white, 1, 1);
            cornerBuilder.Observe(new Vector3(1.5f, 0, 1.5f), Color.white, 1, 1);
            var disconnected = new HuntNavigation(cornerBuilder.Freeze(0), new[] { new Vector2(.5f, .5f), new Vector2(1.5f, 1.5f) }, .1f, .1f);
            Check(disconnected.Find(new Vector2(.5f, .5f), 1, PathSafety.IgnoreObstacles) == null,
                "Diagonal corner cutting and disconnected-floor recovery are forbidden", checks);
            Check(nav.Find(new Vector2(100, 100), 0, PathSafety.IgnoreObstacles) == null,
                "Recovery never expands floor bounds", checks);
            Check(HuntSimulation.FarthestHole(nav, 0) == 3, "Trap is the farthest reachable A* route", checks);
            var distanceNav = new HuntNavigation(grid, new[] { new Vector2(-1, -1.1f), new Vector2(1, -1.1f),
                new Vector2(-1, 1), new Vector2(0, -1.1f) }, .4f, .3f);
            Check(HuntSimulation.FarthestHole(distanceNav, 0) == 1,
                "Trap uses detour length even when another hole is farther in a straight line", checks);
            var directionNav = new HuntNavigation(grid, new[] { new Vector2(-1, 0), new Vector2(1, 0),
                new Vector2(-.3f, -.9f), new Vector2(-2, -2) }, .1f, .3f, new[] { new Vector2(-.55f, 0) });
            var directionRules = Rules(); directionRules.EscapeConeDegrees = 60;
            var directionSim = new HuntSimulation(directionNav, directionRules, new PrototypeInputQueue());
            Check(directionSim.PreviewScare(new Vector2(-2, .3f)).Hole == 2,
                "Scare chooses actual initial detour direction rather than the direct bearing to a hole", checks);

            var overlapHoles = new[] { Vector2.zero, new Vector2(.8f, 0), new Vector2(1.8f, .2f), new Vector2(0, 2.3f) };
            var overlapRules = Rules(); overlapRules.HoleRadius = .1f;
            var overlap = new HuntSimulation(new HuntNavigation(grid, overlapHoles, .1f, .3f), overlapRules, new PrototypeInputQueue());
            Check(overlap.PreviewNormalCandidates().Select(p => p.Hole).SequenceEqual(new[] { 1 }),
                "Overlapping normal directions keep the nearer hole and remove the trap", checks);
            var three = new HuntSimulation(new HuntNavigation(grid, new[] { new Vector2(-1, 0), Vector2.zero, new Vector2(1, 1) }, .2f, .3f), Rules(1), new PrototypeInputQueue());
            three.Tick(1.01f);
            Check(three.PreviousHole == 0 && three.CurrentHole == 1 && three.Destination == 0,
                "Normal fallback relaxes previous-hole exclusion when no other candidate remains", checks);

            // First recovery tier: a corrupted other-hole mask surrounds the stopped mole, but obstacles are clear.
            var holeRecovery = Sim(grid, out _); holeRecovery.Tick(2);
            Vector2 blockedAt = holeRecovery.Motion.Position;
            // Inject overlapping avoidance via the private radius rather than modifying live game inputs.
            typeof(HuntNavigation).GetField("holeRadius", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(holeRecovery.Navigation, 5f);
            holeRecovery.Motion.Follow(Array.Empty<Vector2>()); holeRecovery.Tick(3.01f);
            Check(holeRecovery.RecoveryCount == 1 && holeRecovery.ActiveSafety == PathSafety.IgnoreOtherHoles
                && Vector2.Distance(blockedAt, holeRecovery.Motion.Position) < .01f,
                "First safety tier ignores other holes before considering obstacle relaxation", checks);

            var sim = Sim(grid, out var queue);
            Check(sim.Destination != sim.TrapHole && sim.Destination != sim.CurrentHole,
                "Normal destination excludes trap and current hole", checks);
            var candidates = sim.PreviewNormalCandidates();
            Check(candidates.All(p => p.Hole != sim.TrapHole) && candidates.Count > 0,
                "Normal preview contains legal reachable candidates", checks);
            sim.Tick(5);
            Check(Mathf.Abs(sim.Motion.Travelled - .75f) < .001f && Mathf.Abs(sim.Breath - .875f) < .001f,
                "Movement and breath use metres and elapsed moving seconds", checks);
            Vector2 before = sim.Motion.Position;
            Stomp(sim, queue, new Vector2(100, 100));
            Check(sim.State == MoleState.Normal && sim.ScareCount == 0, "Out-of-range stomp does not scare", checks);
            int expectedEscape = sim.PreviewScare(before - Vector2.right)?.Hole ?? -1;
            Stomp(sim, queue, before - Vector2.right);
            Check(sim.State == MoleState.Startled && sim.Destination == expectedEscape
                && Mathf.Abs(sim.Breath - .675f) < .001f, "Scare chooses deterministic route direction immediately and loses 20 points", checks);
            float breath = sim.Breath;
            Stomp(sim, queue); sim.Tick(2.49f);
            Check(sim.ScareCount == 1 && sim.Motion.Position == before && sim.Breath == breath && !sim.Moving,
                "Pause ignores additional sounds, preserves position/breath and silences movement", checks);
            sim.Tick(.02f);
            Check(sim.State == MoleState.Normal && sim.Motion.Travelled > .75f, "Movement resumes after exact pause duration", checks);

            var crossed = Sim(grid, out var crossedQueue);
            crossed.Tick(29.6f);
            Check(crossed.State == MoleState.Normal && Mathf.Abs(crossed.Breath - .26f) < .001f,
                "Natural drain reaches 26 percent before scare", checks);
            int crossedEscape = crossed.PreviewScare(crossed.Motion.Position)?.Hole ?? -1;
            Stomp(crossed, crossedQueue); crossed.Tick(2.49f);
            Check(crossed.State == MoleState.Startled, "Scare-caused exhaustion waits until pause ends", checks);
            crossed.Tick(.011f);
            Check(crossed.State == MoleState.Exhausted && crossed.Cause == ExhaustionCause.Scare && crossedEscape >= 0
                && crossed.Destination == crossedEscape,
                "26-to-6 percent crossing is attributed to scare and keeps the escape hole chosen at the scare", checks);
            // Natural crossing during an escape run keeps the escape hole too (no switch to the nearest hole).
            var runQueue = new PrototypeInputQueue(); var runRules = Rules(); runRules.BreathSeconds = 12;
            var run = new HuntSimulation(new HuntNavigation(grid, new[] { Vector2.zero, new Vector2(-1.3f, 0),
                new Vector2(1.3f, 0), new Vector2(-.25f, -1.4f) }, .4f, .3f), runRules, runQueue);
            int runEscape = run.PreviewScare(new Vector2(-1, 0))?.Hole ?? -1;
            Stomp(run, runQueue, new Vector2(-1, 0)); run.Tick(2.51f);
            for (int i = 0; i < 2000 && run.State == MoleState.Normal; i++) run.Tick(.01f);
            Check(runEscape == 2 && run.TrapHole == 3 && run.State == MoleState.Exhausted && run.Cause == ExhaustionCause.Natural
                && run.Destination == runEscape && run.LastDecision.Contains("도망 굴 유지"),
                "Running out of breath while fleeing keeps the escape hole", checks);
            // User decision 2026-10-15: a tired mole about to surface still flees a stomp (plan said it ignored scares).
            var tired = Sim(grid, out var tiredQueue); tired.Tick(30.001f);
            for (int i = 0; i < 400 && tired.Motion.RemainingDistance > .3f; i++) tired.Tick(.02f);
            int entering = tired.Destination; Vector2 tiredAt = tired.Motion.Position;
            Vector2 holeSide = tiredAt + (tired.Navigation.Holes[entering] - tiredAt).normalized;
            int expectedEscape2 = tired.PreviewScare(holeSide).Hole;
            Stomp(tired, tiredQueue, holeSide);
            Check(tired.State == MoleState.Startled && tired.ScareCount == 1 && tired.Cause == ExhaustionCause.Scare
                && expectedEscape2 != entering && !tired.Surfaced, "Tired mole about to surface still startles at a stomp", checks);
            tired.Tick(2.51f);
            Check(tired.State == MoleState.Exhausted && tired.Destination == expectedEscape2 && !tired.Surfaced,
                "After the pause the tired mole runs to its escape hole instead of the hole it was entering", checks);
            tired.Tick(100);
            Check(tired.Surfaced && tired.CurrentHole == expectedEscape2, "Tired escape surfaces at the escape hole", checks);
            Check(tired.LastSoundResult != null && tired.LastSoundResult.StartsWith("소리 인정"), "Accepted sound records a debug reason", checks);
            var far = Sim(grid, out var farQueue); far.Tick(1);
            Stomp(far, farQueue, far.Motion.Position + new Vector2(5, 0));
            Check(far.ScareCount == 0 && far.LastSoundResult.Contains("거리"), "Ignored sound records the distance reason for debug", checks);
            var natural = Sim(grid, out _); natural.Tick(30.001f);
            Check(natural.State == MoleState.Exhausted && natural.Cause == ExhaustionCause.Natural && natural.Destination != natural.TrapHole,
                "Natural exhaustion enters immediately and excludes trap", checks);
            float travel = natural.Motion.Travelled; natural.Tick(.5f);
            Check(Mathf.Abs(natural.Motion.Travelled - travel - .15f) < .001f, "Exhausted movement is twice normal speed", checks);
            natural.Tick(100);
            Check(natural.Surfaced && natural.CurrentHole != natural.TrapHole && !natural.Moving,
                "No-input run surfaces at a non-trap hole", checks);

            var guidedQueue = new PrototypeInputQueue(); var guidedRules = Rules();
            var guidedHoles = new[] { new Vector2(-1, 0), new Vector2(-1, 1), new Vector2(1.2f, 0) };
            var guided = new HuntSimulation(new HuntNavigation(grid, guidedHoles, .4f, .3f), guidedRules, guidedQueue);
            Stomp(guided, guidedQueue, new Vector2(-2, 0)); guided.Tick(12.5f);
            Check(guided.Destination == guided.TrapHole && guided.Motion.Position.x > .4f,
                "Scare can steer normal movement toward the trap", checks);
            Stomp(guided, guidedQueue, guided.Motion.Position - Vector2.right); guided.Tick(2.5f);
            Stomp(guided, guidedQueue, guided.Motion.Position - Vector2.right); guided.Tick(2.51f);
            Check(guided.Cause == ExhaustionCause.Scare && guided.Destination == guided.TrapHole,
                "Scare exhaustion near the trap selects the trap", checks);
            guided.Tick(10);
            Check(guided.Surfaced && guided.CurrentHole == guided.TrapHole,
                "Guided run reaches the trap while the no-input run does not", checks);

            var single = Sim(grid, out _); var partitioned = Sim(grid, out _);
            single.Tick(34); for (int i = 0; i < 3400; i++) partitioned.Tick(.01f);
            Check(Vector2.Distance(single.Motion.Position, partitioned.Motion.Position) < .002f
                && single.State == partitioned.State && single.Destination == partitioned.Destination,
                "Long frames and many short frames preserve state boundaries and routes", checks);
            var obstacleSim = Sim(grid, out _); obstacleSim.Tick(2);
            before = obstacleSim.Motion.Position; int oldDestination = obstacleSim.Destination;
            Check(!obstacleSim.RegisterObstacle(Square[0]) && obstacleSim.Navigation.Obstacles.Count == 0,
                "Obstacle registration rejects hole overlap", checks);
            var nearHole = Sim(grid, out _);
            Check(!nearHole.RegisterObstacle(Square[0] + new Vector2(.09f, 0))
                && nearHole.ObstacleDecision.Contains("보호"), "Placement inside the 10cm hole radius is refused", checks);
            Check(nearHole.RegisterObstacle(Square[0] + new Vector2(.4f, 0)),
                "Reachable placement 40cm from a hole is accepted instead of the old 70cm exclusion", checks);
            var coveredHole = Sim(grid, out _);
            Check(!coveredHole.RegisterObstacle(Square[0] + new Vector2(.11f, 0))
                && coveredHole.ObstacleDecision.Contains("고립"), "Outside the visual hole, an object still cannot seal its entrance", checks);
            // One-cell corridor: an object between the only two holes cuts every route, so it must be refused.
            var corridorBuilder = new FloorGridBuilder(.1f);
            for (int x = -15; x < 15; x++) corridorBuilder.Observe(new Vector3((x + .5f) * .1f, 0, .05f), Color.white, 1, 1);
            var corridor = new HuntSimulation(new HuntNavigation(corridorBuilder.Freeze(0),
                new[] { new Vector2(-1.45f, .05f), new Vector2(1.45f, .05f) }, .4f, .3f), Rules(), new PrototypeInputQueue());
            Check(!corridor.RegisterObstacle(new Vector2(0, .05f)) && corridor.Navigation.Obstacles.Count == 0
                && corridor.ObstacleDecision.Contains("고립"), "Obstacle registration rejects trapping the mole and rolls back", checks);

            // Object dropped right on the mole: admitted, startles it, and the mole only digs outward.
            var onMole = Sim(grid, out _); onMole.Tick(6); Vector2 drop = onMole.Motion.Position;
            Check(onMole.RegisterObstacle(drop) && onMole.Navigation.Obstacles.Count == 1 && onMole.State == MoleState.Startled
                && onMole.Destination >= 0, "Object placed on the mole is admitted, startles it and keeps an escape route", checks);
            onMole.Tick(2.51f);
            bool outward = true, exited = false; float previous = Vector2.Distance(onMole.Motion.Position, drop);
            for (int i = 0; i < 400 && !onMole.Surfaced; i++)
            {
                onMole.Tick(.05f); float d = Vector2.Distance(onMole.Motion.Position, drop);
                if (exited ? d < .3f - .0001f : d < previous - .0001f) outward = false;
                if (d >= .3f) exited = true; previous = d;
            }
            Check(outward && exited, "Mole under an object only moves outward and never re-enters the circle", checks);

            Check(obstacleSim.RegisterObstacle(Vector2.zero) && obstacleSim.Motion.Position == before,
                "Accepted obstacle replans from exact current position", checks);
            Check(obstacleSim.Destination == oldDestination && obstacleSim.State == MoleState.Normal,
                "Distant obstacle preserves reachable destination", checks);
            Check(!obstacleSim.RegisterObstacle(Vector2.zero), "Repeated object is not counted twice", checks);

            // Obstacle fault around the moving mole: normal paths fail; only second recovery tier can escape.
            var recovery = Sim(grid, out _); recovery.Tick(2);
            // A sealed ring around (not on) the mole: the outward-exit exception cannot apply, so only recovery escapes.
            for (int i = 0; i < 8; i++)
                InjectObstacle(recovery.Navigation, recovery.Motion.Position
                    + new Vector2(Mathf.Cos(i * Mathf.PI / 4), Mathf.Sin(i * Mathf.PI / 4)) * .35f);
            // Reach natural threshold without crossing the injected footprint through a stale route:
            recovery.Motion.Follow(Array.Empty<Vector2>());
            before = recovery.Motion.Position;
            recovery.Tick(2.99f);
            Check(recovery.RecoveryCount == 0 && recovery.Motion.Position == before, "Safety waits the configured three seconds", checks);
            recovery.Tick(.02f);
            Check(recovery.RecoveryCount == 1 && recovery.ActiveSafety == PathSafety.IgnoreObstacles
                && recovery.RecoveryLog.Count == 1 && Vector2.Distance(before, recovery.Motion.Position) < .01f,
                "Safety escalates masks, records a reason and never teleports", checks);
            // Objects wall off their direction: a hole beyond an object, inside its cone, is not chosen while others exist.
            var wall = new HuntSimulation(new HuntNavigation(grid, Square, .4f, .3f, new[] { new Vector2(0, -1) }), Rules(), new PrototypeInputQueue());
            Check(wall.Shadowed(1) && !wall.Shadowed(2) && wall.PreviewNormalCandidates().All(p => p.Hole != 1) && wall.Destination == 2,
                "Hole behind an object in its direction is not chosen as a destination", checks);
            var walled = new HuntSimulation(new HuntNavigation(grid, Square, .4f, .3f, new[] { new Vector2(0, -1), new Vector2(-1, 0) }),
                Rules(), new PrototypeInputQueue());
            Check(walled.Shadowed(1) && walled.Shadowed(2) && !walled.Shadowed(3) && walled.Destination == walled.TrapHole,
                "When objects wall off every roaming hole but the trap, the mole is herded into the trap", checks);
            var sealedIn = new HuntSimulation(new HuntNavigation(grid, Square, .4f, .3f,
                new[] { new Vector2(0, -1), new Vector2(-1, 0), new Vector2(0, 0) }), Rules(), new PrototypeInputQueue());
            Check(sealedIn.Shadowed(sealedIn.TrapHole) && (sealedIn.Destination == 1 || sealedIn.Destination == 2),
                "When the trap is walled off too, the mole still moves instead of freezing", checks);

            // Object on the route beyond stomp range: no scare, the mole turns to an unblocked hole instead of skirting it.
            var turn = Sim(grid, out _); turn.Tick(.5f);
            int oldTarget = turn.Destination; Vector2 at = turn.Motion.Position;
            Vector2 ahead = at + (turn.Navigation.Holes[oldTarget] - at).normalized * 1.4f;
            Check(turn.RegisterObstacle(ahead) && turn.ScareCount == 0 && turn.State == MoleState.Normal && turn.Breath > .98f
                && turn.Destination >= 0 && turn.Destination != oldTarget && !turn.Shadowed(turn.Destination),
                "Object on the route out of stomp range silently turns the mole to another hole", checks);

            // Trap capture: only a scare can aim the mole at the trap; entering its radius tired enough wins.
            var trapHoles = new[] { new Vector2(-1, 0), new Vector2(-1, 1), new Vector2(1.2f, 0) };
            var captureRules = Rules(); captureRules.ScareLoss = .6f; captureRules.BreathSeconds = 400;
            var captureQueue = new PrototypeInputQueue();
            var capture = new HuntSimulation(new HuntNavigation(grid, trapHoles, .4f, .3f), captureRules, captureQueue);
            Stomp(capture, captureQueue, new Vector2(-2, 0));
            Check(capture.Destination == capture.TrapHole, "Scare away from the player aims the escape at the trap", checks);
            capture.Tick(2.5f + 30);
            Check(capture.Surfaced && capture.CurrentHole == capture.TrapHole && capture.State == MoleState.Normal
                && Mathf.Abs(Vector2.Distance(capture.Motion.Position, trapHoles[2]) - .4f) < .01f,
                "Fleeing into the trap radius at 40 percent breath captures the mole at the radius edge", checks);
            var passRules = Rules(); passRules.BreathSeconds = 400;
            var passQueue = new PrototypeInputQueue();
            var pass = new HuntSimulation(new HuntNavigation(grid, trapHoles, .4f, .3f), passRules, passQueue);
            Stomp(pass, passQueue, new Vector2(-2, 0)); pass.Tick(2.5f + 2.2f / .15f + .5f);
            Check(!pass.Surfaced && pass.CurrentHole == pass.TrapHole && pass.Destination != pass.TrapHole && pass.Moving,
                "Above the capture breath the mole passes through the trap and keeps roaming", checks);
            var keepRules = Rules(); keepRules.ScareLoss = .7f; keepRules.TrapCaptureBreath = .2f;
            var keepQueue = new PrototypeInputQueue();
            var keep = new HuntSimulation(new HuntNavigation(grid, trapHoles, .4f, .3f), keepRules, keepQueue);
            Stomp(keep, keepQueue, new Vector2(-2, 0)); keep.Tick(2.5f + 20);
            Check(keep.Surfaced && keep.CurrentHole == keep.TrapHole && keep.Cause == ExhaustionCause.Natural,
                "Natural exhaustion on a scare-driven run to the trap keeps the trap", checks);

            var layout = HoleLayout.TryCreate(grid, 5, .3f, 1, .4f, .3f, 17, 120);
            Check(layout != null && layout.Length == 5 && layout.All(p => grid[grid.Index(p)].Observed),
                "Default observed floor supports five connected test holes", checks);
            Check(HoleLayout.TryCreate(cornerBuilder.Freeze(0), 5, .3f, 1, .4f, .3f, 17, 3) == null,
                "Impossible layout fails in bounded attempts", checks);
            return new { passed = checks.Count, checks };
        }

        static Task<object> live;
        public static string BeginLive() { live = Live(); return "Started"; }
        public static object LiveStatus() => live == null ? "Not started" : !live.IsCompleted ? "Running" : live.GetAwaiter().GetResult();
        static async Task<object> Live()
        {
            if (!EditorApplication.isPlaying) throw new Exception("Enter Play first.");
            var app = UnityEngine.Object.FindAnyObjectByType<PrototypeBootstrap>();
            if (app.Opening) app.BeginScanning();
            app.Sensors.FreezeGame = false;
            var checks = new List<string>(); app.Restart(); app.StartRound(); app.Round.Tick(app.settings.confirmationSeconds);
            int frame = Time.frameCount;
            await Task.Delay(800);
            Check(Time.frameCount > frame && app.Simulation.Moving && app.audioOutput.Source.isPlaying,
                "Live frames advance with moving spatial audio", checks);
            var p = app.Simulation.Motion.Position;
            app.Inputs.Submit(new PrototypeInput(PrototypeInputKind.Stomp, PrototypeInputSource.PhoneButton, p,
                app.Simulation.Player, Time.realtimeSinceStartupAsDouble));
            await Task.Delay(200);
            Check(app.Simulation.State == MoleState.Startled && !app.audioOutput.Source.isPlaying,
                "Phone-source event reaches common rules and immediately silences audio", checks);
            p = app.Simulation.Motion.Position; bool debug = app.boardView.DebugVisible;
            app.ToggleDebug(); await Task.Delay(150);
            Check(app.Simulation.Motion.Position == p && app.boardView.DebugVisible != debug,
                "Debug toggle during pause preserves mole position", checks);
            app.ToggleDebug(); await Task.Delay(2600);
            Check(app.Simulation.State == MoleState.Normal && app.Simulation.Moving && app.audioOutput.Source.isPlaying,
                "Movement and audio resume after scare pause", checks);
            Check(app.audioOutput.Source.GetSpatializerFloat(0, out _) && app.audioOutput.Source.clip.channels == 1,
                "Native spatializer remains attached to the mono source", checks);
            return new { passed = checks.Count, checks, frame = Time.frameCount };
        }
    }
}
