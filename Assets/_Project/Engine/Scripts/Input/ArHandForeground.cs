using System;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ArHunt.Core;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ArHunt
{
    /// <summary>
    /// One bounded CPU job consumes a private snapshot of the AR camera. No second camera, no floor state.
    /// The recognizer and mask generator run serially off the Unity main thread. Rendering uses live camera color.
    /// Kept light for a phone: it runs only where hands are read (a battle, the test screens), slows down while
    /// no hand is in view, reuses its buffers from frame to frame, and does its own per-pixel work (setting the
    /// picture upright, the mask) in Burst jobs. Status says where the time of a frame went: preparing the
    /// picture (main thread), recognition (worker thread), the mask (a job thread).
    /// </summary>
    public sealed class ArHandForeground : MonoBehaviour
    {
        public string Status { get; internal set; } = "손 가림 준비";
        public HandSign LastSign { get; private set; }

        /// <summary>Seconds between two recognitions right now: the idle interval until a hand has been seen lately.</summary>
        public float FrameInterval =>
            Time.realtimeSinceStartupAsDouble - lastHandAt > IdleAfterSeconds
                ? Mathf.Max(app.settings.handFrameInterval, app.settings.handIdleFrameInterval)
                : app.settings.handFrameInterval;
        const double IdleAfterSeconds = 1;
        double lastHandAt = double.NegativeInfinity;

        // Where the hand was in the last two results, to draw the mask where the hand has moved to since (top-down, 0..1).
        Vector2 lastCentre,
            velocity;
        double lastCentreAt = double.NaN;
        int missingMasks;
        const float MinimumSpeed = .2f,
            MaximumShift = .12f;

        // The upright picture of the frame in work and the mask's arrays: this component's, on the main thread.
        internal NativeArray<byte> frame;
        internal int frameWidth,
            frameHeight;
        internal bool frameMask;
        bool frameForearm;
        readonly HandMaskBuffers maskBuffers = new HandMaskBuffers();
        byte[] maskBytes;

        // The frame whose mask is being built on a job thread; no new frame is taken until it is done.
        internal Result masking;
        JobHandle maskHandle;
        double maskingSince;
        public event Action<HandSign> GestureRecognized;
        public double ProcessingMilliseconds { get; private set; }
        public bool HasMask => view && view.Visible;
        bool diagnosticsEnabled;
        public bool DiagnosticsEnabled
        {
            get => diagnosticsEnabled;
            set
            {
                if (value != diagnosticsEnabled)
                {
                    diagnosticsEnabled = value;
                    ClearTrace();
                }
            }
        }
        readonly Vector2[] tracePoints = new Vector2[21];
        readonly StringBuilder traceLine = new StringBuilder(640);
        double traceCapturedAt = double.NaN,
            nextTraceLog,
            traceSampleAt = double.NaN;
        double nextTraceHeartbeat;
        bool traceHasHand;
        string traceLabel;
        public string TraceLabel => Fresh(traceSampleAt, Time.realtimeSinceStartupAsDouble, 1) ? traceLabel : Status;
        public System.Collections.Generic.IReadOnlyList<Vector2> TracePoints =>
            traceHasHand && Fresh(traceCapturedAt, Time.realtimeSinceStartupAsDouble, .5) ? tracePoints : null;

        void ClearTrace()
        {
            traceHasHand = false;
            traceCapturedAt = traceSampleAt = double.NaN;
            nextTraceLog = 0;
        }

        public void ResetGestureInput()
        {
            gestureGeneration++;
            gestures?.Reset();
            LastSign = HandSign.None;
            ClearTrace();
        }

        readonly ArCameraImageMapping mapping = new ArCameraImageMapping();
        internal HandGestureInput gestures;
        internal HuntSession app;
        ARCameraManager manager;
        ARSession session;
        internal HandForegroundView view;
        internal Worker worker;
        internal byte[] modelBytes;
        Task<Result> pending;
        double pendingSince;
        bool paused;
        internal bool stopped;

        // Failure policy: a worker that throws or stops answering is replaced and retried after a cooldown that
        // grows with repeated failures (2, 5, then 10 seconds). Failures alone never stop recognition for the
        // session: only workers that could not be released do (below). A new battle starts with a clean count.
        internal int failures;

        // Workers abandoned while their task was still running. Decremented on the task's thread only after the
        // worker disposed successfully; a failed dispose keeps counting. At the limit no new worker is created.
        internal int abandonedWorkers;
        internal double retryAt = double.NegativeInfinity;
        const double WorkerTimeoutSeconds = 3,
            UnansweredSeconds = 3;
        const int MaximumAbandonedWorkers = 2;

        static double Cooldown(int failures) =>
            failures <= 1 ? 2
            : failures == 2 ? 5
            : 10;

        // When recognition last became possible and when it last answered (with a hand or without).
        double processingSince = double.NegativeInfinity,
            lastResultAt = double.NegativeInfinity;
        bool wasProcessing;

        /// <summary>
        /// Whether a hand shown now would be read: false on a device without hand input (a PC), while recognition
        /// is stopped or waiting to retry, and when it has not answered for a few seconds. A screen that needs the
        /// signs offers another way to give them while this is false.
        /// </summary>
        public bool InputAvailable =>
            manager
            && CanProcess
            && Time.realtimeSinceStartupAsDouble - Math.Max(processingSince, lastResultAt) <= UnansweredSeconds;

        /// <summary>A new battle: earlier failures are forgotten, and recognition that had stopped starts again when its workers were released.</summary>
        public void Rearm()
        {
            failures = 0;
            retryAt = double.NegativeInfinity;
            if (!stopped || modelBytes == null || Volatile.Read(ref abandonedWorkers) >= MaximumAbandonedWorkers)
                return;
            stopped = false;
            worker ??= new Worker(modelBytes);
            Status = "손 영상 대기";
        }

        public int AbandonedWorkers => Volatile.Read(ref abandonedWorkers);

        /// <summary>Tells the listeners a sign as the recognizer does (the verifications drive them through it).</summary>
        internal void Deliver(HandSign sign) => GestureRecognized?.Invoke(sign);
        bool Suspended => Time.realtimeSinceStartupAsDouble < retryAt;
        internal int gestureGeneration,
            generation;
        int screenWidth,
            screenHeight;
        double nextFrame,
            maskTime = double.NegativeInfinity,
            signTime = double.NegativeInfinity;

        // Diagnostics only: how long LastSign stays shown after its capture. Gesture timing itself lives in HandGestureInput.
        const double SignDisplaySeconds = .5;
        long lastTimestamp = -1;

        internal sealed class Result
        {
            public byte[] mask;
            public int width,
                height,
                generation,
                gestureGeneration;
            public bool hand;
            public Vector2 centre;
            public Vector2[] points;

            // The hand's chroma range of the frame, when the edge is to be decided from the camera's picture.
            public Vector4? chroma;

            // milliseconds: the recognition on the worker thread. prepare and mask: the main thread's share.
            public double capturedAt,
                milliseconds,
                prepareMilliseconds,
                maskMilliseconds;
            public string category;
            public float confidence;
            public HandPoseReading pose;
        }

        internal sealed class Worker : IDisposable
        {
            readonly byte[] model;
            MediaPipeGestureDetector detector;

            // Kept between frames: this worker's own copy of the picture (it may outlive the component's when it is
            // abandoned mid-frame) and the hand's points.
            NativeArray<byte> input;
            Vector2[] points = new Vector2[21];
            readonly Vector3[] worldJoints = new Vector3[21];
            readonly Vector2[] pixelJoints = new Vector2[21];

            public Worker(byte[] bytes)
            {
                model = bytes;
            }

            /// <summary>Main thread, while this worker is idle: takes the picture of the next frame.</summary>
            public void Load(NativeArray<byte> picture)
            {
                if (!input.IsCreated || input.Length != picture.Length)
                {
                    if (input.IsCreated)
                        input.Dispose();
                    input = new NativeArray<byte>(
                        picture.Length,
                        Allocator.Persistent,
                        NativeArrayOptions.UninitializedMemory
                    );
                }
                input.CopyFrom(picture);
            }

            public Result Process(
                int width,
                int height,
                long timestamp,
                double time,
                int generation,
                int gestureGeneration,
                double prepare
            )
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                detector ??= new MediaPipeGestureDetector(model);
                var output = detector.Recognize(input, width, height, 3, timestamp);
                var result = new Result
                {
                    width = width,
                    height = height,
                    capturedAt = time,
                    generation = generation,
                    gestureGeneration = gestureGeneration,
                    prepareMilliseconds = prepare,
                };
                if (output.handLandmarks != null && output.handLandmarks.Count > 0)
                {
                    var hand = output.handLandmarks[0].landmarks;
                    if (points.Length != hand.Count)
                        points = new Vector2[hand.Count];
                    var sum = Vector2.zero;
                    for (int i = 0; i < points.Length; i++)
                    {
                        points[i] = new Vector2(hand[i].x, hand[i].y);
                        sum += points[i];
                    }
                    // The points are this worker's own array: the main thread reads them before it gives the worker its next frame.
                    result.hand = true;
                    result.centre = points.Length > 0 ? sum / points.Length : Vector2.zero;
                    result.points = points;
                    result.pose = MediaPipeGestureDetector.ReadPose(output, width, height, worldJoints, pixelJoints);
                    if (output.gestures != null && output.gestures.Count > 0 && output.gestures[0].categories.Count > 0)
                    {
                        var category = output.gestures[0].categories[0];
                        result.category = category.categoryName;
                        result.confidence = category.score;
                    }
                }
                result.milliseconds = watch.Elapsed.TotalMilliseconds;
                return result;
            }

            public void Dispose()
            {
                detector?.Dispose();
                detector = null;
                if (input.IsCreated)
                    input.Dispose();
            }
        }

        public void Initialize(HuntSession owner)
        {
            app = owner;
            gestures = app.settings.handRecognition
                ? app.settings.handRecognition.CreateInput()
                : throw new InvalidOperationException("The Hand Recognition settings are required.");
            if (!app.Platform.HasArCamera)
            {
                enabled = false;
                Status = "손 가림 비활성";
                return;
            }
            if (!app.Platform.ReadsCameraImage)
            {
                enabled = false;
                Status = "현재 Android 전용";
                return;
            }
            manager = app.arInput.playerCamera.GetComponent<ARCameraManager>();
            session = app.arSession.GetComponent<ARSession>();
            var model = Resources.Load<TextAsset>(MediaPipeGestureDetector.ModelResource);
            if (!manager || !session || !model)
            {
                enabled = false;
                Status = "손 인식 모델/AR 카메라 없음";
                return;
            }
            modelBytes = model.bytes;
            worker = new Worker(modelBytes);
            // Hand depth is written AFTER the camera background and BEFORE virtual objects.
            manager.requestedBackgroundRenderingMode = CameraBackgroundRenderingMode.BeforeOpaques;
            view = new GameObject("Hand foreground (isolated mask)").AddComponent<HandForegroundView>();
            view.Initialize(app.arInput.playerCamera);
            manager.frameReceived += OnFrame;
            Status = "손 영상 대기";
        }

        // Hands are read in a battle (the spells) and on the developer test screens. During a hunt nothing reads
        // them, so the recognizer rests there: it is the heaviest thing the phone would otherwise do all the time.
        bool Wanted => app.BossActive || app.DiagnosticsOpen;
        bool CanProcess =>
            app
            && !paused
            && !stopped
            && !Suspended
            && isActiveAndEnabled
            && !app.Opening
            && Wanted
            && ARSession.state == ARSessionState.SessionTracking;

        void Update()
        {
            if (!manager)
                return;
            if (screenWidth != Screen.width || screenHeight != Screen.height)
            {
                screenWidth = Screen.width;
                screenHeight = Screen.height;
                Invalidate();
            }
            bool processing = CanProcess;
            double now = Time.realtimeSinceStartupAsDouble;
            if (DiagnosticsEnabled && app.BossActive && !Fresh(traceSampleAt, now, 2) && now >= nextTraceHeartbeat)
            {
                nextTraceHeartbeat = now + 2;
                Debug.Log($"[HandTrace] 결과 대기 · {Status} · AR={ARSession.state}");
            }
            if (processing && !wasProcessing)
                processingSince = Time.realtimeSinceStartupAsDouble;
            wasProcessing = processing;
            view.CopyCamera = processing && app.settings.handEdgeRefine && app.settings.handForeground;
            if (!processing)
            {
                Invalidate();
                if (app && !stopped && !paused && !app.Opening && !Wanted)
                    Status = "손 인식 쉬는 중 (전투에서만 사용)";
                return;
            }
            if (!app.settings.handForeground)
                ClearMask("disabled", now);
            if (
                pending != null
                && !pending.IsCompleted
                && Time.realtimeSinceStartupAsDouble - pendingSince > WorkerTimeoutSeconds
            )
            {
                Fail("손 인식 응답 없음", null, replaceWorker: true);
                return;
            }
            if (pending != null && pending.IsCompleted)
            {
                var completed = pending;
                pending = null;
                lastResultAt = Time.realtimeSinceStartupAsDouble;
                try
                {
                    var result = completed.GetAwaiter().GetResult();
                    Consume(result, Time.realtimeSinceStartupAsDouble, app.settings.handMaskMaximumAge);
                    failures = 0;
                }
                catch (Exception e)
                {
                    Fail("손 인식 오류", e, replaceWorker: true);
                }
            }
            if (masking != null && maskHandle.IsCompleted)
                FinishMask();
            now = Time.realtimeSinceStartupAsDouble;
            if (!Fresh(maskTime, now, app.settings.handMaskMaximumAge))
                ClearMask("expired", now);
            else
            {
                // The mask is as old as the recognition took: draw it where the hand has moved to meanwhile.
                var shift =
                    velocity
                    * (float)(Time.realtimeSinceStartupAsDouble - maskTime)
                    * app.settings.handMotionPrediction;
                view.SetOffset(Vector2.ClampMagnitude(shift, MaximumShift));
            }
            if (!Fresh(signTime, Time.realtimeSinceStartupAsDouble, SignDisplaySeconds))
                LastSign = HandSign.None;
        }

        public static bool Fresh(double captured, double now, double maximumAge) =>
            !double.IsNaN(captured) && !double.IsNaN(now) && now >= captured && now - captured <= maximumAge;

        /// <summary>
        /// Hands the mask of the frame just recognized to a Burst job on a job thread, from the picture this
        /// component still holds (no new frame is taken while one is in work). False when the frame needs no mask
        /// (no hand, masks switched off, a frame from before a reset): the caller then uses the result as it is.
        /// </summary>
        bool StartMask(Result result)
        {
            if (
                !result.hand
                || !frameMask
                || result.generation != generation
                || result.points == null
                || result.points.Length != 21
                || !frame.IsCreated
                || result.width != frameWidth
                || result.height != frameHeight
            )
                return false;
            maskHandle = maskBuffers.Schedule(frame, frameWidth, frameHeight, result.points, frameForearm);
            JobHandle.ScheduleBatchedJobs();
            masking = result;
            maskingSince = Time.realtimeSinceStartupAsDouble;
            return true;
        }

        internal void FinishMask()
        {
            var result = masking;
            masking = null;
            maskHandle.Complete();
            if (result.generation != generation)
                return;
            // Two bytes per pixel: the mask and the band where the shader refines its edge.
            var range = maskBuffers.Range;
            float slack = app.settings.handEdgeSlack;
            // The job only publishes a colour range after it has filled a nonempty mask.
            if (!float.IsNaN(range[0]))
            {
                int size = result.width * result.height * 2;
                if (maskBytes == null || maskBytes.Length != size)
                    maskBytes = new byte[size];
                maskBuffers.Packed.CopyTo(maskBytes);
                result.mask = maskBytes;
                if (app.settings.handEdgeRefine)
                    result.chroma = new Vector4(range[0] - slack, range[1] + slack, range[2] - slack, range[3] + slack);
            }
            double now = Time.realtimeSinceStartupAsDouble;
            result.maskMilliseconds = (now - maskingSince) * 1000;
            PresentMask(result, now, app.settings.handMaskMaximumAge);
        }

        internal void Consume(Result result, double now, double maximumAge)
        {
            if (result.generation != generation)
                return;
            if (result.gestureGeneration == gestureGeneration)
            {
                signTime = result.capturedAt;
                var sign = gestures.Observe(
                    result.category,
                    result.confidence,
                    result.capturedAt,
                    result.pose.Sign,
                    result.pose.AllFingersKnown
                );
                LastSign = gestures.SampleSign;
                if (DiagnosticsEnabled)
                    Trace(result, now, sign != HandSign.None);
                if (sign != HandSign.None)
                    GestureRecognized?.Invoke(sign);
            }
            // A listener can reset the combo or invalidate the camera. Only a camera reset discards the mask.
            if (result.generation == generation && !StartMask(result))
                PresentMask(result, now, maximumAge);
        }

        internal void PresentMask(Result result, double now, double maximumAge)
        {
            if (result.generation != generation)
                return;
            ProcessingMilliseconds = result.prepareMilliseconds + result.milliseconds + result.maskMilliseconds;
            bool fresh = Fresh(result.capturedAt, now, maximumAge);
            string cost =
                $"준비 {result.prepareMilliseconds:F1} 인식 {result.milliseconds:F0} 마스크 {result.maskMilliseconds:F1}ms";
            if (result.hand)
                lastHandAt = now;
            if (!app.settings.handForeground)
            {
                ClearMask("disabled", now);
                Status = $"손동작 인식 {cost} · 가림 표시 꺼짐";
                return;
            }
            if (!fresh)
            {
                ClearMask("late", now);
                Status = $"손 결과 지연 {cost} · 가림 생략";
                return;
            }
            if (result.mask == null)
            {
                string reason = result.hand ? "empty" : "no-hand";
                // Preserve the last good texture across one missed observation, without extending its capture time.
                if (view.Visible)
                {
                    missingMasks++;
                    Vector2 predicted =
                        lastCentre + Vector2.ClampMagnitude(velocity * (float)(now - maskTime), MaximumShift);
                    bool leaving = predicted.x < 0 || predicted.x > 1 || predicted.y < 0 || predicted.y > 1;
                    if (leaving || missingMasks >= 2 || !Fresh(maskTime, now, maximumAge))
                        ClearMask(leaving ? "left-frame" : reason, now);
                }
                Status = view.Visible ? $"손 가림 유지 · {cost}" : $"손 가림 대기 · {cost}";
                return;
            }
            if (result.hand)
            {
                double between = result.capturedAt - lastCentreAt; // NaN (no earlier hand) fails both comparisons
                var moved =
                    between > .001 && between <= .3 ? (result.centre - lastCentre) / (float)between : Vector2.zero;
                // A hand held still trembles by a pixel or two: only a real movement shifts the mask.
                velocity = moved.magnitude >= MinimumSpeed ? moved : Vector2.zero;
                lastCentre = result.centre;
                lastCentreAt = result.capturedAt;
            }
            missingMasks = 0;
            maskTime = result.capturedAt;
            view.Show(result.mask, result.width, result.height, result.chroma);
            Status = $"손 가림 · {cost}";
        }

        void ClearMask(string reason, double now)
        {
            if (view.Visible)
            {
                DeviceLog.Detail($"[HandMask] hide={reason} ageMs={(now - maskTime) * 1000:F0} misses={missingMasks}");
                view.Hide();
            }
            maskTime = double.NegativeInfinity;
            missingMasks = 0;
            velocity = Vector2.zero;
            lastCentreAt = double.NaN;
        }

        void Trace(Result result, double now, bool emitted)
        {
            double interval = (result.capturedAt - traceCapturedAt) * 1000;
            traceCapturedAt = result.capturedAt;
            traceSampleAt = now;
            traceHasHand = result.hand && result.points?.Length == tracePoints.Length;
            if (traceHasHand)
                Array.Copy(result.points, tracePoints, tracePoints.Length);
            string source = gestures.UsedLandmarks ? "관절" : "모델",
                sign = app.Text.battle.Sign(LastSign);
            traceLabel = result.hand
                ? $"{result.category ?? "None"} {result.confidence:F2} · {source} {sign} · {gestures.Decision}"
                : "손 미검출";
            if (!emitted && now < nextTraceLog)
                return;
            nextTraceLog = now + .5;
            traceLine.Clear().Append("[HandTrace] ").Append(traceLabel);
            traceLine.AppendFormat(
                CultureInfo.InvariantCulture,
                " threshold={0:F2} jointsPose={1} intervalMs={2:F0} ageMs={3:F0} size={4}x{5}",
                gestures.MinimumConfidence,
                result.pose.Sign,
                interval,
                (now - result.capturedAt) * 1000,
                result.width,
                result.height
            );
            traceLine.Append(
                $" fingers(index,middle,ring,little)={result.pose.Index},{result.pose.Middle},{result.pose.Ring},{result.pose.Little}"
            );
            if (traceHasHand)
            {
                traceLine.Append(" joints(x,y)");
                for (int i = 0; i < tracePoints.Length; i++)
                    traceLine.AppendFormat(
                        CultureInfo.InvariantCulture,
                        " {0}=({1:F2},{2:F2})",
                        i,
                        tracePoints[i].x,
                        tracePoints[i].y
                    );
            }
            Debug.Log(traceLine.ToString());
        }

        void OnFrame(ARCameraFrameEventArgs args)
        {
            try
            {
                Capture(args);
            }
            catch (Exception e)
            {
                Fail("손 영상 처리 오류", e, replaceWorker: false);
            }
        }

        internal void Fail(string reason, Exception error, bool replaceWorker)
        {
            if (error != null)
                Debug.LogError("[HandForeground] " + reason + ": " + error);
            else
                Debug.LogWarning("[HandForeground] " + reason + ": no result within " + WorkerTimeoutSeconds + " s");
            failures++;
            Invalidate();
            if (replaceWorker)
                ReplaceWorker();
            if (stopped)
                return; // the abandoned-worker limit was reached while replacing
            double wait = Cooldown(failures);
            retryAt = Time.realtimeSinceStartupAsDouble + wait;
            Status = $"{reason} · {wait:F0}초 후 재시도 ({failures}번째)";
        }

        // A stuck or faulted detector is abandoned: its task cannot be cancelled, so it disposes itself when it
        // eventually returns. New frames go to a fresh worker with its own detector instance.
        void ReplaceWorker()
        {
            var old = worker;
            var stale = pending;
            pending = null;
            worker = null;
            RetireWorker(old, stale);
            if (Volatile.Read(ref abandonedWorkers) >= MaximumAbandonedWorkers)
            {
                // Every outstanding worker still holds a running task, its input buffer or native detector state.
                stopped = true;
                Invalidate();
                Status = "손 인식 중단 · 해제되지 않은 작업 누적";
                return;
            }
            worker = modelBytes != null ? new Worker(modelBytes) : null;
        }

        /// <summary>
        /// Retires a worker. A still-running task is counted as outstanding until its continuation disposes the
        /// worker successfully; a completed task's worker is disposed now. On either path a failed dispose means the
        /// native resources are still alive, so the worker stays (or becomes) counted instead of vanishing silently.
        /// </summary>
        internal void RetireWorker(IDisposable old, Task stale)
        {
            if (stale != null && !stale.IsCompleted)
            {
                Interlocked.Increment(ref abandonedWorkers);
                _ = stale.ContinueWith(
                    t =>
                    {
                        _ = t.Exception;
                        if (TryDispose(old))
                            Interlocked.Decrement(ref abandonedWorkers);
                    },
                    TaskScheduler.Default
                );
            }
            else if (!TryDispose(old))
                Interlocked.Increment(ref abandonedWorkers);
        }

        static bool TryDispose(IDisposable worker)
        {
            try
            {
                worker?.Dispose();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[HandForeground] worker dispose failed; its resources stay counted: " + e);
                return false;
            }
        }

        void Capture(ARCameraFrameEventArgs args)
        {
            if (!CanProcess || pending != null || masking != null || !args.displayMatrix.HasValue)
                return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (now < nextFrame)
                return;
            nextFrame = now + Mathf.Max(.033f, FrameInterval);
            if (!mapping.Update(session, manager, app.arInput.playerCamera))
            {
                Status = "손 영상 좌표 대기";
                return;
            }
            var activeWorker = worker;
            if (activeWorker == null)
                return;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            if (!manager.TryAcquireLatestCpuImage(out var image))
                return;
            using (image)
            {
                if (args.timestampNs.HasValue && Math.Abs(args.timestampNs.Value * 1e-9 - image.timestamp) > .1)
                    return;
                long timestamp = (long)(image.timestamp * 1000);
                if (timestamp <= lastTimestamp)
                    return;
                lastTimestamp = timestamp;
                int longEdge = Mathf.Clamp(app.settings.handImageLongEdge, 128, 640);
                float aspect = Screen.width / (float)Mathf.Max(1, Screen.height);
                int width = aspect <= 1 ? Mathf.Max(32, Mathf.RoundToInt(longEdge * aspect)) : longEdge;
                int height = aspect <= 1 ? longEdge : Mathf.Max(32, Mathf.RoundToInt(longEdge / aspect));
                // The camera's picture is asked for no larger than the upright one needs (one and a half times its
                // long edge): converting it is main-thread work, and the sampling below takes one pixel for one.
                int sourceWidth = Mathf.Min(image.width, Mathf.Max(160, longEdge * 3 / 2));
                int sourceHeight = Mathf.RoundToInt(sourceWidth * image.height / (float)image.width);
                var conversion = new XRCpuImage.ConversionParams
                {
                    inputRect = new RectInt(0, 0, image.width, image.height),
                    outputDimensions = new Vector2Int(sourceWidth, sourceHeight),
                    outputFormat = TextureFormat.RGB24,
                    transformation = XRCpuImage.Transformation.None,
                };
                using var source = new NativeArray<byte>(image.GetConvertedDataSize(conversion), Allocator.TempJob);
                image.Convert(conversion, source);
                // A separate, upright viewport snapshot: MediaPipe needs top-down pixels.
                // This uses the same calibrated ARCore coordinate conversion as floor input, but a separate instance/buffer.
                var display = args.displayMatrix.Value;
                var origin = mapping.CameraUv(DepthObjectDetector.ImageUv(display, Vector2.zero));
                var right = mapping.CameraUv(DepthObjectDetector.ImageUv(display, Vector2.right)) - origin;
                var up = mapping.CameraUv(DepthObjectDetector.ImageUv(display, Vector2.up)) - origin;
                // One picture buffer for every frame: the last frame's mask was built before this one is taken (pending is null here).
                if (!frame.IsCreated || frame.Length != width * height * 3)
                {
                    if (frame.IsCreated)
                        frame.Dispose();
                    frame = new NativeArray<byte>(
                        width * height * 3,
                        Allocator.Persistent,
                        NativeArrayOptions.UninitializedMemory
                    );
                }
                new HandResampleJob
                {
                    Source = source,
                    SourceWidth = sourceWidth,
                    SourceHeight = sourceHeight,
                    Width = width,
                    Height = height,
                    Origin = new float2(origin.x, origin.y),
                    Right = new float2(right.x, right.y),
                    Up = new float2(up.x, up.y),
                    Output = frame,
                }.Run();
                frameWidth = width;
                frameHeight = height;
                frameMask = app.settings.handForeground;
                frameForearm = app.settings.handForearm;
                activeWorker.Load(frame);
                int revision = generation,
                    gestureRevision = gestureGeneration;
                double prepare = watch.Elapsed.TotalMilliseconds;
                pendingSince = now;
                pending = Task.Run(() =>
                    activeWorker.Process(width, height, timestamp, now, revision, gestureRevision, prepare)
                );
            }
        }

        /// <param name="reuse">A buffer of an earlier call to fill again when it has the right size; otherwise a new one is made.</param>
        public static byte[] Resample(
            NativeArray<byte> source,
            int sw,
            int sh,
            int width,
            int height,
            Vector2 origin,
            Vector2 right,
            Vector2 up,
            byte[] reuse = null
        )
        {
            if (sw < 1 || sh < 1 || width < 1 || height < 1 || source.Length != sw * sh * 3)
                throw new ArgumentException("Invalid RGB image size.");
            var rgb = reuse != null && reuse.Length == width * height * 3 ? reuse : new byte[width * height * 3];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                var uv = origin + right * ((x + .5f) / width) + up * (1 - (y + .5f) / height);
                int sx = Mathf.Clamp((int)(uv.x * sw), 0, sw - 1),
                    sy = Mathf.Clamp((int)(uv.y * sh), 0, sh - 1);
                int from = (sy * sw + sx) * 3,
                    to = (y * width + x) * 3;
                rgb[to] = source[from];
                rgb[to + 1] = source[from + 1];
                rgb[to + 2] = source[from + 2];
            }
            return rgb;
        }

        internal void Invalidate()
        {
            generation++;
            maskTime = signTime = double.NegativeInfinity;
            view?.Hide();
            ResetGestureInput();
            missingMasks = 0;
            velocity = Vector2.zero;
            lastCentreAt = double.NaN;
            lastHandAt = double.NegativeInfinity;
        }

        void OnApplicationPause(bool value)
        {
            paused = value;
            Invalidate();
        }

        void OnDisable()
        {
            Invalidate();
        }

        void OnDestroy()
        {
            // Same retirement rules as a replacement: a failed dispose is logged, never thrown, and the mask object
            // is destroyed regardless. A still-running task disposes its worker when it returns.
            try
            {
                if (manager)
                    manager.frameReceived -= OnFrame;
                var ownedWorker = worker;
                var stale = pending;
                worker = null;
                pending = null;
                RetireWorker(ownedWorker, stale);
            }
            finally
            {
                if (view)
                    Destroy(view.gameObject);
                // This component's own arrays: no task reads them (a worker has its own copy of the picture), and the mask's job is waited for.
                maskHandle.Complete();
                masking = null;
                if (frame.IsCreated)
                    frame.Dispose();
                maskBuffers.Dispose();
            }
        }
    }
}
