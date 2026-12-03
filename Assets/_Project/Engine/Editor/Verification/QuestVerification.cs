using System;
using System.Collections.Generic;
using System.Linq;
using ArHunt.Core;
using UnityEditor;
using UnityEngine;

namespace ArHunt.Editor
{
    /// <summary>Expansion stage 5: quest selection, judgement pairs (works / does not), biome visits by segment, the score.</summary>
    public static class QuestVerification
    {
        static QuestDatabase Database =>
            VerificationScope.Settings.questDatabase;

        static Quest TestQuest(QuestKind kind, string[] ids = null, IEnumerable<BiomeDefinition> definitions = null) =>
            new Quest(kind, ids, definitions, Database.quests.First(q => q.condition == kind));

        static QuestSet Select(QuestCapabilities c, int seed, int count = -1) =>
            QuestSet.Select(c, seed, count, Database);

        static RoundScore Compute(QuestSet set, RoundEventLog events, bool won, int limit = 3) =>
            RoundScore.Compute(set, events, won, Database);

        static List<string> checks;
        static BiomeDefinition[] Definitions =>
            VerificationScope.Settings.biomeDefinitions;

        static void Check(bool value, string label)
        {
            if (!value)
                throw new Exception("FAILED: " + label);
            checks.Add(label);
        }

        static RoundEventLog Log(params (RoundEventKind kind, RoundEventSource source, int id, string detail)[] events)
        {
            var log = new RoundEventLog("t");
            float t = 0;
            foreach (var e in events)
                log.Record(t += 1, e.kind, e.source, e.id, Vector2.zero, e.detail);
            return log;
        }

        static QuestProgress Judge(QuestKind kind, RoundEventLog log, bool captured, string[] biomes = null) =>
            QuestJudge.Evaluate(TestQuest(kind, biomes, Definitions), log, captured);

        [MenuItem("AR Hunt/Verify Quests")]
        public static void FromMenu() => Debug.Log(Run());

