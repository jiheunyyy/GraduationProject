using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>
    /// Hand-only, frame-local segmentation. Input is top-down RGB; output has the same orientation.
    /// No floor classes, calibration, scene textures or shared color state are used or modified.
    /// Landmark-guided color sampling follows the approach of Sanchez-Brizuela et al. (2023);
    /// see StreamingAssets/ThirdPartyNotices/HandForeground.txt. This is a standalone C# implementation.
    /// One instance serves one caller at a time and keeps its buffers between frames: the array Build returns is
    /// its own and stays valid only until the next Build.
    /// </summary>
    public sealed class HandForegroundMask
    {
        static readonly int[] Palm = { 0, 1, 2, 5, 9, 13, 17 };
        static readonly int[] Bones =
        {
            0,
            1,
            1,
            2,
            2,
            3,
            3,
            4,
            0,
            5,
            5,
            6,
            6,
            7,
            7,
            8,
            5,
            9,
            9,
            10,
            10,
            11,
            11,
            12,
            9,
            13,
            13,
            14,
            14,
            15,
            15,
            16,
            13,
            17,
            0,
            17,
            17,
            18,
            18,
            19,
            19,
            20,
        };
        static readonly float[] LinearRgb = MakeLinearRgb();

        /// <summary>
        /// Follows the hand's colour past the wrist, away from the fingers. MediaPipe gives no point past the wrist,
        /// so the forearm is a band from the wrist, about as wide as the palm and ForearmLengths palm lengths long;
        /// as on the hand, only pixels of the hand's colour that are connected to the hand are taken.
        /// </summary>
        public bool Forearm = true;
        const float ForearmLengths = 3,
            ForearmRadius = .55f;

        // Reused between frames (a frame used to allocate about half a megabyte here).
        byte[] result;
        bool[] envelope,
            seed,
            accepted;
        int[] queue;
        readonly Vector2[] p = new Vector2[21];
        readonly List<float> chromaA = new List<float>(),
            chromaB = new List<float>();

        public byte[] Build(byte[] rgb, int width, int height, IReadOnlyList<Vector2> landmarks)
        {
            if (
                width < 1
                || height < 1
                || width > 2048
                || height > 2048
                || rgb == null
                || rgb.Length != width * height * 3
            )
                throw new ArgumentException("Expected top-down RGB24.");
            int size = width * height;
            if (result == null || result.Length != size)
            {
                result = new byte[size];
                envelope = new bool[size];
                seed = new bool[size];
                accepted = new bool[size];
                queue = new int[size];
            }
            else
            {
                Array.Clear(result, 0, size);
                Array.Clear(envelope, 0, size);
                Array.Clear(seed, 0, size);
                Array.Clear(accepted, 0, size);
            }
            chromaA.Clear();
            chromaB.Clear();
            if (landmarks == null || landmarks.Count != 21)
                return result;
            for (int i = 0; i < p.Length; i++)
            {
                var v = landmarks[i];
                if (
                    float.IsNaN(v.x)
                    || float.IsNaN(v.y)
                    || float.IsInfinity(v.x)
                    || float.IsInfinity(v.y)
                    || v.x < -.15f
                    || v.x > 1.15f
                    || v.y < -.15f
                    || v.y > 1.15f
                )
                    return result;
                p[i] = new Vector2(v.x * width, v.y * height);
            }
            float palmWidth = Vector2.Distance(p[5], p[17]);
            if (palmWidth < 5 || palmWidth > Mathf.Max(width, height) * .9f)
                return result;
            float seedRadius = Mathf.Max(.8f, palmWidth * .025f);
            float tipRadius = Mathf.Max(.8f, palmWidth * .05f);
            float tipRadiusSquared = tipRadius * tipRadius;
            float envelopeRadius = Mathf.Max(3, palmWidth * .22f);
            float seedRadiusSquared = seedRadius * seedRadius,
                envelopeRadiusSquared = envelopeRadius * envelopeRadius;
            float minX = width,
                minY = height,
                maxX = 0,
                maxY = 0;
            foreach (var v in p)
            {
                minX = Mathf.Min(minX, v.x);
                minY = Mathf.Min(minY, v.y);
                maxX = Mathf.Max(maxX, v.x);
                maxY = Mathf.Max(maxY, v.y);
            }
            // The forearm's band: from the wrist, straight on from the line of the middle finger's knuckle to the wrist.
            var back = p[0] - p[9];
            float palmLength = back.magnitude;
            bool arm = Forearm && palmLength > 1;
            var elbow = arm ? p[0] + back / palmLength * (palmLength * ForearmLengths) : p[0];
            float armRadius = palmWidth * ForearmRadius,
                armRadiusSquared = armRadius * armRadius,
                reach = envelopeRadius;
            if (arm)
            {
                minX = Mathf.Min(minX, elbow.x);
                minY = Mathf.Min(minY, elbow.y);
                maxX = Mathf.Max(maxX, elbow.x);
                maxY = Mathf.Max(maxY, elbow.y);
                reach = Mathf.Max(envelopeRadius, armRadius);
            }
            int x0 = Mathf.Clamp(Mathf.FloorToInt(minX - reach), 0, width - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt(minY - reach), 0, height - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt(maxX + reach), 0, width - 1);
            int y1 = Mathf.Clamp(Mathf.CeilToInt(maxY + reach), 0, height - 1);
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                int index = y * width + x;
                var q = new Vector2(x + .5f, y + .5f);
                float distance = float.PositiveInfinity;
                for (int b = 0; b < Bones.Length; b += 2)
                {
                    int end = Bones[b + 1];
                    float d = SegmentDistanceSquared(q, p[Bones[b]], p[end]);
                    distance = Mathf.Min(distance, d);
                    if (end % 4 == 0 && d <= tipRadiusSquared)
                        seed[index] = true;
                }
                envelope[index] =
                    distance <= envelopeRadiusSquared
                    || InPalm(q, p)
                    || arm && SegmentDistanceSquared(q, p[0], elbow) <= armRadiusSquared;
                if (distance > seedRadiusSquared)
                    continue;
                seed[index] = true;
                Chroma(rgb, index * 3, out float a, out float c);
                chromaA.Add(a);
                chromaB.Add(c);
            }
            if (chromaA.Count < 12)
                return result;
            chromaA.Sort();
            chromaB.Sort();
            // Broad luminance tolerance; frame-local chroma adapts to the detected hand rather than a fixed skin tone.
            int lo = chromaA.Count / 4,
                hi = chromaA.Count * 3 / 4;
            float a0 = chromaA[lo] - 7,
                a1 = chromaA[hi] + 7;
            float b0 = chromaB[lo] - 7,
                b1 = chromaB[hi] + 7;
            int head = 0,
                tail = 0;
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                int index = y * width + x;
                if (!envelope[index])
                    continue;
                Chroma(rgb, index * 3, out float a, out float b);
                accepted[index] = seed[index] || a >= a0 && a <= a1 && b >= b0 && b <= b1;
                if (seed[index])
                {
                    result[index] = 255;
                    queue[tail++] = index;
                }
            }
            // Keep only candidate pixels connected to the observed hand skeleton.
            while (head < tail)
            {
                int i = queue[head++],
                    x = i % width,
                    y = i / width;
                if (x > 0)
                    Visit(i - 1);
                if (x + 1 < width)
                    Visit(i + 1);
                if (y > 0)
                    Visit(i - width);
                if (y + 1 < height)
                    Visit(i + width);
            }
            return result;

            void Visit(int i)
            {
                if (accepted[i] && result[i] == 0)
                {
                    result[i] = 255;
                    queue[tail++] = i;
                }
            }
        }

        static float SegmentDistanceSquared(Vector2 q, Vector2 a, Vector2 b)
        {
            var d = b - a;
            float t = d.sqrMagnitude < .001f ? 0 : Mathf.Clamp01(Vector2.Dot(q - a, d) / d.sqrMagnitude);
            return (q - a - t * d).sqrMagnitude;
        }

        static bool InPalm(Vector2 q, Vector2[] p)
        {
            bool inside = false;
            for (int i = 0, j = Palm.Length - 1; i < Palm.Length; j = i++)
            {
                var a = p[Palm[i]];
                var b = p[Palm[j]];
                if ((a.y > q.y) != (b.y > q.y) && q.x < (b.x - a.x) * (q.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
        }

        static float[] MakeLinearRgb()
        {
            var table = new float[256];
            for (int i = 0; i < table.Length; i++)
            {
                float v = i / 255f;
                table[i] = v <= .04045f ? v / 12.92f : (float)Math.Pow((v + .055f) / 1.055f, 2.4);
            }
            return table;
        }

        static float Lab(float v) => v > .008856f ? (float)Math.Pow(v, 1.0 / 3) : 7.787f * v + 16f / 116;

        static void Chroma(byte[] rgb, int i, out float a, out float b)
        {
            float r = LinearRgb[rgb[i]],
                g = LinearRgb[rgb[i + 1]],
                blue = LinearRgb[rgb[i + 2]];
            float x = Lab((.4124564f * r + .3575761f * g + .1804375f * blue) / .95047f);
            float y = Lab(.2126729f * r + .7151522f * g + .072175f * blue);
            float z = Lab((.0193339f * r + .119192f * g + .9503041f * blue) / 1.08883f);
            a = 500 * (x - y);
            b = 200 * (y - z);
        }
    }
}
