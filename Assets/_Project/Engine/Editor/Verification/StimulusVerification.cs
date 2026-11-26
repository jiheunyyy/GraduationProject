using System;
using System.Collections.Generic;
using ArHunt.Core;
using UnityEditor;
using UnityEngine;

namespace ArHunt.Editor
{
    /// <summary>Stage 4: object scares and lures, step splitting, placement, states, the input gate and the tap gate.</summary>
    public static class StimulusVerification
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
            };

        /// <summary>A 4×4 m floor from (0,0) with a material per cell (null = observed but unknown).</summary>
        static FloorGrid Floor(Func<float, float, FloorMaterial?> material)
        {
            var b = new FloorGridBuilder(.1f);
            for (int z = 0; z < 40; z++)
            for (int x = 0; x < 40; x++)
            {
                var m = material((x + .5f) * .1f, (z + .5f) * .1f);
                for (int v = 0; v < 3; v++)
                    b.Observe(new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f), Color.white, 1, 1, m, 1);
            }
            return b.Freeze(1);
        }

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

        static void Send(
            HuntSimulation sim,
            HuntInputQueue queue,
            HuntInputKind kind,
            Vector2 at,
            float radius = 1,
            float duration = 6,
            Quaternion? facing = null
        )
        {
            queue.Submit(
                new HuntInput(
                    kind,
                    HuntInputSource.Object,
                    at,
                    new PlayerPose(new Vector3(at.x, 1.6f, at.y), facing ?? Quaternion.identity, true),
                    sim.Elapsed,
                    radius,
                    duration
                )
            );
            sim.Tick(0);
        }

        static InteractiveObjectDefinition Definition(
            string id,
            InteractiveEffect effect,
            float radius = 1,
            int uses = 3,
            float cooldown = 8,
            string[] tags = null
        )
        {
            var d = ScriptableObject.CreateInstance<InteractiveObjectDefinition>();
            d.id = id;
            d.effect = effect;
            d.radius = radius;
            d.usesPerRound = uses;
            d.cooldownSeconds = cooldown;
            d.floorTags = tags;
            d.hideFlags = HideFlags.HideAndDontSave;
            return d;
        }

        [MenuItem("AR Hunt/Verify Stimuli and Objects")]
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
                var a = Sim(grid, line, out var qa);
                a.Tick(2); // ~0.3 m along its first route
                int heading = a.Destination;
                Check(heading == 1 || heading == 2, "setup: the mole walks towards hole 2 or 3");
                var facingAlong = Quaternion.LookRotation(heading == 1 ? Vector3.right : Vector3.left);
                Send(a, qa, HuntInputKind.ScareAt, a.Motion.Position, 1, 0, facingAlong);
                Check(a.State == TargetState.Startled && a.ScareCount == 1, "object scare startles like a voice scare");
                Check(
                    a.Destination == 3 - heading,
                    $"object scare underfoot flees from the object (reverses heading), not the way the player faces (hole {a.Destination + 1})"
                );
                var b = Sim(grid, line, out var qb);
                b.Tick(2);
                b.Player = new PlayerPose(
                    new Vector3(b.Motion.Position.x, 1.6f, b.Motion.Position.y),
                    facingAlong,
                    true
                );
                qb.Submit(
                    new HuntInput(
                        HuntInputKind.Stomp,
                        HuntInputSource.Desktop,
                        b.Motion.Position,
                        new PlayerPose(new Vector3(b.Motion.Position.x, 1.6f, b.Motion.Position.y), facingAlong, true),
                        0
                    )
                );
                b.Tick(0);
                Check(
                    b.State == TargetState.Startled && b.Destination == heading,
                    "voice scare underfoot still flees the way the player faces (regression)"
                );
                var far = Sim(grid, line, out var qf);
                far.Tick(2);
                Send(far, qf, HuntInputKind.ScareAt, far.Motion.Position + new Vector2(0, 1.5f), 1);
                Check(
                    far.State == TargetState.Normal && far.LastSoundResult.Contains("거리"),
                    "an object scare outside its own radius is ignored"
                );
                // Same spot, mole not moving: direction is seeded and reproducible.
                var s1 = Sim(grid, line, out var q1, 5);
                var s2 = Sim(grid, line, out var q2, 5);
                Send(s1, q1, HuntInputKind.ScareAt, s1.Motion.Position);
                Send(s2, q2, HuntInputKind.ScareAt, s2.Motion.Position);
                Check(
                    s1.Destination == s2.Destination,
                    "a scare at the exact mole position picks a deterministic escape"
                );

                // 2. Lure: walks to the lure spot itself within the given time; expiry on the way ends the pull mid-route.
                var square = new[]
                {
                    new Vector2(-1.5f, -1.5f),
                    new Vector2(1.5f, -1.5f),
                    new Vector2(1.5f, 1.5f),
                    new Vector2(-1.5f, 1.5f),
                };
                var square2 = new[]
                {
                    new Vector2(.5f, .5f),
                    new Vector2(3.5f, .5f),
                    new Vector2(3.5f, 3.5f),
                    new Vector2(.5f, 3.5f),
                };
                var l = Sim(grid, square, out var ql);
                l.Tick(1);
                Send(l, ql, HuntInputKind.LureAt, new Vector2(1.6f, 1.4f), 5, 6);
                Check(
                    l.LureActive
                        && l.LureTravelling
                        && l.Destination < 0
                        && l.Motion.Moving
                        && (l.Motion.Route[l.Motion.Route.Count - 1] - new Vector2(1.6f, 1.4f)).magnitude < .0001f
                        && l.LureCount == 1
                        && Mathf.Abs(l.LureRemaining - 6) < .0001f,
                    "a lure in range sends the mole to the lure spot itself (no hole as destination)"
                );
                Check(l.LureRemaining == 6, "the lure timer only runs inside Tick (paused game = paused lure)");
                l.Tick(.5f);
                Check(Mathf.Abs(l.LureRemaining - 5.5f) < .0001f, "the lure timer runs with mole time");
                var e = Sim(grid, square, out var qe);
                e.Tick(1);
                Send(e, qe, HuntInputKind.LureAt, new Vector2(1.6f, 1.4f), 5, .1f);
                float before = e.Elapsed;
                e.Tick(.5f);
                Check(
                    !e.LureActive && Mathf.Abs(e.Elapsed - before - .5f) < .0001f,
                    "the lure expires inside the tick at its exact time and the tick loses no time"
                );
                Check(
                    e.LastDecision.Contains("끌기 끝") || e.Destination != 2 || e.LastDecision.Contains("평소"),
                    "after expiry the mole re-chooses a normal destination"
                );
                // Same total time in one tick or many: identical outcome (step splitting is exact).
                var one = Sim(grid, square, out var qo, 9);
                var many = Sim(grid, square, out var qm, 9);
                one.Tick(1);
                many.Tick(1);
                Send(one, qo, HuntInputKind.LureAt, new Vector2(1.6f, 1.4f), 5, .1f);
                Send(many, qm, HuntInputKind.LureAt, new Vector2(1.6f, 1.4f), 5, .1f);
                one.Tick(.5f);
                for (int i = 0; i < 10; i++)
                    many.Tick(.05f);
                Check(
                    (one.Motion.Position - many.Motion.Position).magnitude < .0001f
                        && Mathf.Abs(one.Breath - many.Breath) < .0001f
                        && one.Destination == many.Destination,
                    "one 0.5 s tick equals ten 0.05 s ticks (position, breath, destination)"
                );
                // Exhausted ignores lures; a scare wins over a lure in the same tick and cancels a running lure.
                var x = Sim(grid, square, out var qx);
                x.Tick(40);
                Check(x.State == TargetState.Exhausted, "setup: the mole is out of breath");
                int destination = x.Destination;
                Send(x, qx, HuntInputKind.LureAt, x.Motion.Position, 5, 6);
                Check(
                    !x.LureActive
                        && x.Destination == destination
                        && x.LureCount == 0
                        && x.LastLureResult.StartsWith("끌기 무시"),
                    "a tired (or already surfaced) mole ignores the lure"
                );
                var p = Sim(grid, square, out var qp);
                p.Tick(1);
                qp.Submit(
                    new HuntInput(
                        HuntInputKind.LureAt,
                        HuntInputSource.Object,
                        new Vector2(1.6f, 1.4f),
                        new PlayerPose(Vector3.zero, Quaternion.identity, true),
                        0,
                        5,
                        6
                    )
                );
                qp.Submit(
                    new HuntInput(
                        HuntInputKind.ScareAt,
                        HuntInputSource.Object,
                        p.Motion.Position,
                        new PlayerPose(Vector3.zero, Quaternion.identity, true),
                        0,
                        1,
                        0
                    )
                );
                p.Tick(0);
                Check(
                    p.State == TargetState.Startled && !p.LureActive,
                    "scare and lure in one tick: the scare wins, the lure is dropped"
                );
                var c = Sim(grid, square, out var qc);
                c.Tick(1);
                Send(c, qc, HuntInputKind.LureAt, new Vector2(1.6f, 1.4f), 5, 6);
                Check(c.LureActive, "setup: lure active");
                Send(c, qc, HuntInputKind.ScareAt, c.Motion.Position, 1, 0);
                Check(c.State == TargetState.Startled && !c.LureActive, "a successful scare cancels a running lure");

                // 3. States.
                var def = Definition("bell", InteractiveEffect.Scare, 1, 2, 8);
                defs.Add(def);
                var state = new InteractiveObjectState(def);
                Check(
                    state.Touch(10, .25f)
                        && state.Status == InteractiveObjectStatus.Cooldown
                        && !state.Touch(10.1, .25f),
                    "a touch starts the cooldown; a re-tap inside the window is ignored"
                );
                state.Tick(7.9f);
                Check(state.Status == InteractiveObjectStatus.Cooldown, "still cooling");
                state.Tick(.2f);
                Check(
                    state.Status == InteractiveObjectStatus.Ready && state.UsesLeft == 1,
                    "cooldown ends → Ready, one use left"
                );
                Check(
                    state.Touch(20, .25f) && state.Status == InteractiveObjectStatus.Depleted,
                    "the last use depletes the object"
                );
                var other = new InteractiveObjectState(def);
                other.Block();
                Check(
                    other.Status == InteractiveObjectStatus.Blocked && other.Status != InteractiveObjectStatus.Depleted,
                    "an obstacle blocks an object: Blocked, not Depleted"
                );
                other.Reset();
                Check(other.Status == InteractiveObjectStatus.Ready && other.UsesLeft == 2, "Restart resets the state");
                // Review fix: a touch whose stimulus never reached the round is refunded (use back, cooldown cancelled).
                var dropped = new InteractiveObjectState(def);
                dropped.Touch(30, .25f);
                dropped.Refund();
                Check(
                    dropped.Status == InteractiveObjectStatus.Ready
                        && dropped.UsesLeft == 2
                        && dropped.Uses == 0
                        && dropped.Touch(30.1, .25f),
                    "a refunded touch: Ready, both uses back, no re-tap window, usable at once"
                );
                var lastUse = new InteractiveObjectState(def);
                lastUse.Touch(0, .25f);
                lastUse.Tick(9);
                lastUse.Touch(20, .25f);
                lastUse.Refund();
                Check(
                    lastUse.Status == InteractiveObjectStatus.Ready && lastUse.UsesLeft == 1,
                    "refunding the depleting touch: one use left again, Ready"
                );
                var fresh = new InteractiveObjectState(def);
                fresh.Refund();
                Check(
                    fresh.Status == InteractiveObjectStatus.Ready && fresh.UsesLeft == 2,
                    "a refund with nothing to refund changes nothing"
                );
                var blockedRefund = new InteractiveObjectState(def);
                blockedRefund.Touch(0, .25f);
                blockedRefund.Block();
                blockedRefund.Refund();
                Check(
                    blockedRefund.Status == InteractiveObjectStatus.Blocked && blockedRefund.UsesLeft == 2,
                    "a blocked object gets its use back but stays blocked"
                );

                // 4. Placement.
                var scareDef = Definition("bell", InteractiveEffect.Scare, 1);
                var lureDef = Definition("basket", InteractiveEffect.Lure, 1.2f);
                var biomeDef = Definition("snowman", InteractiveEffect.Scare, 1, 3, 8, new[] { "biome:biomeA" });
                defs.Add(scareDef);
                defs.Add(lureDef);
                defs.Add(biomeDef);
                var objectDefs = new List<InteractiveObjectDefinition> { scareDef, lureDef, biomeDef };
                var big = Floor(25);
                var navigation = new HuntNavigation(big, square, .4f, .3f);
                var os = InteractiveObjectSettings.Default;
                var layout = InteractiveObjectSpawner.Create(big, navigation, null, objectDefs, os, 3);
                Check(
                    layout.Objects.Count >= 2 && layout.Objects.Count <= os.Maximum,
                    $"object count within bounds ({layout.Objects.Count}; {layout.Summary})"
                );
                Check(
                    Mathf.Abs(layout.Count(InteractiveEffect.Scare) - layout.Count(InteractiveEffect.Lure)) <= 1,
                    "scare and lure counts differ by at most one"
                );
                foreach (var o in layout.Objects)
                {
                    foreach (var h in square)
                        Check(Vector2.Distance(o.Position, h) >= os.HoleMargin, "objects keep clear of burrows");
                    foreach (var p2 in layout.Objects)
                        Check(
                            ReferenceEquals(o, p2) || Vector2.Distance(o.Position, p2.Position) >= os.Spacing,
                            "objects keep their spacing"
                        );
                    Check(o.Definition != 2, "a biome-only object is never placed on plain floor");
                }
                Check(layout.Usable, "a usable scare and a usable lure exist");
                Check(
                    InteractiveObjectSpawner.Create(big, navigation, null, objectDefs, os, 3).Objects.Count
                        == layout.Objects.Count
                        && InteractiveObjectSpawner.Create(big, navigation, null, objectDefs, os, 3).Objects[0].Position
                            == layout.Objects[0].Position,
                    "same seed, same placement"
                );
                var tiny = new List<InteractiveObjectDefinition>
                {
                    Definition("s", InteractiveEffect.Scare, .05f),
                    Definition("l", InteractiveEffect.Lure, .05f),
                };
                defs.AddRange(tiny);
                var tinyLayout = InteractiveObjectSpawner.Create(big, navigation, null, tiny, os, 3);
                Check(!tinyLayout.Usable, "objects whose radius cannot reach a route are not usable");
                var blockedNav = new HuntNavigation(big, square, .4f, .3f, new[] { new Vector2(0, 0) });
                foreach (var o in InteractiveObjectSpawner.Create(big, blockedNav, null, objectDefs, os, 3).Objects)
                    Check(
                        Vector2.Distance(o.Position, Vector2.zero) >= os.ObstacleMargin,
                        "objects keep clear of obstacles"
                    );
                // Biome patch: its own object inside, with the biome tag.
                var biome = ScriptableObject.CreateInstance<BiomeDefinition>();
                biome.id = "biomeA";
                biome.hideFlags = HideFlags.HideAndDontSave;
                var patchCells = new List<int>();
                for (int cx = -4; cx < 4; cx++)
                for (int cz = 6; cz < 14; cz++)
                    patchCells.Add(big.Index(new Vector2(cx * .1f + .05f, cz * .1f + .05f)));
                var manual = BiomeLayout.Manual(big, patchCells, 0, new List<BiomeDefinition> { biome });
                var withBiome = InteractiveObjectSpawner.Create(big, navigation, manual, objectDefs, os, 3);
                bool biomeObject = false;
                foreach (var o in withBiome.Objects)
                    if (o.Definition == 2)
                    {
                        biomeObject = true;
                        Check(
                            manual.BiomeAt(big, o.Position) == 0 && o.FloorTag == "biome:biomeA",
                            "the biome object sits inside the patch with the biome tag"
                        );
                    }
                Check(biomeObject, "a biome patch gets its own object");
                // Only a lure lives on the biome: the patch still gets it even though the scare kind is tried first.
                var biomeLure = Definition("frog", InteractiveEffect.Lure, 1.2f, 3, 8, new[] { "biome:biomeA" });
                defs.Add(biomeLure);
                var lureOnly = InteractiveObjectSpawner.Create(
                    big,
                    navigation,
                    manual,
                    new List<InteractiveObjectDefinition> { scareDef, lureDef, biomeLure },
                    os,
                    3
                );
                bool frog = false;
                foreach (var o in lureOnly.Objects)
                    if (o.Definition == 2)
                        frog = true;
                Check(frog, $"a biome whose only object kind is a lure still gets it ({lureOnly.Summary})");
                // A patch that follows the route (every cell within 0.2 m of it) still gets an object: patch cells are ranked, not excluded.
                var routePatch = new List<int>();
                for (int cx = 6; cx < 12; cx++)
                for (int cz = -2; cz < 1; cz++)
                    routePatch.Add(big.Index(new Vector2(cx * .1f + .05f, cz * .1f + .05f)));
                var alongRoute = InteractiveObjectSpawner.Create(
                    big,
                    new HuntNavigation(
                        big,
                        new[] { new Vector2(-1.5f, -.05f), new Vector2(1.5f, -.05f), new Vector2(0, 1.5f) },
                        .4f,
                        .3f
                    ),
                    BiomeLayout.Manual(big, routePatch, 0, new List<BiomeDefinition> { biome }),
                    objectDefs,
                    os,
                    3
                );
                bool onRoutePatch = false;
                foreach (var o in alongRoute.Objects)
                    if (o.FloorTag == "biome:biomeA")
                        onRoutePatch = true;
                Check(onRoutePatch, $"a patch lying on the route still gets its object ({alongRoute.Summary})");
                UnityEngine.Object.DestroyImmediate(biome);

                // 4b. Review fixes: the cap and the kind balance hold when each kind has its own floor; unknown floor gets nothing.
                var split = Floor((x, z) => z >= 2.5f ? FloorMaterial.Grass : FloorMaterial.Stone);
                var splitHoles = new[] { new Vector2(.5f, .5f), new Vector2(3.5f, .5f), new Vector2(.5f, 1.5f) };
                var stoneScare = Definition("stone-bell", InteractiveEffect.Scare, 1, 3, 8, new[] { "real:Stone" });
                var grassLure = Definition("grass-basket", InteractiveEffect.Lure, 1.2f, 3, 8, new[] { "real:Grass" });
                defs.Add(stoneScare);
                defs.Add(grassLure);
                var splitDefs = new List<InteractiveObjectDefinition> { stoneScare, grassLure };
                for (int seed = 0; seed < 10; seed++)
                {
                    var sl = InteractiveObjectSpawner.Create(
                        split,
                        new HuntNavigation(split, splitHoles, .4f, .3f),
                        null,
                        splitDefs,
                        os,
                        seed
                    );
                    int sc = sl.Count(InteractiveEffect.Scare),
                        lu = sl.Count(InteractiveEffect.Lure);
                    Check(
                        sl.Objects.Count <= os.Maximum,
                        $"seed {seed}: the cap holds with per-kind floors ({sl.Summary})"
                    );
                    Check(
                        sc > 0 && lu > 0 && (Mathf.Abs(sc - lu) <= 1 || sl.Summary.Contains("out of room")),
                        $"seed {seed}: both kinds placed; imbalance only when one kind ran out of room ({sl.Summary})"
                    );
                    // Same floors with a burrow on the grass: both kinds have normal room, so the counts stay within one.
                    var both = InteractiveObjectSpawner.Create(
                        split,
                        new HuntNavigation(
                            split,
                            new[] { new Vector2(.5f, .5f), new Vector2(3.5f, .5f), new Vector2(.5f, 3.5f) },
                            .4f,
                            .3f
                        ),
                        null,
                        splitDefs,
                        os,
                        seed
                    );
                    int bs = both.Count(InteractiveEffect.Scare),
                        bl = both.Count(InteractiveEffect.Lure);
                    Check(
                        both.Objects.Count <= os.Maximum
                            && Mathf.Abs(bs - bl) <= 1
                            && !both.Summary.Contains("out of room"),
                        $"seed {seed}: with room for both kinds the counts differ by at most one ({both.Summary})"
                    );
                    Check(
                        sl.Summary.Contains($"scare={sc} lure={lu}"),
                        $"seed {seed}: the summary counters equal the real counts"
                    );
                }
                var unknown = Floor((x, z) => null);
                Check(
                    unknown.UnknownCount == unknown.PlayableCellCount && unknown.PlayableCellCount == 1600,
                    "setup: 1600 observed cells without a material verdict"
                );
                var unknownLayout = InteractiveObjectSpawner.Create(
                    unknown,
                    new HuntNavigation(unknown, square2, .4f, .3f),
                    null,
                    objectDefs,
                    os,
                    3
                );
                Check(unknownLayout.Objects.Count == 0 && !unknownLayout.Usable, "unknown floor gets no objects");
                Check(
                    layout.UsableWhere(null) == layout.Usable && !layout.UsableWhere(i => false),
                    "UsableWhere honours the activity filter"
                );
                Check(
                    withBiome.UsableWhere(i => withBiome.Objects[i].FloorTag.StartsWith("real:"))
                        == withBiome.UsableWhere(i => withBiome.Objects[i].Definition != 2),
                    "biome objects off (biomes disabled) leaves the plain-floor objects to decide usability"
                );
                // CSV names: two recordings in the same second get different files.
                string dir = System.IO.Path.Combine(Application.temporaryCachePath, "diag-test");
                System.IO.Directory.CreateDirectory(dir);
                var stamp = new DateTime(2026, 10, 25, 12, 34, 56);
                string first = DiagnosticsLog.UniquePath(dir, stamp);
                System.IO.File.WriteAllText(first, "x");
                string second = DiagnosticsLog.UniquePath(dir, stamp);
                Check(
                    first.EndsWith("lighting-20261025-123456.csv") && second.EndsWith("lighting-20261025-123456-2.csv"),
                    "a second recording in the same second gets a -2 file"
                );
                System.IO.Directory.Delete(dir, true);
                // Review 2: the animation clock restarts after a round reset; the sound pool never moves a playing source.
                var clockDef = Definition("clock", InteractiveEffect.Scare, 1, 0, 8);
                defs.Add(clockDef);
                var clockState = new InteractiveObjectState(clockDef);
                var clock = new ObjectAnimationClock();
                clock.Update(clockState.Uses, .1f);
                clockState.Touch(1, .25f);
                Check(
                    clock.Update(clockState.Uses, .1f) == 0
                        && Mathf.Abs(clock.Update(clockState.Uses, .3f) - .3f) < .0001f,
                    "first use starts the animation clock at 0 and it then counts gameplay time"
                );
                clockState.Reset();
                clock.Reset();
                clock.Update(clockState.Uses, .1f);
                clockState.Touch(2, .25f);
                Check(clock.Update(clockState.Uses, .1f) == 0, "use → reset → use: the second use starts at 0 again");
                var noReset = new ObjectAnimationClock();
                var st2 = new InteractiveObjectState(clockDef);
                st2.Touch(1, .25f);
                noReset.Update(st2.Uses, 0);
                st2.Reset();
                noReset.Update(st2.Uses, .1f);
                st2.Touch(2, .25f);
                Check(
                    noReset.Update(st2.Uses, .1f) == 0,
                    "even without an explicit reset, Uses dropping to 0 re-arms the clock"
                );
                st2.Reset();
                Check(st2.Touch(2.01, .25f), "round reset clears the previous round's retap lock");
                var food = new ObjectFoodVisibility();
                Check(!food.Update(0, 100, false, 3), "unused objects show no food");
                Check(
                    food.Update(1, 0, false, 3) && !food.Update(1, 3, false, 3),
                    "unaccepted lure food expires after the short drop"
                );
                Check(
                    food.Update(2, 10, true, 3) && food.Update(2, 23, true, 3),
                    "food survives long travel and dwelling beyond cooldown"
                );
                Check(!food.Update(2, 23, false, 3), "food disappears when dwelling finishes or the lure is cancelled");
                Check(
                    food.Update(3, 0, true, 3) && !food.Update(3, .1f, false, 3) && !food.Update(3, .2f, false, 3),
                    "early cancellation cannot redisplay food during the fallback window"
                );
                food.Reset();
                Check(
                    !food.Update(0, 100, false, 3) && food.Update(1, 0, true, 3),
                    "round reset clears food state for the next use"
                );
                var playing = new List<bool>();
                var starts = new List<double>();
                for (int i = 0; i < AudioOutput.ObjectSourceCount; i++)
                {
                    playing.Add(false);
                    starts.Add(double.NegativeInfinity);
                }
                var picks = new List<int>();
                for (int n = 0; n < AudioOutput.ObjectSourceCount + 3; n++)
                {
                    int pick = AudioOutput.ChooseObjectSource(playing, starts);
                    picks.Add(pick);
                    playing[pick] = true;
                    starts[pick] = n;
                }
                bool freeFirst = true;
                for (int i = 0; i < AudioOutput.ObjectSourceCount; i++)
                    if (picks[i] != i)
                        freeFirst = false;
                Check(freeFirst, "free sources are taken first");
                Check(
                    picks[AudioOutput.ObjectSourceCount] == 0
                        && picks[AudioOutput.ObjectSourceCount + 1] == 1
                        && picks[AudioOutput.ObjectSourceCount + 2] == 2,
                    "with every source busy the one that started earliest is reused (stopped first), nine overlapping sounds"
                );
                playing[3] = false;
                Check(
                    AudioOutput.ChooseObjectSource(playing, starts) == 3,
                    "a source that finished is preferred over cutting a playing one"
                );
                // Review 3: a patch whose cells the object's radius cannot reach the route from gets no object at all.
                var plainFloor = Floor((x, z) => FloorMaterial.Stone);
                var farPatch = new List<int>();
                for (int cx = 10; cx < 20; cx++)
                for (int cz = 10; cz < 20; cz++)
                    farPatch.Add(plainFloor.Index(new Vector2(cx * .1f + .05f, cz * .1f + .05f)));
                var farBiome = ScriptableObject.CreateInstance<BiomeDefinition>();
                farBiome.id = "biomeA";
                farBiome.hideFlags = HideFlags.HideAndDontSave;
                var tinyReach = Definition("tiny", InteractiveEffect.Scare, .1f, 3, 8, new[] { "biome:biomeA" });
                defs.Add(tinyReach);
                var farLayout = InteractiveObjectSpawner.Create(
                    plainFloor,
                    new HuntNavigation(plainFloor, new[] { new Vector2(.5f, .5f), new Vector2(3.5f, .5f) }, .4f, .3f),
                    BiomeLayout.Manual(plainFloor, farPatch, 0, new List<BiomeDefinition> { farBiome }),
                    new List<InteractiveObjectDefinition> { tinyReach },
                    os,
                    0
                );
                Check(
                    farLayout.Objects.Count == 0 && !farLayout.Usable,
                    $"a patch out of the object's reach gets nothing ({farLayout.Summary})"
                );
                UnityEngine.Object.DestroyImmediate(farBiome);

                // 6. Movement boundaries (review a): both sides of a grid line, duplicate waypoints, a bent route in negative
                // coordinates, and lure expiry coinciding with exhaustion and a grid line — one tick always equals many.
                var justBefore = new RouteMotion(new Vector2(.0999f, .05f));
                justBefore.Follow(new[] { new Vector2(3, .05f) });
                var justAfter = new RouteMotion(new Vector2(.1001f, .05f));
                justAfter.Follow(new[] { new Vector2(3, .05f) });
                Check(
                    Mathf.Abs(justBefore.DistanceToCellBoundary(.1f) - .0001f) < .00002f
                        && Mathf.Abs(justAfter.DistanceToCellBoundary(.1f) - .0999f) < .00002f,
                    "just before a grid line the line itself is next; just after it the following line is"
                );
                var duplicates = new RouteMotion(Vector2.zero);
                duplicates.Follow(new[] { new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(2, 0) });
                duplicates.Tick(1.5f, 1);
                Check(
                    Mathf.Abs(duplicates.Position.x - 1.5f) < .0001f
                        && duplicates.Waypoint == 3
                        && Mathf.Abs(duplicates.RemainingDistance - .5f) < .0001f,
                    "duplicate waypoints are passed in one tick without losing distance"
                );
                var onDuplicate = new RouteMotion(new Vector2(1, 0));
                onDuplicate.Follow(new[] { new Vector2(1, 0), new Vector2(2, 0) });
                Check(
                    onDuplicate.Heading == Vector2.zero
                        && float.IsPositiveInfinity(onDuplicate.DistanceToCellBoundary(.1f)),
                    "a zero-length first segment has no heading and no boundary"
                );
                // The simulation itself steps past a duplicate first waypoint: it advances, time and breath are accounted, nothing stalls.
                var dup = Sim(grid, line, out var qdup, 1);
                var dupTarget = dup.Navigation.Holes[dup.Destination];
                dup.Motion.Follow(new[] { dup.Motion.Position, dup.Motion.Position, dupTarget });
                float dupBreath = dup.Breath;
                dup.Tick(1);
                Check(
                    Mathf.Abs(dup.Motion.Travelled - .15f) < .0005f
                        && Mathf.Abs(dup.Elapsed - 1) < .0001f
                        && Mathf.Abs(dupBreath - dup.Breath - 1f / 40) < .0005f
                        && dup.Motion.Waypoint >= 2,
                    $"a duplicate first waypoint is stepped past: 0.15 m in 1 s, breath down by 1/40 ({dup.Motion.Travelled:F3} m, waypoint {dup.Motion.Waypoint})"
                );
                // Four holes: the trap is the far corner; both non-trap straight lines carry obstacles, so whichever hole the
                // mole picks first, its route bends (it takes the right-hand one: (-2,-2) → (0.05,-1.35) → (2,-2)). Bands by x:
                // slow on the left (x < -1), fast on the right (x > 1). The scales actually sampled are recorded.
                var usedScales = new HashSet<float>();
                Func<Vector2, float> bandY = p =>
                {
                    float sc =
                        p.x < -1 ? .5f
                        : p.x > 1 ? 1.3f
                        : 1;
                    usedScales.Add(sc);
                    return sc;
                };
                var bentHoles = new[]
                {
                    new Vector2(-2, -2),
                    new Vector2(2.2f, 2.2f),
                    new Vector2(-.5f, .5f),
                    new Vector2(2, -2),
                };
                var bentNav = new HuntNavigation(
                    grid,
                    bentHoles,
                    .4f,
                    .3f,
                    new[]
                    {
                        new Vector2(-1.25f, -.75f),
                        new Vector2(-1.55f, -1.25f),
                        new Vector2(-.95f, -.25f),
                        new Vector2(0, -2),
                        new Vector2(0, -1.7f),
                        new Vector2(0, -2.3f),
                    }
                );
                var bentOne = new HuntSimulation(bentNav, Rules(), new HuntInputQueue(), 0, 4) { SpeedScale = bandY };
                Check(
                    bentOne.Destination == 3 && bentOne.TrapHole == 1,
                    $"setup: the mole heads for the right-hand hole, the trap is the far corner (dest {bentOne.Destination + 1}, trap {bentOne.TrapHole + 1})"
                );
                var bentRoute = new List<Vector2>(bentOne.Motion.Route);
                float turn = 0;
                for (int i = 2; i < bentRoute.Count; i++)
                    turn += Vector2.Angle(bentRoute[i - 1] - bentRoute[i - 2], bentRoute[i] - bentRoute[i - 1]);
                bool crossesObstacle = false;
                foreach (var o in bentNav.Obstacles)
                    for (int i = 1; i < bentRoute.Count; i++)
                        if (HuntNavigation.DistanceToSegment(o, bentRoute[i - 1], bentRoute[i]) < .3f)
                            crossesObstacle = true;
                Check(
                    bentRoute.Count >= 3 && turn > 30 && !crossesObstacle,
                    $"setup: the route bends around the obstacles ({bentRoute.Count} points, {turn:F0}° of turning)"
                );
                var bentMany = new HuntSimulation(bentNav, Rules(), new HuntInputQueue(), 0, 4) { SpeedScale = bandY };
                usedScales.Clear();
                bentOne.Tick(40);
                Check(
                    usedScales.Contains(.5f) && usedScales.Contains(1.3f) && usedScales.Contains(1f),
                    $"both speed bands and the plain floor were sampled while walking it ({string.Join(",", usedScales)})"
                );
                Check(
                    bentOne.CurrentHole == 3 || bentOne.Motion.Position.x > 1,
                    "the mole reached the fast band on the right within 40 s"
                );
                for (int i = 0; i < 400; i++)
                    bentMany.Tick(.1f);
                Check(
                    (bentOne.Motion.Position - bentMany.Motion.Position).magnitude < .0001f
                        && Mathf.Abs(bentOne.Breath - bentMany.Breath) < .0001f
                        && bentOne.Destination == bentMany.Destination
                        && bentOne.CurrentHole == bentMany.CurrentHole,
                    $"the bent route with two speed bands: one 40 s tick equals 400 ticks ({bentOne.Motion.Travelled:F2} m)"
                );
                // Lure give-up (still on the way) exactly when the breath runs out: both happen, in that tick, with no time lost.
                // Line layout, 25 s in: the mole is on the x axis at breath 0.375 (5 s left); the spot 1.5 m to the side takes 10 s.
                var co = Sim(grid, line, out var qco, 7);
                co.Tick(25);
                float untilTired = (co.Breath - Rules().Threshold) * Rules().BreathSeconds;
                Vector2 coSpot = co.Motion.Position + new Vector2(0, 1.5f);
                Send(co, qco, HuntInputKind.LureAt, coSpot, 5, untilTired);
                Check(
                    co.LureTravelling && Mathf.Abs(co.LureRemaining - untilTired) < .0001f && untilTired > 1,
                    "setup: lure lasts exactly until the breath threshold"
                );
                float t0 = co.Elapsed;
                co.Tick(untilTired + 1);
                Check(
                    co.State == TargetState.Exhausted
                        && !co.LureActive
                        && Mathf.Abs(co.Elapsed - t0 - (untilTired + 1)) < .001f,
                    "lure expiry and exhaustion in the same instant: tired, lure gone, time intact"
                );
                var coMany = Sim(grid, line, out var qcm, 7);
                coMany.Tick(25);
                Send(coMany, qcm, HuntInputKind.LureAt, coSpot, 5, untilTired);
                for (int i = 0; i < 100; i++)
                    coMany.Tick((untilTired + 1) / 100);
                Check(
                    coMany.State == co.State
                        && (coMany.Motion.Position - co.Motion.Position).magnitude < .001f
                        && coMany.Destination == co.Destination,
                    "the same coincidence split into 100 ticks ends in the same place and state"
                );
                // Lure expiry landing on a grid line (straight route from the origin: lines every 0.1 m, 2 s at 0.15 m/s puts it on x = 0.3).
                var gl = Sim(grid, line, out var qgl, 2);
                var glMany = Sim(grid, line, out var qglm, 2);
                Send(gl, qgl, HuntInputKind.LureAt, gl.Motion.Position + new Vector2(.5f, 0), 5, 2);
                Send(glMany, qglm, HuntInputKind.LureAt, glMany.Motion.Position + new Vector2(.5f, 0), 5, 2);
                gl.Tick(3);
                for (int i = 0; i < 30; i++)
                    glMany.Tick(.1f);
                Check(
                    !gl.LureActive
                        && (gl.Motion.Position - glMany.Motion.Position).magnitude < .0001f
                        && Mathf.Abs(gl.Elapsed - glMany.Elapsed) < .0001f,
                    "lure expiry on a grid line: one tick equals thirty"
                );
                // 5. Gates.
                Check(
                    TouchInputRouter.WorldTapAllowed(false, false, false, false, false, RoundPhase.Playing, true)
                        && !TouchInputRouter.WorldTapAllowed(false, true, false, false, false, RoundPhase.Playing, true)
                        && !TouchInputRouter.WorldTapAllowed(false, false, false, false, true, RoundPhase.Playing, true)
                        && !TouchInputRouter.WorldTapAllowed(
                            false,
                            false,
                            false,
                            false,
                            false,
                            RoundPhase.Confirming,
                            true
                        ),
                    "world taps only during play with no UI/placement/pause"
                );
                Check(
                    TouchInputRouter.ToScreenPoint(new Vector2(10, 30), 500) == new Vector2(10, 470),
                    "IMGUI top-left y is flipped for the camera ray"
                );
                return new { passed = checks.Count, checks = checks.ToArray() };
            }
            finally
            {
                foreach (var d in defs)
                    if (d)
                        UnityEngine.Object.DestroyImmediate(d);
            }
        }
    }
}
