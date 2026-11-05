using System;
using Mediapipe;
using Mediapipe.Tasks.Core;
using Mediapipe.Tasks.Vision.Core;
using Mediapipe.Tasks.Vision.GestureRecognizer;
using Unity.Collections;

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
    }
}