        public static object Run()
        {
            checks = new List<string>();
            var empty = Log();
            // 1. Twelve pairs: each quest in a state that counts and one that does not.
            Check(Judge(QuestKind.PerfectHunt, empty, true).Achieved, "완벽한 사냥: no light, captured → achieved");
            Check(
                !Judge(QuestKind.PerfectHunt, empty, false).Achieved
                    && Judge(QuestKind.PerfectHunt, empty, false).ConditionMet,
                "완벽한 사냥: no light but no capture → not yet (condition met)"
            );
            var lit = Log((RoundEventKind.FlashUsed, RoundEventSource.Light, -1, "miss"));
            Check(
                !Judge(QuestKind.PerfectHunt, lit, true).Achieved && Judge(QuestKind.PerfectHunt, lit, true).Failed,
                "완벽한 사냥: a light used → failed even with the capture"
            );
            var objectScare = Log((RoundEventKind.ScareAccepted, RoundEventSource.Object, -1, "hole:1"));
            Check(
                Judge(QuestKind.CleverHunter, objectScare, true).Achieved,
                "똑똑한 사냥꾼: an object scare applied, captured → achieved"
            );
            var voiceOnly = Log(
                (RoundEventKind.ScareAccepted, RoundEventSource.Voice, -1, ""),
                (RoundEventKind.ScareIgnored, RoundEventSource.Object, -1, "distance")
            );
            Check(
                !Judge(QuestKind.CleverHunter, voiceOnly, true).Achieved,
                "똑똑한 사냥꾼: voice scares and an out-of-range object touch do not count"
            );
            Check(
                !Judge(QuestKind.CleverHunter, objectScare, false).Achieved,
                "똑똑한 사냥꾼: without the capture nothing is paid"
            );
            var three = Log(
                (RoundEventKind.ScareAccepted, RoundEventSource.Voice, -1, ""),
                (RoundEventKind.ScareIgnored, RoundEventSource.Object, -1, "distance"),
                (RoundEventKind.LureAccepted, RoundEventSource.Object, -1, ""),
                (RoundEventKind.ScareIgnored, RoundEventSource.Voice, -1, "startled"),
                (RoundEventKind.FlashUsed, RoundEventSource.Light, -1, "hit"),
                (RoundEventKind.SensorEntered, RoundEventSource.System, 100, "")
            );
            Check(
                Judge(QuestKind.CarefulDrive, three, true).Achieved && three.StimulusCount() == 3,
                "신중한 몰이: 3 stimuli (startled rejection, light, sensor not counted), captured → achieved"
            );
            var four = Log(
                (RoundEventKind.ScareAccepted, RoundEventSource.Voice, -1, ""),
                (RoundEventKind.ScareAccepted, RoundEventSource.Voice, -1, ""),
                (RoundEventKind.ScareIgnored, RoundEventSource.Voice, -1, "distance"),
                (RoundEventKind.LureIgnored, RoundEventSource.Object, -1, "distance")
            );
            Check(
                !Judge(QuestKind.CarefulDrive, four, true).Achieved && Judge(QuestKind.CarefulDrive, four, true).Failed,
                "신중한 몰이: 4 stimuli (out-of-range ones included) → failed"
            );
            var visits = Log(
                (RoundEventKind.BiomeEntered, RoundEventSource.System, -1, "swamp"),
                (RoundEventKind.BiomeEntered, RoundEventSource.System, -1, "snow"),
                (RoundEventKind.BiomeEntered, RoundEventSource.System, -1, "swamp")
            );
            Check(
                Judge(QuestKind.AllAsPlanned, visits, false, new[] { "snow", "swamp" }).Achieved,
                "모든 건 계획대로: both kinds entered (order free, repeats ignored), no capture needed → achieved"
            );
            Check(
                !Judge(QuestKind.AllAsPlanned, visits, true, new[] { "snow", "swamp", "leaves" }).Achieved
                    && Judge(QuestKind.AllAsPlanned, visits, true, new[] { "snow", "swamp", "leaves" })
                        .Detail.Contains("☐ 낙엽"),
                "모든 건 계획대로: a missing kind → not achieved, the detail shows which in Korean"
            );
            var areas = Judge(QuestKind.AllAsPlanned, visits, true, new[] { "snow", "swamp", "leaves" }).Visited;
            Check(
                areas.Length == 3 && areas[0] && areas[1] && !areas[2]
                    && Judge(QuestKind.CarefulDrive, visits, true).Visited == null,
                "모든 건 계획대로: the progress says area by area what was entered, for a screen to word"
            );
            Check(
                QuestCatalog.BiomeNames(new[] { "snow", "flower", "swamp", "leaves" }, Definitions)
                    == "눈밭, 꽃밭, 늪, 낙엽",
                "all quest biome labels are Korean while saved IDs remain stable"
            );
            var rerouted = Log(
                (RoundEventKind.ObstacleRegistered, RoundEventSource.Obstacle, 0, ""),
                (RoundEventKind.RouteChanged, RoundEventSource.Obstacle, 0, "route")
            );
            Check(
                Judge(QuestKind.MyWay, rerouted, false).Achieved,
                "길은 내가 정한다: an obstacle changed the route → achieved at once"
            );
            var registeredOnly = Log(
                (RoundEventKind.ObstacleRegistered, RoundEventSource.Obstacle, 0, ""),
                (RoundEventKind.ScareAccepted, RoundEventSource.Obstacle, -1, ""),
                (RoundEventKind.ObstacleRemoved, RoundEventSource.Obstacle, 0, ""),
                (RoundEventKind.SensorPlaced, RoundEventSource.System, 100, "")
            );
            Check(
                !Judge(QuestKind.MyWay, registeredOnly, true).Achieved,
                "길은 내가 정한다: registration, its scare, a release or a sensor alone do not count"
            );
            var sensed = Log(
                (RoundEventKind.SensorPlaced, RoundEventSource.System, 100, "outside"),
                (RoundEventKind.SensorEntered, RoundEventSource.System, 100, ""),
                (RoundEventKind.SensorEntered, RoundEventSource.System, 101, ""),
                (RoundEventKind.SensorRemoved, RoundEventSource.System, 100, "")
            );
            Check(
                Judge(QuestKind.TrustedMyGut, sensed, false).Achieved
                    && Judge(QuestKind.TrustedMyGut, sensed, false).Points == 100,
                "내 감을 믿었지: a detection → achieved once, kept after the release, two sensors still 100"
            );
            var placedOnly = Log((RoundEventKind.SensorPlaced, RoundEventSource.System, 100, "inside"));
            Check(
                !Judge(QuestKind.TrustedMyGut, placedOnly, true).Achieved,
                "내 감을 믿었지: placing (even over the mole) is not a detection"
            );

