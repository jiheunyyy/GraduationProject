using System;
using System.Collections.Generic;
using ArHunt.Core;
using MoleHunt.Editor;
using UnityEditor;
using UnityEngine;

namespace ArHunt.Editor
{
    /// <summary>Expansion stage 2: hole count by area, candidate search, scoring, slicing, revalidation.</summary>
    public static class FieldPreparationVerification
    {
        static List<string> checks;

        static void Check(bool value, string label)
        {
            if (!value)
                throw new Exception("FAILED: " + label);
            checks.Add(label);
        }

        static FloorGrid Floor(float width, float depth, Func<float, float, bool> skip = null)
        {
            var b = new FloorGridBuilder(.1f);
            int nx = Mathf.RoundToInt(width / .1f),
                nz = Mathf.RoundToInt(depth / .1f);
            for (int z = 0; z < nz; z++)
            for (int x = 0; x < nx; x++)
            {
                float px = (x + .5f) * .1f,
                    pz = (z + .5f) * .1f;
                if (skip != null && skip(px, pz))
                    continue;
                for (int v = 0; v < 3; v++)
                    b.Observe(new Vector3(px, 0, pz), Color.white, 1, 1, FloorMaterial.Stone, 1);
            }
            return b.Freeze(1);
        }

        static InteractiveObjectDefinition Definition(
            string id,
            InteractiveEffect effect,
            float radius,
            List<UnityEngine.Object> owned
        )
        {
            var d = ScriptableObject.CreateInstance<InteractiveObjectDefinition>();
            d.id = id;
            d.effect = effect;
            d.radius = radius;
            d.floorTags = new string[0];
            d.hideFlags = HideFlags.HideAndDontSave;
            owned.Add(d);
            return d;
        }

        static HoleCandidateSearch Search(
            FloorGrid grid,
            int count,
            int seed,
            HoleSearchSettings s,
            List<BiomeDefinition> biomes,
            List<InteractiveObjectDefinition> objects
        ) =>
            new HoleCandidateSearch(
                grid,
                count,
                seed,
                s,
                biomes,
                BiomeSettings.Default,
                biomes != null,
                objects,
                InteractiveObjectSettings.Default,
                objects != null
            );

        static bool SameHoles(Vector2[] a, Vector2[] b)
        {
            if (a == null || b == null || a.Length != b.Length)
                return false;
            for (int i = 0; i < a.Length; i++)
                if ((a[i] - b[i]).sqrMagnitude > .00000001f)
                    return false;
            return true;
        }

        [MenuItem("AR Hunt/Verify Field Preparation")]
        public static void FromMenu() => Debug.Log(Run());

        public static object Run()
        {
            checks = new List<string>();
            var owned = new List<UnityEngine.Object>();
            try
            {
                var sourceSettings = ScriptableObject.CreateInstance<GameSettings>();
                owned.Add(sourceSettings);
                var restoredSettings = ScriptableObject.CreateInstance<GameSettings>();
                owned.Add(restoredSettings);
                sourceSettings.holeScoreWeights = new HoleScoreWeights
                {
                    DirectionSpread = 2,
                    RouteVariety = 3,
                    LengthMix = 4,
                    TrapLure = 5,
                    SpaceUse = 6,
                    Extras = 7,
                };
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(sourceSettings), restoredSettings);
                var weights = restoredSettings.holeScoreWeights;
                Check(
                    weights.DirectionSpread == 2
                        && weights.RouteVariety == 3
                        && weights.LengthMix == 4
                        && weights.TrapLure == 5
                        && weights.SpaceUse == 6
                        && weights.Extras == 7,
                    "Custom hole scoring weights survive settings serialization"
                );
                // 1. Count by area and the spacing rule.
                var rule = HoleCountRule.Default;
                Check(
                    rule.CountFor(2.99f) == 0
                        && rule.CountFor(3) == 3
                        && rule.CountFor(5.99f) == 3
                        && rule.CountFor(6) == 4
                        && rule.CountFor(9) == 5
                        && rule.CountFor(12) == 6
                        && rule.CountFor(15) == 7
                        && rule.CountFor(18) == 7
                        && rule.CountFor(40) == 7,
                    "count by area: <3 none, 3/6/9/12/15 ㎡ → 3…7, capped at 7"
                );
                Check(
                    rule.AreaFor(3) == 3 && rule.AreaFor(7) == 15 && rule.AreaFor(8) == 0 && rule.MaximumCount == 7,
                    "AreaFor and MaximumCount"
                );
                Check(
                    Mathf.Abs(HoleCountRule.SpacingFor(7, 15, .85f, 1, 2) - .85f * Mathf.Sqrt(15f / 7)) < .0001f
                        && HoleCountRule.SpacingFor(3, 3, .85f, 1, 2) == 1
                        && HoleCountRule.SpacingFor(3, 40, .85f, 1, 2) == 2,
                    "spacing follows √(area/count) × factor, clamped to [minimum, maximum]"
                );

