using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ArHunt.Core;
using MoleHunt.Editor;
using UnityEditor;
using UnityEngine;

namespace ArHunt.Editor
{
    public static class DepthVerification
    {
        static List<string> checks;

        static void Check(bool value, string name)
        {
            if (!value)
                throw new Exception("FAILED: " + name);
            checks.Add(name);
        }

        static List<Vector3> Box(float x = 0, float height = .2f)
        {
            var points = new List<Vector3>();
            for (int z = 0; z < 4; z++)
            for (int i = 0; i < 4; i++)
                points.Add(new Vector3(x + i * .04f, height, z * .04f));
            return points;
        }

        static List<Vector2Int> Square(int x0, int z0, int size)
        {
            var cells = new List<Vector2Int>();
            for (int x = 0; x < size; x++)
            for (int z = 0; z < size; z++)
                cells.Add(new Vector2Int(x0 + x, z0 + z));
            return cells;
        }

        // Four depth points per 10 cm cell: floor everywhere, raised where an object stands.
        static void HeightFrame(
            DepthHeightMap map,
            List<Vector2Int> floor,
            List<Vector2Int> a,
            float aHeight,
            List<Vector2Int> b,
            float bHeight,
            double time
        )
        {
            var points = new List<Vector3>();
            foreach (var c in floor)
            {
                float h =
                    a != null && a.Contains(c) ? aHeight
                    : b != null && b.Contains(c) ? bHeight
                    : 0;
                for (int i = 0; i < 4; i++)
                    points.Add(new Vector3(c.x * .1f + .02f + i * .02f, h, c.y * .1f + .05f));
            }
            map.ObserveFrame(points, time);
        }

        // Three 10 cm cells in a row (or on a diagonal), `points` depth points each, at one height.
        static List<Vector3> Strip(float height, bool diagonal = false, int points = 4)
        {
            var result = new List<Vector3>();
            for (int x = 0; x < 3; x++)
            for (int j = 0; j < points; j++)
                result.Add(new Vector3(x * .1f + .02f + j * .01f, height, (diagonal ? x * .1f : 0) + .02f));
            return result;
        }

        static DepthHeightMap TunedBaseline(bool diagonal = false)
        {
            var map = new DepthHeightMap { ReferenceFrames = 5, MinimumPoints = 4 };
            for (int i = 0; i < 5; i++)
                map.ObserveFrame(Strip(0, diagonal), i * .15);
            map.Learning = false;
            return map;
        }

