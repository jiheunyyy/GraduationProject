using System.Collections.Generic;
using ArHunt.Core;
using Unity.Collections;
using UnityEngine;

namespace ArHunt
{
    /// <summary>Frame colour statistics and independent-cell evidence, with no camera, HUD or anchor dependency.</summary>
    public sealed class FloorObservationProcessor
    {
        readonly Dictionary<Vector2Int, Evidence> evidence = new Dictionary<Vector2Int, Evidence>();
        readonly HashSet<Vector2Int> frameCells = new HashSet<Vector2Int>();

        struct Evidence
        {
            public int count;
            public double time;
        }

        public readonly BrightnessTracker Brightness = new BrightnessTracker();
        public readonly GrayWorldBalance GrayWorld = new GrayWorldBalance();
        public Vector3 FrameMeans { get; private set; }
        double darkSince = double.NegativeInfinity;
        public string DarkWarning { get; private set; }
        public int UniqueCells => frameCells.Count;

        public void ClearEvidence()
        {
            evidence.Clear();
            frameCells.Clear();
        }

        public void BeginFrame() => frameCells.Clear();

        public bool Admit(Vector2Int key, double now, int requiredFrames)
        {
            if (!frameCells.Add(key))
                return false;
            evidence.TryGetValue(key, out var e);
            e.count = now - e.time <= 1 ? e.count + 1 : 1;
            e.time = now;
            evidence[key] = e;
            return e.count >= Mathf.Max(1, requiredFrames);
        }

        public void Reset(GameSettings s)
        {
            ClearEvidence();
            Brightness.DarkEnter = s.brightnessDarkEnter;
            Brightness.DarkExit = s.brightnessDarkExit;
            Brightness.BrightEnter = s.brightnessBrightEnter;
            Brightness.BrightExit = s.brightnessBrightExit;
            Brightness.Reset();
            GrayWorld.MinimumGain = s.grayWorldGainMin;
            GrayWorld.MaximumGain = s.grayWorldGainMax;
            GrayWorld.UpdateRate = s.grayWorldUpdateRate;
            GrayWorld.Reset();
            darkSince = double.NegativeInfinity;
            DarkWarning = null;
        }

        public void AnalyzeFrame(
            NativeArray<byte> data,
            int width,
            int height,
            bool grayWorld,
            double now,
            GameSettings settings
        )
        {
            // Frame brightness and channel means over the same downsampled buffer (every 2nd pixel each way).
            double sumR = 0,
                sumG = 0,
                sumB = 0;
            int samples = 0,
                referenceCount = 0;
            Vector3 referenceSum = Vector3.zero;
            for (int y = 0; y < height; y += 2)
            for (int x = 0; x < width; x += 2)
            {
                int index = (y * width + x) * 3;
                sumR += data[index];
                sumG += data[index + 1];
                sumB += data[index + 2];
                samples++;
                if (!grayWorld)
                    continue;
                var pixel = Pixel(data, width, x, y);
                if (GrayWorldBalance.IsReference(pixel))
                {
                    referenceSum += new Vector3(pixel.r, pixel.g, pixel.b);
                    referenceCount++;
                }
            }
            if (samples > 0)
            {
                FrameMeans = new Vector3(
                    (float)(sumR / samples / 255),
                    (float)(sumG / samples / 255),
                    (float)(sumB / samples / 255)
                );
                Brightness.Update(FloorColorAnalysis.Luminance(new Color(FrameMeans.x, FrameMeans.y, FrameMeans.z)));
                if (grayWorld)
                    GrayWorld.UpdateReferences(referenceSum, referenceCount, samples);
            }
            if (Brightness.Level == FloorBrightness.Dark)
            {
                if (double.IsNegativeInfinity(darkSince))
                    darkSince = now;
            }
            else
                darkSince = double.NegativeInfinity;
            DarkWarning =
                !double.IsNegativeInfinity(darkSince) && now - darkSince >= settings.darkWarningSeconds
                    ? "주변이 어두워 바닥 색을 읽기 어려워요"
                    : null;
        }

        public static Color Sample(NativeArray<byte> data, int width, int x, int y, out float spread)
        {
            Color color = Pixel(data, width, x, y);
            spread = 0;
            for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                var p = Pixel(data, width, x + i, y + j);
                spread = Mathf.Max(
                    spread,
                    Mathf.Abs(p.r - color.r),
                    Mathf.Abs(p.g - color.g),
                    Mathf.Abs(p.b - color.b)
                );
            }
            return color;
        }

        public static Color Pixel(NativeArray<byte> data, int width, int x, int y)
        {
            int index = (y * width + x) * 3;
            return new Color(data[index] / 255f, data[index + 1] / 255f, data[index + 2] / 255f);
        }
    }
}
