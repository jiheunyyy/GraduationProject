using System;
using System.Collections.Generic;
using MoleHunt.Prototype.Core;
using UnityEditor;
using UnityEngine;

namespace MoleHunt.Prototype.Editor
{
    /// <summary>Stage 4: object scares and lures, step splitting, placement, states, the input gate and the tap gate.</summary>
    public static class StimulusVerification
    {
        static List<string> checks;
        static void Check(bool value, string label) { if (!value) throw new Exception("FAILED: " + label); checks.Add(label); }
        static HuntRules Rules() => new HuntRules {
            HoleRadius = .4f, ObstacleRadius = .3f, DirectionOverlap = 45, EscapeSampleLength = .5f, EscapeConeDegrees = 90, EscapeTieDegrees = 30,
            Speed = .15f, ExhaustedMultiplier = 2, BreathSeconds = 40, ScareLoss = .2f, Threshold = .25f,
            PauseSeconds = 2.5f, RetrySeconds = 1, RecoverySeconds = 3, StompRange = 1.2f, ObstacleLimit = 3, MinimumEscapeDistance = 1.5f, TrapCaptureBreath = .5f, ObstacleBlockDegrees = 30 };
        static FloorGrid Floor(int half = 25)
        {
            var b = new FloorGridBuilder(.1f);
            for (int z = -half; z < half; z++) for (int x = -half; x < half; x++)
                for (int v = 0; v < 3; v++) b.Observe(new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f), Color.white, 1, 1, FloorMaterial.Stone, 1);
            return b.Freeze(1);
        }
        static HuntSimulation Sim(FloorGrid grid, Vector2[] holes, out PrototypeInputQueue queue, int seed = 1)
        { queue = new PrototypeInputQueue(); return new HuntSimulation(new HuntNavigation(grid, holes, .4f, .3f), Rules(), queue, 0, seed); }
        static void Send(HuntSimulation sim, PrototypeInputQueue queue, PrototypeInputKind kind, Vector2 at, float radius = 1, float duration = 6, Quaternion? facing = null)
        {
            queue.Submit(new PrototypeInput(kind, PrototypeInputSource.Object, at, new PlayerPose(new Vector3(at.x, 1.6f, at.y), facing ?? Quaternion.identity, true), sim.Elapsed, radius, duration));
            sim.Tick(0);
        }
        static InteractiveObjectDefinition Definition(string id, InteractiveEffect effect, float radius = 1, int uses = 3, float cooldown = 8, string[] tags = null)
        {
            var d = ScriptableObject.CreateInstance<InteractiveObjectDefinition>(); d.id = id; d.effect = effect; d.radius = radius; d.usesPerRound = uses; d.cooldownSeconds = cooldown; d.floorTags = tags; d.hideFlags = HideFlags.HideAndDontSave; return d;
        }

        [MenuItem("Mole Hunt/Prototype/Verify Stimuli and Objects")]
        public static void FromMenu() => Debug.Log(Run());

