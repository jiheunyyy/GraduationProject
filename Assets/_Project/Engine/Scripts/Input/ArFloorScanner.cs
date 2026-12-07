using System;
using System.Collections.Generic;
using ArHunt.Core;
using Unity.Collections;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ArHunt
{
    // Plane detection establishes the origin only. Each observation needs fresh image AND depth evidence.
    public sealed class ArFloorScanner : MonoBehaviour
    {
        HuntSession app;
        ARCameraManager cameraManager;
        AROcclusionManager occlusion;
        ARSession session;
        readonly ArCameraImageMapping imageMapping = new ArCameraImageMapping();
        internal FloorGridBuilder builder;
        readonly FloorObservationProcessor observations = new FloorObservationProcessor();
        readonly List<Vector3> points = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        double nextFrame,
            lastTimestamp = double.NegativeInfinity;
        double lastTrackedFrame = double.NegativeInfinity;
        double lastProcessedFrame = double.NegativeInfinity;
        int anchorRevision = -1;
        float nextDiagnostic;
        string frameDetails = "카메라 프레임 대기";
        public bool Frozen { get; private set; }
        public float PlayCoverage { get; private set; }
        public Vector2 MissingGround { get; private set; }
        public bool PlayAreaReady =>
            app.Round != null
            && app.Round.CanStart
            && HoleLayout.CoverageMet(PlayCoverage, app.settings.requiredRouteCoverage);
        public int PlayAreaEvaluations { get; private set; }

        public void EvaluatePlayArea(FloorGrid grid, System.Collections.Generic.IReadOnlyList<Vector2> holes)
        {
            PlayAreaEvaluations++;
            PlayCoverage = HoleLayout.PlayCoverage(
                grid,
                holes,
                app.settings.holeVisualDiameter * .5f,
                app.settings.otherHoleAvoidanceRadius,
                app.settings.obstacleRadius,
                out var missing
            );
            MissingGround = missing;
        }

        public string CoverageHint
        {
            get
            {
                var words = app.Text.scan;
                if (builder != null && builder.FreezeIssue == FloorFreezeIssue.TooScattered)
                    return words.tooScattered;
                if (app.Round == null || !app.Round.CanStart)
                    return words.coverWider;
                var camera = app.Viewer.Camera;
                var local = camera.transform.InverseTransformPoint(app.Frame.ToWorld(MissingGround));
                if (local.z < 0)
                    return words.coverBehind;
                if (local.x < -.3f)
                    return words.coverLeft;
                if (local.x > .3f)
                    return words.coverRight;
                return words.coverAhead;
            }
        }
        public int ObservedCount => builder?.ObservedCount ?? 0;
        public float Area => cachedSnapshot?.PlayableArea ?? 0;
        public int ObservationRevision => observationRevision;
        public int SnapshotRevision => snapshotRevision;
        public float CollectedArea => builder?.ObservedArea ?? 0;
        public FloorGridBuilder Collected => builder;

        /// <summary>The maximum scan area was reached; new floor outside the locked region stays out of play (grey).</summary>
        public bool AreaLocked => builder?.AreaLocked ?? false;

        public bool InPlay(Vector2Int key) => builder == null || builder.InPlay(key);

        FloorGrid cachedSnapshot;
        int snapshotRevision = -1;
        internal int observationRevision;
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
        public BrightnessTracker Brightness => observations.Brightness;
        public GrayWorldBalance GrayWorld => observations.GrayWorld;
        bool grayWorldEnabled,
            brightnessAdaptation = true;

        /// <summary>Gray-world white balance. Changing it mid-scan drops the material votes so old and new readings never share a window.</summary>
        public bool GrayWorldEnabled
        {
            get => grayWorldEnabled;
            set
            {
                if (value == grayWorldEnabled)
                    return;
                grayWorldEnabled = value;
                if (!grayWorldEnabled)
                    GrayWorld.Reset();
                ResetVotes();
            }
        }

        /// <summary>Brightness affects confidence only; never changes the chromatic family. Same vote reset policy.</summary>
        public bool BrightnessAdaptation
        {
            get => brightnessAdaptation;
            set
            {
                if (value == brightnessAdaptation)
                    return;
                brightnessAdaptation = value;
                ResetVotes();
            }
        }

        void ResetVotes()
        {
            if (builder == null || Frozen)
            {
                pendingNotice = Frozen;
                return;
            }
            builder.ClearVotes();
            observationRevision++;
        }

        bool pendingNotice;

        /// <summary>True when a colour setting changed after the board was fixed: it applies from the next scan.</summary>
        public bool ColorSettingsPending => pendingNotice;
        public Vector3 FrameMeans => observations.FrameMeans;
        public Color ProbeCorrected { get; private set; }
        public FloorColorVerdict ProbeVerdict { get; private set; }
        public FloorMaterial ProbeLegacy { get; private set; }
        public Vector2Int ProbeKey { get; private set; }

        /// <summary>Set while the frame has been Dark for darkWarningSeconds; the scan card shows it, the game is not blocked.</summary>
        public string DarkWarning => observations.DarkWarning;
        double nextProbeLog;
        int summaryCells = -1;
        double nextSummary;
        public double ImageDepthDelta { get; private set; }

        public void Initialize(HuntSession owner)
        {
            app = owner;
            heightCorrection = new FloorHeightCorrection(
                app.arInput,
                () => Frozen,
                () => this && isActiveAndEnabled,
                () => CollectedArea,
                () => app.settings.floorFollowDelaySeconds,
                delta =>
                {
                    RebaseAfterShift(delta);
                    app.Depth.ClearBaseline();
                },
                delta =>
                {
                    builder.RebaseHeight(delta);
                    observationRevision++;
                }
            );
            ResetScan();
            if (!app.Platform.ScansFloor)
                return;
            cameraManager = app.arInput.playerCamera.GetComponent<ARCameraManager>();
            session = app.arSession.GetComponent<ARSession>();
            occlusion = cameraManager.GetComponent<AROcclusionManager>();
            cameraManager.frameReceived += OnFrame;
        }

        string filterDetails = "filters=pending";

        public void ResetScan()
        {
            if (app.Lighting && !app.Opening)
                app.Lighting.BeginScanMeasurement();
            scanGeneration++;
            heightCorrection.Reset();
            var s = app.settings;
            builder = new FloorGridBuilder(
                s.cellSize,
                s.minimumObservationConfidence,
                s.mergeHeightTolerance,
                s.VoteRule
            );
            // The soft floor correction belongs to the discarded observations: a new scan measures the floor again.
            if (app.Platform.ScansFloor && app.arInput)
                app.arInput.FloorOffset = 0;
            if (scanGeneration == 1)
            {
                grayWorldEnabled = s.grayWorldEnabled;
                brightnessAdaptation = true;
            }
            observations.Reset(s);
            pendingNotice = false;
            cachedSnapshot = null;
            snapshotRevision = -1;
            observationRevision = 0;
            observations.ClearEvidence();
            points.Clear();
            colors.Clear();
            Frozen = false;
            Frames = 0;
            HasProbe = false;
            Array.Clear(sectorFrames, 0, sectorFrames.Length);
            CoveredSectors = 0;
            TooFast = false;
            lastYawTime = 0;
            lastTimestamp = double.NegativeInfinity;
            filterDetails = "filters=pending";
            nextFrame = 0;
            nextDiagnostic = 0;
            frameDetails = "카메라 프레임 대기";
            PlayCoverage = 0;
            MissingGround = Vector2.zero;
            Status = "바닥을 이어서 스캔해 주세요. 영상과 깊이가 함께 확인된 칸만 기록해요.";
        }

        // Read-only access: UI/status/rendering must never trigger grid construction.
        public FloorGrid Snapshot() => cachedSnapshot;

        public FloorGrid RefreshSnapshot()
        {
            if (Frozen)
                return cachedSnapshot;
            if (builder == null || ObservedCount == 0)
                return null;
            if (snapshotRevision == observationRevision)
                return cachedSnapshot;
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

        public void Freeze()
        {
            Frozen = true;
            Status = "게임판 고정 · 새 관측은 다음 스캔부터 적용";
        }

        /// <summary>Back from the voice step: keep the observations and the board, and resume scanning.</summary>
        public void Unfreeze()
        {
            if (!Frozen)
                return;
            app.Lighting.ResumeScanMeasurement();
            Frozen = false;
            snapshotRevision = -1;
            Status = "스캔을 이어서 해요";
        }

        int scanGeneration;
        FloorHeightCorrection heightCorrection;
        public double ProcessingMs { get; private set; }
        public float? DepthFloor => heightCorrection?.DepthFloor;
        FloorHeightEstimator floorEstimator => heightCorrection.Estimator;

        /// <summary>After a vertical board move: keep the cells, restart the frame evidence, the estimator and the follow delay.</summary>
        public void RebaseAfterShift(float heightDelta = 0)
        {
            builder?.RebaseHeight(heightDelta);
            observations.ClearEvidence();
            heightCorrection.ResetEvidence();
            observationRevision++;
        }

        public void FreezeSnapshot(FloorGrid shown)
        {
            if (shown == null)
                throw new ArgumentNullException(nameof(shown));
            cachedSnapshot = shown;
            Freeze();
        }

        void Update()
        {
            if (app && !app.Viewer.Tracking)
                lastTrackedFrame = double.NegativeInfinity;
            if (app == null || !app.Platform.ScansFloor || app.Opening || Frozen || Time.unscaledTime < nextDiagnostic)
                return;
            nextDiagnostic = Time.unscaledTime + 5;
            var planes = app.arRig.GetComponent<ARPlaneManager>();
            DeviceLog.Detail(
                $"[FloorScan] session={ARSession.state}, reason={ARSession.notTrackingReason}, planes={planes?.trackables.count}, surface={app.arInput.HasSurface}, placed={app.arInput.BoardPlaced}, tracking={app.arInput.Tracking}, depth={occlusion?.currentEnvironmentDepthMode}, cells={ObservedCount}, status={Status}, {frameDetails}, {filterDetails}"
                    + $", planes:{app.arInput.PlaneSummary()}"
            );
        }

        void OnFrame(ARCameraFrameEventArgs args)
        {
            if (
                app.Opening
                || Frozen
                || heightCorrection.Correcting
                || app.Pauses.Contains(PauseReason.Settings)
                || !isActiveAndEnabled
                || !app.arInput.Tracking
            )
                return;
            double now = Time.realtimeSinceStartupAsDouble;
            // Recovery, pause and long image gaps must earn fresh height support before moving the board again.
            if (
                now - lastTrackedFrame > 1
                || now - lastProcessedFrame > 1
                || anchorRevision != app.arInput.AnchorRevision
            )
            {
                anchorRevision = app.arInput.AnchorRevision;
                heightCorrection.ResetEvidence();
                observations.ClearEvidence();
            }
            lastTrackedFrame = now;
            if (now < nextFrame)
                return;
            nextFrame = now + Mathf.Max(.05f, app.settings.floorScanInterval);
            HasProbe = false;
            points.Clear();
            colors.Clear();
            if (
                !args.displayMatrix.HasValue
                || !args.projectionMatrix.HasValue
                || !args.timestampNs.HasValue
                || !occlusion
            )
            {
                Status = "카메라 좌표·깊이 준비 대기";
                return;
            }
            if (!cameraManager.TryAcquireLatestCpuImage(out var image))
            {
                Status = "카메라 영상 대기";
                return;
            }
            using (image)
            {
                if (!occlusion.TryAcquireRawEnvironmentDepthCpuImage(out var depth))
                {
                    Status = "신뢰할 수 있는 깊이 대기 · 천천히 옆으로 이동해 주세요";
                    return;
                }
                using (depth)
                {
                    if (!occlusion.TryAcquireEnvironmentDepthConfidenceCpuImage(out var confidence))
                    {
                        Status = "깊이 신뢰도 대기";
                        return;
                    }
                    using (confidence)
                    {
                        ImageDepthDelta = Math.Abs(image.timestamp - depth.timestamp);
                        frameDetails =
                            $"image={image.width}x{image.height}, depth={depth.width}x{depth.height}/{depth.format}, delta={ImageDepthDelta:F3}s";
                        float tolerance = app.settings.floorFrameTolerance;
                        if (
                            ImageDepthDelta > tolerance
                            || Math.Abs(args.timestampNs.Value * 1e-9 - image.timestamp) > tolerance
                            || Math.Abs(depth.timestamp - confidence.timestamp) > .03
                        )
                        {
                            Status = "촬영 시각이 다른 영상 제외 · 새 프레임 대기";
                            return;
                        }
                        if (depth.timestamp <= lastTimestamp)
                            return;
                        if (
                            depth.format != XRCpuImage.Format.DepthUint16
                            || confidence.format != XRCpuImage.Format.OneComponent8
                            || depth.width != confidence.width
                            || depth.height != confidence.height
                        )
                        {
                            Status = "깊이/신뢰도 형식 불일치 · 관측 제외";
                            return;
                        }
                        if (!imageMapping.Update(session, cameraManager, app.arInput.playerCamera))
                        {
                            Status = "카메라 영상 좌표 변환 준비 대기";
                            return;
                        }
                        lastTimestamp = depth.timestamp;
                        try
                        {
                            var timer = System.Diagnostics.Stopwatch.StartNew();
                            Read(image, depth, confidence, args.displayMatrix.Value, args.projectionMatrix.Value, now);
                            timer.Stop();
                            ProcessingMs = timer.Elapsed.TotalMilliseconds;
                            lastProcessedFrame = now;
                        }
                        catch (Exception e)
                        {
                            Status = "스캔 처리 실패: " + e.Message;
                        }
                    }
                }
            }
        }

        void Read(
            XRCpuImage image,
            XRCpuImage depth,
            XRCpuImage confidence,
            Matrix4x4 display,
            Matrix4x4 projection,
            double now
        )
        {
            int width = Mathf.Min(320, image.width),
                height = Mathf.RoundToInt(width * image.height / (float)image.width);
            var conversion = new XRCpuImage.ConversionParams
            {
                inputRect = new RectInt(0, 0, image.width, image.height),
                outputDimensions = new Vector2Int(width, height),
                outputFormat = TextureFormat.RGB24,
                transformation = XRCpuImage.Transformation.None,
            };
            using (var data = new NativeArray<byte>(image.GetConvertedDataSize(conversion), Allocator.Temp))
            {
                image.Convert(conversion, data);
                if (app.DiagnosticsOpen)
                {
                    if (!Image || Image.width != width || Image.height != height)
                    {
                        if (Image)
                            Destroy(Image);
                        Image = new Texture2D(width, height, TextureFormat.RGB24, false);
                    }
                    Image.LoadRawTextureData(data);
                    Image.Apply(false);
                }
                var d = depth.GetPlane(0);
                var c = confidence.GetPlane(0);
                if (d.pixelStride < 2 || c.pixelStride < 1)
                    return;
                var s = app.settings;
                var inverse = projection.inverse;
                var camera = app.arInput.playerCamera;
                var frame = app.Frame;
                observations.BeginFrame();
                float best = float.PositiveInfinity;
                int columns = Mathf.Clamp(s.floorScanColumns, 8, 80),
                    rows = Mathf.Clamp(s.floorScanRows, 8, 60);
                int reliable = 0,
                    inRange = 0,
                    atFloor = 0,
                    uniform = 0,
                    stable = 0,
                    admitted = 0,
                    unknownVotes = 0;
                float minHeight = float.PositiveInfinity,
                    maxHeight = float.NegativeInfinity;
                observations.AnalyzeFrame(data, width, height, grayWorldEnabled, now, s);
                var analysis = s.AnalysisRule(brightnessAdaptation);
                floorEstimator.BeginFrame();
                for (int y = 0; y < rows; y++)
                for (int x = 0; x < columns; x++)
                {
                    var viewport = new Vector2((x + .5f) / columns, (y + .5f) / rows);
                    var uv = DepthObjectDetector.ImageUv(display, viewport);
                    if (uv.x < .01f || uv.x >= .99f || uv.y < .01f || uv.y >= .99f)
                        continue;
                    var colorUv = imageMapping.CameraUv(uv);
                    if (colorUv.x < .01f || colorUv.x >= .99f || colorUv.y < .01f || colorUv.y >= .99f)
                        continue;
                    int px = (int)(uv.x * depth.width),
                        py = (int)(uv.y * depth.height);
                    int di = py * d.rowStride + px * d.pixelStride,
                        ci = py * c.rowStride + px * c.pixelStride;
                    if (di + 1 >= d.data.Length || ci >= c.data.Length || c.data[ci] < s.floorDepthConfidence)
                        continue;
                    reliable++;
                    float distance = (d.data[di] | d.data[di + 1] << 8) * .001f;
                    if (distance < .25f || distance > s.floorScanRange)
                        continue;
                    inRange++;
                    var local = DepthObjectDetector.CameraPoint(inverse, viewport, distance);
                    var point = frame.ToLocal(camera.transform.TransformPoint(local));
                    if (DepthObjectDetector.Finite(point))
                    {
                        minHeight = Mathf.Min(minHeight, point.y);
                        maxHeight = Mathf.Max(maxHeight, point.y);
                        if (
                            local.magnitude <= s.floorScanRange
                            && Mathf.Abs(point.x) <= s.floorScanExtent
                            && Mathf.Abs(point.z) <= s.floorScanExtent
                        )
                            floorEstimator.Add(point);
                    }
                    int ix = Mathf.Clamp((int)(colorUv.x * width), 1, width - 2),
                        iy = Mathf.Clamp((int)(colorUv.y * height), 1, height - 2);
                    Color color = FloorObservationProcessor.Sample(data, width, ix, iy, out float spread);
                    // Shape and colour are judged separately: floor with an unusable colour is still floor.
                    var sample = FloorSampleFilter.Evaluate(
                        new FloorSample(c.data[ci], distance, point, local.magnitude, spread),
                        new FloorSampleLimits(
                            s.floorDepthConfidence,
                            .25f,
                            s.floorScanRange,
                            s.mergeHeightTolerance,
                            s.floorScanExtent,
                            s.floorColorSpread
                        )
                    );
                    if (!sample.Shape)
                        continue;
                    atFloor++;
                    if (sample.Color)
                        uniform++;
                    var corrected = grayWorldEnabled ? GrayWorld.Apply(color) : color;
                    var verdict = sample.Color
                        ? FloorColorAnalysis.Classify(corrected, s.ColorRule, Brightness.Level, analysis, 1 - spread)
                        : new FloorColorVerdict(null, 0, "색 불균일 · 투표 없음");
                    var key = builder.Key(point);
                    float score = (viewport - Vector2.one * .5f).sqrMagnitude;
                    if (score < best)
                    {
                        best = score;
                        HasProbe = true;
                        ProbeUv = colorUv;
                        ProbeDepthUv = uv;
                        ProbeColor = color;
                        ProbeCorrected = corrected;
                        ProbePoint = point;
                        ProbeDistance = distance;
                        ProbeVerdict = verdict;
                        ProbeKey = key;
                    }
                    if (!observations.Admit(key, now, s.floorStableFrames))
                        continue;
                    // Provisional camera mapping: physical pixel/world alignment still needs phone verification.
                    stable++;
                    if (!verdict.Known)
                        unknownVotes++;
                    if (
                        builder.Observe(
                            point,
                            color,
                            c.data[ci] / 255f,
                            1 - spread,
                            verdict.Material,
                            verdict.Confidence
                        )
                    )
                    {
                        admitted++;
                        observationRevision++;
                    }
                    points.Add(point);
                    colors.Add(color);
                }
                filterDetails =
                    $"filters total={columns * rows} reliable={reliable} range={inRange} floor={atFloor} color={uniform} unique={observations.UniqueCells} stable={stable} admitted={admitted} noVote={unknownVotes} brightness={Brightness.Level}/{Brightness.Luminance:F2} gains={GrayWorld.Gains.x:F2},{GrayWorld.Gains.y:F2},{GrayWorld.Gains.z:F2} heights={minHeight:F2}..{maxHeight:F2}m floorOffset={app.arInput.FloorOffset * 100:+0;-0}cm floorEst×{floorEstimator.StableFrames}({(heightCorrection.FollowReady ? floorEstimator.LastReason : "delayed")}) depthFloor={(DepthFloor.HasValue ? DepthFloor.Value.ToString("+0.00;-0.00") + "m×" + heightCorrection.DepthFrames : "none")} depthReason={heightCorrection.DepthReason} shifts={heightCorrection.Shifts}";
                heightCorrection.MarkFrame(now);
                Frames++;
                Status = $"전체 수집 {CollectedArea:F2}㎡ · 프레임 {Frames}";
                RecordHeading(camera, frame, now);
                heightCorrection.MeasureDepthFloor();
                _ = CorrectFloorSafely();
                if (HasProbe)
                {
                    // Legacy rule on the raw colour (two-path comparison) next to the new verdict on the corrected colour.
                    ProbeLegacy = FloorMaterials.Explain(ProbeColor, s.ColorRule, out string reason);
                    ProbeMaterial = ProbeVerdict.Material ?? ProbeLegacy;
                    ProbeReason = ProbeVerdict.Reason;
                    ProbeObserved?.Invoke(this);
                    if (now >= nextProbeLog)
                    {
                        // Compare these numbers with the floor under the on-screen white marker.
                        nextProbeLog = now + 1;
                        DeviceLog.Detail(
                            $"[FloorColor] probe board=({ProbePoint.x:F2}, {ProbePoint.z:F2})m dist={ProbeDistance:F2}m depthUv=({ProbeDepthUv.x:F3}, {ProbeDepthUv.y:F3}) cameraUv=({ProbeUv.x:F3}, {ProbeUv.y:F3}) {FloorMaterials.Rgb(ProbeColor)} → {(ProbeVerdict.Known ? ProbeVerdict.Material.ToString() : "Unknown")} {ProbeVerdict.Confidence:F2} [{ProbeVerdict.Reason}] legacy={ProbeLegacy} [{reason}] brightness={Brightness.Level} frameCells={observations.UniqueCells} timeDelta={ImageDepthDelta * 1000:F0}ms"
                        );
                    }
                }
            }
        }

        // Look-around guidance: existing furniture is only recorded if the camera has faced it before the game.
        public const int SectorCount = 12;
        readonly int[] sectorFrames = new int[SectorCount];
        float lastYaw;
        double lastYawTime;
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
            TooFast =
                lastYawTime > 0
                && Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw)) / Mathf.Max(.05f, (float)(now - lastYawTime))
                    > app.settings.scanMaximumTurnDegreesPerSecond;
            lastYaw = yaw;
            lastYawTime = now;
            if (TooFast || observations.UniqueCells < 5)
                return;
            int sector = Mathf.Min(SectorCount - 1, (int)(yaw / (360f / SectorCount)));
            if (++sectorFrames[sector] == 3)
            {
                CoveredSectors++;
                Debug.Log(
                    $"[FloorScan] look-around sector {sector} ({sector * 30}°) covered · {CoveredSectors}/{RequiredSectors}"
                );
            }
        }

        /// <summary>Material counts and average camera colour of the board, logged when the scan changes.</summary>
        public void LogMaterialSummary(FloorGrid grid, bool force = false)
        {
            if (grid == null || app == null)
                return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (!force && (grid.PlayableCellCount == summaryCells || now < nextSummary))
                return;
            summaryCells = grid.PlayableCellCount;
            nextSummary = now + 5;
            var counts = new int[FloorMaterials.Count];
            var sums = new Color[FloorMaterials.Count];
            for (int i = 0; i < grid.Count; i++)
                if (grid[i].Observed)
                {
                    int m = (int)grid[i].Material;
                    counts[m]++;
                    sums[m] += grid[i].Color;
                }
            var text = new System.Text.StringBuilder();
            text.Append(
                $"[FloorColor] board {grid.PlayableCellCount} cells ({grid.PlayableArea:F2}㎡) unknown={grid.UnknownCount} ({(grid.PlayableCellCount > 0 ? 100f * grid.UnknownCount / grid.PlayableCellCount : 0):F0}%) source={(app.settings.virtualMaterialZones ? "virtual zones (not camera)" : "camera colour rule")}:"
            );
            for (int m = 0; m < counts.Length; m++)
            {
                if (counts[m] == 0)
                    continue;
                var mean = sums[m] / counts[m];
                text.Append(
                    $" {(FloorMaterial)m}={counts[m]} ({100f * counts[m] / grid.PlayableCellCount:F0}%, mean {FloorMaterials.Rgb(mean)})"
                );
            }
            Debug.Log(text.ToString());
        }

        public event Action<ArFloorScanner> ProbeObserved;

        async System.Threading.Tasks.Task CorrectFloorSafely()
        {
            try
            {
                await heightCorrection.CorrectFloor();
            }
            catch (Exception e)
            {
                if (this)
                    Debug.LogWarning("[FloorScan] correction failed: " + e.Message);
            }
        }

        void OnDisable()
        {
            heightCorrection?.Invalidate();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                observations.ClearEvidence();
                HasProbe = false;
                points.Clear();
                colors.Clear();
            }
        }

        void OnDestroy()
        {
            if (cameraManager)
                cameraManager.frameReceived -= OnFrame;
            if (Image)
                Destroy(Image);
        }
    }
}
