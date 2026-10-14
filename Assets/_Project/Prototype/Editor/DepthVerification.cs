using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MoleHunt.Prototype.Core;
using UnityEditor;
using UnityEngine;

namespace MoleHunt.Prototype.Editor
{
    public static class DepthVerification
    {
        static List<string> checks;
        static void Check(bool value, string name) { if (!value) throw new Exception("FAILED: " + name); checks.Add(name); }
        static List<Vector3> Box(float x = 0, float height = .2f)
        {
            var points = new List<Vector3>();
            for (int z = 0; z < 4; z++) for (int i = 0; i < 4; i++) points.Add(new Vector3(x + i * .04f, height, z * .04f));
            return points;
        }
        public static object Run()
        {
            checks = new List<string>();
            var p = Matrix4x4.Perspective(60, 1.7f, .01f, 100);
            foreach (var uv in new[] { new Vector2(.5f, .5f), new Vector2(.1f, .9f) })
            {
                Vector3 point = DepthObjectDetector.CameraPoint(p.inverse, uv, 2);
                Vector4 clip = p * new Vector4(point.x, point.y, -point.z, 1);
                Check(Mathf.Abs(point.z - 2) < .0001f && Vector2.Distance(uv, new Vector2(clip.x / clip.w * .5f + .5f, clip.y / clip.w * .5f + .5f)) < .0001f,
                    "depth-axis unprojection round trip " + uv);
            }
            Check(DepthObjectDetector.CameraPoint(p.inverse, new Vector2(.9f, .9f), 2).magnitude > 2.2f, "edge depth is not normalized-ray length");
            Matrix4x4 display = Matrix4x4.zero; display.m01 = -1; display.m10 = 1; display.m21 = 1;
            Check(Vector2.Distance(DepthObjectDetector.ImageUv(display, new Vector2(.2f, .7f)), new Vector2(.7f, .8f)) < .0001f, "display row-vector rotation and translation");
            var frame = new BoardFrame(new Vector3(3, .7f, -2), 73);
            var local = new Vector3(.4f, .2f, -.3f);
            Check(Vector3.Distance(frame.ToLocal(frame.ToWorld(local)), local) < .0001f, "height uses anchor floor and yaw without scale drift");
            var detector = new DepthObjectDetector(); var box = Box();
            detector.Observe(box, .1f, 1, 1); detector.Observe(box, .1f, 1, 1.1);
            Check(detector.Candidates.Count == 1 && !detector.Candidates[0].Stable && detector.Candidates[0].Hits == 1, "duplicate depth timestamp cannot establish stability");
            detector.Observe(box, .1f, 2, 1.15); detector.Observe(box, .1f, 3, 1.3);
            Check(detector.Candidates[0].Stable, "three fresh observations establish stability");
            detector.Observe(new List<Vector3>(), .1f, 4, 1.45);
            Check(!detector.Candidates[0].Stable, "missing observation revokes current stability");
            detector.Expire(2.1); Check(detector.Candidates.Count == 0, "stale candidates disappear");
            detector.Clear(); detector.Observe(Box(0, .099f), .1f, 5, 3);
            Check(detector.Candidates.Count == 0, "sub-10cm surfaces are not objects");
            detector.Observe(Box(0, .1f), .1f, 6, 3.15);
            Check(detector.Candidates.Count == 1, "10cm threshold is inclusive");
            detector.Clear(); var both = Box(-.5f); both.AddRange(Box(.5f)); detector.Observe(both, .1f, 7, 4);
            Check(detector.Candidates.Count == 2, "separated objects remain separate clusters");
            detector.Clear(); var wall = new List<Vector3>(); for (int i = 0; i < 30; i++) wall.Add(new Vector3(i * .04f, .3f, 0));
            detector.Observe(wall, .1f, 8, 5); Check(detector.Candidates.Count == 0, "broad surface rejected");
            detector.Clear(); detector.Observe(new[] { new Vector3(float.NaN, .2f, 0), new Vector3(0, float.PositiveInfinity, 0), Vector3.zero }, .1f, 9, 6);
            Check(detector.Candidates.Count == 0, "invalid coordinates and floor rejected");
            detector.Observe(box.GetRange(0, 4), .1f, 10, 6.15); Check(detector.Candidates.Count == 0, "four isolated samples are insufficient");

            var settings = AssetDatabase.LoadAssetAtPath<PrototypeSettings>(PrototypeSceneSetup.SettingsPath);
            var queue = new PrototypeInputQueue();
            var holes = new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) };
            var round = new HuntRound(DesktopFloorProvider.Create(settings), holes, settings.CreateHuntRules(4), settings.CreateRoundRules(), queue, 1);
            round.Start(); round.Tick(settings.confirmationSeconds);
            var pose = new PlayerPose(new Vector3(0, 1, 0), Quaternion.identity, true);
            queue.Submit(new PrototypeInput(PrototypeInputKind.ObstacleRequested, PrototypeInputSource.Depth, Vector2.zero, pose, 0)); round.Tick(0);
            Check(round.Simulation.Navigation.Obstacles.Count == 1 && round.LastInput.Source == PrototypeInputSource.Depth, "depth request passes shared round admission");
            queue.Submit(new PrototypeInput(PrototypeInputKind.ObstacleRequested, PrototypeInputSource.TouchCorrection, holes[1], pose, 1)); round.Tick(0);
            Check(round.Simulation.Navigation.Obstacles.Count == 1 && round.Simulation.LastDecision.Contains("굴 보호"), "touch correction cannot bypass hole protection");
            Check(round.Simulation.ObstacleDecision.Contains("굴 보호") && round.Simulation.ObstacleFeedback == "물건 등록 불가 · 굴과 너무 가까움"
                && round.Simulation.ObstacleDecisions == 2 && round.Simulation.LastObstaclePoint == holes[1],
                "admission keeps a debug reason and a neutral player message for each request");
            queue.Submit(new PrototypeInput(PrototypeInputKind.ObstacleRequested, PrototypeInputSource.Depth, Vector2.zero, pose, 2)); round.Tick(0);
            Check(round.Simulation.Navigation.Obstacles.Count == 1, "reappearing depth object cannot duplicate existing obstacle");
            detector.Clear(); round.Tick(.01f);
            Check(round.Simulation.Navigation.Obstacles.Count == 1, "clearing observations never removes admitted obstacles");
            return new { passed = checks.Count, checks = checks.ToArray() };
        }
        public static string LiveStatus { get; private set; }
        public static string BeginLive() { LiveStatus = "running"; _ = Live(); return LiveStatus; }
        static async Task Live()
        {
            try
            {
                int before = Time.frameCount;
                await Task.Delay(1200);
                if (Time.frameCount <= before + 3) throw new Exception("Editor frames are not advancing");
                var app = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
                if (!app || !app.Depth || app.Depth.CanDeliver) throw new Exception("PC depth adapter must not deliver physical input");
                app.hud.enabled = false;
                var hud = app.GetComponent<PhoneTestHud>(); if (!hud) hud = app.gameObject.AddComponent<PhoneTestHud>();
                hud.app = app; hud.depthTab = true; hud.hapticTab = false;
                app.Depth.CorrectAtCentre();
                if (app.Depth.Requests != 0) throw new Exception("Unarmed correction delivered input");
                LiveStatus = $"passed=3; frame advance={Time.frameCount - before}; preview ready; no physical depth verified";
            }
            catch (Exception e) { LiveStatus = "failed: " + e; Debug.LogException(e); }
        }
    }
}
