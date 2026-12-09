using System;
using ArHunt.Core;
using UnityEditor;
using UnityEngine;

namespace ArHunt.Editor
{
    public static class FloorStabilityVerification
    {
        static int checks;

        static void Check(bool value, string label)
        {
            if (!value)
                throw new Exception("FAILED: " + label);
            checks++;
        }

        [MenuItem("AR Hunt/Verify Floor Stability")]
        public static void RunAll()
        {
            Debug.Log(FoundationVerification.Rules());
            Debug.Log(RoundVerification.Run());
            Debug.Log(BehaviourVerification.Run());
            checks = 0;
            var corner = new FloorGridBuilder(.1f);
            void Cell(int x, int z) =>
                corner.Observe(new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f), Color.gray, 1, 1);
            var pair = new[] { new Vector2(.05f, .05f), new Vector2(.15f, .15f) };
            Cell(0, 0);
            Cell(1, 1);
            HuntPath CornerRoute() => new HuntNavigation(corner.Freeze(0, 0), pair, .01f, .01f).Find(pair[0], 1);
            Check(CornerRoute() == null, "Diagonal cannot cross two unobserved corner cells");
            Cell(1, 0);
            Check(
                CornerRoute() != null && CornerRoute().Length > .19f,
                "One blocked corner forces the safe two-step route"
            );
            Cell(0, 1);
            Check(
                Mathf.Abs(CornerRoute().Length - Mathf.Sqrt(2) * .1f) < .001f,
                "Clear diagonal replaces a single-cell staircase"
            );
            var area = new FloorGridBuilder(.1f);
            void Observe(int x, int z) =>
                area.Observe(new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f), Color.gray, 1, 1);
            for (int x = 0; x < 30; x++)
            for (int z = 0; z < 30; z++)
                if (x < 5 || z < 5 || x >= 25 || z >= 25)
                    Observe(x, z);
            Observe(150, 150);
            Check(area.MainObservedRegion().Count == 500, "Distant noise is excluded from main region");
            area.LockArea(.3f);
            Check(!area.InPlay(new Vector2Int(150, 150)), "Noise cannot expand locked play area");
            Check(area.InPlay(new Vector2Int(15, 15)), "Enclosed missing floor can still be filled after lock");
            var before = area.Freeze(1);
            // Gap filling closes only one- and two-cell gaps; the middle of a large enclosed hole stays unobserved.
            Check(
                !before[before.Index(new Vector2(1.55f, 1.55f))].Observed,
                "Admission mask never fabricates observations inside a large hole"
            );
            Observe(15, 15);
            var after = area.Freeze(1);
            Check(
                after[after.Index(new Vector2(1.55f, 1.55f))].Observed
                    && after.PlayableCellCount == before.PlayableCellCount + 1,
                "New evidence fills enclosed gap after lock"
            );

