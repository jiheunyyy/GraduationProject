using System;
using System.Collections.Generic;
using MoleHunt.Prototype.Core;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace MoleHunt.Prototype
{
    public sealed class PhoneDepthInput : MonoBehaviour
    {
        PrototypeBootstrap app;
        ARCameraManager cameraManager;
        AROcclusionManager occlusion;
        readonly List<Vector3> elevated = new List<Vector3>();
        readonly List<Vector3> floor = new List<Vector3>();
        readonly HashSet<int> attempted = new HashSet<int>();
        readonly HashSet<int> pixels = new HashSet<int>();
        double nextSample, lastFrameAt, lastDepthTimestamp = double.NegativeInfinity;
        int lastSound;
        public readonly DepthObjectDetector Detector = new DepthObjectDetector();
        public IReadOnlyList<Vector3> Elevated => elevated;
        public IReadOnlyList<Vector3> Floor => floor;
        public bool Running = true, AutoRegister, CorrectionArmed;
        public int Confidence = 128;
        public int Frames { get; private set; }
        public int Sampled { get; private set; }
        public int Reliable { get; private set; }
        public int Requests { get; private set; }
        public double ProcessingMs { get; private set; }
        public string Status { get; private set; } = "바닥에 기준점을 배치하세요.";
        public string Delivery { get; private set; } = "자동 등록 시험 꺼짐 · 인식 표시만 합니다.";
        public string Format { get; private set; } = "아직 깊이 영상 없음";
        public bool SoundPriority => Time.realtimeSinceStartupAsDouble < priorityUntil;
        double priorityUntil;

        public void Initialize(PrototypeBootstrap owner)
        {
            app = owner;
            if (app.Desktop) { Status = "PC에서는 실제 깊이를 받을 수 없습니다."; return; }
            cameraManager = app.arInput.playerCamera.GetComponent<ARCameraManager>();
            occlusion = cameraManager.GetComponent<AROcclusionManager>();
            if (!occlusion) occlusion = cameraManager.gameObject.AddComponent<AROcclusionManager>();
            occlusion.requestedEnvironmentDepthMode = EnvironmentDepthMode.Fastest;
            occlusion.environmentDepthTemporalSmoothingRequested = false;
            // Read depth without hiding the diagnostic markers behind the objects being inspected.
            occlusion.requestedOcclusionPreferenceMode = OcclusionPreferenceMode.NoOcclusion;
            cameraManager.frameReceived += OnFrame;
        }

        public void ResetTrial()
        {
            Detector.Clear(); elevated.Clear(); floor.Clear(); attempted.Clear();
            Frames = Sampled = Reliable = Requests = 0;
            lastDepthTimestamp = double.NegativeInfinity; lastFrameAt = 0;
            CorrectionArmed = false;
        }
        public void SetAutoRegister(bool value)
        {
            AutoRegister = value; attempted.Clear();
            Delivery = value ? "자동 등록 시험 켜짐 · 게임 진행 중 안정 후보만 요청합니다." : "자동 등록 시험 꺼짐 · 인식 표시만 합니다.";
        }
        public void NewRound() { SetAutoRegister(false); CorrectionArmed = false; }
        void ClearObservations() { Detector.Clear(); elevated.Clear(); floor.Clear(); Reliable = Sampled = 0; }
        void Update()
        {
            if (!app) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (app.Sensors.Detector.MicImpacts != lastSound)
            {
                lastSound = app.Sensors.Detector.MicImpacts; priorityUntil = now + 1;
                // Sound only speeds up the next depth inspection. It never creates an obstacle.
                nextSample = 0;
            }
            Detector.Expire(now);
            if (!Running || !app.arInput.Tracking || now - lastFrameAt > .75)
            {
                ClearObservations();
                if (!app.Desktop && (!Running || !app.arInput.Tracking))
                    Status = !Running ? "깊이 시험 중지" : "바닥 기준점 / AR 추적 대기";
                else if (!app.Desktop && Status.StartsWith("깊이 수신")) Status = "새 깊이 영상 대기 · 폰을 천천히 옆으로 움직이세요.";
            }
        }
        void OnFrame(ARCameraFrameEventArgs args)
        {
            if (!isActiveAndEnabled || !Running || !app.arInput.Tracking) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (now < nextSample) return;
            nextSample = now + (SoundPriority ? .08 : .15);
            if (occlusion.descriptor?.environmentDepthImageSupported == Supported.Unsupported)
            { Status = "이 기기는 깊이 데이터를 지원하지 않습니다."; return; }
            if (!args.displayMatrix.HasValue || !args.timestampNs.HasValue) { Status = "카메라 좌표 / 시간 정보 대기"; return; }
            if (!occlusion.TryAcquireRawEnvironmentDepthCpuImage(out var depth)) { Status = "Raw Depth 대기 · 옆으로 천천히 스캔하세요."; return; }
            using (depth)
            {
                if (!occlusion.TryAcquireEnvironmentDepthConfidenceCpuImage(out var confidence)) { Status = "깊이 신뢰도 영상 대기"; return; }
                using (confidence)
                {
                    Format = $"{depth.width}×{depth.height} {depth.format}";
                    if (depth.format != XRCpuImage.Format.DepthUint16 || confidence.format != XRCpuImage.Format.OneComponent8
                        || depth.width != confidence.width || depth.height != confidence.height || depth.planeCount < 1 || confidence.planeCount < 1)
                    { Status = "지원하지 않는 깊이 / 신뢰도 형식"; return; }
                    if (Math.Abs(depth.timestamp - confidence.timestamp) > .03 || Math.Abs(args.timestampNs.Value * 1e-9 - depth.timestamp) > .5)
                    { Status = "오래되었거나 서로 맞지 않는 영상 제외"; return; }
                    if (depth.timestamp <= lastDepthTimestamp) return;
                    lastDepthTimestamp = depth.timestamp;
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    Read(depth, confidence, args.displayMatrix.Value, now);
                    watch.Stop(); ProcessingMs = watch.Elapsed.TotalMilliseconds;
                }
            }
        }
        void Read(XRCpuImage depth, XRCpuImage confidence, Matrix4x4 display, double now)
        {
            var d = depth.GetPlane(0); var c = confidence.GetPlane(0);
            if (d.pixelStride < 2 || c.pixelStride < 1) { Status = "깊이 픽셀 간격 오류"; return; }
            elevated.Clear(); floor.Clear(); pixels.Clear(); Sampled = Reliable = 0;
            var camera = app.arInput.playerCamera;
            Matrix4x4 inverseProjection = camera.projectionMatrix.inverse;
            var frame = app.Frame;
            // Screen-aligned sampling uses the same crop/rotation as the AR background.
            for (int y = 0; y < 60; y++) for (int x = 0; x < 80; x++)
            {
                var viewport = new Vector2((x + .5f) / 80, (y + .5f) / 60);
                var uv = DepthObjectDetector.ImageUv(display, viewport);
                if (!(uv.x >= 0 && uv.x < 1 && uv.y >= 0 && uv.y < 1)) continue;
                int px = (int)(uv.x * depth.width), py = (int)(uv.y * depth.height);
                if (!pixels.Add(py * depth.width + px)) continue;
                int di = py * d.rowStride + px * d.pixelStride, ci = py * c.rowStride + px * c.pixelStride;
                if (di + 1 >= d.data.Length || ci >= c.data.Length) continue;
                Sampled++;
                float metres = (d.data[di] | d.data[di + 1] << 8) * .001f;
                if (metres < .25f || metres > 3 || c.data[ci] < Confidence) continue;
                Reliable++;
                var local = DepthObjectDetector.CameraPoint(inverseProjection, viewport, metres);
                var p = frame.ToLocal(camera.transform.TransformPoint(local));
                if (!DepthObjectDetector.Finite(p) || local.magnitude > 3 || (app.Grid == null || !app.Grid.IsWalkable(new Vector2(p.x, p.z)))) continue;
                if (Mathf.Abs(p.y) <= .05f) { if (floor.Count < 300) floor.Add(p); }
                else if (p.y >= app.settings.obstacleMinimumHeight && p.y <= 1.2f) elevated.Add(p);
            }
            Detector.Observe(elevated, app.settings.obstacleMinimumHeight, depth.timestamp, now);
            Frames++; lastFrameAt = now;
            Status = "깊이 수신 중 · 노랑 후보 / 초록 안정 / 하늘색 바닥";
            if (AutoRegister && CanDeliver)
            {
                // At most one expensive A* admission request per depth frame.
                DepthCandidate selected = null; float best = float.PositiveInfinity;
                foreach (var candidate in Detector.Candidates)
                {
                    if (!candidate.Stable || attempted.Contains(candidate.Id)) continue;
                    bool registered = false;
                    foreach (var point in app.Simulation.Navigation.Obstacles)
                        if (Vector2.Distance(point, candidate.Ground) < app.settings.obstacleRadius) { registered = true; break; }
                    if (registered) { attempted.Add(candidate.Id); continue; }
                    var v = camera.WorldToViewportPoint(frame.ToWorld(candidate.Ground));
                    float score = (new Vector2(v.x, v.y) - new Vector2(.5f, .5f)).sqrMagnitude;
                    if (score < best) { best = score; selected = candidate; }
                }
                if (selected != null) { attempted.Add(selected.Id); Deliver(selected.Ground, PrototypeInputSource.Depth); }
            }
        }
        public bool CanDeliver => app && app.arInput.Tracking && !app.Sensors.FreezeGame && app.Round?.Phase == RoundPhase.Playing;
        void Deliver(Vector2 point, PrototypeInputSource source)
        {
            if (!CanDeliver) { Delivery = "게임 시작 + 게임 진행 켜기 + AR 추적이 필요합니다."; return; }
            app.Inputs.Submit(new PrototypeInput(PrototypeInputKind.ObstacleRequested, source, point, app.arInput.Pose, Time.realtimeSinceStartupAsDouble));
            Requests++; Delivery = $"{source} 등록 요청 ({point.x:F2}, {point.y:F2}) · 승인 여부는 게임 판정 확인";
        }
        public void CorrectAtCentre()
        {
            if (!CorrectionArmed || !CanDeliver) { Delivery = "인식 실패 보정을 켜고 게임을 진행하세요."; return; }
            var camera = app.arInput.playerCamera;
            var ray = camera.ViewportPointToRay(new Vector3(.5f, .5f));
            var plane = new Plane(Vector3.up, app.Frame.Origin);
            if (!plane.Raycast(ray, out float distance) || distance > 3)
            { Delivery = "3m 이내 바닥의 물건 밑부분을 중앙에 맞추세요."; return; }
            Deliver(app.Frame.GroundPoint(ray.GetPoint(distance)), PrototypeInputSource.TouchCorrection);
        }
        void OnApplicationPause(bool paused) { if (paused) { ClearObservations(); SetAutoRegister(false); CorrectionArmed = false; } }
        void OnDisable() { ClearObservations(); AutoRegister = false; }
        void OnDestroy() { if (cameraManager) cameraManager.frameReceived -= OnFrame; }
    }
}