                // 2. A 4×4 m floor (16 ㎡ → 7): the search finds a layout that meets every hard condition.
                var square = Floor(4, 4);
                var dark = ScriptableObject.CreateInstance<BiomeDefinition>();
                dark.id = "dark";
                dark.tileColor = new Color(.1f, .1f, .1f);
                dark.hideFlags = HideFlags.HideAndDontSave;
                owned.Add(dark);
                var biomes = new List<BiomeDefinition> { dark };
                var objects = new List<InteractiveObjectDefinition>
                {
                    Definition("bell", InteractiveEffect.Scare, 1, owned),
                    Definition("basket", InteractiveEffect.Lure, 1.2f, owned),
                };
                var s = HoleSearchSettings.Default;
                s.Spacing = HoleCountRule.SpacingFor(7, square.PlayableArea, .85f, 1, 2);
                int count = rule.CountFor(square.PlayableArea);
                Check(count == 7, $"setup: 16 ㎡ asks for 7 burrows ({square.PlayableArea:F1} ㎡)");
                var search = Search(square, count, 11, s, biomes, objects);
                var field = search.RunNow();
                Check(
                    field != null && field.HoleCount == 7,
                    $"7 burrows placed on 4×4 m ({search.FailureReason}; {search.Reports.Count} reports)"
                );
                Check(
                    HoleCandidateSearch.Revalidate(field, square, s) == null,
                    "the chosen layout passes every hard condition on its own grid"
                );
                Check(
                    field.Biomes != null && field.Objects != null && field.Objects.Objects.Count > 0,
                    $"biomes and objects were fitted ({field.Summary})"
                );
                Check(search.Reports.Count == s.Candidates, "one report per candidate");
                int chosen = 0;
                foreach (var r in search.Reports)
                    if (r.Chosen)
                        chosen++;
                Check(chosen == 1 && field.Log.Contains("chosen"), "exactly one candidate is marked chosen");
                float bestFitted = 0;
                foreach (var r in search.Reports)
                    if (r.Fitted && r.Rejection == null)
                        bestFitted = Mathf.Max(bestFitted, r.Total);
                var strict = s;
                strict.Tolerance = 0;
                var strictField = Search(square, count, 11, strict, biomes, objects).RunNow();
                Check(
                    Mathf.Abs(strictField.Total - bestFitted) < .0001f,
                    "with zero tolerance the best fitted total wins"
                );
                Check(
                    field.Total >= bestFitted * (1 - s.Tolerance) - .0001f,
                    "with tolerance the chosen total is within the band of the best"
                );
                // Determinism: same seed, same layout; slicing does not change it.
                var again = Search(square, count, 11, s, biomes, objects).RunNow();
                Check(
                    SameHoles(field.Holes, again.Holes) && again.Total == field.Total,
                    "same grid, settings and seed → same layout"
                );
                var sliced = Search(square, count, 11, s, biomes, objects);
                int steps = 0;
                while (!sliced.Step(0))
                    steps++;
                Check(
                    steps > 10 && SameHoles(sliced.Result.Holes, field.Holes),
                    $"stepping with a zero budget takes many slices ({steps}) and ends in the same layout"
                );
                var other = Search(square, count, 12, s, biomes, objects).RunNow();
                Check(other != null && other.HoleCount == 7, "another seed also succeeds (re-placement)");