        public static object Run()
        {
            checks = new List<string>();
            var grid = Floor();
            // Mole starts at hole 0 (origin) and walks east towards hole 1; holes west and east.
            var line = new[] { Vector2.zero, new Vector2(2, 0), new Vector2(-2, 0) };
            var defs = new List<InteractiveObjectDefinition>();
            try
            {
                // 1. Object scare: flees away from the object even when the object is right under the mole and the player faces east.
                var a = Sim(grid, line, out var qa); a.Tick(2);                  // ~0.3 m along its first route
                int heading = a.Destination; Check(heading == 1 || heading == 2, "setup: the mole walks towards hole 2 or 3");
                var facingAlong = Quaternion.LookRotation(heading == 1 ? Vector3.right : Vector3.left);
                Send(a, qa, PrototypeInputKind.ScareAt, a.Motion.Position, 1, 0, facingAlong);
                Check(a.State == MoleState.Startled && a.ScareCount == 1, "object scare startles like a voice scare");
                Check(a.Destination == 3 - heading, $"object scare underfoot flees from the object (reverses heading), not the way the player faces (hole {a.Destination + 1})");
                var b = Sim(grid, line, out var qb); b.Tick(2); b.Player = new PlayerPose(new Vector3(b.Motion.Position.x, 1.6f, b.Motion.Position.y), facingAlong, true);
                qb.Submit(new PrototypeInput(PrototypeInputKind.Stomp, PrototypeInputSource.Desktop, b.Motion.Position, new PlayerPose(new Vector3(b.Motion.Position.x, 1.6f, b.Motion.Position.y), facingAlong, true), 0)); b.Tick(0);
                Check(b.State == MoleState.Startled && b.Destination == heading, "voice scare underfoot still flees the way the player faces (regression)");
                var far = Sim(grid, line, out var qf); far.Tick(2);
                Send(far, qf, PrototypeInputKind.ScareAt, far.Motion.Position + new Vector2(0, 1.5f), 1);
                Check(far.State == MoleState.Normal && far.LastSoundResult.Contains("거리"), "an object scare outside its own radius is ignored");
                // Same spot, mole not moving: direction is seeded and reproducible.
                var s1 = Sim(grid, line, out var q1, 5); var s2 = Sim(grid, line, out var q2, 5);
                Send(s1, q1, PrototypeInputKind.ScareAt, s1.Motion.Position); Send(s2, q2, PrototypeInputKind.ScareAt, s2.Motion.Position);
                Check(s1.Destination == s2.Destination, "a scare at the exact mole position picks a deterministic escape");

                // 2. Lure: heads for the hole nearest the lure, for the given time; expiry ends the pull mid-route.
                var square = new[] { new Vector2(-1.5f, -1.5f), new Vector2(1.5f, -1.5f), new Vector2(1.5f, 1.5f), new Vector2(-1.5f, 1.5f) };
                var l = Sim(grid, square, out var ql); l.Tick(1);
                Send(l, ql, PrototypeInputKind.LureAt, new Vector2(1.6f, 1.4f), 5, 6);
                Check(l.LureActive && l.Destination == 2 && l.LureCount == 1 && Mathf.Abs(l.LureRemaining - 6) < .0001f, "a lure in range sends the mole to the hole nearest the lure");
                Check(l.LureRemaining == 6, "the lure timer only runs inside Tick (paused game = paused lure)");
                l.Tick(.5f); Check(Mathf.Abs(l.LureRemaining - 5.5f) < .0001f, "the lure timer runs with mole time");
                var e = Sim(grid, square, out var qe); e.Tick(1);
                Send(e, qe, PrototypeInputKind.LureAt, new Vector2(1.6f, 1.4f), 5, .1f);
                float before = e.Elapsed; e.Tick(.5f);
                Check(!e.LureActive && Mathf.Abs(e.Elapsed - before - .5f) < .0001f, "the lure expires inside the tick at its exact time and the tick loses no time");
                Check(e.LastDecision.Contains("끌기 끝") || e.Destination != 2 || e.LastDecision.Contains("평소"), "after expiry the mole re-chooses a normal destination");
                // Same total time in one tick or many: identical outcome (step splitting is exact).
                var one = Sim(grid, square, out var qo, 9); var many = Sim(grid, square, out var qm, 9);
                one.Tick(1); many.Tick(1);
                Send(one, qo, PrototypeInputKind.LureAt, new Vector2(1.6f, 1.4f), 5, .1f); Send(many, qm, PrototypeInputKind.LureAt, new Vector2(1.6f, 1.4f), 5, .1f);
                one.Tick(.5f); for (int i = 0; i < 10; i++) many.Tick(.05f);
                Check((one.Motion.Position - many.Motion.Position).magnitude < .0001f && Mathf.Abs(one.Breath - many.Breath) < .0001f && one.Destination == many.Destination,
                    "one 0.5 s tick equals ten 0.05 s ticks (position, breath, destination)");
                // Exhausted ignores lures; a scare wins over a lure in the same tick and cancels a running lure.
                var x = Sim(grid, square, out var qx); x.Tick(40);
                Check(x.State == MoleState.Exhausted, "setup: the mole is out of breath");
                int destination = x.Destination;
                Send(x, qx, PrototypeInputKind.LureAt, x.Motion.Position, 5, 6);
                Check(!x.LureActive && x.Destination == destination && x.LureCount == 0 && x.LastLureResult.StartsWith("끌기 무시"), "a tired (or already surfaced) mole ignores the lure");
                var p = Sim(grid, square, out var qp); p.Tick(1);
                qp.Submit(new PrototypeInput(PrototypeInputKind.LureAt, PrototypeInputSource.Object, new Vector2(1.6f, 1.4f), new PlayerPose(Vector3.zero, Quaternion.identity, true), 0, 5, 6));
                qp.Submit(new PrototypeInput(PrototypeInputKind.ScareAt, PrototypeInputSource.Object, p.Motion.Position, new PlayerPose(Vector3.zero, Quaternion.identity, true), 0, 1, 0));
                p.Tick(0);
                Check(p.State == MoleState.Startled && !p.LureActive, "scare and lure in one tick: the scare wins, the lure is dropped");
                var c = Sim(grid, square, out var qc); c.Tick(1);
                Send(c, qc, PrototypeInputKind.LureAt, new Vector2(1.6f, 1.4f), 5, 6); Check(c.LureActive, "setup: lure active");
                Send(c, qc, PrototypeInputKind.ScareAt, c.Motion.Position, 1, 0);
                Check(c.State == MoleState.Startled && !c.LureActive, "a successful scare cancels a running lure");

                // 3. States.
                var def = Definition("bell", InteractiveEffect.Scare, 1, 2, 8); defs.Add(def);
                var state = new InteractiveObjectState(def);
                Check(state.Touch(10, .25f) && state.Status == InteractiveObjectStatus.Cooldown && !state.Touch(10.1, .25f), "a touch starts the cooldown; a re-tap inside the window is ignored");
                state.Tick(7.9f); Check(state.Status == InteractiveObjectStatus.Cooldown, "still cooling"); state.Tick(.2f);
                Check(state.Status == InteractiveObjectStatus.Ready && state.UsesLeft == 1, "cooldown ends → Ready, one use left");
                Check(state.Touch(20, .25f) && state.Status == InteractiveObjectStatus.Depleted, "the last use depletes the object");
                var other = new InteractiveObjectState(def); other.Block();
                Check(other.Status == InteractiveObjectStatus.Blocked && other.Status != InteractiveObjectStatus.Depleted, "an obstacle blocks an object: Blocked, not Depleted");
                other.Reset(); Check(other.Status == InteractiveObjectStatus.Ready && other.UsesLeft == 2, "Restart resets the state");

                // 4. Placement.
                var scareDef = Definition("bell", InteractiveEffect.Scare, 1); var lureDef = Definition("basket", InteractiveEffect.Lure, 1.2f);
                var biomeDef = Definition("snowman", InteractiveEffect.Scare, 1, 3, 8, new[] { "biome:biomeA" });
                defs.Add(scareDef); defs.Add(lureDef); defs.Add(biomeDef);
                var objectDefs = new List<InteractiveObjectDefinition> { scareDef, lureDef, biomeDef };
                var big = Floor(25); var navigation = new HuntNavigation(big, square, .4f, .3f);
                var os = InteractiveObjectSettings.Default;
                var layout = InteractiveObjectSpawner.Create(big, navigation, null, objectDefs, os, 3);
                Check(layout.Objects.Count >= 2 && layout.Objects.Count <= os.Maximum, $"object count within bounds ({layout.Objects.Count}; {layout.Summary})");
                Check(Mathf.Abs(layout.Count(InteractiveEffect.Scare) - layout.Count(InteractiveEffect.Lure)) <= 1, "scare and lure counts differ by at most one");
                foreach (var o in layout.Objects)
                {
                    foreach (var h in square) Check(Vector2.Distance(o.Position, h) >= os.HoleMargin, "objects keep clear of burrows");
                    foreach (var p2 in layout.Objects) Check(ReferenceEquals(o, p2) || Vector2.Distance(o.Position, p2.Position) >= os.Spacing, "objects keep their spacing");
                    Check(o.Definition != 2, "a biome-only object is never placed on plain floor");
                }
                Check(layout.Usable, "a usable scare and a usable lure exist");
                Check(InteractiveObjectSpawner.Create(big, navigation, null, objectDefs, os, 3).Objects.Count == layout.Objects.Count
                    && InteractiveObjectSpawner.Create(big, navigation, null, objectDefs, os, 3).Objects[0].Position == layout.Objects[0].Position, "same seed, same placement");
                var tiny = new List<InteractiveObjectDefinition> { Definition("s", InteractiveEffect.Scare, .05f), Definition("l", InteractiveEffect.Lure, .05f) }; defs.AddRange(tiny);
                var tinyLayout = InteractiveObjectSpawner.Create(big, navigation, null, tiny, os, 3);
                Check(!tinyLayout.Usable, "objects whose radius cannot reach a route are not usable");
                var blockedNav = new HuntNavigation(big, square, .4f, .3f, new[] { new Vector2(0, 0) });
                foreach (var o in InteractiveObjectSpawner.Create(big, blockedNav, null, objectDefs, os, 3).Objects) Check(Vector2.Distance(o.Position, Vector2.zero) >= os.ObstacleMargin, "objects keep clear of obstacles");
                // Biome patch: its own object inside, with the biome tag.
                var biome = ScriptableObject.CreateInstance<BiomeDefinition>(); biome.id = "biomeA"; biome.hideFlags = HideFlags.HideAndDontSave;
                var patchCells = new List<int>(); for (int cx = -4; cx < 4; cx++) for (int cz = 6; cz < 14; cz++) patchCells.Add(big.Index(new Vector2(cx * .1f + .05f, cz * .1f + .05f)));
                var manual = BiomeLayout.Manual(big, patchCells, 0, new List<BiomeDefinition> { biome });
                var withBiome = InteractiveObjectSpawner.Create(big, navigation, manual, objectDefs, os, 3);
                bool biomeObject = false; foreach (var o in withBiome.Objects) if (o.Definition == 2) { biomeObject = true; Check(manual.BiomeAt(big, o.Position) == 0 && o.FloorTag == "biome:biomeA", "the biome object sits inside the patch with the biome tag"); }
                Check(biomeObject, "a biome patch gets its own object");
                UnityEngine.Object.DestroyImmediate(biome);

                // 5. Gates.
                Check(!InputGate.Ready(true, true, false, true) && InputGate.Ready(true, true, true, false) && InputGate.Ready(false, false, false, true) && !InputGate.Ready(false, true, true, false),
                    "touch-only needs usable objects and ignores the voice word; voice needs the word and ignores objects");
                Check(!InputGate.Ready(true, false, true, true), "objects OFF makes touch-only unstartable");
                Check(TouchInputRouter.WorldTapAllowed(false, false, false, false, false, RoundPhase.Playing, true)
                    && !TouchInputRouter.WorldTapAllowed(false, true, false, false, false, RoundPhase.Playing, true)
                    && !TouchInputRouter.WorldTapAllowed(false, false, false, false, true, RoundPhase.Playing, true)
                    && !TouchInputRouter.WorldTapAllowed(false, false, false, false, false, RoundPhase.Confirming, true), "world taps only during play with no UI/placement/pause");
                Check(TouchInputRouter.ToScreenPoint(new Vector2(10, 30), 500) == new Vector2(10, 470), "IMGUI top-left y is flipped for the camera ray");
                return new { passed = checks.Count, checks = checks.ToArray() };
            }
            finally { foreach (var d in defs) if (d) UnityEngine.Object.DestroyImmediate(d); }
        }
    }
}
