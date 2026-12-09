using System;
using ArHunt.Core;
using Mediapipe;
using Mediapipe.Tasks.Core;
using Mediapipe.Tasks.Vision.Core;
using Mediapipe.Tasks.Vision.GestureRecognizer;
using Unity.Collections;
using UnityEngine;

namespace ArHunt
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
            if (model == null || model.Length == 0)
                throw new ArgumentException("Gesture model is required", nameof(model));
            recognizer = GestureRecognizer.CreateFromOptions(
                new GestureRecognizerOptions(
                    new BaseOptions(BaseOptions.Delegate.CPU, modelAssetBuffer: model),
                    runningMode: RunningMode.VIDEO,
                    numHands: 1
                )
            );
        }

        public GestureRecognizerResult Recognize(
            NativeArray<byte> pixels,
            int width,
            int height,
            int channels,
            long timestampMilliseconds,
            int rotationDegrees = 0
        )
        {
            if (recognizer == null)
                throw new ObjectDisposedException(nameof(MediaPipeGestureDetector));
            if (
                width <= 0
                || height <= 0
                || (channels != 3 && channels != 4)
                || !pixels.IsCreated
                || pixels.Length != (long)width * height * channels
            )
                throw new ArgumentException("Expected tightly packed RGB24 or RGBA32 pixels");
            if (timestampMilliseconds < 0 || timestampMilliseconds <= lastTimestamp)
                throw new ArgumentException("Frame timestamps must increase strictly", nameof(timestampMilliseconds));
            if (rotationDegrees % 90 != 0)
                throw new ArgumentException("Rotation must be a multiple of 90", nameof(rotationDegrees));
            using var image = new Image(
                channels == 3 ? ImageFormat.Types.Format.Srgb : ImageFormat.Types.Format.Srgba,
                width,
                height,
                width * channels,
                pixels
            );
            lastTimestamp = timestampMilliseconds;
            return recognizer.RecognizeForVideo(
                image,
                timestampMilliseconds,
                new ImageProcessingOptions(rotationDegrees: rotationDegrees)
            );
        }

        public void Dispose()
        {
            ((IDisposable)recognizer)?.Dispose();
            recognizer = null;
        }

        /// <summary>
        /// The sign the hand's joints make (HandPoseClassifier): from the world landmarks, which have one scale on
        /// all three axes even on a tall portrait picture, and for a flat open hand from the picture itself.
        /// </summary>
        public static HandSign LandmarkSign(GestureRecognizerResult result, int width, int height) =>
            ReadPose(result, width, height, new Vector3[21], new Vector2[21]).Sign;

        internal static HandPoseReading ReadPose(
            GestureRecognizerResult result,
            int width,
            int height,
            Vector3[] worldBuffer,
            Vector2[] imageBuffer
        )
        {
            Vector3[] world = null;
            Vector2[] image = null;
            if (result.handWorldLandmarks != null && result.handWorldLandmarks.Count > 0)
            {
                var joints = result.handWorldLandmarks[0].landmarks;
                if (joints != null && joints.Count == 21)
                {
                    world = worldBuffer;
                    for (int i = 0; i < 21; i++)
                        world[i] = new Vector3(joints[i].x, joints[i].y, joints[i].z);
                }
            }
            if (result.handLandmarks != null && result.handLandmarks.Count > 0)
            {
                var joints = result.handLandmarks[0].landmarks;
                if (joints != null && joints.Count == 21)
                {
                    image = imageBuffer;
                    for (int i = 0; i < 21; i++)
                        image[i] = new Vector2(joints[i].x * width, joints[i].y * height);
                }
            }
            return HandPoseClassifier.Read(world, image);
        }
    }
}
