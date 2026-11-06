using System;
using System.Threading.Tasks;
using MoleHunt.Prototype.Core;
using Unity.Collections;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace MoleHunt.Prototype
{
    /// <summary>
    /// One bounded CPU job consumes a private snapshot of the AR camera. No second camera, no floor state.
    /// The recognizer and mask generator run serially off the Unity main thread. Rendering uses live camera color.
    /// </summary>
    public sealed class ArHandForeground : MonoBehaviour
    {
        public string Status { get; private set; } = "손 가림 준비";
        public HandSign LastSign { get; private set; }
        public event Action<HandSign> GestureRecognized;
        public double ProcessingMilliseconds { get; private set; }
        public bool HasMask => view && view.Visible;
        public void ResetGestureInput()
        {
            gestureGeneration++;
            gestures?.Reset();
            LastSign = HandSign.None;
        }
        readonly ArCameraImageMapping mapping = new ArCameraImageMapping();
        HandGestureInput gestures;
        PrototypeBootstrap app;
        ARCameraManager manager;
        ARSession session;
        HandForegroundView view;
        Worker worker;
        Task<Result> pending;
        bool paused, stopped;
        int generation, gestureGeneration, screenWidth, screenHeight;
        double nextFrame, maskTime = double.NegativeInfinity;
        long lastTimestamp = -1;

        sealed class Result
        {
            public byte[] mask; public int width, height, generation, gestureGeneration;
            public double capturedAt, milliseconds;
            public string category; public float confidence;
        }
        sealed class Worker : IDisposable
        {
            readonly byte[] model;
            MediaPipeGestureDetector detector;
            readonly HandForegroundMask segmentation = new HandForegroundMask();
            public Worker(byte[] bytes) { model = bytes; }
            public Result Process(byte[] rgb, int width, int height, long timestamp, double time, int generation, int gestureGeneration, bool makeMask)
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                detector ??= new MediaPipeGestureDetector(model);
                using var input = new NativeArray<byte>(rgb, Allocator.Persistent);
                var output = detector.Recognize(input, width, height, 3, timestamp);
                var result = new Result { width = width, height = height, capturedAt = time, generation = generation, gestureGeneration = gestureGeneration };
                if (output.handLandmarks != null && output.handLandmarks.Count > 0)
                {
                    var hand = output.handLandmarks[0].landmarks;
                    var points = new Vector2[hand.Count];
                    for (int i = 0; i < points.Length; i++) points[i] = new Vector2(hand[i].x, hand[i].y);
                    if(makeMask) result.mask = segmentation.Build(rgb, width, height, points);
                    if (output.gestures != null && output.gestures.Count > 0 && output.gestures[0].categories.Count > 0)
                    {
                        var category = output.gestures[0].categories[0];
                        result.category = category.categoryName; result.confidence = category.score;
                    }
                }
                result.milliseconds = watch.Elapsed.TotalMilliseconds;
                return result;
            }
            public void Dispose() { detector?.Dispose(); detector = null; }
        }

        public void Initialize(PrototypeBootstrap owner)
        {
            app = owner;
            gestures=app.settings.handRecognition ? app.settings.handRecognition.CreateInput() : throw new InvalidOperationException("Hand Recognition 설정이 필요합니다.");
            if (app.Desktop) { enabled = false; Status = "손 가림 비활성"; return; }
            // Current game and CPU image mapping are Android-only. Do not silently use a wrong iOS transform.
            if (Application.platform != RuntimePlatform.Android) { enabled = false; Status = "현재 Android 전용"; return; }
            manager = app.arInput.playerCamera.GetComponent<ARCameraManager>();
            session = app.arSession.GetComponent<ARSession>();
            var model = Resources.Load<TextAsset>(MediaPipeGestureDetector.ModelResource);
            if (!manager || !session || !model) { enabled = false; Status = "손 인식 모델/AR 카메라 없음"; return; }
            worker = new Worker(model.bytes);
            // Hand depth is written AFTER the camera background and BEFORE virtual objects.
            manager.requestedBackgroundRenderingMode = CameraBackgroundRenderingMode.BeforeOpaques;
            view = new GameObject("Hand foreground (isolated mask)").AddComponent<HandForegroundView>();
            view.Initialize(app.arInput.playerCamera);
            manager.frameReceived += OnFrame;
            Status = "손 영상 대기";
        }

        bool CanProcess => app && !paused && !stopped && isActiveAndEnabled
            && !app.Opening && ARSession.state == ARSessionState.SessionTracking;

        void Update()
        {
            if (!manager) return;
            if (screenWidth != Screen.width || screenHeight != Screen.height)
            { screenWidth = Screen.width; screenHeight = Screen.height; Invalidate(); }
            if (!CanProcess) { Invalidate(); return; }
            if(!app.settings.handForeground) view.Hide();
            if (pending != null && pending.IsCompleted)
            {
                var completed = pending; pending = null;
                try
                {
                    Consume(completed.GetAwaiter().GetResult(), Time.realtimeSinceStartupAsDouble, app.settings.handMaskMaximumAge);
                }
                catch (Exception e)
                {
                    stopped = true; Invalidate(); Status = "손 인식 오류";
                    Debug.LogError("[HandForeground] " + e);
                }
            }
            if (!Fresh(maskTime, Time.realtimeSinceStartupAsDouble, app.settings.handMaskMaximumAge))
            { view.Hide(); LastSign = HandSign.None; }
        }

        public static bool Fresh(double captured, double now, double maximumAge) =>
            !double.IsNaN(captured) && !double.IsNaN(now) && now >= captured && now - captured <= maximumAge;

        void Consume(Result result, double now, double maximumAge)
        {
            ProcessingMilliseconds = result.milliseconds;
            if (result.generation != generation) return;
            if (!Fresh(result.capturedAt, now, maximumAge))
            { Invalidate(); Status = "손 결과 지연 · 다음 영상 대기"; return; }

            // A combo reset invalidates gesture history, never a valid camera mask.
            // Render before notifying listeners, which may reset input or invalidate the camera.
            maskTime = result.mask == null ? double.NegativeInfinity : result.capturedAt;
            if(!app.settings.handForeground) { view.Hide(); Status = "손동작 인식 · 가림 표시 꺼짐"; }
            else if (result.mask == null) { view.Hide(); Status = "손 없음"; }
            else { view.Show(result.mask, result.width, result.height); Status = $"손 가림 · {result.milliseconds:F0}ms"; }
            if (result.gestureGeneration != gestureGeneration) return;
            LastSign = HandGestureInput.Map(result.category);
            var sign = gestures.Observe(result.category, result.confidence, result.capturedAt);
            if (sign != HandSign.None) GestureRecognized?.Invoke(sign);
        }

        void OnFrame(ARCameraFrameEventArgs args)
        {
            try { Capture(args); }
            catch (Exception e)
            {
                stopped = true; Invalidate(); Status = "손 영상 처리 오류";
                Debug.LogError("[HandForeground] " + e);
            }
        }

        void Capture(ARCameraFrameEventArgs args)
        {
            if (!CanProcess || pending != null || !args.displayMatrix.HasValue) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (now < nextFrame) return;
            nextFrame = now + Mathf.Max(.033f, app.settings.handFrameInterval);
            if (!mapping.Update(session, manager, app.arInput.playerCamera)) { Status = "손 영상 좌표 대기"; return; }
            if (!manager.TryAcquireLatestCpuImage(out var image)) return;
            using (image)
            {
                if (args.timestampNs.HasValue && Math.Abs(args.timestampNs.Value * 1e-9 - image.timestamp) > .1) return;
                long timestamp = (long)(image.timestamp * 1000);
                if (timestamp <= lastTimestamp) return;
                lastTimestamp = timestamp;
                int longEdge = Mathf.Clamp(app.settings.handImageLongEdge, 128, 640);
                float aspect = Screen.width / (float)Mathf.Max(1, Screen.height);
                int width = aspect <= 1 ? Mathf.Max(32, Mathf.RoundToInt(longEdge * aspect)) : longEdge;
                int height = aspect <= 1 ? longEdge : Mathf.Max(32, Mathf.RoundToInt(longEdge / aspect));
                int sourceWidth = Mathf.Min(640, image.width);
                int sourceHeight = Mathf.RoundToInt(sourceWidth * image.height / (float)image.width);
                var conversion = new XRCpuImage.ConversionParams {
                    inputRect = new RectInt(0,0,image.width,image.height), outputDimensions = new Vector2Int(sourceWidth,sourceHeight),
                    outputFormat = TextureFormat.RGB24, transformation = XRCpuImage.Transformation.None };
                using var source = new NativeArray<byte>(image.GetConvertedDataSize(conversion), Allocator.Temp);
                image.Convert(conversion, source);
                // A separate, upright viewport snapshot: MediaPipe needs top-down pixels.
                // This uses the same calibrated ARCore coordinate conversion as floor input, but a separate instance/buffer.
                var display = args.displayMatrix.Value;
                var origin = mapping.CameraUv(DepthObjectDetector.ImageUv(display, Vector2.zero));
                var right = mapping.CameraUv(DepthObjectDetector.ImageUv(display, Vector2.right)) - origin;
                var up = mapping.CameraUv(DepthObjectDetector.ImageUv(display, Vector2.up)) - origin;
                byte[] rgb = Resample(source, sourceWidth, sourceHeight, width, height, origin, right, up);
                var activeWorker = worker; int revision = generation, gestureRevision = gestureGeneration;
                bool makeMask=app.settings.handForeground;
                pending = Task.Run(() => activeWorker.Process(rgb, width, height, timestamp, now, revision, gestureRevision, makeMask));
            }
        }

        public static byte[] Resample(NativeArray<byte> source, int sw, int sh, int width, int height, Vector2 origin, Vector2 right, Vector2 up)
        {
            if (sw < 1 || sh < 1 || width < 1 || height < 1 || source.Length != sw * sh * 3) throw new ArgumentException("Invalid RGB image size.");
            var rgb = new byte[width * height * 3];
            for (int y = 0; y < height; y++) for (int x = 0; x < width; x++)
            {
                var uv = origin + right * ((x + .5f) / width) + up * (1 - (y + .5f) / height);
                int sx = Mathf.Clamp((int)(uv.x * sw), 0, sw - 1), sy = Mathf.Clamp((int)(uv.y * sh), 0, sh - 1);
                int from = (sy * sw + sx) * 3, to = (y * width + x) * 3;
                rgb[to] = source[from]; rgb[to+1] = source[from+1]; rgb[to+2] = source[from+2];
            }
            return rgb;
        }
        void Invalidate() { generation++; maskTime = double.NegativeInfinity; view?.Hide(); ResetGestureInput(); }
        void OnApplicationPause(bool value) { paused = value; Invalidate(); }
        void OnDisable() { Invalidate(); }
        void OnDestroy()
        {
            if (manager) manager.frameReceived -= OnFrame;
            var ownedWorker = worker; worker = null;
            if (pending != null) _ = pending.ContinueWith(t => { _ = t.Exception; ownedWorker?.Dispose(); }, TaskScheduler.Default);
            else ownedWorker?.Dispose();
            if (view) Destroy(view.gameObject);
        }
    }
}