            // 2. Score: 500 + quests, paid once; failure keeps the immediate ones.
            var set = new QuestSet(new[] { TestQuest(QuestKind.PerfectHunt), TestQuest(QuestKind.MyWay) }, 1);
            var won = Compute(set, rerouted, true);
            var lost = Compute(set, rerouted, false);
            Check(won.Total == 700 && won.Capture == 500, "won with both quests: 700");
            Check(
                lost.Total == 100 && lost.Capture == 0 && lost.Quests[1].Achieved && !lost.Quests[0].Achieved,
                "lost: the immediate quest's 100 stays, capture and capture-quests pay nothing"
            );
            Check(
                Compute(set, rerouted, true).Total == 700 && Compute(set, rerouted, true).Total == 700,
                "computing twice from the same log gives the same total (no double pay)"
            );
            Check(Compute(null, rerouted, true).Total == 500, "no quests: capture only");

            // 3. Selection: capabilities decide the pool, seeds reproduce, three distinct quests, biome ids from the field.
            var full = new QuestCapabilities
            {
                ObjectsUsable = true,
                ObstaclesAllowed = true,
                SensorsAllowed = true,
                BiomeIds = new[] { "snow", "swamp", "leaves" },
            };
            var a = Select(full, 5);
            var b = Select(full, 5);
            Check(
                a.Quests.Length == 3
                    && a.Quests[2].Kind != a.Quests[0].Kind
                    && a.Quests[2].Kind != a.Quests[1].Kind
                    && a.Quests[2].Kind == b.Quests[2].Kind
                    && a.Quests[0].Kind != a.Quests[1].Kind
                    && a.Quests[0].Kind == b.Quests[0].Kind
                    && a.Quests[1].Kind == b.Quests[1].Kind,
                "three distinct quests, reproducible per seed"
            );
            bool sawSensor = false,
                sawClever = false,
                sawBiome = false;
            for (int seed = 0; seed < 40; seed++)
            {
                var q = Select(full, seed);
                if (q.Has(QuestKind.TrustedMyGut))
                    sawSensor = true;
                if (q.Has(QuestKind.CleverHunter))
                    sawClever = true;
                if (q.Has(QuestKind.AllAsPlanned))
                    sawBiome = true;
            }
            Check(sawSensor && sawClever && sawBiome, "every kind can be selected when the field allows it");
            var none = new QuestCapabilities
            {
                ObjectsUsable = false,
                ObstaclesAllowed = false,
                SensorsAllowed = false,
                BiomeIds = Array.Empty<string>(),
            };
            for (int seed = 0; seed < 20; seed++)
            {
                var q = Select(none, seed);
                Check(
                    !q.Has(QuestKind.TrustedMyGut)
                        && !q.Has(QuestKind.CleverHunter)
                        && !q.Has(QuestKind.AllAsPlanned)
                        && !q.Has(QuestKind.MyWay)
                        && q.Quests.Length == 2,
                    "with nothing available only the two always-possible quests remain"
                );
            }
            for (int seed = 0; seed < 40; seed++)
                foreach (var q in Select(full, seed).Quests)
                    if (q.Kind == QuestKind.AllAsPlanned)
                        Check(
                            q.BiomeIds.Length >= 1 && q.BiomeIds.Length <= 3,
                            "the biome quest names 1‥3 of the field's kinds"
                        );