        public static object Run()
        {
            checks = new List<string>();
            var p = Matrix4x4.Perspective(60, 1.7f, .01f, 100);
            foreach (var uv in new[] { new Vector2(.5f, .5f), new Vector2(.1f, .9f) })
            {
                Vector3 point = DepthObjectDetector.CameraPoint(p.inverse, uv, 2);
                Vector4 clip = p * new Vector4(point.x, point.y, -point.z, 1);
                Check(
                    Mathf.Abs(point.z - 2) < .0001f
                        && Vector2.Distance(uv, new Vector2(clip.x / clip.w * .5f + .5f, clip.y / clip.w * .5f + .5f))
                            < .0001f,
                    "depth-axis unprojection round trip " + uv
                );
            }
            Check(
                DepthObjectDetector.CameraPoint(p.inverse, new Vector2(.9f, .9f), 2).magnitude > 2.2f,
                "edge depth is not normalized-ray length"
            );
            Matrix4x4 display = Matrix4x4.zero;
            display.m01 = -1;
            display.m10 = 1;
            display.m21 = 1;
            Check(
                Vector2.Distance(DepthObjectDetector.ImageUv(display, new Vector2(.2f, .7f)), new Vector2(.7f, .8f))
                    < .0001f,
                "display row-vector rotation and translation"
            );
            var frame = new BoardFrame(new Vector3(3, .7f, -2), 73);
            var local = new Vector3(.4f, .2f, -.3f);
            Check(
                Vector3.Distance(frame.ToLocal(frame.ToWorld(local)), local) < .0001f,
                "height uses anchor floor and yaw without scale drift"
            );
            var detector = new DepthObjectDetector();
            var box = Box();
            detector.Observe(box, .1f, 1, 1);
            detector.Observe(box, .1f, 1, 1.1);
            Check(
                detector.Candidates.Count == 1 && !detector.Candidates[0].Stable && detector.Candidates[0].Hits == 1,
                "duplicate depth timestamp cannot establish stability"
            );
            detector.Observe(box, .1f, 2, 1.15);
            detector.Observe(box, .1f, 3, 1.3);
            Check(detector.Candidates[0].Stable, "three fresh observations establish stability");
            detector.Observe(new List<Vector3>(), .1f, 4, 1.45);
            Check(!detector.Candidates[0].Stable, "missing observation revokes current stability");
            detector.Expire(2.1);
            Check(detector.Candidates.Count == 0, "stale candidates disappear");
            detector.Clear();
            detector.Observe(Box(0, .099f), .1f, 5, 3);
            Check(detector.Candidates.Count == 0, "sub-10cm surfaces are not objects");
            detector.Observe(Box(0, .1f), .1f, 6, 3.15);
            Check(detector.Candidates.Count == 1, "10cm threshold is inclusive");
            detector.Clear();
            var both = Box(-.5f);
            both.AddRange(Box(.5f));
            detector.Observe(both, .1f, 7, 4);
            Check(detector.Candidates.Count == 2, "separated objects remain separate clusters");
            detector.Clear();
            var wall = new List<Vector3>();
            for (int i = 0; i < 30; i++)
                wall.Add(new Vector3(i * .04f, .3f, 0));
            detector.Observe(wall, .1f, 8, 5);
            Check(detector.Candidates.Count == 0, "broad surface rejected");
            detector.Clear();
            detector.Observe(
                new[] { new Vector3(float.NaN, .2f, 0), new Vector3(0, float.PositiveInfinity, 0), Vector3.zero },
                .1f,
                9,
                6
            );
            Check(detector.Candidates.Count == 0, "invalid coordinates and floor rejected");
            detector.Observe(box.GetRange(0, 4), .1f, 10, 6.15);
            Check(detector.Candidates.Count == 0, "four isolated samples are insufficient");

            // Height map: the scanned room is the reference; only lasting rises above it are new objects.
            var map = new DepthHeightMap();
            var room = new List<Vector2Int>();
            for (int x = -10; x < 10; x++)
            for (int z = -10; z < 10; z++)
                room.Add(new Vector2Int(x, z));
            var furniture = Square(-6, -1, 3);
            var placed = Square(4, 4, 3);
            double time = 0;
            for (int i = 0; i < 5; i++)
                HeightFrame(map, room, furniture, .4f, null, 0, time += .15);
            Check(map.KnownCells == 400, "scan records every observed cell as environment");
            var groups = map.Environment(.1f);
            Check(
                groups.Count == 1 && groups[0].Cells.Count == 9 && groups[0].Ground.x < 0,
                "existing furniture is part of the scanned environment"
            );
            map.Learning = false;
            for (int i = 0; i < 4; i++)
                HeightFrame(map, room, furniture, .4f, null, 0, time += .15);
            Check(map.FindChanges(time).Count == 0, "unchanged room (including furniture) reports nothing");
            double placedAt = time;
            HeightFrame(map, room, furniture, .4f, placed, .25f, time += .15);
            Check(map.FindChanges(time).Count == 0, "a single frame is not a change");
            while (time < placedAt + .8)
                HeightFrame(map, room, furniture, .4f, placed, .25f, time += .15);
            Check(map.FindChanges(time).Count == 0, "change must persist before it counts");
            while (time < placedAt + 1.4)
                HeightFrame(map, room, furniture, .4f, placed, .25f, time += .15);
            var changes = map.FindChanges(time);
            Check(
                changes.Count == 1
                    && changes[0].Cells.Count == 9
                    && Vector2.Distance(changes[0].Ground, new Vector2(.55f, .55f)) < .01f
                    && Mathf.Abs(changes[0].Rise - .25f) < .01f,
                "object placed on scanned floor is found where it was placed"
            );
            map.Consume(changes[0]);
            Check(map.FindChanges(time).Count == 0, "consumed change is not reported twice");
            var flicker = new DepthHeightMap();
            time = 0;
            for (int i = 0; i < 5; i++)
                HeightFrame(flicker, room, null, 0, null, 0, time += .15);
            flicker.Learning = false;
            for (int i = 0; i < 16; i++)
                HeightFrame(flicker, room, null, 0, placed, i % 2 == 0 ? .3f : 0, time += .15);
            Check(flicker.FindChanges(time).Count == 0, "flickering depth noise (half the frames) is not an object");
            var tiny = Square(0, 0, 1);
            tiny.Add(new Vector2Int(1, 0));
            for (int i = 0; i < 12; i++)
                HeightFrame(flicker, room, null, 0, tiny, .3f, time += .15);
            Check(flicker.FindChanges(time).Count == 0, "two-cell blip is below the minimum object size");
            var unseen = Square(30, 30, 3);
            var outside = new List<Vector2Int>(room);
            outside.AddRange(unseen);
            for (int i = 0; i < 12; i++)
                HeightFrame(flicker, outside, unseen, .5f, null, 0, time += .15);
            Check(
                flicker.FindChanges(time).Count == 0 && flicker.IsKnown(new Vector2(3.05f, 3.05f)),
                "objects in never-scanned cells are learned as environment, not reported"
            );
            Check(map.CommitEnvironment(time) == 9, "next round: last round's object becomes environment");
            for (int i = 0; i < 12; i++)
                HeightFrame(map, room, furniture, .4f, placed, .25f, time += .15);
            Check(
                map.FindChanges(time).Count == 0 && map.Environment(.1f).Count == 2,
                "committed object is not a new change next round"
            );
            for (int i = 0; i < 12; i++)
                HeightFrame(map, room, null, 0, placed, .25f, time += .15);
            Check(map.FindChanges(time).Count == 0, "removing furniture (height drop) is not an object");
            map.Clear();
            Check(map.KnownCells == 0 && map.Learning, "new scan clears the height map");