                // 3. Score sanity on hand-made layouts.
                var nav4 = new HuntNavigation(
                    square,
                    new[]
                    {
                        new Vector2(.5f, .5f),
                        new Vector2(3.5f, .5f),
                        new Vector2(3.5f, 3.5f),
                        new Vector2(.5f, 3.5f),
                    },
                    .4f,
                    .3f
                );
                var routes4 = new List<HuntPath>();
                for (int a = 0; a < 4; a++)
                for (int b = 0; b < 4; b++)
                    if (a != b)
                        routes4.Add(nav4.Find(nav4.Holes[a], b));
                var squareScore = HoleCandidateSearch.Evaluate(
                    square,
                    new List<Vector2>(nav4.Holes).ToArray(),
                    nav4,
                    routes4
                );
                var lineHoles = new[]
                {
                    new Vector2(.5f, 2),
                    new Vector2(1.5f, 2),
                    new Vector2(2.5f, 2),
                    new Vector2(3.5f, 2),
                };
                var navLine = new HuntNavigation(square, lineHoles, .4f, .3f);
                var routesLine = new List<HuntPath>();
                for (int a = 0; a < 4; a++)
                for (int b = 0; b < 4; b++)
                    if (a != b)
                        routesLine.Add(navLine.Find(lineHoles[a], b));
                var lineScore = HoleCandidateSearch.Evaluate(square, lineHoles, navLine, routesLine);
                Check(
                    squareScore.DirectionSpread > .95f && lineScore.DirectionSpread < .05f,
                    $"direction spread: a square scores ~1, a line ~0 ({squareScore.DirectionSpread:F2} / {lineScore.DirectionSpread:F2})"
                );
                Check(
                    squareScore.RouteVariety > lineScore.RouteVariety,
                    $"route variety: square routes share less than a line's ({squareScore.RouteVariety:F2} > {lineScore.RouteVariety:F2})"
                );
                Check(
                    squareScore.SpaceUse > lineScore.SpaceUse && squareScore.SpaceUse > .9f,
                    "space use: the square hull fills the field, the line has none"
                );
                Check(
                    Mathf.Abs(
                        HoleCandidateSearch.HullArea(
                            new[] { Vector2.zero, new Vector2(2, 0), new Vector2(2, 2), new Vector2(0, 2) }
                        ) - 4
                    ) < .0001f,
                    "hull area of a 2×2 square is 4"
                );

                // 4. No valid candidate: two separate 2×2 blocks (8 ㎡ → 4) can never be connected; the search says why.
                // The 2.5 m gap is wider than the walkable halo (1 m each side), so no route can cross it.
                var split = Floor(6.5f, 2, (x, z) => x > 2 && x < 4.5f);
                Check(
                    split.PlayableArea > 7.9f && rule.CountFor(split.PlayableArea) == 4,
                    $"setup: two blocks, {split.PlayableArea:F1} ㎡ → 4 burrows"
                );
                var splitSettings = s;
                splitSettings.Spacing = HoleCountRule.SpacingFor(4, split.PlayableArea, .85f, 1, 2);
                var none = Search(split, 4, 3, splitSettings, biomes, objects);
                none.RunNow();
                Check(
                    none.Result == null
                        && none.FailureReason != null
                        && (none.FailureReason.Contains("경로 끊김") || none.FailureReason.Contains("길 관측")),
                    $"disconnected blocks: no layout, the reason names the broken route or its unscanned floor ({none.FailureReason})"
                );

