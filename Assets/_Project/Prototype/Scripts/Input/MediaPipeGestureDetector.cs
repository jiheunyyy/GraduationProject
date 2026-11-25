using System;
using Mediapipe;
using Mediapipe.Tasks.Core;
using Mediapipe.Tasks.Vision.Core;
using Mediapipe.Tasks.Vision.GestureRecognizer;
using MoleHunt.Prototype.Core;
using Unity.Collections;
using UnityEngine;

namespace MoleHunt.Prototype
{
    /// <summary>
    /// Shared Android/iOS/desktop CPU recognizer. Accepts AR camera pixels; never opens a second camera.
    /// Calls are synchronous and must be serialized. Keep the input alive until Recognize returns.
    /// The AR frame adapter must supply upright RGB/RGBA pixels or a clockwise rotation in multiples of 90.
    /// </summary>
    public sealed class MediaPipeGestureDetector : IDisposable
    {
        public const string ModelResource = "HandTracking/gesture_recognizer";
        GestureRecognizer recognizer;
        long lastTimestamp = -1;

        public MediaPipeGestureDetector(byte[] model)
        {
            if (model == null || model.Length == 0) throw new ArgumentException("Gesture model is required", nameof(model));
            recognizer = GestureRecognizer.CreateFromOptions(new GestureRecognizerOptions(
                new BaseOptions(BaseOptions.Delegate.CPU, modelAssetBuffer: model),
                runningMode: RunningMode.VIDEO, numHands: 1));
        }

        public GestureRecognizerResult Recognize(NativeArray<byte> pixels, int width, int height,
            int channels, long timestampMilliseconds, int rotationDegrees = 0)
        {
            if (recognizer == null) throw new ObjectDisposedException(nameof(MediaPipeGestureDetector));
            if (width <= 0 || height <= 0 || (channels != 3 && channels != 4) || !pixels.IsCreated
                || pixels.Length != (long)width * height * channels) throw new ArgumentException("Expected tightly packed RGB24 or RGBA32 pixels");
            if (timestampMilliseconds < 0 || timestampMilliseconds <= lastTimestamp)
                throw new ArgumentException("Frame timestamps must increase strictly", nameof(timestampMilliseconds));
            if (rotationDegrees % 90 != 0) throw new ArgumentException("Rotation must be a multiple of 90", nameof(rotationDegrees));
            using var image = new Image(channels == 3 ? ImageFormat.Types.Format.Srgb : ImageFormat.Types.Format.Srgba,
                width, height, width * channels, pixels);
            lastTimestamp = timestampMilliseconds;
            return recognizer.RecognizeForVideo(image, timestampMilliseconds,
                new ImageProcessingOptions(rotationDegrees: rotationDegrees));
        }

        public void Dispose() { ((IDisposable)recognizer)?.Dispose(); recognizer = null; }

        // World landmarks have the same scale on all three axes, even on a tall portrait display.
        public static HandSign LandmarkSign(GestureRecognizerResult result, int width, int height)
        {
            if (result.handWorldLandmarks == null || result.handWorldLandmarks.Count == 0) return HandSign.None;
            var joints = result.handWorldLandmarks[0].landmarks;
            if (joints == null || joints.Count != 21) return HandSign.None;
            Vector3 Point(int index)
            {
                var p = joints[index];
                return new Vector3(p.x, p.y, p.z);
            }
            int Finger(int baseIndex)
            {
                var wrist = Point(0);
                var knuckle = Point(baseIndex);
                var middle = Point(baseIndex + 1);
                var tip = Point(baseIndex + 3);
                var first = middle - knuckle;
                var end = tip - middle;
                if (first.sqrMagnitude < .000001f || end.sqrMagnitude < .000001f) return 0;
                float straight = Vector3.Dot(first.normalized, end.normalized);
                float reach = Vector3.Distance(tip, wrist) - Vector3.Distance(middle, wrist);
                if (straight > .78f && reach > first.magnitude * .35f) return 1;
                if (straight < .35f && reach < first.magnitude * .2f) return -1;
                return 0;
            }
            int index = Finger(5), middle = Finger(9), ring = Finger(13), little = Finger(17);
            if (index == 1 && middle == 1 && ring == 1 && little == 1) return HandSign.Paper;
            if (index == 1 && middle == 1 && ring == -1 && little == -1) return HandSign.Scissors;
            if (index == -1 && middle == -1 && ring == -1 && little == -1
                && Vector3.Distance(Point(4), Point(5)) < Vector3.Distance(Point(0), Point(9)) * .8f
                && Vector3.Distance(Point(4), Point(17)) < Vector3.Distance(Point(5), Point(17)) * 1.35f)
                return HandSign.Rock;

            // For a hand facing the camera the image can show four straight fingers clearly
            // even when the single-camera estimate of knuckle depth is poor.
            if (result.handLandmarks == null || result.handLandmarks.Count == 0) return HandSign.None;
            var image = result.handLandmarks[0].landmarks;
            if (image == null || image.Count != 21) return HandSign.None;
            Vector2 Pixel(int i) => new Vector2(image[i].x * width, image[i].y * height);
            for (int finger = 5; finger <= 17; finger += 4)
            {
                var proximal = Pixel(finger + 1) - Pixel(finger);
                var distal = Pixel(finger + 3) - Pixel(finger + 1);
                float reach = Vector2.Distance(Pixel(finger + 3), Pixel(0)) - Vector2.Distance(Pixel(finger + 1), Pixel(0));
                if (proximal.magnitude < 2 || distal.magnitude < 2 || Vector2.Dot(proximal.normalized, distal.normalized) < .8f
                    || reach < proximal.magnitude * .4f) return HandSign.None;
            }
            return HandSign.Paper;
        }
    }
}