            var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(MoleHuntSceneSetup.SettingsPath);
            var queue = new HuntInputQueue();
            var holes = new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) };
            var round = new HuntRound(
                DesktopFloorProvider.Create(settings),
                holes,
                settings.CreateHuntRules(4),
                settings.CreateRoundRules(),
                queue,
                1
            );
            round.Start();
            round.Tick(settings.confirmationSeconds);
            var pose = new PlayerPose(new Vector3(0, 1, 0), Quaternion.identity, true);
            queue.Submit(new HuntInput(HuntInputKind.ObstacleRequested, HuntInputSource.Depth, Vector2.zero, pose, 0));
            round.Tick(0);
            Check(
                round.Simulation.Navigation.Obstacles.Count == 1 && round.LastInput.Source == HuntInputSource.Depth,
                "depth request passes shared round admission"
            );
            queue.Submit(
                new HuntInput(HuntInputKind.ObstacleRequested, HuntInputSource.TouchCorrection, holes[1], pose, 1)
            );
            round.Tick(0);
            Check(
                round.Simulation.Navigation.Obstacles.Count == 1 && round.Simulation.LastDecision.Contains("굴 보호"),
                "touch correction cannot bypass hole protection"
            );
            Check(
                round.Simulation.ObstacleDecision.Contains("굴 보호")
                    && round.Simulation.ObstacleFeedback == "물건 등록 불가 · 굴과 너무 가까움"
                    && round.Simulation.ObstacleDecisions == 2
                    && round.Simulation.LastObstaclePoint == holes[1],
                "admission keeps a debug reason and a neutral player message for each request"
            );
            queue.Submit(new HuntInput(HuntInputKind.ObstacleRequested, HuntInputSource.Depth, Vector2.zero, pose, 2));
            round.Tick(0);
            Check(
                round.Simulation.Navigation.Obstacles.Count == 1,
                "reappearing depth object cannot duplicate existing obstacle"
            );
            detector.Clear();
            round.Tick(.01f);
            Check(
                round.Simulation.Navigation.Obstacles.Count == 1,
                "clearing observations never removes admitted obstacles"
            );