                // 5. Revalidation on a changed floor.
                Check(
                    HoleCandidateSearch.Revalidate(field, Floor(4, 4), s) == null,
                    "the same floor re-observed still validates"
                );
                var hole0 = field.Holes[0];
                var eroded = Floor(4, 4, (x, z) => Vector2.Distance(new Vector2(x, z), hole0) < .25f);
                string why = HoleCandidateSearch.Revalidate(field, eroded, s);
                Check(why != null && why.Contains("바닥"), $"a burrow whose floor vanished fails revalidation ({why})");
                var noObjects = new PreparedField(
                    square,
                    field.Holes,
                    field.Biomes,
                    new InteractiveObjectLayout(new List<InteractiveObjectPlacement>(), objects, 1, "none"),
                    1,
                    s.Spacing,
                    s.EdgeMargin,
                    1,
                    field.Score,
                    field.Total,
                    ""
                );
                Check(
                    HoleCandidateSearch.Revalidate(noObjects, square, s) == null,
                    "revalidation is spatial only: a field without objects still validates"
                );
                var tinyObjects = new List<InteractiveObjectDefinition>
                {
                    Definition("s", InteractiveEffect.Scare, .05f, owned),
                    Definition("l", InteractiveEffect.Lure, .05f, owned),
                };
                var unusableField = Search(square, count, 11, s, biomes, tinyObjects).RunNow();
                Check(
                    unusableField != null
                        && !unusableField.Objects.Usable
                        && HoleCandidateSearch.Revalidate(unusableField, square, s) == null,
                    "a layout whose objects are not usable is still prepared and still valid"
                );
                // Review fix 5: slices stay near the budget. PC numbers, not phone numbers; the point is that no single slice runs away.
                var timed = Search(square, count, 11, s, biomes, objects);
                var slices = new List<double>();
                double last = 0;
                while (!timed.Step(2))
                {
                    slices.Add(timed.ElapsedMs - last);
                    last = timed.ElapsedMs;
                }
                slices.Sort();
                double median = slices[slices.Count / 2],
                    max = slices[slices.Count - 1];
                Check(
                    slices.Count > 20 && max < 40,
                    $"Step(2): {slices.Count} slices, median {median:F2} ms, max {max:F2} ms, {timed.Units} units, total {timed.ElapsedMs:F0} ms (PC)"
                );

                // 6. Small floors: 3 ㎡ → 3 burrows with the minimum spacing.
                var small = Floor(2, 1.5f);
                var smallSettings = s;
                smallSettings.Spacing = HoleCountRule.SpacingFor(3, small.PlayableArea, .85f, 1, 2);
                smallSettings.EdgeMargin = HoleCountRule.EdgeMarginFor(small.PlayableArea, .3f, .1f, 12);
                Check(
                    Mathf.Abs(smallSettings.EdgeMargin - .1f) < .0001f
                        && Mathf.Abs(HoleCountRule.EdgeMarginFor(6, .3f, .1f, 12) - .15f) < .0001f
                        && HoleCountRule.EdgeMarginFor(12, .3f, .1f, 12) == .3f
                        && HoleCountRule.EdgeMarginFor(18, .3f, .1f, 12) == .3f,
                    "edge margin by area: 0.1 at 3 ㎡, 0.15 at 6 ㎡, the full 0.3 from the recommended area on"
                );
                var smallSearch = Search(small, rule.CountFor(small.PlayableArea), 5, smallSettings, biomes, objects);
                var smallField = smallSearch.RunNow();
                Check(
                    rule.CountFor(small.PlayableArea) == 3 && smallField != null && smallField.HoleCount == 3,
                    $"3 ㎡ → 3 burrows placed ({small.PlayableArea:F1} ㎡, spacing {smallSettings.Spacing:F2}; {smallSearch.FailureReason})"
                );
                // 7. Scan readiness rules (stage 3): the bar holds under the next tick until that count is prepared; dots; hints.
                Check(
                    Mathf.Abs(ScanReadiness.BarValue(7, 3, 4, rule, 18) - (6 - .18f)) < .0001f,
                    "7 ㎡ with 3 prepared and 4 allowed: the fill holds just under the 6 ㎡ tick"
                );
                Check(
                    Mathf.Abs(ScanReadiness.BarValue(7, 4, 4, rule, 18) - 7) < .0001f,
                    "7 ㎡ with 4 prepared: the fill follows the area"
                );
                Check(
                    Mathf.Abs(ScanReadiness.BarValue(4, 0, 3, rule, 18) - (3 - .18f)) < .0001f
                        && ScanReadiness.BarValue(2, 0, 0, rule, 18) == 2,
                    "nothing prepared yet: the fill holds under the first tick; below the minimum it just shows the area"
                );
                Check(
                    Mathf.Abs(ScanReadiness.BarValue(16, 7, 7, rule, 18) - 16) < .0001f
                        && Mathf.Abs(ScanReadiness.BarValue(30, 7, 7, rule, 18) - 18) < .0001f,
                    "at the maximum count the fill follows the area, capped at the bar's end"
                );
                Check(
                    ScanReadiness.DotState(2, 3, 4) == ScanDotState.Prepared
                        && ScanReadiness.DotState(3, 3, 4) == ScanDotState.Allowed
                        && ScanReadiness.DotState(4, 3, 4) == ScanDotState.Locked,
                    "dots: prepared / allowed by area / locked"
                );
                Check(
                    ScanReadiness.Hint(2.5f, 3, 0, 0, false, null, null) == "바닥을 더 넓게 비춰 주세요"
                        && ScanReadiness.Hint(7, 3, 3, 4, false, null, null)
                            == "굴 3개 준비 완료\n더 스캔하면 굴이 늘어나요"
                        && ScanReadiness.Hint(7, 3, 3, 4, true, null, null).Contains("4개 배치 확인 중")
                        && ScanReadiness.Hint(4, 3, 0, 3, true, null, null) == "굴 3개 배치 확인 중"
                        && ScanReadiness.Hint(4, 3, 0, 3, false, "x", "옆쪽 바닥도 비춰 주세요")
                            == "옆쪽 바닥도 비춰 주세요",
                    "hints per state"
                );

