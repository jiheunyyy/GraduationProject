using System;
using MoleHunt.Prototype.Core;
using UnityEditor;
using UnityEngine;

namespace MoleHunt.Prototype.Editor
{
    public static class TunnelVerification
    {
        static int checks;
        static void Check(bool value, string label)
        { if (!value) throw new Exception("FAILED: " + label); checks++; }
        [MenuItem("Mole Hunt/Prototype/Verify Tunnels and Floor Stability")]
        public static void RunAll()
        {
            Debug.Log(PrototypeVerification.Rules());
            Debug.Log(RoundVerification.Run());
            Debug.Log(BehaviourVerification.Run());
            checks = 0;
            var settings = AssetDatabase.LoadAssetAtPath<PrototypeSettings>(PrototypeSceneSetup.SettingsPath);
            var holes = new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) };
            var grid = DesktopFloorProvider.Create(settings);
            var nav = new HuntNavigation(grid, holes, .15f, .25f, useTunnels: true);
            Check(nav.Tunnels.Edges.Count > 0, "Actual network exists");
            bool lattice = true, curved = false;
            foreach (var edge in nav.Tunnels.Edges)
            {
                bool atHole = false;
                foreach (var hole in holes)
                    if (Vector2.Distance(edge.A, hole) < .3f || Vector2.Distance(edge.B, hole) < .3f) atHole = true;
                var delta = edge.B - edge.A;
                if (!atHole) lattice &= Mathf.Abs(delta.x) <= grid.CellSize + .001f
                    && Mathf.Abs(delta.y) <= grid.CellSize + .001f;
                foreach (var point in nav.Tunnels.DisplayPoints(edge))
                    if (!nav.Tunnels.Contains(point)) curved = true;
            }
            Check(lattice, "Outside hole lips every edge follows one eight-direction grid step");
            Check(curved, "Display rounds corners without changing the movement graph");
            var centres = new Vector2[holes.Length];
            for (int i = 0; i < holes.Length; i++) centres[i] = grid.Centre(grid.Index(holes[i]));
            var centred = new HuntNavigation(grid, centres, .4f, .25f, useTunnels: true);
            bool allSteps = true, hasDiagonal = false;
            foreach (var edge in centred.Tunnels.Edges)
            {
                var delta = edge.B - edge.A;
                allSteps &= Mathf.Abs(delta.x) <= grid.CellSize + .001f && Mathf.Abs(delta.y) <= grid.CellSize + .001f;
                hasDiagonal |= Mathf.Abs(delta.x) > .001f && Mathf.Abs(delta.y) > .001f;
            }
            Check(allSteps && hasDiagonal, "Cell-centred holes use adjacent diagonal steps without long shortcuts");
            var corner = new FloorGridBuilder(.1f);
            void Cell(int x, int z) => corner.Observe(new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f), Color.gray, 1, 1);
            var pair = new[] { new Vector2(.05f, .05f), new Vector2(.15f, .15f) };
            Cell(0, 0); Cell(1, 1);
            HuntPath CornerRoute() => new HuntNavigation(corner.Freeze(0, 0), pair, .01f, .01f, useTunnels: true).Find(pair[0], 1);
            Check(CornerRoute() == null, "Diagonal cannot cross two unobserved corner cells");
            Cell(1, 0);
            Check(CornerRoute() != null && CornerRoute().Length > .19f, "One blocked corner forces the safe two-step route");
            Cell(0, 1);
            Check(Mathf.Abs(CornerRoute().Length - Mathf.Sqrt(2) * .1f) < .001f, "Clear diagonal replaces a single-cell staircase");
            for (int a = 0; a < holes.Length; a++) for (int b = 0; b < holes.Length; b++)
            {
                if (a == b) continue;
                var path = nav.Find(holes[a], b);
                Check(path != null, $"All holes connected {a} -> {b}");
                for (int p = 1; p < path.Points.Count; p++)
                    for (int i = 0; i <= 10; i++)
                        Check(nav.Tunnels.Contains(Vector2.Lerp(path.Points[p - 1], path.Points[p], i / 10f)), "Routes stay on displayed network");
            }
            Check(nav.Find(new Vector2(.123f, .456f), 0) == null, "Off-network source cannot invent a route");
            var junction = nav.Tunnels.Edges[nav.Tunnels.Edges.Count / 2].A;
            Check(nav.Find(junction, 0, PathSafety.IgnoreOtherHoles) != null && nav.Find(junction, 3, PathSafety.IgnoreOtherHoles) != null,
                "Grid junction connects to both ends");
            // Runtime changes preserve the graph, unlike building a different field.
            typeof(HuntNavigation).GetMethod("AddObstacle", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(nav, new object[] { new Vector2(0, -1) });
            var detour = nav.Find(holes[0], 1, PathSafety.IgnoreObstacles);
            Check(detour != null && detour.Length > 2.01f, "Recovery reroutes instead of ignoring obstacle");
            for (int p = 1; p < detour.Points.Count; p++)
                Check(!nav.TunnelBlocked(detour.Points[p - 1], detour.Points[p]), "Detour never crosses blocked segment");

            var input = new PrototypeInputQueue();
            var sim = new HuntSimulation(nav, settings.CreateHuntRules(4), input, 0, 7);
            bool onNetwork = true;
            for (int i = 0; i < 500; i++)
            {
                if (i % 60 == 0)
                {
                    Vector2 at = sim.Motion.Position + Vector2.right * .5f;
                    input.Submit(new PrototypeInput(PrototypeInputKind.Stomp, PrototypeInputSource.Desktop, at,
                        new PlayerPose(new Vector3(at.x, 1.6f, at.y), Quaternion.identity, true), i * .05));
                }
                sim.Tick(.05f); onNetwork &= nav.Tunnels.Contains(sim.Motion.Position);
            }
            Check(onNetwork, "Normal and startled motion stay on actual tunnel network");

            var area = new FloorGridBuilder(.1f);
            void Observe(int x, int z) => area.Observe(new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f), Color.gray, 1, 1);
            for (int x = 0; x < 30; x++) for (int z = 0; z < 30; z++)
                if (x < 5 || z < 5 || x >= 25 || z >= 25) Observe(x, z);
            Observe(150, 150);
            Check(area.MainObservedRegion().Count == 500, "Distant noise is excluded from main region");
            area.LockArea(.3f);
            Check(!area.InPlay(new Vector2Int(150, 150)), "Noise cannot expand locked play area");
            Check(area.InPlay(new Vector2Int(15, 15)), "Enclosed missing floor can still be filled after lock");
            var before = area.Freeze(1);
            // Gap filling closes only one- and two-cell gaps; the middle of a large enclosed hole stays unobserved.
            Check(!before[before.Index(new Vector2(1.55f, 1.55f))].Observed, "Admission mask never fabricates observations inside a large hole");
            Observe(15, 15);
            var after = area.Freeze(1);
            Check(after[after.Index(new Vector2(1.55f, 1.55f))].Observed && after.ObservedCount == before.ObservedCount + 1, "New evidence fills enclosed gap after lock");

            var estimator = new FloorHeightEstimator();
            bool Sample(float y, float cumulative = 0, int width = 10, int depth = 10)
            {
                estimator.BeginFrame();
                for (int x = 0; x < width; x++) for (int z = 0; z < depth; z++)
                    estimator.Add(new Vector3(x * .11f, y, z * .11f));
                return estimator.TryCorrection(cumulative, out _);
            }
            for (int i = 0; i < 7; i++) Check(!Sample(.08f), "No early height correction");
            Check(Sample(.08f), "Eight supported frames permit correction");
            estimator.BeginFrame(); Check(!estimator.TryCorrection(0, out _), "Old evidence cannot survive an empty frame");
            Check(!Sample(.08f), "Support must restart after missing frame");
            estimator.Reset();
            for (int i = 0; i < 12; i++) Check(!Sample(.08f, 0, 30, 2), "Narrow object cannot stand in for floor");
            estimator.Reset();
            for (int i = 0; i < 10; i++) Check(!Sample(.12f, .12f), "Cumulative height correction is bounded");
            // Device log 2026-10-22: ARCore's floor rose ~9 cm under a fixed board within a minute and the scan
            // stalled. Soft following must keep the floor inside the ±5 cm scan tolerance the whole time.
            estimator.Reset();
            float offset = 0, worst = 0; int follows = 0;
            for (int frame = 0; frame < 600; frame++)
            {
                float floor = Mathf.Min(.12f, frame * .0004f); // 12 cm over 300 frames (~30 s at 10 Hz), then steady
                estimator.BeginFrame();
                for (int x = 0; x < 10; x++) for (int z = 0; z < 10; z++)
                    estimator.Add(new Vector3(x * .11f, floor - offset, z * .11f));
                if (estimator.TryFollow(ref offset, .15f, out _)) follows++;
                worst = Mathf.Max(worst, Mathf.Abs(floor - offset));
            }
            Check(follows > 0 && worst < .05f && Mathf.Abs(.12f - offset) < .035f,
                $"Slow floor drift is followed without leaving the scan tolerance (worst {worst * 100:F1} cm)");
            estimator.Reset(); offset = .14f;
            for (int i = 0; i < 9; i++)
            {
                estimator.BeginFrame();
                for (int x = 0; x < 10; x++) for (int z = 0; z < 10; z++) estimator.Add(new Vector3(x * .11f, .05f, z * .11f));
                estimator.TryFollow(ref offset, .15f, out _);
            }
            Check(Mathf.Abs(offset - .15f) < .0001f, "Soft following never exceeds its 15 cm limit");
            Debug.Log("Tunnel/floor checks passed: " + checks);
        }
    }
}
