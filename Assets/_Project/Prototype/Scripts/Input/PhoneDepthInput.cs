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
        readonly List<Vector3> floor = new List<Vector3>(), heightPoints = new List<Vector3>();
        double nextSummary, nextMarks, nextNearLog;
        readonly HashSet<int> pixels = new HashSet<int>();
        readonly List<(Vector2 point, PrototypeInputSource source, PrototypeInputKind kind)> pending = new List<(Vector2, PrototypeInputSource, PrototypeInputKind)>();
        readonly List<string> log = new List<string>();
        int seenDecisions, seenSensorInputs;
        double nextSample, lastFrameAt, lastDepthTimestamp = double.NegativeInfinity;
        public readonly DepthObjectDetector Detector = new DepthObjectDetector();
        // Recent raised depth points (board x, height, z) for outlining an object the player registers by hand.
        readonly List<(Vector3 point, double time)> recentRaised = new List<(Vector3, double)>();
        // The same depth points with their camera colour, collected only while placing an obstacle.
        readonly List<(Vector3 point, Color color, double time)> recentColored = new List<(Vector3, Color, double)>();
        readonly ArCameraImageMapping imageMapping = new ArCameraImageMapping();
        ARSession session;
        byte[] colorBuffer; int colorWidth, colorHeight; bool colorReady;
        bool CaptureColor()
        {
            if (!session) session = app.arSession ? app.arSession.GetComponent<ARSession>() : null;
            if (!session || !cameraManager.TryAcquireLatestCpuImage(out var image)) return false;
            using (image)
            {
                if (!imageMapping.Update(session, cameraManager, app.arInput.playerCamera)) return false;
                colorWidth = Mathf.Min(160, image.width); colorHeight = Mathf.RoundToInt(colorWidth * image.height / (float)image.width);
                var conversion = new XRCpuImage.ConversionParams {
                    inputRect = new RectInt(0, 0, image.width, image.height), outputDimensions = new Vector2Int(colorWidth, colorHeight),
                    outputFormat = TextureFormat.RGB24, transformation = XRCpuImage.Transformation.None };
                using (var data = new Unity.Collections.NativeArray<byte>(image.GetConvertedDataSize(conversion), Unity.Collections.Allocator.Temp))
                {
                    image.Convert(conversion, data);
                    if (colorBuffer == null || colorBuffer.Length != data.Length) colorBuffer = new byte[data.Length];
                    data.CopyTo(colorBuffer);
                }
                return true;
            }
        }
        Color ColorAt(Vector2 depthUv)
        {
            var uv = imageMapping.CameraUv(depthUv);
            int x = Mathf.Clamp((int)(uv.x * colorWidth), 0, colorWidth - 1), y = Mathf.Clamp((int)(uv.y * colorHeight), 0, colorHeight - 1);
            int i = (y * colorWidth + x) * 3;
            return new Color(colorBuffer[i] / 255f, colorBuffer[i + 1] / 255f, colorBuffer[i + 2] / 255f);
        }
        readonly List<(Vector2 centre, Vector2[] outline)> outlines = new List<(Vector2, Vector2[])>();
        /// <summary>Short player-facing result of the last hand registration attempt (shown under the status bar).</summary>
        public string Feedback { get; private set; }
        public double FeedbackUntil { get; private set; }
        public bool HasPlacementPreview { get; private set; }
        public bool PlacementValid { get; private set; }
        public Vector2 PlacementPoint { get; private set; }
        public Vector2[] PlacementOutline { get; private set; }
        public string PlacementHint { get; private set; }
        public bool RegistrationPending => pending.Exists(p => p.source == PrototypeInputSource.TouchCorrection);
        double nextPlacementCheck;
        double outlineDepthTimestamp = double.NegativeInfinity; Vector2 outlinePoint;
        public string RawDepthStatus { get; private set; } = "미수신";
        public string OcclusionDepthStatus { get; private set; } = "미수신";
        double lastOcclusionFrame = double.NegativeInfinity;
        double lastRawFrame = double.NegativeInfinity;
        /// <summary>Measured floor outline, or null when depth cannot establish the object's boundary.</summary>
        public Vector2[] OutlineAt(Vector2 point)
        {
            foreach (var o in outlines) if ((o.centre - point).sqrMagnitude < .000001f) return o.outline;
            return null;
        }
        /// <summary>A released obstacle or sensor takes its outline with it, so a later registration at the same spot shows its own object.</summary>
        public void ForgetOutline(Vector2 point) => outlines.RemoveAll(o => (o.centre - point).sqrMagnitude < .000001f);
        void RememberOutline(Vector2 point, Vector2[] outline) { ForgetOutline(point); outlines.Add((point, outline)); }
        Vector2[] MeasureOutline(Vector2 point)
        {
            double now = Time.realtimeSinceStartupAsDouble;
            recentRaised.RemoveAll(r => now - r.time > app.settings.obstacleOutlineSeconds);
            recentColored.RemoveAll(r => now - r.time > app.settings.obstacleOutlineSeconds);
            var points = new List<Vector3>(recentRaised.Count);
            foreach (var sample in recentRaised) points.Add(sample.point);
            var colored = new List<(Vector3 point, Color color)>(recentColored.Count);
            foreach (var sample in recentColored) colored.Add((sample.point, sample.color));
            return ObjectFootprint.Outline(points, point, app.settings.obstacleOutlineSearchRadius, app.settings.obstacleOutlineMinimumHeight,
                colored: colored.Count > 0 ? colored : null);
        }
        /// <summary>Scanned room heights; objects are cells that rose above it during the game. Kept across rounds of the same scan.</summary>
        public readonly DepthHeightMap Heights = new DepthHeightMap();
        public IReadOnlyList<Vector3> Elevated => elevated;
        public IReadOnlyList<Vector3> Floor => floor;
        public bool Running = true, AutoRegister, CorrectionArmed;
        public bool PlacementPaused => CorrectionArmed && app && app.Round?.Phase == RoundPhase.Playing;
        public void BeginPlacement()
        {
            if (!CanDeliver || RegistrationPending) return;
            app.Inputs.Clear();
            Feedback = null; CorrectionArmed = true; RefreshPlacement(true);
        }
        /// <summary>
        /// The app dropped the queued inputs (tracking lost, game frozen, screen change): the requests this adapter
        /// is waiting on will never be judged, so they are forgotten here too. A hand registration that was pending
        /// keeps its card armed, with a note, so the player can register again once the game runs.
        /// </summary>
        public void DiscardRequests(string reason)
        {
            if (pending.Count == 0) return;
            bool manual = RegistrationPending; int dropped = pending.Count;
            pending.Clear();
            AddLog($"요청 {dropped}건 폐기 · {reason}");
            if (manual) Manual("등록 요청이 취소되었습니다. 다시 등록해 주십시오.", "폐기: " + reason);
        }
        public void CancelPlacement()
        {
            if (RegistrationPending) return;
            CorrectionArmed = false; HasPlacementPreview = PlacementValid = false;
            PlacementOutline = null; Feedback = null;
            app.boardView.ShowPlacementPreview(PlacementPoint, app.settings.obstacleRadius, false, false);
        }
        public int Confidence { get => app.settings.obstacleDepthConfidence; set => app.settings.obstacleDepthConfidence = value; }
        public int Frames { get; private set; }
        public int Sampled { get; private set; }
        public int Reliable { get; private set; }
        public int Requests { get; private set; }
        public int OutsideFloorSkips { get; private set; }
        public int NearPlayerSkips { get; private set; }
        public IReadOnlyList<string> Log => log;
        public double ProcessingMs { get; private set; }
        public string Status { get; private set; } = "바닥에 기준점을 배치하십시오.";
        public string Delivery { get; private set; } = "자동 등록 시험 꺼짐 · 인식 표시만 합니다.";
        public string Format { get; private set; } = "아직 깊이 영상 없음";

        public void Initialize(PrototypeBootstrap owner)
        {
            app = owner;
            var s = app.settings;
            Detector.Cell = Mathf.Max(.01f, s.obstacleClusterCell);
            Detector.MaximumHeight = s.obstacleMaximumHeight; Detector.MaximumWidth = s.obstacleMaximumWidth;
            Detector.MatchDistance = s.obstacleMatchDistance; Detector.HitGap = s.obstacleHitGap;
            Detector.ExpirySeconds = s.obstacleExpirySeconds; Detector.MinimumSamples = s.obstacleMinimumSamples;
            Detector.StableFrames = Mathf.Max(1, s.obstacleStableFrames); Detector.MaximumCandidates = s.obstacleMaximumCandidates;
            Heights.Cell = Detector.Cell; Heights.Rise = s.obstacleMinimumHeight; Heights.PersistSeconds = s.obstacleChangePersistSeconds;
            Heights.MinimumFraction = s.obstacleChangeFraction; Heights.MinimumCells = Mathf.Max(1, s.obstacleChangeMinimumCells);
            Heights.ReferenceFrames = Mathf.Max(5, s.obstacleReferenceFrames);
            Heights.MinimumPoints = 4;
            if (app.Desktop) { Status = "PC에서는 실제 깊이를 받을 수 없습니다."; return; }
            cameraManager = app.arInput.playerCamera.GetComponent<ARCameraManager>();
            occlusion = cameraManager.GetComponent<AROcclusionManager>();
            if (!occlusion) occlusion = cameraManager.gameObject.AddComponent<AROcclusionManager>();
            // Real hands and objects in front of a hole must hide it: the camera background writes environment depth.
            // Smoothing only affects that occlusion texture; obstacle and floor detection read the raw depth image.
            occlusion.requestedEnvironmentDepthMode = s.arOcclusionDepthMode;
            occlusion.environmentDepthTemporalSmoothingRequested = true;
            occlusion.requestedOcclusionPreferenceMode = s.arOcclusion ? OcclusionPreferenceMode.PreferEnvironmentOcclusion : OcclusionPreferenceMode.NoOcclusion;
            Debug.Log($"[AR] occlusion={occlusion.requestedOcclusionPreferenceMode} depth={occlusion.requestedEnvironmentDepthMode} smoothing=true");
            cameraManager.frameReceived += OnFrame;
        }

        public void ResetTrial()
        {
            Detector.Clear(); elevated.Clear(); floor.Clear(); heightPoints.Clear();
            Frames = Sampled = Reliable = Requests = 0;
            lastDepthTimestamp = double.NegativeInfinity; lastFrameAt = 0;
            CorrectionArmed = false;
            OutsideFloorSkips = NearPlayerSkips = 0;
            pending.Clear(); log.Clear(); seenDecisions = 0; seenSensorInputs = 0; outlines.Clear(); Feedback = null;
        }
        // Pairs each game admission result with the request this adapter sent, for the phone test record.
        // Obstacles are judged by the simulation (ObstacleDecisions), sensors by the round (SensorInputs): each
        // kind clears its own pending request, so the placement card never waits for a result that cannot come.
        void RecordDecisions()
        {
            var sim = app.Simulation; var round = app.Round;
            if (sim != null && sim.ObstacleDecisions != seenDecisions)
            {
                seenDecisions = sim.ObstacleDecisions;
                int match = pending.FindIndex(p => p.kind == PrototypeInputKind.ObstacleRequested && (p.point - sim.LastObstaclePoint).sqrMagnitude < .000001f);
                if (match >= 0)
                {
                    var request = pending[match]; pending.RemoveRange(0, match + 1);
                    if (request.source == PrototypeInputSource.TouchCorrection)
                    {
                        bool accepted = sim.LastObstacleAccepted;
                        CorrectionArmed = !accepted;
                        Manual(accepted && OutlineAt(request.point) == null ? "등록했습니다. 물체 윤곽은 확인되지 않았습니다." : sim.ObstacleFeedback, "게임 판정: " + sim.ObstacleDecision);
                    }
                    AddLog($"{(request.source == PrototypeInputSource.Depth ? "자동" : "보정")} ({request.point.x:F2}, {request.point.y:F2}) → {sim.ObstacleDecision}");
                }
            }
            if (round != null && round.SensorInputs != seenSensorInputs)
            {
                seenSensorInputs = round.SensorInputs;
                int match = pending.FindIndex(p => p.kind == PrototypeInputKind.SensorRequested && (p.point - round.LastSensorPoint).sqrMagnitude < .000001f);
                if (match >= 0)
                {
                    var request = pending[match]; pending.RemoveRange(0, match + 1);
                    if (request.source == PrototypeInputSource.TouchCorrection)
                    {
                        CorrectionArmed = !round.LastSensorAccepted;
                        Manual(round.LastSensorResult, "게임 판정: " + round.LastSensorResult);
                    }
                    AddLog($"센서 ({request.point.x:F2}, {request.point.y:F2}) → {round.LastSensorResult}");
                }
            }
        }
        void AddLog(string line)
        {
            Debug.Log("[DepthObstacle] " + line);
            log.Add(line); if (log.Count > 6) log.RemoveAt(0);
        }
        /// <summary>Starts a new environment record (new scan or new board origin).</summary>
        public void ClearBaseline() { Heights.Clear(); existingMarks.Clear(); Debug.Log("[DepthObstacle] height map cleared (new scan)"); }
        readonly List<Vector3> existingMarks = new List<Vector3>();
        /// <summary>Board positions (x, height, z) of raised furniture in the scanned environment, for the scan screen.</summary>
        public IReadOnlyList<Vector3> ExistingMarks => existingMarks;
        public void SetAutoRegister(bool value)
        {
            AutoRegister = value;
            Delivery = value ? "자동 등록 켜짐 · 스캔 때보다 1초 이상 높아진 곳만 요청합니다." : "자동 등록 시험 꺼짐 · 인식 표시만 합니다.";
        }
        public void NewRound()
        {
            // Objects placed during the previous round are still on the floor: they become the next round's environment.
            int committed = Heights.CommitEnvironment(Time.realtimeSinceStartupAsDouble);
            if (committed > 0) Debug.Log($"[DepthObstacle] {committed} changed cell(s) from the previous round added to the environment");
            Running = true; ResetTrial(); SetAutoRegister(app.settings.automaticObstacleRegistration); CorrectionArmed = false;
        }
        void ClearObservations() { Detector.Clear(); elevated.Clear(); floor.Clear(); heightPoints.Clear(); recentRaised.Clear(); recentColored.Clear(); Reliable = Sampled = 0; }
        void Update()
        {
            if (!app) return;
            double now = Time.realtimeSinceStartupAsDouble;
            RecordDecisions();
            RefreshPlacement();
            app.boardView.ShowPlacementPreview(PlacementPoint, app.settings.obstacleRadius,
                CorrectionArmed && CanDeliver && HasPlacementPreview, PlacementValid && !RegistrationPending, PlacementOutline);
            if (now - lastOcclusionFrame > 1) OcclusionDepthStatus = "새 프레임 대기";
            if (now - lastRawFrame > 1) RawDepthStatus = "새 프레임 대기";
            Detector.Expire(now);
            if (!Running || !app.arInput.Tracking || now - lastFrameAt > app.settings.obstacleExpirySeconds)
            {
                ClearObservations();
                if (!app.Desktop && (!Running || !app.arInput.Tracking))
                    Status = !Running ? "깊이 시험 중지" : "바닥 기준점 / AR 추적 대기";
                else if (!app.Desktop && Status.StartsWith("깊이 수신")) Status = "새 깊이 영상 대기 · 폰을 천천히 옆으로 움직이십시오.";
            }
        }
        void OnFrame(ARCameraFrameEventArgs args)
        {
            if (!isActiveAndEnabled || !Running || !app.arInput.Tracking) return;
            if (app.Opening || app.Round?.Finished == true || app.FlowHud.SettingsOpen) return;
            bool scanning = !app.FloorScanner.Frozen;
            bool activeHunt = app.Round?.Phase == RoundPhase.Playing;
            if (!scanning && !activeHunt && !app.DiagnosticsOpen) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (now < nextSample) return;
            bool intensive = CorrectionArmed || AutoRegister || app.DiagnosticsOpen;
            nextSample = now + (intensive ? app.settings.obstacleSampleInterval
                : app.settings.idleDepthInterval);
            // Observe the rendering depth independently of raw-depth availability and confidence filtering.
            if (app.DiagnosticsOpen && occlusion.TryAcquireEnvironmentDepthCpuImage(out var renderedDepth))
            {
                using (renderedDepth)
                {
                    lastOcclusionFrame = now;
                    OcclusionDepthStatus = $"수신 {renderedDepth.width}×{renderedDepth.height} · 텍스처 {(occlusion.TryGetEnvironmentDepthTexture(out _) ? "있음" : "없음")} · {occlusion.currentOcclusionPreferenceMode}";
                }
            }
            if (occlusion.descriptor?.environmentDepthImageSupported == Supported.Unsupported)
            { Status = "이 기기는 깊이 데이터를 지원하지 않습니다."; return; }
            if (!args.displayMatrix.HasValue || !args.timestampNs.HasValue) { Status = "카메라 좌표 / 시간 정보 대기"; return; }
            if (!occlusion.TryAcquireRawEnvironmentDepthCpuImage(out var depth)) { RawDepthStatus = "미수신"; Status = "Raw Depth 대기 · 옆으로 천천히 스캔하십시오."; return; }
            using (depth)
            {
                RawDepthStatus = $"수신 {depth.width}×{depth.height}";
                lastRawFrame = now;
                if (!occlusion.TryAcquireEnvironmentDepthConfidenceCpuImage(out var confidence)) { RawDepthStatus += " · 신뢰도 없음"; Status = "깊이 신뢰도 영상 대기"; return; }
                using (confidence)
                {
                    Format = $"{depth.width}×{depth.height} {depth.format}";
                    if (depth.format != XRCpuImage.Format.DepthUint16 || confidence.format != XRCpuImage.Format.OneComponent8
                        || depth.width != confidence.width || depth.height != confidence.height || depth.planeCount < 1 || confidence.planeCount < 1)
                    { Status = "지원하지 않는 깊이 / 신뢰도 형식"; return; }
                    if (Math.Abs(depth.timestamp - confidence.timestamp) > app.settings.obstacleConfidenceTimeTolerance || Math.Abs(args.timestampNs.Value * 1e-9 - depth.timestamp) > app.settings.obstacleCameraTimeTolerance)
                    { Status = "오래되었거나 서로 맞지 않는 영상 제외"; return; }
                    if (depth.timestamp <= lastDepthTimestamp) return;
                    lastDepthTimestamp = depth.timestamp;
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    // While placing an obstacle, sample the camera colour too: it sharpens the outline edges.
                    colorReady = CorrectionArmed && CaptureColor();
                    Read(depth, confidence, args.displayMatrix.Value, now);
                    watch.Stop(); ProcessingMs = watch.Elapsed.TotalMilliseconds;
                }
            }
        }
        void Read(XRCpuImage depth, XRCpuImage confidence, Matrix4x4 display, double now)
        {
            var d = depth.GetPlane(0); var c = confidence.GetPlane(0);
            if (d.pixelStride < 2 || c.pixelStride < 1) { Status = "깊이 픽셀 간격 오류"; return; }
            elevated.Clear(); floor.Clear(); heightPoints.Clear(); pixels.Clear(); Sampled = Reliable = 0;
            var camera = app.arInput.playerCamera;
            Matrix4x4 inverseProjection = camera.projectionMatrix.inverse;
            var frame = app.Frame;
            recentRaised.RemoveAll(r => now - r.time > app.settings.obstacleOutlineSeconds);
            recentColored.RemoveAll(r => now - r.time > app.settings.obstacleOutlineSeconds);
            // Screen-aligned sampling uses the same crop/rotation as the AR background.
            for (int y = 0; y < app.settings.obstacleScanRows; y++) for (int x = 0; x < app.settings.obstacleScanColumns; x++)
            {
                var viewport = new Vector2((x + .5f) / app.settings.obstacleScanColumns, (y + .5f) / app.settings.obstacleScanRows);
                var uv = DepthObjectDetector.ImageUv(display, viewport);
                if (!(uv.x >= 0 && uv.x < 1 && uv.y >= 0 && uv.y < 1)) continue;
                int px = (int)(uv.x * depth.width), py = (int)(uv.y * depth.height);
                if (!pixels.Add(py * depth.width + px)) continue;
                int di = py * d.rowStride + px * d.pixelStride, ci = py * c.rowStride + px * c.pixelStride;
                if (di + 1 >= d.data.Length || ci >= c.data.Length) continue;
                Sampled++;
                float metres = (d.data[di] | d.data[di + 1] << 8) * .001f;
                if (metres < app.settings.obstacleMinimumDepth || metres > app.settings.obstacleScanRange || c.data[ci] < Confidence) continue;
                Reliable++;
                var local = DepthObjectDetector.CameraPoint(inverseProjection, viewport, metres);
                var p = frame.ToLocal(camera.transform.TransformPoint(local));
                // Before the board exists the whole view is recorded, so the environment also covers the scanning phase.
                if (!DepthObjectDetector.Finite(p) || local.magnitude > app.settings.obstacleScanRange) continue;
                // Manual outlines may be close to the phone; the leg filter below belongs to automatic detection.
                // Floor points are kept too: the outline measures the object against the floor around it.
                if (colorReady && p.y >= -.1f && p.y <= app.settings.obstacleMaximumHeight && recentColored.Count < 6000)
                    recentColored.Add((p, ColorAt(uv), now));
                if (p.y >= -.1f && p.y <= app.settings.obstacleMaximumHeight && recentRaised.Count < 6000)
                    recentRaised.Add((p, now));
                if (Vector2.Distance(new Vector2(p.x, p.z), app.arInput.Pose.Ground) < app.settings.obstaclePlayerExclusionRadius) continue;
                if (p.y >= -.15f && p.y <= app.settings.obstacleMaximumHeight) heightPoints.Add(p);
                if (Mathf.Abs(p.y) <= app.settings.mergeHeightTolerance) { if (floor.Count < 300) floor.Add(p); }
                else if (p.y >= app.settings.obstacleMinimumHeight && p.y <= app.settings.obstacleMaximumHeight) elevated.Add(p);
            }
            bool preparing = app.Simulation == null || app.Round?.Phase == RoundPhase.Confirming;
            Heights.Learning = preparing;
            Heights.ObserveFrame(heightPoints, now);
            if (app.Simulation != null)
                foreach (var point in app.Simulation.Navigation.Obstacles)
                    if (OutlineAt(point) == null)
                    {
                        var outline = MeasureOutline(point);
                        if (outline != null) RememberOutline(point, outline);
                    }
            Detector.Observe(elevated, app.settings.obstacleMinimumHeight, depth.timestamp, now);
            Frames++; lastFrameAt = now;
            Status = "깊이 수신 중 · 노랑 후보 / 초록 안정 / 하늘색 바닥";
            if (now >= nextMarks) { nextMarks = now + 1; RefreshMarks(); }
            if (now >= nextSummary)
            {
                nextSummary = now + 5;
                Debug.Log($"[DepthObstacle] summary phase={app.Round?.Phase.ToString() ?? "none"} learning={preparing} frames={Frames} reliable={Reliable}/{Sampled} knownCells={Heights.KnownCells} environmentObjects={existingMarks.Count} requests={Requests} nearPlayerSkips={NearPlayerSkips} outsideFloorSkips={OutsideFloorSkips}");
            }
            if (AutoRegister && CanDeliver && !PlacementPaused) DeliverChange(camera, frame, now);
        }
        // Registers at most one change per depth frame: the one nearest the screen centre.
        void DeliverChange(Camera camera, BoardFrame frame, double now)
        {
            var player = app.arInput.Pose.Ground;
            HeightChange selected = null; float best = float.PositiveInfinity;
            foreach (var change in Heights.FindChanges(now))
            {
                // A room-wide depth shift is not a newly placed object. Every occupied cell must be
                // inside the observed board and outside the player's exclusion zone, not just its centre.
                Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity), max = -min;
                bool supported = true;
                foreach (var key in change.Cells)
                {
                    var centre = Heights.Centre(key);
                    min = Vector2.Min(min, centre); max = Vector2.Max(max, centre);
                    int index = app.Grid.Index(centre);
                    if (index < 0 || !app.Grid[index].Observed || Vector2.Distance(centre, player) < app.settings.obstacleChangePlayerRadius)
                        supported = false;
                }
                if (!supported || Mathf.Max(max.x - min.x, max.y - min.y) + Heights.Cell > app.settings.obstacleMaximumWidth) continue;
                string where = $"({change.Ground.x:F2}, {change.Ground.y:F2})m 상승 {change.Rise:F2}m 칸 {change.Cells.Count} 지속 {change.Seconds:F1}s 관측 {change.Observations}";
                int cell = app.Grid.Index(change.Ground);
                if (cell < 0 || !app.Grid[cell].Observed)
                { Heights.Consume(change); OutsideFloorSkips++; AddLog("제외 · 게임판 밖 변화 " + where); continue; }
                // The phone holder's own legs: not consumed, the player may step away.
                if (Vector2.Distance(change.Ground, player) < app.settings.obstacleChangePlayerRadius)
                { NearPlayerSkips++; if (now >= nextNearLog) { nextNearLog = now + 2; AddLog("보류 · 플레이어 발밑 변화 " + where); } continue; }
                bool registered = false;
                foreach (var point in app.Simulation.Navigation.Obstacles)
                    if (Vector2.Distance(point, change.Ground) < app.settings.obstacleRadius) { registered = true; break; }
                if (registered) { Heights.Consume(change); continue; }
                var v = camera.WorldToViewportPoint(frame.ToWorld(change.Ground));
                if (v.z <= 0 || v.x < 0 || v.x > 1 || v.y < 0 || v.y > 1) continue;
                float score = (new Vector2(v.x, v.y) - new Vector2(.5f, .5f)).sqrMagnitude;
                if (score < best) { best = score; selected = change; }
            }
            if (selected == null) return;
            Heights.Consume(selected);
            Debug.Log($"[DepthObstacle] 스캔 대비 변화 → 등록 요청 ({selected.Ground.x:F2}, {selected.Ground.y:F2})m 상승 {selected.Rise:F2}m 칸 {selected.Cells.Count} 지속 {selected.Seconds:F1}s 관측 {selected.Observations}");
            Deliver(selected.Ground, PrototypeInputSource.Depth, PrototypeInputKind.ObstacleRequested);
        }
        void RefreshMarks()
        {
            existingMarks.Clear();
            foreach (var item in Heights.Environment(app.settings.obstacleMinimumHeight))
                existingMarks.Add(new Vector3(item.Ground.x, item.Rise, item.Ground.y));
        }
        public bool CanDeliver => app && (app.Desktop || app.arInput.Tracking) && !app.Sensors.FreezeGame && app.Round?.Phase == RoundPhase.Playing;
        // The kind is decided by the caller: automatic depth detection registers obstacles only; a hand registration
        // follows the installation the player chose (PendingInstallation), so a cancelled sensor card cannot leak into it.
        void Deliver(Vector2 point, PrototypeInputSource source, PrototypeInputKind kind)
        {
            if (!CanDeliver) { Delivery = "게임 시작 + 게임 진행 켜기 + AR 추적이 필요합니다."; return; }
            app.Inputs.Submit(new PrototypeInput(kind, source, point, app.Desktop ? app.desktopInput.Pose : app.arInput.Pose, Time.realtimeSinceStartupAsDouble));
            pending.Add((point, source, kind)); Requests++; Delivery = $"{source} 등록 요청 ({point.x:F2}, {point.y:F2}) · 승인 여부는 게임 판정 확인";
        }
        public bool CorrectAtCentre()
        {
            if (!CorrectionArmed || !CanDeliver) { Manual("게임 진행 중에만 등록할 수 있습니다", $"거부: armed={CorrectionArmed} canDeliver={CanDeliver}"); return false; }
            if (RegistrationPending) return false;
            if (HasPlacementPreview)
            {
                string issue = app.PendingInstallation == InstallationKind.Sensor ? app.Round.SensorPlacementIssue(PlacementPoint) : app.Simulation.ObstaclePlacementIssue(PlacementPoint);
                PlacementValid = issue == null;
                if (issue != null) PlacementHint = issue;
            }
            if (!HasPlacementPreview || !PlacementValid) { Manual(PlacementHint, "거부: " + PlacementHint); return false; }
            // Keep the selected position; the measured outline is visual evidence, not a new registration centre.
            if (PlacementOutline != null) RememberOutline(PlacementPoint, PlacementOutline);
            Deliver(PlacementPoint, PrototypeInputSource.TouchCorrection,
                app.PendingInstallation == InstallationKind.Sensor ? PrototypeInputKind.SensorRequested : PrototypeInputKind.ObstacleRequested);
            Manual("등록 확인 중…", $"요청 ({PlacementPoint.x:F2}, {PlacementPoint.y:F2})");
            return true;
        }
        public void RefreshPlacement(bool force = false)
        {
            if (!CorrectionArmed || !CanDeliver) { HasPlacementPreview = PlacementValid = false; return; }
            double now = Time.realtimeSinceStartupAsDouble;
            if (!force && now < nextPlacementCheck) return;
            nextPlacementCheck = now + .15;
            HasPlacementPreview = PlacementValid = false;
            var camera = app.Desktop ? app.desktopInput.playerCamera : app.arInput.playerCamera;
            var ray = camera.ViewportPointToRay(new Vector3(.5f, .5f));
            var plane = new Plane(Vector3.up, app.Frame.Origin);
            if (!plane.Raycast(ray, out float distance) || distance > app.settings.obstacleScanRange)
            { PlacementHint = $"+ 를 {app.settings.obstacleScanRange:F0}m 안 바닥에 맞춰 주십시오"; return; }
            PlacementPoint = app.Frame.GroundPoint(ray.GetPoint(distance)); HasPlacementPreview = true;
            bool sensor = app.PendingInstallation == InstallationKind.Sensor;
            // Both kinds are real objects the player put on the floor (choose the kind, show the object, register):
            // the outline is measured for sensors too. It is measured again only when new depth samples arrived or
            // the aim moved (> 5 cm): the cluster search is quadratic in the collected points.
            if (lastDepthTimestamp != outlineDepthTimestamp || (PlacementPoint - outlinePoint).sqrMagnitude > .0025f)
            { PlacementOutline = MeasureOutline(PlacementPoint); outlineDepthTimestamp = lastDepthTimestamp; outlinePoint = PlacementPoint; }
            // The preview follows the installation kind, like the button press: sensors have their own limit and spacing rules.
            string issue = sensor ? app.Round.SensorPlacementIssue(PlacementPoint) : app.Simulation.ObstaclePlacementIssue(PlacementPoint);
            PlacementValid = issue == null;
            PlacementHint = issue ?? (PlacementOutline != null ? "테두리를 확인한 뒤 등록 버튼을 누릅니다." : "윤곽을 확인하고 있습니다. 물체를 위에서 내려다보듯 비춰 주십시오.");
        }
        void Manual(string feedback, string detail)
        {
            Feedback = feedback; FeedbackUntil = Time.realtimeSinceStartupAsDouble + 3; Delivery = feedback;
            Debug.Log("[DepthObstacle] 수동 등록 " + detail);
        }
        void OnApplicationPause(bool paused) { if (paused) { ClearObservations(); CorrectionArmed = false; } }
        void OnDisable() { ClearObservations(); CorrectionArmed = false; }
        void OnDestroy() { if (cameraManager) cameraManager.frameReceived -= OnFrame; }
    }
}