            // Device-tuned height map (4 points per cell, 5 reference frames): real objects pass, depth noise does not.
            var tuned = TunedBaseline();
            for (int i = 0; i < 9; i++)
                tuned.ObserveFrame(Strip(.25f), 1 + i * .15);
            Check(tuned.FindChanges(2.2).Count == 1, "stable new object is still accepted");
            tuned.ObserveFrame(Strip(0), 2.35);
            Check(tuned.FindChanges(2.35).Count == 0, "current empty floor overrides historical high majority");
            tuned = TunedBaseline();
            for (int i = 0; i < 5; i++)
                tuned.ObserveFrame(Strip(.25f), 1 + i * .15);
            for (int i = 0; i < 4; i++)
                tuned.ObserveFrame(Strip(.25f), 2.2 + i * .15);
            Check(tuned.FindChanges(2.65).Count == 0, "unobserved gap does not count as persistent height");
            tuned = TunedBaseline();
            for (int i = 0; i < 9; i++)
                tuned.ObserveFrame(Strip(.25f), 1 + i * .15);
            tuned.ObserveFrame(new Vector3[0], 2.35);
            Check(tuned.FindChanges(2.35).Count == 0, "old cells cannot be registered in an empty frame");
            tuned = TunedBaseline(true);
            for (int i = 0; i < 9; i++)
                tuned.ObserveFrame(Strip(.25f, true), 1 + i * .15);
            Check(tuned.FindChanges(2.2).Count == 0, "diagonal noise does not join into an object");
            tuned = new DepthHeightMap { ReferenceFrames = 5, MinimumPoints = 4 };
            for (int i = 0; i < 8; i++)
                tuned.ObserveFrame(Strip(i % 2 == 0 ? 0 : .25f), i * .15);
            Check(tuned.KnownCells == 0, "unstable reference heights are not trusted");
            tuned = TunedBaseline();
            for (int i = 0; i < 9; i++)
                tuned.ObserveFrame(Strip(.25f, false, 2), 1 + i * .15);
            Check(tuned.FindChanges(2.2).Count == 0, "sparse depth noise is not accepted");
            tuned = TunedBaseline();
            var noisy = Strip(0);
            for (int i = 3; i < noisy.Count; i += 4)
                noisy[i] += Vector3.up * .3f;
            for (int i = 0; i < 9; i++)
                tuned.ObserveFrame(noisy, 1 + i * .15);
            Check(tuned.FindChanges(2.2).Count == 0, "one raised outlier per cell cannot lift an empty floor");
            tuned = new DepthHeightMap { ReferenceFrames = 5, MinimumPoints = 4 };
            for (int i = 0; i < 5; i++)
                tuned.ObserveFrame(Strip(i == 2 ? .4f : 0), i * .15);
            Check(
                tuned.Environment(.1f).Count == 0,
                "one noisy scan frame does not create furniture (median of frames)"
            );

