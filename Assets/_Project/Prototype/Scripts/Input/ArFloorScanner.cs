using System;
using System.Collections.Generic;
using MoleHunt.Prototype.Core;
using Unity.Collections;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace MoleHunt.Prototype
{
    // Plane detection establishes the origin only. Each observation needs fresh image AND depth evidence.
    public sealed class ArFloorScanner : MonoBehaviour
    {
        PrototypeBootstrap app;
        ARCameraManager cameraManager;
        AROcclusionManager occlusion;
        ARSession session;
        readonly ArCameraImageMapping imageMapping = new ArCameraImageMapping();
        FloorGridBuilder builder;
        readonly Dictionary<Vector2Int, Evidence> evidence = new Dictionary<Vector2Int, Evidence>();
        readonly HashSet<Vector2Int> frameCells = new HashSet<Vector2Int>();
        readonly List<Vector3> points = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        struct Evidence { public int count; public double time; }
        double nextFrame, lastTimestamp = double.NegativeInfinity;
        double lastTrackedFrame = double.NegativeInfinity;
        double lastProcessedFrame = double.NegativeInfinity;
        int anchorRevision = -1;
        float nextDiagnostic;
        string frameDetails = "카메라 프레임 대기";
        public bool Frozen { get; private set; }
        public float PlayCoverage { get; private set; }
        public Vector2 MissingGround { get; private set; }
        public bool PlayAreaReady => app.Round != null && app.Round.CanStart && PlayCoverage >= app.settings.requiredRouteCoverage;
        public int PlayAreaEvaluations { get; private set; }
        public void EvaluatePlayArea(FloorGrid grid, System.Collections.Generic.IReadOnlyList<Vector2> holes)
        {
            PlayAreaEvaluations++;
            PlayCoverage = HoleLayout.PlayCoverage(grid, holes, app.settings.holeVisualDiameter * .5f,
                app.settings.otherHoleAvoidanceRadius, app.settings.obstacleRadius, out var missing);
            MissingGround = missing;
        }
        public string CoverageHint
        {
            get
            {
                if (!string.IsNullOrEmpty(builder?.LastFreezeIssue)) return builder.LastFreezeIssue;
                if (app.Round == null || !app.Round.CanStart) return "빈 바닥을 이어서 넓게 비춰 주세요";
                var camera = app.Desktop ? app.desktopInput.playerCamera : app.arInput.playerCamera;
                var local = camera.transform.InverseTransformPoint(app.Frame.ToWorld(MissingGround));
                if (local.z < 0) return "뒤쪽 바닥을 돌아서 비춰 주세요";
                if (local.x < -.3f) return "왼쪽 바닥을 조금 더 비춰 주세요";
                if (local.x > .3f) return "오른쪽 바닥을 조금 더 비춰 주세요";
                return "앞쪽 빈 바닥을 조금 더 비춰 주세요";
            }
        }
        public int ObservedCount => builder?.ObservedCount ?? 0;
        public float Area => cachedSnapshot?.ObservedArea ?? 0;
        public int ObservationRevision => observationRevision;
        public int SnapshotRevision => snapshotRevision;
        public float CollectedArea => builder?.ObservedArea ?? 0;
        public FloorGridBuilder Collected => builder;
        /// <summary>The maximum scan area was reached; new floor outside the locked region stays out of play (grey).</summary>
        public bool AreaLocked => builder?.AreaLocked ?? false;
        public bool InPlay(Vector2Int key) => builder == null || builder.InPlay(key);
        FloorGrid cachedSnapshot;
        int snapshotRevision = -1, observationRevision;
        public int Frames { get; private set; }
        public string Status { get; private set; } = "바닥 기준점 배치 후 천천히 스캔해 주세요.";
        public Texture2D Image { get; private set; }
        public IReadOnlyList<Vector3> Points => points;
        public IReadOnlyList<Color> Colors => colors;
        public Vector2 ProbeUv { get; private set; }
        public Color ProbeColor { get; private set; }
        public Vector3 ProbePoint { get; private set; }
        public bool HasProbe { get; private set; }
        public Vector2 ProbeDepthUv { get; private set; }
        public float ProbeDistance { get; private set; }
        public FloorMaterial ProbeMaterial { get; private set; }
        public string ProbeReason { get; private set; } = "";
        // Stage 2: frame brightness, optional white balance, and the new classification with confidence.
        public readonly BrightnessTracker Brightness = new BrightnessTracker();
        public readonly GrayWorldBalance GrayWorld = new GrayWorldBalance();
        bool grayWorldEnabled, brightnessAdaptation = true;
        /// <summary>Gray-world white balance. Changing it mid-scan drops the material votes so old and new readings never share a window.</summary>
        public bool GrayWorldEnabled { get => grayWorldEnabled; set { if (value == grayWorldEnabled) return; grayWorldEnabled = value; if (!grayWorldEnabled) GrayWorld.Reset(); ResetVotes(); } }
        /// <summary>Brightness affects confidence only; never changes the chromatic family. Same vote reset policy.</summary>
        public bool BrightnessAdaptation { get => brightnessAdaptation; set { if (value == brightnessAdaptation) return; brightnessAdaptation = value; ResetVotes(); } }
        void ResetVotes() { if (builder == null || Frozen) { pendingNotice = Frozen; return; } builder.ClearVotes(); observationRevision++; }
        bool pendingNotice;
        /// <summary>True when a colour setting changed after the board was fixed: it applies from the next scan.</summary>
        public bool ColorSettingsPending => pendingNotice;
        public Vector3 FrameMeans { get; private set; }
        public Color ProbeCorrected { get; private set; }
        public FloorColorVerdict ProbeVerdict { get; private set; }
        public FloorMaterial ProbeLegacy { get; private set; }
        public Vector2Int ProbeKey { get; private set; }
        double darkSince = double.NegativeInfinity;
        /// <summary>Set while the frame has been Dark for darkWarningSeconds; the scan card shows it, the game is not blocked.</summary>
        public string DarkWarning { get; private set; }
        double nextProbeLog;
        int summaryCells = -1; double nextSummary;
        public double ImageDepthDelta { get; private set; }
        public void Initialize(PrototypeBootstrap owner)
        {
            app = owner; ResetScan();
            if (app.Desktop) return;
            cameraManager = app.arInput.playerCamera.GetComponent<ARCameraManager>();
            session = app.arSession.GetComponent<ARSession>();
            occlusion = cameraManager.GetComponent<AROcclusionManager>();
            cameraManager.frameReceived += OnFrame;
        }
        string filterDetails = "filters=pending";
        public void ResetScan()
        {
            if (app.Lighting && !app.Opening) app.Lighting.BeginScanMeasurement();
            scanGeneration++;
            var s = app.settings;
            builder = new FloorGridBuilder(s.cellSize, s.minimumObservationConfidence, s.minimumColorConfidence, s.mergeHeightTolerance, s.VoteRule);
            boardShifts = 0; floorEstimator.Reset(); firstFrameAt = double.NaN; DepthFloor = null; depthFloorFrames = 0;
            // The soft floor correction belongs to the discarded observations: a new scan measures the floor again.
            if (!app.Desktop && app.arInput) app.arInput.FloorOffset = 0;
            if (scanGeneration == 1) { grayWorldEnabled = s.grayWorldEnabled; brightnessAdaptation = true; }
            Brightness.DarkEnter = s.brightnessDarkEnter; Brightness.DarkExit = s.brightnessDarkExit;
            Brightness.BrightEnter = s.brightnessBrightEnter; Brightness.BrightExit = s.brightnessBrightExit; Brightness.Reset();
            GrayWorld.MinimumGain = s.grayWorldGainMin; GrayWorld.MaximumGain = s.grayWorldGainMax; GrayWorld.UpdateRate = s.grayWorldUpdateRate; GrayWorld.Reset();
            darkSince = double.NegativeInfinity; DarkWarning = null; pendingNotice = false;
            cachedSnapshot = null; snapshotRevision = -1; observationRevision = 0;
            evidence.Clear(); points.Clear(); colors.Clear(); Frozen = false; Frames = 0; HasProbe = false;
            Array.Clear(sectorFrames, 0, sectorFrames.Length); CoveredSectors = 0; TooFast = false; lastYawTime = 0;
            lastTimestamp = double.NegativeInfinity;
            filterDetails = "filters=pending";
            nextFrame = 0; nextDiagnostic = 0; frameDetails = "카메라 프레임 대기";
            PlayCoverage = 0; MissingGround = Vector2.zero;
            Status = "바닥을 이어서 스캔해 주세요. 영상과 깊이가 함께 확인된 칸만 기록해요.";
        }
        // Read-only access: UI/status/rendering must never trigger grid construction.
        public FloorGrid Snapshot() => cachedSnapshot;
        public FloorGrid RefreshSnapshot()
        {
            if (Frozen) return cachedSnapshot;
            if (builder == null || ObservedCount == 0) return null;
            if (snapshotRevision == observationRevision) return cachedSnapshot;
            snapshotRevision = observationRevision;
            // Only a sufficiently large connected region triggers the lock; scattered noise does not count.
            float maxArea = app.settings.maximumScanArea;
            if (maxArea > 0 && !builder.AreaLocked && builder.ObservedArea + .0001f >= maxArea)
            {
                var region = builder.MainObservedRegion();
                if (region.Count * builder.CellSize * builder.CellSize + .0001f >= maxArea)
                    builder.LockArea(app.settings.maximumAreaMargin, region);
            }
            cachedSnapshot = builder.Freeze(app.settings.walkableDistance, app.settings.boundsMargin);
            return cachedSnapshot;
        }
        public void Freeze() { Frozen = true; Status = "게임판 고정 · 새 관측은 다음 스캔부터 적용"; }
        /// <summary>Back from the voice step: keep the observations and the board, and resume scanning.</summary>
        public void Unfreeze() { if (!Frozen) return; app.Lighting.ResumeScanMeasurement(); Frozen = false; snapshotRevision = -1; Status = "스캔을 이어서 해요"; }

        int scanGeneration;
        readonly FloorHeightEstimator floorEstimator = new FloorHeightEstimator();
        // Largest soft correction: beyond it the board is on another surface and must be re-placed instead.
        const float FloorFollowLimit = .15f;
        int boardShifts;
        bool correctingFloor;
        double nextFloorCorrection;
        // Time of the first processed depth frame of this scan; the soft correction waits floorFollowDelaySeconds after it.
        double firstFrameAt = double.NaN;
        // Depth floor relative to the board, measured every frame over a wide range (FloorHeightEstimator.TryWideFloor):
        // it both vets the "lower plane" shift and, when it stays far off the board, moves the board onto it.
        public float? DepthFloor { get; private set; }
        int depthFloorFrames; float depthFloorReference;
        string depthFloorReason = "no-measurement";
        const int DepthRelocateFrames = 10; const float DepthRelocateJitter = .05f, DepthPlaneTolerance = .2f;
        double nextRejectLog;
        bool FollowAllowed => !double.IsNaN(firstFrameAt) && Time.realtimeSinceStartupAsDouble - firstFrameAt >= app.settings.floorFollowDelaySeconds;
        public double ProcessingMs { get; private set; }
        /// <summary>After a vertical board move: keep the cells, restart the frame evidence, the estimator and the follow delay.</summary>
        public void RebaseAfterShift(float heightDelta = 0)
        {
            builder?.RebaseHeight(heightDelta);
            evidence.Clear(); frameCells.Clear(); floorEstimator.Reset();
            DepthFloor = null; depthFloorFrames = 0; firstFrameAt = double.NaN;
            observationRevision++;
        }
        /// <summary>Per frame, after the depth points were added: the wide depth floor and how long it has disagreed with the board.</summary>
        void MeasureDepthFloor()
        {
            if (floorEstimator.TryWideFloor(out float height))
            {
                DepthFloor = height;
                ObserveDepthHeight(height);
            }
            else { DepthFloor = null; depthFloorFrames = 0; depthFloorReason = "no-measurement"; }
        }
        void ObserveDepthHeight(float height)
        {
            if (depthFloorFrames > 0 && Mathf.Abs(height - depthFloorReference) <= DepthRelocateJitter)
            { depthFloorFrames++; depthFloorReason = "stable"; }
            else
            {
                depthFloorReason = depthFloorFrames > 0 ? "height-changed" : "first-sample";
                depthFloorFrames = 1; depthFloorReference = height;
            }
        }
        async void CorrectFloor()
        {
            if (Frozen || correctingFloor || app.arInput.Placing || !app.arInput.BoardPlaced) return;
            // ARCore's floor height settles over the first minutes; follow small drift at any time without
            // clearing the scan, otherwise the floor leaves the height tolerance and the scan stalls.
            // Depth from motion is biased for the first seconds (device log 2026-10-31: a -14 cm follow at 5 s left the
            // converged floor 7 cm above the board for the rest of the scan), so the first follow waits.
            float offset = app.arInput.FloorOffset;
            if (FollowAllowed && floorEstimator.TryFollow(ref offset, FloorFollowLimit, out float step))
            {
                app.arInput.FloorOffset = offset;
                builder.RebaseHeight(step); observationRevision++;
                Debug.Log($"[FloorScan] floor followed {step * 100:+0.0;-0.0}cm, offset {offset * 100:+0.0;-0.0}cm; planes:{app.arInput.PlaneSummary()}");
                return;
            }
            if (boardShifts >= 3 || Time.realtimeSinceStartupAsDouble < nextFloorCorrection) return;
            double now = Time.realtimeSinceStartupAsDouble;
            // 1. The depth points put the floor well off the board for a while: re-anchor the board there (onto the AR
            //    plane at that height when one exists). Device log 2026-10-31: a phantom plane had pulled the board
            //    0.74 m under the real floor; only the depth could say so. Allowed at any scanned area, since nothing
            //    is collected while the board is wrong anyway; it waits like the soft follow for the depth to converge.
            if (FollowAllowed && DepthFloor.HasValue && depthFloorFrames >= DepthRelocateFrames && Mathf.Abs(DepthFloor.Value) > FloorFollowLimit)
            {
                float move = DepthFloor.Value + offset;   // anchor-relative: the board is anchor + FloorOffset
                var target = app.arInput.PlaneNearHeight(app.arInput.AnchorY + move, DepthPlaneTolerance);
                if (target) move = target.transform.position.y - app.arInput.AnchorY;
                await Shift(move, target, $"re-anchored onto the depth floor {DepthFloor.Value * 100:+0;-0}cm ({(target ? "plane y=" + target.transform.position.y.ToString("F2") : "free anchor")})");
                return;
            }
            // 2. A large settled AR plane well below the board means it was placed on furniture: move down onto that
            //    plane. This clears the scan, so it is allowed only early on, and only when the depth floor agrees
            //    with that plane (within the soft-follow limit): ARCore also reports phantom planes far below the floor.
            if (!FollowAllowed || depthFloorFrames < DepthRelocateFrames || CollectedArea >= 1f
                || !app.arInput.LowerFloorBelowBoard(out float dy, out var plane)) return;
            if (!DepthFloor.HasValue || Mathf.Abs(dy - offset - DepthFloor.Value) > FloorFollowLimit)
            {
                if (now >= nextRejectLog)
                {
                    nextRejectLog = now + 3;
                    Debug.Log($"[FloorScan] lower plane {dy:F2}m below the anchor rejected: depth floor {(DepthFloor.HasValue ? (DepthFloor.Value + offset).ToString("+0.00;-0.00") + "m" : "unknown")}; planes:{app.arInput.PlaneSummary()}");
                }
                return;
            }
            await Shift(dy, plane, $"moved {dy:F3}m onto the lower floor plane (depth floor agrees)");
        }
        /// <summary>Moves the board anchor by <paramref name="dy"/> (onto <paramref name="plane"/> when given) and starts the scan over.</summary>
        async System.Threading.Tasks.Task Shift(float dy, ARPlane plane, string why)
        {
            correctingFloor = true;
            nextFloorCorrection = Time.realtimeSinceStartupAsDouble + 3;
            int shifts = boardShifts + 1;
            try
            {
                int generation = scanGeneration;
                float previousY = app.arInput.boardRoot.position.y;
                if (!await app.arInput.ShiftBoardAsync(dy, () => this && scanGeneration == generation && !Frozen, plane))
                { floorEstimator.Reset(); depthFloorFrames = 0; return; }
                if (!this || !app) return;
                app.RebaseScanHeight(app.arInput.boardRoot.position.y - previousY);
                boardShifts = shifts;
                Debug.Log($"[FloorScan] board {why}; shifts={shifts}");
            }
            finally { if (this) correctingFloor = false; }
        }
        public void FreezeSnapshot(FloorGrid shown)
        {
            if (shown == null) throw new ArgumentNullException(nameof(shown));
            cachedSnapshot = shown;
            Freeze();
        }
        void Update()
        {
            if (app && !app.Desktop && !app.arInput.Tracking) lastTrackedFrame = double.NegativeInfinity;
            if (app == null || app.Desktop || app.Opening || Frozen || Time.unscaledTime < nextDiagnostic) return;
            nextDiagnostic = Time.unscaledTime + 5;
            var planes = app.arRig.GetComponent<ARPlaneManager>();
            Debug.Log($"[FloorScan] session={ARSession.state}, reason={ARSession.notTrackingReason}, planes={planes?.trackables.count}, surface={app.arInput.HasSurface}, placed={app.arInput.BoardPlaced}, tracking={app.arInput.Tracking}, depth={occlusion?.currentEnvironmentDepthMode}, cells={ObservedCount}, status={Status}, {frameDetails}, {filterDetails}" + $", planes:{app.arInput.PlaneSummary()}");
        }
        void OnFrame(ARCameraFrameEventArgs args)
        {
            if (app.Opening || Frozen || correctingFloor || app.FlowHud.SettingsOpen || !isActiveAndEnabled || !app.arInput.Tracking) return;
            double now = Time.realtimeSinceStartupAsDouble;
            // Recovery, pause and long image gaps must earn fresh height support before moving the board again.
            if (now - lastTrackedFrame > 1 || now - lastProcessedFrame > 1 || anchorRevision != app.arInput.AnchorRevision)
            {
                anchorRevision = app.arInput.AnchorRevision;
                floorEstimator.Reset(); depthFloorFrames = 0; DepthFloor = null;
                firstFrameAt = double.NaN; evidence.Clear();
            }
            lastTrackedFrame = now;
            if (now < nextFrame) return;
            nextFrame = now + Mathf.Max(.05f, app.settings.floorScanInterval);
            HasProbe = false; points.Clear(); colors.Clear();
            if (!args.displayMatrix.HasValue || !args.projectionMatrix.HasValue || !args.timestampNs.HasValue || !occlusion)
            { Status = "카메라 좌표·깊이 준비 대기"; return; }
            if (!cameraManager.TryAcquireLatestCpuImage(out var image)) { Status = "카메라 영상 대기"; return; }
            using (image)
            {
                if (!occlusion.TryAcquireRawEnvironmentDepthCpuImage(out var depth)) { Status = "신뢰할 수 있는 깊이 대기 · 천천히 옆으로 이동해 주세요"; return; }
                using (depth)
                {
                    if (!occlusion.TryAcquireEnvironmentDepthConfidenceCpuImage(out var confidence)) { Status = "깊이 신뢰도 대기"; return; }
                    using (confidence)
                    {
                        ImageDepthDelta = Math.Abs(image.timestamp - depth.timestamp);
                        frameDetails = $"image={image.width}x{image.height}, depth={depth.width}x{depth.height}/{depth.format}, delta={ImageDepthDelta:F3}s";
                        float tolerance = app.settings.floorFrameTolerance;
                        if (ImageDepthDelta > tolerance || Math.Abs(args.timestampNs.Value * 1e-9 - image.timestamp) > tolerance
                            || Math.Abs(depth.timestamp - confidence.timestamp) > .03)
                        { Status = "촬영 시각이 다른 영상 제외 · 새 프레임 대기"; return; }
                        if (depth.timestamp <= lastTimestamp) return;
                        if (depth.format != XRCpuImage.Format.DepthUint16 || confidence.format != XRCpuImage.Format.OneComponent8
                            || depth.width != confidence.width || depth.height != confidence.height)
                        { Status = "깊이/신뢰도 형식 불일치 · 관측 제외"; return; }
                        if (!imageMapping.Update(session, cameraManager, app.arInput.playerCamera))
                        { Status = "카메라 영상 좌표 변환 준비 대기"; return; }
                        lastTimestamp = depth.timestamp;
                        try { var timer = System.Diagnostics.Stopwatch.StartNew(); Read(image, depth, confidence, args.displayMatrix.Value, args.projectionMatrix.Value, now); timer.Stop(); ProcessingMs = timer.Elapsed.TotalMilliseconds; lastProcessedFrame = now; }
                        catch (Exception e) { Status = "스캔 처리 실패: " + e.Message; }
                    }
                }
            }
        }
        void Read(XRCpuImage image, XRCpuImage depth, XRCpuImage confidence, Matrix4x4 display, Matrix4x4 projection, double now)
        {
            int width = Mathf.Min(320, image.width), height = Mathf.RoundToInt(width * image.height / (float)image.width);
            var conversion = new XRCpuImage.ConversionParams {
                inputRect = new RectInt(0, 0, image.width, image.height), outputDimensions = new Vector2Int(width, height),
                outputFormat = TextureFormat.RGB24, transformation = XRCpuImage.Transformation.None };
            using (var data = new NativeArray<byte>(image.GetConvertedDataSize(conversion), Allocator.Temp))
            {
                image.Convert(conversion, data);
                if (app.DiagnosticsOpen)
                {
                    if (!Image || Image.width != width || Image.height != height)
                    { if (Image) Destroy(Image); Image = new Texture2D(width, height, TextureFormat.RGB24, false); }
                    Image.LoadRawTextureData(data); Image.Apply(false);
                }
                var d = depth.GetPlane(0); var c = confidence.GetPlane(0);
                if (d.pixelStride < 2 || c.pixelStride < 1) return;
                var s = app.settings; var inverse = projection.inverse; var camera = app.arInput.playerCamera;
                var frame = app.Frame; frameCells.Clear(); float best = float.PositiveInfinity;
                int columns = Mathf.Clamp(s.floorScanColumns, 8, 80), rows = Mathf.Clamp(s.floorScanRows, 8, 60);
                int reliable = 0, inRange = 0, atFloor = 0, uniform = 0, stable = 0, admitted = 0, unknownVotes = 0;
                float minHeight = float.PositiveInfinity, maxHeight = float.NegativeInfinity;
                // Frame brightness and channel means over the same downsampled buffer (every 2nd pixel each way).
                double sumR = 0, sumG = 0, sumB = 0; int samples = 0, referenceCount = 0;
                Vector3 referenceSum = Vector3.zero;
                for (int y = 0; y < height; y += 2) for (int x = 0; x < width; x += 2)
                {
                    int index = (y * width + x) * 3; sumR += data[index]; sumG += data[index + 1]; sumB += data[index + 2]; samples++;
                    if (!grayWorldEnabled) continue;
                    var pixel = Pixel(data, width, x, y);
                    if (GrayWorldBalance.IsReference(pixel)) { referenceSum += new Vector3(pixel.r, pixel.g, pixel.b); referenceCount++; }
                }
                if (samples > 0)
                {
                    FrameMeans = new Vector3((float)(sumR / samples / 255), (float)(sumG / samples / 255), (float)(sumB / samples / 255));
                    Brightness.Update(FloorColorAnalysis.Luminance(new Color(FrameMeans.x, FrameMeans.y, FrameMeans.z)));
                    if (grayWorldEnabled) GrayWorld.UpdateReferences(referenceSum, referenceCount, samples);
                }
                if (Brightness.Level == FloorBrightness.Dark) { if (double.IsNegativeInfinity(darkSince)) darkSince = now; }
                else darkSince = double.NegativeInfinity;
                DarkWarning = !double.IsNegativeInfinity(darkSince) && now - darkSince >= s.darkWarningSeconds ? "주변이 어두워 바닥 색을 읽기 어려워요" : null;
                var analysis = s.AnalysisRule(brightnessAdaptation);
                floorEstimator.BeginFrame();
                for (int y = 0; y < rows; y++) for (int x = 0; x < columns; x++)
                {
                    var viewport = new Vector2((x + .5f) / columns, (y + .5f) / rows);
                    var uv = DepthObjectDetector.ImageUv(display, viewport);
                    if (uv.x < .01f || uv.x >= .99f || uv.y < .01f || uv.y >= .99f) continue;
                    var colorUv = imageMapping.CameraUv(uv);
                    if (colorUv.x < .01f || colorUv.x >= .99f || colorUv.y < .01f || colorUv.y >= .99f) continue;
                    int px = (int)(uv.x * depth.width), py = (int)(uv.y * depth.height);
                    int di = py * d.rowStride + px * d.pixelStride, ci = py * c.rowStride + px * c.pixelStride;
                    if (di + 1 >= d.data.Length || ci >= c.data.Length || c.data[ci] < s.floorDepthConfidence) continue;
                    reliable++;
                    float distance = (d.data[di] | d.data[di + 1] << 8) * .001f;
                    if (distance < .25f || distance > s.floorScanRange) continue;
                    inRange++;
                    var local = DepthObjectDetector.CameraPoint(inverse, viewport, distance);
                    var point = frame.ToLocal(camera.transform.TransformPoint(local));
                    if (DepthObjectDetector.Finite(point))
                    {
                        minHeight = Mathf.Min(minHeight, point.y); maxHeight = Mathf.Max(maxHeight, point.y);
                        if (local.magnitude <= s.floorScanRange && Mathf.Abs(point.x) <= s.floorScanExtent && Mathf.Abs(point.z) <= s.floorScanExtent) floorEstimator.Add(point);
                    }
                    int ix = Mathf.Clamp((int)(colorUv.x * width), 1, width - 2), iy = Mathf.Clamp((int)(colorUv.y * height), 1, height - 2);
                    Color color = Pixel(data, width, ix, iy); float spread = 0;
                    for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
                    {
                        var p = Pixel(data, width, ix + i, iy + j);
                        spread = Mathf.Max(spread, Mathf.Abs(p.r - color.r), Mathf.Abs(p.g - color.g), Mathf.Abs(p.b - color.b));
                    }
                    // Shape and colour are judged separately: floor with an unusable colour is still floor.
                    var sample = FloorSampleFilter.Evaluate(c.data[ci], s.floorDepthConfidence, distance, .25f, s.floorScanRange,
                        point, local.magnitude, s.mergeHeightTolerance, s.floorScanExtent, spread, s.floorColorSpread);
                    if (!sample.Shape) continue;
                    atFloor++;
                    if (sample.Color) uniform++;
                    var corrected = grayWorldEnabled ? GrayWorld.Apply(color) : color;
                    var verdict = sample.Color ? FloorColorAnalysis.Classify(corrected, s.ColorRule, Brightness.Level, analysis, 1 - spread)
                        : new FloorColorVerdict(null, 0, "색 불균일 · 투표 없음");
                    var key = builder.Key(point);
                    float score = (viewport - Vector2.one * .5f).sqrMagnitude;
                    if (score < best)
                    {
                        best = score; HasProbe = true; ProbeUv = colorUv; ProbeDepthUv = uv; ProbeColor = color; ProbeCorrected = corrected;
                        ProbePoint = point; ProbeDistance = distance; ProbeVerdict = verdict; ProbeKey = key;
                    }
                    if (!frameCells.Add(key)) continue;
                    evidence.TryGetValue(key, out var e);
                    e.count = now - e.time <= 1 ? e.count + 1 : 1; e.time = now; evidence[key] = e;
                    if (e.count < Mathf.Max(1, s.floorStableFrames)) continue;
                    // Provisional camera mapping: physical pixel/world alignment still needs phone verification.
                    stable++;
                    if (!verdict.Known) unknownVotes++;
                    if (builder.Observe(point, color, c.data[ci] / 255f, 1 - spread, verdict.Material, verdict.Confidence))
                    { admitted++; observationRevision++; }
                    points.Add(point); colors.Add(color);
                }
                filterDetails = $"filters total={columns * rows} reliable={reliable} range={inRange} floor={atFloor} color={uniform} unique={frameCells.Count} stable={stable} admitted={admitted} noVote={unknownVotes} brightness={Brightness.Level}/{Brightness.Luminance:F2} gains={GrayWorld.Gains.x:F2},{GrayWorld.Gains.y:F2},{GrayWorld.Gains.z:F2} heights={minHeight:F2}..{maxHeight:F2}m floorOffset={app.arInput.FloorOffset * 100:+0;-0}cm floorEst×{floorEstimator.StableFrames}({(FollowAllowed ? floorEstimator.LastReason : "delayed")}) depthFloor={(DepthFloor.HasValue ? DepthFloor.Value.ToString("+0.00;-0.00") + "m×" + depthFloorFrames : "none")} depthReason={depthFloorReason} shifts={boardShifts}";
                if (double.IsNaN(firstFrameAt)) firstFrameAt = now;
                Frames++; Status = $"전체 수집 {CollectedArea:F2}㎡ · 프레임 {Frames}";
                RecordHeading(camera, frame, now);
                MeasureDepthFloor();
                CorrectFloor();
                if (HasProbe)
                {
                    // Legacy rule on the raw colour (two-path comparison) next to the new verdict on the corrected colour.
                    ProbeLegacy = FloorMaterials.Explain(ProbeColor, s.ColorRule, out string reason);
                    ProbeMaterial = ProbeVerdict.Material ?? ProbeLegacy; ProbeReason = ProbeVerdict.Reason;
                    var hud = app.GetComponent<PhoneTestHud>();
                    if (hud != null && hud.Lighting.Log.Recording)
                    {
                        Color.RGBToHSV(ProbeCorrected, out float h, out float sat, out float v);
                        var cell = builder.TopVotes(ProbeKey);
                        hud.Lighting.Log.Write(grayWorldEnabled, Brightness.Level.ToString(),
                            ProbeColor.r, ProbeColor.g, ProbeColor.b, ProbeCorrected.r, ProbeCorrected.g, ProbeCorrected.b, h * 360, sat, v,
                            ProbeVerdict.Material?.ToString() ?? "Unknown", ProbeVerdict.Confidence, ProbeLegacy.ToString(),
                            cell.first?.ToString() ?? "", cell.firstShare, "", "", "", "", 0, $"votes={cell.votes}");
                    }
                    if (now >= nextProbeLog)
                    {
                        // Compare these numbers with the floor under the on-screen white marker.
                        nextProbeLog = now + 1;
                        Debug.Log($"[FloorColor] probe board=({ProbePoint.x:F2}, {ProbePoint.z:F2})m dist={ProbeDistance:F2}m depthUv=({ProbeDepthUv.x:F3}, {ProbeDepthUv.y:F3}) cameraUv=({ProbeUv.x:F3}, {ProbeUv.y:F3}) {FloorMaterials.Rgb(ProbeColor)} → {(ProbeVerdict.Known ? ProbeVerdict.Material.ToString() : "Unknown")} {ProbeVerdict.Confidence:F2} [{ProbeVerdict.Reason}] legacy={ProbeLegacy} [{reason}] brightness={Brightness.Level} frameCells={frameCells.Count} timeDelta={ImageDepthDelta * 1000:F0}ms");
                    }
                }
            }
        }
        // Look-around guidance: existing furniture is only recorded if the camera has faced it before the game.
        public const int SectorCount = 12;
        readonly int[] sectorFrames = new int[SectorCount];
        float lastYaw; double lastYawTime;
        public int CoveredSectors { get; private set; }
        public bool TooFast { get; private set; }
        public bool SectorCovered(int sector) => sectorFrames[sector] >= 3;
        public int RequiredSectors => Mathf.Clamp(app.settings.scanLookAroundSectors, 0, SectorCount);
        public bool LookAroundDone => CoveredSectors >= RequiredSectors;
        void RecordHeading(Camera camera, BoardFrame frame, double now)
        {
            var forward = frame.LocalRotation(camera.transform.rotation) * Vector3.forward;
            float yaw = (Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg + 360) % 360;
            // A fast turn smears depth/colour; such frames do not count towards coverage.
            TooFast = lastYawTime > 0 && Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw)) / Mathf.Max(.05f, (float)(now - lastYawTime)) > app.settings.scanMaximumTurnDegreesPerSecond;
            lastYaw = yaw; lastYawTime = now;
            if (TooFast || frameCells.Count < 5) return;
            int sector = Mathf.Min(SectorCount - 1, (int)(yaw / (360f / SectorCount)));
            if (++sectorFrames[sector] == 3)
            {
                CoveredSectors++;
                Debug.Log($"[FloorScan] look-around sector {sector} ({sector * 30}°) covered · {CoveredSectors}/{RequiredSectors}");
            }
        }
        /// <summary>Material counts and average camera colour of the board, logged when the scan changes.</summary>
        public void LogMaterialSummary(FloorGrid grid, bool force = false)
        {
            if (grid == null || app == null) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (!force && (grid.ObservedCount == summaryCells || now < nextSummary)) return;
            summaryCells = grid.ObservedCount; nextSummary = now + 5;
            var counts = new int[6]; var sums = new Color[6];
            for (int i = 0; i < grid.Count; i++)
                if (grid[i].Observed) { int m = (int)grid[i].Material; counts[m]++; sums[m] += grid[i].Color; }
            var text = new System.Text.StringBuilder();
            text.Append($"[FloorColor] board {grid.ObservedCount} cells ({grid.ObservedArea:F2}㎡) unknown={grid.UnknownCount} ({(grid.ObservedCount > 0 ? 100f * grid.UnknownCount / grid.ObservedCount : 0):F0}%) source={(app.settings.virtualMaterialZones ? "virtual zones (not camera)" : "camera colour rule")}:");
            for (int m = 0; m < counts.Length; m++)
            {
                if (counts[m] == 0) continue;
                var mean = sums[m] / counts[m];
                text.Append($" {(FloorMaterial)m}={counts[m]} ({100f * counts[m] / grid.ObservedCount:F0}%, mean {FloorMaterials.Rgb(mean)})");
            }
            Debug.Log(text.ToString());
        }
        static Color Pixel(NativeArray<byte> data, int width, int x, int y)
        { int index = (y * width + x) * 3; return new Color(data[index] / 255f, data[index + 1] / 255f, data[index + 2] / 255f); }
        void OnApplicationPause(bool paused) { if (paused) { evidence.Clear(); HasProbe = false; points.Clear(); colors.Clear(); } }
        void OnDestroy() { if (cameraManager) cameraManager.frameReceived -= OnFrame; if (Image) Destroy(Image); }
    }
}