            var estimator = new FloorHeightEstimator();
            bool Sample(float y, float cumulative = 0, int width = 10, int depth = 10)
            {
                estimator.BeginFrame();
                for (int x = 0; x < width; x++)
                for (int z = 0; z < depth; z++)
                    estimator.Add(new Vector3(x * .11f, y, z * .11f));
                return estimator.TryCorrection(cumulative, out _);
            }
            for (int i = 0; i < 7; i++)
                Check(!Sample(.08f), "No early height correction");
            Check(Sample(.08f), "Eight supported frames permit correction");
            estimator.BeginFrame();
            Check(!estimator.TryCorrection(0, out _), "Old evidence cannot survive an empty frame");
            Check(!Sample(.08f), "Support must restart after missing frame");
            estimator.Reset();
            for (int i = 0; i < 12; i++)
                Check(!Sample(.08f, 0, 30, 2), "Narrow object cannot stand in for floor");
            estimator.Reset();
            for (int i = 0; i < 10; i++)
                Check(!Sample(.12f, .12f), "Cumulative height correction is bounded");
            // Device log 2026-10-22: ARCore's floor rose ~9 cm under a fixed board within a minute and the scan
            // stalled. Soft following must keep the floor inside the ±5 cm scan tolerance the whole time.
            estimator.Reset();
            float offset = 0,
                worst = 0;
            int follows = 0;
            for (int frame = 0; frame < 600; frame++)
            {
                float floor = Mathf.Min(.12f, frame * .0004f); // 12 cm over 300 frames (~30 s at 10 Hz), then steady
                estimator.BeginFrame();
                for (int x = 0; x < 10; x++)
                for (int z = 0; z < 10; z++)
                    estimator.Add(new Vector3(x * .11f, floor - offset, z * .11f));
                if (estimator.TryFollow(ref offset, .15f, out _))
                    follows++;
                worst = Mathf.Max(worst, Mathf.Abs(floor - offset));
            }
            Check(
                follows > 0 && worst < .05f && Mathf.Abs(.12f - offset) < .035f,
                $"Slow floor drift is followed without leaving the scan tolerance (worst {worst * 100:F1} cm)"
            );
            estimator.Reset();
            offset = .14f;
            for (int i = 0; i < 9; i++)
            {
                estimator.BeginFrame();
                for (int x = 0; x < 10; x++)
                for (int z = 0; z < 10; z++)
                    estimator.Add(new Vector3(x * .11f, .05f, z * .11f));
                estimator.TryFollow(ref offset, .15f, out _);
            }
            Check(Mathf.Abs(offset - .15f) < .0001f, "Soft following never exceeds its 15 cm limit");
            estimator.Reset();
            offset = 0;
            for (int frame = 0; frame < 40; frame++)
            {
                estimator.BeginFrame();
                for (int x = 0; x < 10; x++)
                for (int z = 0; z < 10; z++)
                    estimator.Add(new Vector3(x * .11f, -.132f - offset, z * .11f));
                if (estimator.TryFollow(ref offset, .15f, out float step))
                    Check(Mathf.Abs(step) <= .04001f, "One supporting window cannot sink the board 13 cm");
            }
            Check(Mathf.Abs(offset + .132f) <= .03f, "A persistent height change is still followed");
            // Device log 2026-10-31: depth from motion wobbled a few centimetres between frames while the floor sat
            // 7 cm above the board; the old 1.5 cm restart rule never let the support reach eight frames.
            estimator.Reset();
            for (int i = 0; i < 7; i++)
                Check(!Sample(i % 2 == 0 ? .07f : .09f), "Wobble within the jitter still needs eight frames");
            Check(Sample(.08f), "A 2 cm wobble between frames does not restart the support");
            estimator.Reset();
            for (int i = 0; i < 5; i++)
                Sample(.08f);
            Check(!Sample(.14f), "A jump beyond the jitter is not a correction by itself");
            for (int i = 0; i < 6; i++)
                Check(!Sample(.14f), "The new height needs its own eight supported frames");
            Check(Sample(.14f), "Eight frames at the new height permit correction");
            estimator.Reset();
            for (int i = 0; i < 7; i++)
                Sample(.08f);
            for (int i = 0; i < 7; i++)
                Check(!Sample(-.08f), "Opposite height cannot inherit old support");
            Check(Sample(-.08f), "Opposite height is accepted only after eight frames");
            // Device log 2026-10-31: a phantom plane put the board 0.74 m under the floor; the narrow estimator saw
            // nothing (points above +0.6 m are outside its window) while the wide measure must still find the floor.
            estimator.Reset();
            estimator.BeginFrame();
            for (int x = 0; x < 10; x++)
            for (int z = 0; z < 10; z++)
                estimator.Add(new Vector3(x * .11f, 1.25f, z * .11f));
            Check(!estimator.TryCorrection(0, out _), "Narrow estimator ignores a floor 1.25 m above the board");
            Check(
                estimator.TryWideFloor(out float wide) && Mathf.Abs(wide - 1.25f) < .03f,
                $"Wide measure finds the floor 1.25 m above the board ({wide:F2})"
            );
            estimator.BeginFrame();
            for (int x = 0; x < 10; x++)
            for (int z = 0; z < 10; z++)
                estimator.Add(new Vector3(x * .11f, -.9f, z * .11f));
            Check(
                estimator.TryWideFloor(out wide) && Mathf.Abs(wide + .9f) < .03f,
                $"Wide measure finds a floor 0.9 m below the board ({wide:F2})"
            );
            estimator.BeginFrame();
            for (int x = 0; x < 30; x++)
            for (int z = 0; z < 2; z++)
                estimator.Add(new Vector3(x * .11f, 1.25f, z * .11f));
            Check(!estimator.TryWideFloor(out _), "A narrow strip is not a floor for the wide measure either");
            estimator.BeginFrame();
            Check(!estimator.TryWideFloor(out _), "Wide measure needs this frame's points");
            Debug.Log("Floor stability checks passed: " + checks);
        }
    }
}