            // Hand registration outline: raised points of a small 12 x 8 cm box at (1, .5), floor points and a second object nearby.
            var scene = new List<Vector3>();
            for (float x = .94f; x <= 1.061f; x += .02f)
            for (float z = .46f; z <= .541f; z += .02f)
                scene.Add(new Vector3(x, .06f, z));
            for (float x = 0; x <= 2; x += .05f)
            for (float z = 0; z <= 1; z += .05f)
                scene.Add(new Vector3(x, .005f, z));
            for (float x = 1.5f; x <= 1.6f; x += .02f)
                scene.Add(new Vector3(x, .3f, .5f));
            var smallBox = ObjectFootprint.Outline(scene, new Vector2(1, .43f), .4f, .04f);
            Check(
                smallBox != null
                    && smallBox.All(q => q.x >= .939f && q.x <= 1.061f && q.y >= .459f && q.y <= .541f)
                    && Vector2.Distance(ObjectFootprint.Centre(smallBox), new Vector2(1, .5f)) < .02f,
                "outline wraps only the aimed small object, not the floor or the object 0.5m away"
            );
            Check(
                ObjectFootprint.Outline(scene, new Vector2(.3f, .3f), .3f, .04f) == null,
                "bare floor gives no measured outline"
            );
            // A 40 x 30 cm bag turned 30 degrees, on a floor measured 3 cm above the board with +/-2 cm noise.
            var bagScene = new List<Vector3>();
            var rng = new System.Random(3);
            var bagU = new Vector2(Mathf.Cos(30 * Mathf.Deg2Rad), Mathf.Sin(30 * Mathf.Deg2Rad));
            var bagV = new Vector2(-bagU.y, bagU.x);
            for (float x = -.5f; x <= .5f; x += .02f)
            for (float z = -.5f; z <= .5f; z += .02f)
            {
                var g = new Vector2(x, z);
                float a = Vector2.Dot(g, bagU),
                    b = Vector2.Dot(g, bagV);
                bool bag = Mathf.Abs(a) <= .2f && Mathf.Abs(b) <= .15f;
                bagScene.Add(new Vector3(x, (bag ? .15f : .03f) + (float)(rng.NextDouble() - .5) * .04f, z));
            }
            var bagBox = ObjectFootprint.Outline(bagScene, Vector2.zero, .4f, .06f);
            float bagLong = 0,
                bagShort = 0;
            if (bagBox != null)
                foreach (var q in bagBox)
                {
                    bagLong = Mathf.Max(bagLong, Mathf.Abs(Vector2.Dot(q, bagU)));
                    bagShort = Mathf.Max(bagShort, Mathf.Abs(Vector2.Dot(q, bagV)));
                }
            Check(
                bagBox != null && bagLong > .15f && bagLong < .24f && bagShort > .11f && bagShort < .19f,
                "a turned rectangular object gets a turned box about its size, not a floor-wide blob"
            );
            // Colour: a 40 x 30 cm green bag whose outer 6 cm droop below the height threshold, on a grey floor.
            var droop = new List<Vector3>();
            var drooped = new List<(Vector3 point, Color color)>();
            for (float x = -.5f; x <= .5f; x += .02f)
            for (float z = -.5f; z <= .5f; z += .02f)
            {
                bool body = Mathf.Abs(x) <= .14f && Mathf.Abs(z) <= .09f,
                    edge = !body && Mathf.Abs(x) <= .2f && Mathf.Abs(z) <= .15f;
                var dp = new Vector3(
                    x,
                    body ? .15f
                        : edge ? .03f
                        : 0,
                    z
                );
                droop.Add(dp);
                drooped.Add((dp, body || edge ? new Color(.45f, .55f, .1f) : new Color(.75f, .75f, .72f)));
            }
            var depthOnly = ObjectFootprint.Outline(droop, Vector2.zero, .4f, .06f);
            var withColor = ObjectFootprint.Outline(droop, Vector2.zero, .4f, .06f, colored: drooped);
            float Width(Vector2[] outline)
            {
                float m = 0;
                foreach (var q in outline)
                    m = Mathf.Max(m, Mathf.Abs(q.x));
                return m;
            }
            Check(
                depthOnly != null
                    && withColor != null
                    && Width(depthOnly) < .16f
                    && Width(withColor) > .17f
                    && Width(withColor) < .22f,
                "colour recovers drooping edges that depth alone misses, within the margin"
            );
            var square = ObjectFootprint.Hull(
                new List<Vector2>
                {
                    Vector2.zero,
                    Vector2.right,
                    Vector2.one,
                    Vector2.up,
                    new Vector2(.5f, .5f),
                    new Vector2(.5f, 0),
                }
            );
            Check(square.Length == 4, "hull drops interior and collinear points");
            return new { passed = checks.Count, checks = checks.ToArray() };
        }

        public static string LiveStatus { get; private set; }

        public static string BeginLive()
        {
            LiveStatus = "running";
            _ = Live();
            return LiveStatus;
        }

        static async Task Live()
        {
            try
            {
                int before = Time.frameCount;
                await Task.Delay(1200);
                if (Time.frameCount <= before + 3)
                    throw new Exception("Editor frames are not advancing");
                var app = UnityEngine.Object.FindAnyObjectByType<HuntSession>();
                if (!app || !app.Depth || app.Depth.CanDeliver)
                    throw new Exception("PC depth adapter must not deliver physical input");
                app.hud.enabled = false;
                var hud = app.GetComponent<PhoneTestHud>();
                if (!hud)
                    hud = app.gameObject.AddComponent<PhoneTestHud>();
                hud.app = app;
                hud.depthTab = true;
                hud.hapticTab = false;
                app.Depth.CorrectAtCentre();
                if (app.Depth.Requests != 0)
                    throw new Exception("Unarmed correction delivered input");
                LiveStatus =
                    $"passed=3; frame advance={Time.frameCount - before}; preview ready; no physical depth verified";
            }
            catch (Exception e)
            {
                LiveStatus = "failed: " + e;
                Debug.LogException(e);
            }
        }
    }
}