                // 8. The preparer: grows only when a count is prepared, keeps the field on a failed reshuffle, ignores an input-method change.
                var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(MoleHuntSceneSetup.SettingsPath);
                var preparer = new FieldPreparer(settings);
                int frames = 0;
                while (!preparer.Update(square, 11, 1000) && frames++ < 50) { }
                Check(
                    preparer.Prepared != null && preparer.PreparedCount == 7 && !preparer.Searching,
                    $"the preparer prepares 7 on 16 ㎡ ({preparer.Status})"
                );
                var keep = preparer.Prepared;
                preparer.Update(square, 11, 1000);
                Check(
                    ReferenceEquals(preparer.Prepared, keep),
                    "an update without a new floor does not change the prepared field"
                );
                Check(preparer.Reshuffle(square, 99), "setup: a reshuffle starts");
                frames = 0;
                while (preparer.Searching && frames++ < 50)
                    preparer.Update(square, 99, 1000);
                Check(
                    preparer.Prepared != null
                        && preparer.PreparedCount == 7
                        && !ReferenceEquals(preparer.Prepared, keep),
                    "a reshuffle replaces the field with another valid 7-burrow layout"
                );
                // Review fix: a round started mid-reshuffle cancels the search; the field it started on stays.
                var started = preparer.Prepared;
                Check(
                    preparer.Reshuffle(square, 123)
                        && preparer.Searching
                        && preparer.CancelSearch()
                        && !preparer.Searching
                        && ReferenceEquals(preparer.Prepared, started),
                    "cancelling a running reshuffle keeps the current field"
                );
                frames = 0;
                while (frames++ < 5)
                    preparer.Update(square, 123, 1000, allowGrow: false);
                Check(
                    ReferenceEquals(preparer.Prepared, started) && !preparer.Searching && !preparer.CancelSearch(),
                    "…and later frames do not resume it; nothing left to cancel"
                );
                // A smaller snapshot that invalidates the field (a burrow's floor gone) drops it; a floor too small for more never lowers the count.
                var smallerPreparer = new FieldPreparer(settings);
                frames = 0;
                while (!smallerPreparer.Update(square, 11, 1000) && frames++ < 50) { }
                var hole = smallerPreparer.Prepared.Holes[0];
                var gone = Floor(4, 4, (x, z) => Vector2.Distance(new Vector2(x, z), hole) < .25f);
                smallerPreparer.Update(gone, 11, 0);
                Check(
                    smallerPreparer.Prepared == null || !ReferenceEquals(smallerPreparer.Prepared, keep),
                    "a field whose burrow floor vanished is not kept as prepared"
                );
                // Growing: 3 prepared on 3.0 ㎡, then the area reaches 6 ㎡ but the search for 4 keeps 3 until it succeeds; no grow on a frozen field.
                var grow = new FieldPreparer(settings);
                var threeFloor = Floor(2, 1.5f);
                frames = 0;
                while (!grow.Update(threeFloor, 5, 1000) && frames++ < 50) { }
                Check(grow.PreparedCount == 3, $"3 prepared on 3 ㎡ ({grow.Status})");
                var sixFloor = Floor(3, 2);
                grow.Update(sixFloor, 5, 0);
                Check(
                    grow.TargetCount == 4 && grow.PreparedCount == 3 && grow.Searching,
                    "6 ㎡: the target is 4, the prepared 3 stays while the search runs"
                );
                frames = 0;
                while (grow.Searching && frames++ < 50)
                    grow.Update(sixFloor, 5, 1000);
                Check(grow.PreparedCount == 4, $"…and becomes 4 once the layout is prepared ({grow.Status})");
                // Review fix 8: a new snapshot on which the objects would be unusable keeps the prepared field (revalidation is spatial only).
                var voiceOnly = new FieldPreparer(settings);
                frames = 0;
                while (!voiceOnly.Update(threeFloor, 5, 1000) && frames++ < 50) { }
                var kept = voiceOnly.Prepared;
                voiceOnly.Update(Floor(2, 1.5f), 5, 1000);
                Check(
                    ReferenceEquals(voiceOnly.Prepared, kept),
                    "a new snapshot: the field is re-validated spatially and kept"
                );
                // Review fix 5: a passed revalidation is cached per floor.
                int before = voiceOnly.Revalidations;
                var same = Floor(2, 1.5f);
                voiceOnly.Update(same, 5, 0);
                voiceOnly.Update(same, 5, 0);
                voiceOnly.Update(same, 5, 0);
                Check(
                    voiceOnly.Revalidations == before + 1,
                    $"three updates on the same new floor re-validate once ({voiceOnly.Revalidations - before})"
                );
                // Review fix 4 (2nd pass): the round is rebuilt only when the field changes, not when the latest floor grows.
                var f1 = voiceOnly.Prepared;
                var grown = Floor(2.5f, 1.5f);
                Check(
                    !HuntSession.RoundStale(f1.Grid, f1.Grid, f1, f1) && HuntSession.RoundStale(null, f1.Grid, f1, f1),
                    "a round on the field's grid is kept; no round means build"
                );
                Check(
                    !HuntSession.RoundStale(f1.Grid, f1.Grid, f1, f1) && !ReferenceEquals(grown, f1.Grid),
                    "a newer floor alone does not make the round stale"
                );
                Check(
                    HuntSession.RoundStale(f1.Grid, f1.Grid, f1, null)
                        && HuntSession.RoundStale(grown, f1.Grid, f1, f1),
                    "a changed field or a round on another grid is stale"
                );
                var frozen = new FieldPreparer(settings);
                frames = 0;
                while (!frozen.Update(threeFloor, 5, 1000) && frames++ < 50) { }
                frozen.Update(sixFloor, 5, 1000, allowGrow: false);
                Check(frozen.PreparedCount == 3 && !frozen.Searching, "a confirmed field never grows its count");
                return new { passed = checks.Count, checks = checks.ToArray() };
            }
            finally
            {
                foreach (var o in owned)
                    if (o)
                        UnityEngine.Object.DestroyImmediate(o);
            }
        }
    }
}
