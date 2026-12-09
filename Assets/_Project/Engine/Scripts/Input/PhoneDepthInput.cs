using System;
using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ArHunt
{
    public sealed class PhoneDepthInput : MonoBehaviour
    {
        HuntSession app;
        ARCameraManager cameraManager;
        AROcclusionManager occlusion;
        readonly List<Vector3> elevated = new List<Vector3>();
        readonly List<Vector3> floor = new List<Vector3>(),
            heightPoints = new List<Vector3>();
        double nextSummary,
            nextMarks,
            nextNearLog;
        readonly HashSet<int> pixels = new HashSet<int>();
        double nextSample,
            lastFrameAt,
            lastDepthTimestamp = double.NegativeInfinity;
        public readonly DepthObjectDetector Detector = new DepthObjectDetector();

        // Recent raised depth points (board x, height, z) for outlining an object the player registers by hand.
        internal readonly List<(Vector3 point, double time)> recentRaised = new List<(Vector3, double)>();

        // The same depth points with their camera colour, collected only while placing an obstacle.
        readonly List<(Vector3 point, Color color, double time)> recentColored = new List<(Vector3, Color, double)>();
        readonly ArCameraImageMapping imageMapping = new ArCameraImageMapping();
        ARSession session;
        byte[] colorBuffer;
        int colorWidth,
            colorHeight;
        bool colorReady;

        bool CaptureColor()
        {
            if (!session)
                session = app.arSession ? app.arSession.GetComponent<ARSession>() : null;
            if (!session || !cameraManager.TryAcquireLatestCpuImage(out var image))
                return false;
            using (image)
            {
                if (!imageMapping.Update(session, cameraManager, app.arInput.playerCamera))
                    return false;
                colorWidth = Mathf.Min(160, image.width);
                colorHeight = Mathf.RoundToInt(colorWidth * image.height / (float)image.width);
                var conversion = new XRCpuImage.ConversionParams
                {
                    inputRect = new RectInt(0, 0, image.width, image.height),
                    outputDimensions = new Vector2Int(colorWidth, colorHeight),
                    outputFormat = TextureFormat.RGB24,
                    transformation = XRCpuImage.Transformation.None,
                };
                using (
                    var data = new Unity.Collections.NativeArray<byte>(
                        image.GetConvertedDataSize(conversion),
                        Unity.Collections.Allocator.Temp
                    )
                )
                {
                    image.Convert(conversion, data);
                    if (colorBuffer == null || colorBuffer.Length != data.Length)
                        colorBuffer = new byte[data.Length];
                    data.CopyTo(colorBuffer);
                }
                return true;
            }
        }

        Color ColorAt(Vector2 depthUv)
        {
            var uv = imageMapping.CameraUv(depthUv);
            int x = Mathf.Clamp((int)(uv.x * colorWidth), 0, colorWidth - 1),
                y = Mathf.Clamp((int)(uv.y * colorHeight), 0, colorHeight - 1);
            int i = (y * colorWidth + x) * 3;
            return new Color(colorBuffer[i] / 255f, colorBuffer[i + 1] / 255f, colorBuffer[i + 2] / 255f);
        }

        readonly List<(Vector2 centre, Vector2[] outline)> outlines = new List<(Vector2, Vector2[])>();
        ToolController Tools => app.Tools;
        public string Feedback => Tools.Feedback;
        public double FeedbackUntil => Tools.FeedbackUntil;
        public bool HasPlacementPreview => Tools.HasPlacementPreview;
        public bool PlacementValid => Tools.PlacementValid;
        public Vector2 PlacementPoint => Tools.PlacementPoint;
        public Vector2[] PlacementOutline => Tools.PlacementOutline;
        public string PlacementHint => Tools.PlacementHint;
        public bool RegistrationPending => Tools.RegistrationPending;
        public double DepthTimestamp => lastDepthTimestamp;
        public string RawDepthStatus { get; private set; } = "미수신";
        public string OcclusionDepthStatus { get; private set; } = "미수신";
        double lastOcclusionFrame = double.NegativeInfinity;
        double lastRawFrame = double.NegativeInfinity;

        /// <summary>Measured floor outline, or null when depth cannot establish the object's boundary.</summary>
        public Vector2[] OutlineAt(Vector2 point)
        {
            foreach (var o in outlines)
                if ((o.centre - point).sqrMagnitude < .000001f)
                    return o.outline;
            return null;
        }

        /// <summary>A released obstacle or sensor takes its outline with it, so a later registration at the same spot shows its own object.</summary>
        public void ForgetOutline(Vector2 point) => outlines.RemoveAll(o => (o.centre - point).sqrMagnitude < .000001f);

        public void RememberOutline(Vector2 point, Vector2[] outline)
        {
            ForgetOutline(point);
            outlines.Add((point, outline));
        }

        public Vector2[] MeasureOutline(Vector2 point)
        {
            double now = Time.realtimeSinceStartupAsDouble;
            recentRaised.RemoveAll(r => now - r.time > app.settings.obstacleOutlineSeconds);
            recentColored.RemoveAll(r => now - r.time > app.settings.obstacleOutlineSeconds);
            var points = new List<Vector3>(recentRaised.Count);
            foreach (var sample in recentRaised)
                points.Add(sample.point);
            var colored = new List<(Vector3 point, Color color)>(recentColored.Count);
            foreach (var sample in recentColored)
                colored.Add((sample.point, sample.color));
            return ObjectFootprint.Outline(
                points,
                point,
                app.settings.obstacleOutlineSearchRadius,
                app.settings.obstacleOutlineMinimumHeight,
                colored: colored.Count > 0 ? colored : null
            );
        }

        /// <summary>Scanned room heights; objects are cells that rose above it during the game. Kept across rounds of the same scan.</summary>
        public readonly DepthHeightMap Heights = new DepthHeightMap();
        public IReadOnlyList<Vector3> Elevated => elevated;
        public IReadOnlyList<Vector3> Floor => floor;
        public bool Running = true;
        public bool CorrectionArmed
        {
            get => Tools.Mode == ToolMode.Placement;
            set => Tools.SetMode(ToolMode.Placement, value);
        }
        public bool ChoosingInstallation => Tools.Mode == ToolMode.Menu;
        public bool PlacementPaused => Tools.Paused;

        public void SetInstallationMenu(bool open) => Tools.SetMode(ToolMode.Menu, open);

        public void BeginPlacement() => Tools.BeginPlacement(Tools.Installation);

        public void CancelPlacement() => Tools.SetMode(ToolMode.Placement, false);

        public int Confidence
        {
            get => app.settings.obstacleDepthConfidence;
            set => app.settings.obstacleDepthConfidence = value;
        }
        public int Frames { get; private set; }
        public int Sampled { get; private set; }
        public int Reliable { get; private set; }
        public int Requests => Tools.Requests;
        public int OutsideFloorSkips { get; private set; }
        public int NearPlayerSkips { get; private set; }
        public IReadOnlyList<string> Log => Tools.Log;
        public double ProcessingMs { get; private set; }

        /// <summary>What the depth input is doing or waiting for, in words for the test panel.</summary>
        public string Status
        {
            get => status;
            private set
            {
                status = value;
                receiving = false;
            }
        }

        string status = "바닥에 기준점을 배치해 주세요.";

        /// <summary>True while the last thing reported was a processed depth frame; any other status clears it.</summary>
        bool receiving;
        public string Delivery => Tools.Delivery;
        public string Format { get; private set; } = "아직 깊이 영상 없음";

        public void Initialize(HuntSession owner)
        {
            app = owner;
            var s = app.settings;
            Detector.Cell = Mathf.Max(.01f, s.obstacleClusterCell);
            Detector.MaximumHeight = s.obstacleMaximumHeight;
            Detector.MaximumWidth = s.obstacleMaximumWidth;
            Detector.MatchDistance = s.obstacleMatchDistance;
            Detector.HitGap = s.obstacleHitGap;
            Detector.ExpirySeconds = s.obstacleExpirySeconds;
            Detector.MinimumSamples = s.obstacleMinimumSamples;
            Detector.StableFrames = Mathf.Max(1, s.obstacleStableFrames);
            Detector.MaximumCandidates = s.obstacleMaximumCandidates;
            Heights.Cell = Detector.Cell;
            Heights.Rise = s.obstacleMinimumHeight;
            Heights.PersistSeconds = s.obstacleChangePersistSeconds;
            Heights.MinimumFraction = s.obstacleChangeFraction;
            Heights.MinimumCells = Mathf.Max(1, s.obstacleChangeMinimumCells);
            Heights.ReferenceFrames = Mathf.Max(GameSettings.MinimumObstacleReferenceFrames, s.obstacleReferenceFrames);
            Heights.MinimumPoints = 4;
            if (!app.Platform.HasArCamera)
            {
                Status = "PC에서는 실제 깊이를 받을 수 없어요.";
                return;
            }
            cameraManager = app.arInput.playerCamera.GetComponent<ARCameraManager>();
            occlusion = cameraManager.GetComponent<AROcclusionManager>();
            if (!occlusion)
                occlusion = cameraManager.gameObject.AddComponent<AROcclusionManager>();
            // Floor and obstacle measurements need raw depth even when the game keeps its holes fully visible.
            occlusion.requestedEnvironmentDepthMode = s.arOcclusionDepthMode;
            occlusion.environmentDepthTemporalSmoothingRequested = true;
            occlusion.requestedOcclusionPreferenceMode = s.arOcclusion
                ? OcclusionPreferenceMode.PreferEnvironmentOcclusion
                : OcclusionPreferenceMode.NoOcclusion;
            Debug.Log(
                $"[AR] occlusion={occlusion.requestedOcclusionPreferenceMode} depth={occlusion.requestedEnvironmentDepthMode} smoothing=true"
            );
            cameraManager.frameReceived += OnFrame;
        }

        public void ResetTrial()
        {
            Detector.Clear();
            elevated.Clear();
            floor.Clear();
            heightPoints.Clear();
            Frames = Sampled = Reliable = 0;
            lastDepthTimestamp = double.NegativeInfinity;
            lastFrameAt = 0;
            OutsideFloorSkips = NearPlayerSkips = 0;
            outlines.Clear();
        }

        /// <summary>Starts a new environment record (new scan or new board origin).</summary>
        public void ClearBaseline()
        {
            Heights.Clear();
            existingMarks.Clear();
            Debug.Log("[DepthObstacle] height map cleared (new scan)");
        }

        readonly List<Vector3> existingMarks = new List<Vector3>();

        /// <summary>Board positions (x, height, z) of raised furniture in the scanned environment, for the scan screen.</summary>
        public IReadOnlyList<Vector3> ExistingMarks => existingMarks;

        public void NewRound()
        {
            // Objects placed during the previous round are still on the floor: they become the next round's environment.
            int committed = Heights.CommitEnvironment(Time.realtimeSinceStartupAsDouble);
            if (committed > 0)
                Debug.Log(
                    $"[DepthObstacle] {committed} changed cell(s) from the previous round added to the environment"
                );
            Running = true;
            ResetTrial();
        }

        void ClearObservations()
        {
            Detector.Clear();
            elevated.Clear();
            floor.Clear();
            heightPoints.Clear();
            recentRaised.Clear();
            recentColored.Clear();
            Reliable = Sampled = 0;
        }

        void Update()
        {
            if (!app)
                return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (now - lastOcclusionFrame > 1)
                OcclusionDepthStatus = "새 프레임 대기";
            if (now - lastRawFrame > 1)
                RawDepthStatus = "새 프레임 대기";
            Detector.Expire(now);
            if (!Running || !app.arInput.Tracking || now - lastFrameAt > app.settings.obstacleExpirySeconds)
            {
                ClearObservations();
                if (app.Platform.HasArCamera && (!Running || !app.arInput.Tracking))
                    Status = !Running ? "깊이 시험 중지" : "바닥 기준점 / AR 추적 대기";
                else if (app.Platform.HasArCamera && receiving)
                    Status = "새 깊이 영상 대기 · 폰을 천천히 옆으로 움직여 주세요.";
            }
        }

        void OnFrame(ARCameraFrameEventArgs args)
        {
            if (!isActiveAndEnabled || !Running || !app.arInput.Tracking)
                return;
            if (app.Opening || app.Round?.Finished == true || app.Pauses.Contains(PauseReason.Settings))
                return;
            bool scanning = !app.FloorScanner.Frozen;
            bool activeHunt = app.Round?.Phase == RoundPhase.Playing;
            if (!scanning && !activeHunt && !app.DiagnosticsOpen)
                return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (now < nextSample)
                return;
            bool intensive = CorrectionArmed || app.DiagnosticsOpen;
            nextSample = now + (intensive ? app.settings.obstacleSampleInterval : app.settings.idleDepthInterval);
            // Observe the rendering depth independently of raw-depth availability and confidence filtering.
            if (app.DiagnosticsOpen && occlusion.TryAcquireEnvironmentDepthCpuImage(out var renderedDepth))
            {
                using (renderedDepth)
                {
                    lastOcclusionFrame = now;
                    OcclusionDepthStatus =
                        $"수신 {renderedDepth.width}×{renderedDepth.height} · 텍스처 {(occlusion.TryGetEnvironmentDepthTexture(out _) ? "있음" : "없음")} · {occlusion.currentOcclusionPreferenceMode}";
                }
            }
            if (occlusion.descriptor?.environmentDepthImageSupported == Supported.Unsupported)
            {
                Status = "이 기기는 깊이 데이터를 지원하지 않아요.";
                return;
            }
            if (!args.displayMatrix.HasValue || !args.timestampNs.HasValue)
            {
                Status = "카메라 좌표 / 시간 정보 대기";
                return;
            }
            if (!occlusion.TryAcquireRawEnvironmentDepthCpuImage(out var depth))
            {
                RawDepthStatus = "미수신";
                Status = "Raw Depth 대기 · 옆으로 천천히 스캔해 주세요.";
                return;
            }
            using (depth)
            {
                RawDepthStatus = $"수신 {depth.width}×{depth.height}";
                lastRawFrame = now;
                if (!occlusion.TryAcquireEnvironmentDepthConfidenceCpuImage(out var confidence))
                {
                    RawDepthStatus += " · 신뢰도 없음";
                    Status = "깊이 신뢰도 영상 대기";
                    return;
                }
                using (confidence)
                {
                    Format = $"{depth.width}×{depth.height} {depth.format}";
                    if (
                        depth.format != XRCpuImage.Format.DepthUint16
                        || confidence.format != XRCpuImage.Format.OneComponent8
                        || depth.width != confidence.width
                        || depth.height != confidence.height
                        || depth.planeCount < 1
                        || confidence.planeCount < 1
                    )
                    {
                        Status = "지원하지 않는 깊이 / 신뢰도 형식";
                        return;
                    }
                    if (
                        Math.Abs(depth.timestamp - confidence.timestamp) > app.settings.obstacleConfidenceTimeTolerance
                        || Math.Abs(args.timestampNs.Value * 1e-9 - depth.timestamp)
                            > app.settings.obstacleCameraTimeTolerance
                    )
                    {
                        Status = "오래되었거나 서로 맞지 않는 영상 제외";
                        return;
                    }
                    if (depth.timestamp <= lastDepthTimestamp)
                        return;
                    lastDepthTimestamp = depth.timestamp;
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    // While placing an obstacle, sample the camera colour too: it sharpens the outline edges.
                    colorReady = CorrectionArmed && CaptureColor();
                    Read(depth, confidence, args.displayMatrix.Value, now);
                    watch.Stop();
                    ProcessingMs = watch.Elapsed.TotalMilliseconds;
                }
            }
        }

        // Metres relative to the board. The height reference includes a wider band than the visible outline.
        const float MinimumOutlineHeight = -.10f, MinimumReferenceHeight = -.15f;
        const int MaximumOutlineSamples = 6000, MaximumFloorSamplesPerFrame = 300;

        void Read(XRCpuImage depth, XRCpuImage confidence, Matrix4x4 display, double now)
        {
            var d = depth.GetPlane(0);
            var c = confidence.GetPlane(0);
            if (d.pixelStride < 2 || c.pixelStride < 1)
            {
                Status = "깊이 픽셀 간격 오류";
                return;
            }
            elevated.Clear();
            floor.Clear();
            heightPoints.Clear();
            pixels.Clear();
            Sampled = Reliable = 0;
            var camera = app.arInput.playerCamera;
            Matrix4x4 inverseProjection = camera.projectionMatrix.inverse;
            var frame = app.Frame;
            recentRaised.RemoveAll(r => now - r.time > app.settings.obstacleOutlineSeconds);
            recentColored.RemoveAll(r => now - r.time > app.settings.obstacleOutlineSeconds);
            // Screen-aligned sampling uses the same crop/rotation as the AR background.
            for (int y = 0; y < app.settings.obstacleScanRows; y++)
            for (int x = 0; x < app.settings.obstacleScanColumns; x++)
            {
                var viewport = new Vector2(
                    (x + .5f) / app.settings.obstacleScanColumns,
                    (y + .5f) / app.settings.obstacleScanRows
                );
                var uv = DepthObjectDetector.ImageUv(display, viewport);
                if (!(uv.x >= 0 && uv.x < 1 && uv.y >= 0 && uv.y < 1))
                    continue;
                int px = (int)(uv.x * depth.width),
                    py = (int)(uv.y * depth.height);
                if (!pixels.Add(py * depth.width + px))
                    continue;
                int di = py * d.rowStride + px * d.pixelStride,
                    ci = py * c.rowStride + px * c.pixelStride;
                if (di + 1 >= d.data.Length || ci >= c.data.Length)
                    continue;
                Sampled++;
                float metres = (d.data[di] | d.data[di + 1] << 8) * .001f;
                if (
                    metres < app.settings.obstacleMinimumDepth
                    || metres > app.settings.obstacleScanRange
                    || c.data[ci] < Confidence
                )
                    continue;
                Reliable++;
                var local = DepthObjectDetector.CameraPoint(inverseProjection, viewport, metres);
                var p = frame.ToLocal(camera.transform.TransformPoint(local));
                // Before the board exists the whole view is recorded, so the environment also covers the scanning phase.
                if (!DepthObjectDetector.Finite(p) || local.magnitude > app.settings.obstacleScanRange)
                    continue;
                // Manual outlines may be close to the phone; the leg filter below belongs to automatic detection.
                // Floor points are kept too: the outline measures the object against the floor around it.
                if (
                    colorReady
                    && p.y >= MinimumOutlineHeight
                    && p.y <= app.settings.obstacleMaximumHeight
                    && recentColored.Count < MaximumOutlineSamples
                )
                    recentColored.Add((p, ColorAt(uv), now));
                if (p.y >= MinimumOutlineHeight && p.y <= app.settings.obstacleMaximumHeight && recentRaised.Count < MaximumOutlineSamples)
                    recentRaised.Add((p, now));
                if (
                    Vector2.Distance(new Vector2(p.x, p.z), app.arInput.Pose.Ground)
                    < app.settings.obstaclePlayerExclusionRadius
                )
                    continue;
                if (p.y >= MinimumReferenceHeight && p.y <= app.settings.obstacleMaximumHeight)
                    heightPoints.Add(p);
                if (Mathf.Abs(p.y) <= app.settings.mergeHeightTolerance)
                {
                    if (floor.Count < MaximumFloorSamplesPerFrame)
                        floor.Add(p);
                }
                else if (p.y >= app.settings.obstacleMinimumHeight && p.y <= app.settings.obstacleMaximumHeight)
                    elevated.Add(p);
            }
            bool preparing = app.Simulation == null || app.Round?.Phase == RoundPhase.Confirming;
            Heights.Learning = preparing;
            Heights.ObserveFrame(heightPoints, now);
            if (app.Simulation != null)
                foreach (var point in app.Simulation.Navigation.Obstacles)
                    if (OutlineAt(point) == null)
                    {
                        var outline = MeasureOutline(point);
                        if (outline != null)
                            RememberOutline(point, outline);
                    }
            Detector.Observe(elevated, app.settings.obstacleMinimumHeight, depth.timestamp, now);
            Frames++;
            lastFrameAt = now;
            Status = "깊이 수신 중 · 노랑 후보 / 초록 안정 / 하늘색 바닥";
            receiving = true;
            if (now >= nextMarks)
            {
                nextMarks = now + 1;
                RefreshMarks();
            }
            if (now >= nextSummary)
            {
                nextSummary = now + 5;
                DeviceLog.Detail(
                    $"[DepthObstacle] summary phase={app.Round?.Phase.ToString() ?? "none"} learning={preparing} frames={Frames} reliable={Reliable}/{Sampled} knownCells={Heights.KnownCells} environmentObjects={existingMarks.Count} requests={Requests} nearPlayerSkips={NearPlayerSkips} outsideFloorSkips={OutsideFloorSkips}"
                );
            }
        }

        void RefreshMarks()
        {
            existingMarks.Clear();
            foreach (var item in Heights.Environment(app.settings.obstacleMinimumHeight))
                existingMarks.Add(new Vector3(item.Ground.x, item.Rise, item.Ground.y));
        }

        public bool CanDeliver => Tools.CanDeliver;

        public bool CorrectAtCentre() => Tools.CorrectAtCentre();

        public void RefreshPlacement(bool force = false) => Tools.RefreshPlacement(force);

        void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                ClearObservations();
            }
        }

        void OnDisable()
        {
            ClearObservations();
        }

        void OnDestroy()
        {
            if (cameraManager)
                cameraManager.frameReceived -= OnFrame;
        }
    }
}