            // 4. Biome visits by segment: a big tick through a patch counts, a bent route is checked piece by piece, repeats add nothing, sync is silent.
            var b2 = new FloorGridBuilder(.1f);
            for (int z = 0; z < 30; z++)
            for (int x = 0; x < 30; x++)
            for (int v = 0; v < 3; v++)
                b2.Observe(new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f), Color.white, 1, 1, FloorMaterial.Stone, 1);
            var grid = b2.Freeze(1);
            var swamp = ScriptableObject.CreateInstance<BiomeDefinition>();
            swamp.id = "swamp";
            swamp.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var cells = new List<int>();
                for (int cx = 10; cx < 15; cx++)
                for (int cz = 10; cz < 15; cz++)
                    cells.Add(grid.Index(new Vector2(cx * .1f + .05f, cz * .1f + .05f)));
                var layout = BiomeLayout.Manual(grid, cells, 0, new List<BiomeDefinition> { swamp });
                var log = new RoundEventLog("v");
                var tracker = new BiomeVisitTracker(grid, layout, new Vector2(.5f, 1.25f));
                int n = tracker.Observe(new[] { (new Vector2(.5f, 1.25f), new Vector2(2.5f, 1.25f)) }, 1, log);
                Check(
                    n == 1
                        && log.CountOf(RoundEventKind.BiomeEntered) == 1
                        && log.Last(RoundEventKind.BiomeEntered).Value.Detail == "swamp",
                    "one long segment through the patch: entered once"
                );
                n = tracker.Observe(
                    new[]
                    {
                        (new Vector2(2.5f, 1.25f), new Vector2(.5f, 1.25f)),
                        (new Vector2(.5f, 1.25f), new Vector2(2.5f, 1.25f)),
                    },
                    2,
                    log
                );
                Check(
                    n == 2 && log.CountOf(RoundEventKind.BiomeEntered) == 3 && tracker.Visited.Count == 1,
                    "back and forth: each entry is logged, the visited kinds stay one"
                );
                var corner = new BiomeVisitTracker(grid, layout, new Vector2(.5f, .5f));
                Check(
                    corner.Observe(
                        new[]
                        {
                            (new Vector2(.5f, .5f), new Vector2(.5f, 2.5f)),
                            (new Vector2(.5f, 2.5f), new Vector2(2.5f, 2.5f)),
                        },
                        1,
                        log
                    ) == 0,
                    "a bent route around the patch (whose chord would cross it) never enters"
                );
                var synced = new BiomeVisitTracker(grid, layout, new Vector2(.5f, .5f));
                int before = log.Count;
                synced.Sync(new Vector2(1.25f, 1.25f));
                Check(
                    log.Count == before
                        && synced.Observe(new[] { (new Vector2(1.25f, 1.25f), new Vector2(1.3f, 1.25f)) }, 3, log) == 0,
                    "sync inside the patch records nothing and moving inside does not re-enter"
                );
                var one = new BiomeVisitTracker(grid, layout, new Vector2(.5f, 1.25f));
                var many = new BiomeVisitTracker(grid, layout, new Vector2(.5f, 1.25f));
                var l1 = new RoundEventLog("1");
                var l2 = new RoundEventLog("2");
                one.Observe(new[] { (new Vector2(.5f, 1.25f), new Vector2(2.5f, 1.25f)) }, 1, l1);
                for (int i = 0; i < 20; i++)
                    many.Observe(
                        new[]
                        {
                            (
                                Vector2.Lerp(new Vector2(.5f, 1.25f), new Vector2(2.5f, 1.25f), i / 20f),
                                Vector2.Lerp(new Vector2(.5f, 1.25f), new Vector2(2.5f, 1.25f), (i + 1) / 20f)
                            ),
                        },
                        1,
                        l2
                    );
                Check(
                    l1.CountOf(RoundEventKind.BiomeEntered) == l2.CountOf(RoundEventKind.BiomeEntered),
                    "one big tick and twenty small ones record the same entries"
                );
                // Review fix 7: the crossing time is exact. The patch starts at x = 1.0; a 2 m segment over 4 s from x = 0.5 enters at 1.0 s.
                var tOne = new BiomeVisitTracker(grid, layout, new Vector2(.5f, 1.25f));
                var tMany = new BiomeVisitTracker(grid, layout, new Vector2(.5f, 1.25f));
                var lOne = new RoundEventLog("1");
                var lMany = new RoundEventLog("2");
                tOne.Observe(new[] { new MoveSegment(new Vector2(.5f, 1.25f), new Vector2(2.5f, 1.25f), 0, 4) }, lOne);
                for (int i = 0; i < 20; i++)
                    tMany.Observe(
                        new[]
                        {
                            new MoveSegment(
                                new Vector2(.5f + i * .1f, 1.25f),
                                new Vector2(.5f + (i + 1) * .1f, 1.25f),
                                i * .2f,
                                (i + 1) * .2f
                            ),
                        },
                        lMany
                    );
                Check(
                    Mathf.Abs(lOne.Last(RoundEventKind.BiomeEntered).Value.Time - 1) < .001f
                        && Mathf.Abs(lMany.Last(RoundEventKind.BiomeEntered).Value.Time - 1) < .001f,
                    $"the entry time is the boundary crossing (1.0 s) in one tick ({lOne.Last(RoundEventKind.BiomeEntered).Value.Time:F4}) and in twenty ({lMany.Last(RoundEventKind.BiomeEntered).Value.Time:F4})"
                );
                // Review fix 2: the round consumes segments once, right after the simulation moves — the arrival tick included.
                var settings = VerificationScope.Settings;
                var floor = DesktopFloorProvider.Create(settings);
                var holes = new[]
                {
                    new Vector2(-1.5f, -1.5f),
                    new Vector2(1.5f, -1.5f),
                    new Vector2(1.5f, 1.5f),
                    new Vector2(-1.5f, 1.5f),
                };
                var queue = new HuntInputQueue();
                var round = new HuntRound(
                    floor,
                    holes,
                    settings.CreateHuntRules(4),
                    settings.CreateRoundRules(),
                    queue,
                    1
                );
                round.Start();
                round.Tick(settings.confirmationSeconds + .01f);
                round.Tick(.5f);
                // A patch of the destination burrow's surroundings, attached after the first move so the mole is outside it.
                int dest = round.Simulation.Destination;
                var around = new List<int>();
                for (int i = 0; i < floor.Count; i++)
                    if (Vector2.Distance(floor.Centre(i), holes[dest]) < .35f)
                        around.Add(i);
                var ring = BiomeLayout.Manual(floor, around, 0, new List<BiomeDefinition> { swamp });
                var r2 = new HuntRound(
                    floor,
                    holes,
                    settings.CreateHuntRules(4),
                    settings.CreateRoundRules(),
                    new HuntInputQueue(),
                    1
                );
                r2.SetBiomes(ring);
                r2.Start();
                r2.Tick(settings.confirmationSeconds + .01f);
                for (int i = 0; i < 2400 && r2.Phase == RoundPhase.Playing; i++)
                    r2.Tick(.05f);
                Check(
                    r2.Visits != null && r2.Events.CountOf(RoundEventKind.BiomeEntered) >= 1,
                    $"the round's own tracker saw the entry into the patch around the burrow it arrived at (phase {r2.Phase})"
                );
                // Review fix 3: toggling biomes mid-round swaps the tracker. OFF: passing the patch records nothing; ON while outside: the next pass records; ON while inside: the switch itself is no entry.
                var offRound = new HuntRound(
                    floor,
                    holes,
                    settings.CreateHuntRules(4),
                    settings.CreateRoundRules(),
                    new HuntInputQueue(),
                    1
                );
                offRound.SetBiomes(ring);
                offRound.Start();
                offRound.Tick(settings.confirmationSeconds + .01f);
                offRound.SetBiomes(null);
                for (int i = 0; i < 2400 && offRound.Phase == RoundPhase.Playing; i++)
                    offRound.Tick(.05f);
                Check(
                    offRound.Visits == null && offRound.Events.CountOf(RoundEventKind.BiomeEntered) == 0,
                    "biomes switched off during play: no visit events"
                );
                var onRound = new HuntRound(
                    floor,
                    holes,
                    settings.CreateHuntRules(4),
                    settings.CreateRoundRules(),
                    new HuntInputQueue(),
                    1
                );
                onRound.Start();
                onRound.Tick(settings.confirmationSeconds + .01f);
                onRound.Tick(.5f);
                onRound.SetBiomes(ring);
                Check(
                    onRound.Visits != null && onRound.Events.CountOf(RoundEventKind.BiomeEntered) == 0,
                    "biomes switched on while the mole is outside: a tracker, no event yet"
                );
                for (int i = 0; i < 2400 && onRound.Phase == RoundPhase.Playing; i++)
                    onRound.Tick(.05f);
                Check(onRound.Events.CountOf(RoundEventKind.BiomeEntered) >= 1, "…and the pass afterwards is recorded");
                var everywhere = new List<int>();
                for (int i = 0; i < floor.Count; i++)
                    everywhere.Add(i);
                var all = BiomeLayout.Manual(floor, everywhere, 0, new List<BiomeDefinition> { swamp });
                var insideRound = new HuntRound(
                    floor,
                    holes,
                    settings.CreateHuntRules(4),
                    settings.CreateRoundRules(),
                    new HuntInputQueue(),
                    1
                );
                insideRound.Start();
                insideRound.Tick(settings.confirmationSeconds + .01f);
                insideRound.SetBiomes(all);
                insideRound.Tick(1);
                Check(
                    insideRound.Events.CountOf(RoundEventKind.BiomeEntered) == 0,
                    "biomes switched on while the mole is already inside a patch: the switch is no entry"
                );
                int afterArrival = r2.Events.CountOf(RoundEventKind.BiomeEntered);
                r2.Tick(0);
                r2.Tick(0);
                Check(
                    r2.Events.CountOf(RoundEventKind.BiomeEntered) == afterArrival,
                    "ticks that move nothing add no entries (segments are consumed once)"
                );
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(swamp);
            }
            return new { passed = checks.Count, checks = checks.ToArray() };
        }
    }
}
