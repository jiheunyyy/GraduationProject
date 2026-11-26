using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace ArHunt
{
    /// <summary>
    /// The camera picture, cut to what the screen shows and set upright, as a Burst job: the same sampling as
    /// ArHandForeground.Resample (which stays as the plain reference the verification compares this with), without
    /// a managed loop over every pixel on the main thread.
    /// </summary>
    [BurstCompile(CompileSynchronously = true)]
    public struct HandResampleJob : IJob
    {
        [ReadOnly]
        public NativeArray<byte> Source;
        public int SourceWidth,
            SourceHeight,
            Width,
            Height;
        public float2 Origin,
            Right,
            Up;

        [WriteOnly]
        public NativeArray<byte> Output;

        public void Execute()
        {
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                float2 uv = Origin + Right * ((x + .5f) / Width) + Up * (1 - (y + .5f) / Height);
                int sx = math.clamp((int)(uv.x * SourceWidth), 0, SourceWidth - 1),
                    sy = math.clamp((int)(uv.y * SourceHeight), 0, SourceHeight - 1);
                int from = (sy * SourceWidth + sx) * 3,
                    to = (y * Width + x) * 3;
                Output[to] = Source[from];
                Output[to + 1] = Source[from + 1];
                Output[to + 2] = Source[from + 2];
            }
        }
    }

    /// <summary>
    /// The hand's mask as a Burst job: the steps and thresholds of Core.HandForegroundMask.Build, one for one (the
    /// envelope around the skeleton and the palm, the forearm's band, the hand's own chroma taken on the skeleton,
    /// the fill from the skeleton through matching pixels). The managed version stays as the reference: the
    /// verification compares the two on the same pictures. All arrays are the caller's and are reused every frame.
    /// </summary>
    [BurstCompile(CompileSynchronously = true)]
    public struct HandMaskJob : IJob
    {
        [ReadOnly]
        public NativeArray<byte> Rgb; // top-down RGB24

        [ReadOnly]
        public NativeArray<float2> Landmarks; // 21 points, 0..1, top-down

        [ReadOnly]
        public NativeArray<float> LinearRgb; // sRGB byte to linear, 256 entries
        public int Width,
            Height;
        public bool Forearm;
        public NativeArray<byte> Result,
            Envelope,
            Seed,
            Accepted;
        public NativeArray<int> Queue;
        public NativeList<float> ChromaA,
            ChromaB;

        /// <summary>
        /// For the GPU: two bytes a pixel, the mask and how much hand there is in the 5 by 5 pixels around (0..255).
        /// The shader takes the pixels deep inside as hand, and decides those of the band around the edge from the
        /// camera's colour.
        /// </summary>
        public NativeArray<byte> Packed;

        /// <summary>The hand's chroma range of this frame (a min, a max, b min, b max); NaN when there is none.</summary>
        public NativeArray<float> Range;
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
        const float ForearmLengths = 3,
            ForearmRadius = .55f;
        const byte SkeletonSeed = 1,
            FingertipCore = 2;

        public void Execute()
        {
            int size = Width * Height;
            for (int i = 0; i < size; i++)
            {
                Result[i] = 0;
                Envelope[i] = 0;
                Seed[i] = 0;
                Accepted[i] = 0;
            }
            for (int i = 0; i < size * 2; i++)
                Packed[i] = 0;
            for (int i = 0; i < 4; i++)
                Range[i] = float.NaN;
            ChromaA.Clear();
            ChromaB.Clear();
            if (Landmarks.Length != 21)
                return;
            var p = new NativeArray<float2>(21, Allocator.Temp);
            for (int i = 0; i < 21; i++)
            {
                float2 v = Landmarks[i];
                if (
                    !math.isfinite(v.x)
                    || !math.isfinite(v.y)
                    || v.x < -.15f
                    || v.x > 1.15f
                    || v.y < -.15f
                    || v.y > 1.15f
                )
                    return;
                p[i] = new float2(v.x * Width, v.y * Height);
            }
            float palmWidth = math.distance(p[5], p[17]);
            if (palmWidth < 5 || palmWidth > math.max(Width, Height) * .9f)
                return;
            float seedRadius = math.max(.8f, palmWidth * .025f);
            float tipRadius = math.max(.8f, palmWidth * .05f);
            float tipRadiusSquared = tipRadius * tipRadius;
            float envelopeRadius = math.max(3, palmWidth * .22f);
            float seedRadiusSquared = seedRadius * seedRadius,
                envelopeRadiusSquared = envelopeRadius * envelopeRadius;
            float minX = Width,
                minY = Height,
                maxX = 0,
                maxY = 0;
            for (int i = 0; i < 21; i++)
            {
                minX = math.min(minX, p[i].x);
                minY = math.min(minY, p[i].y);
                maxX = math.max(maxX, p[i].x);
                maxY = math.max(maxY, p[i].y);
            }
            float2 back = p[0] - p[9];
            float palmLength = math.length(back);
            bool arm = Forearm && palmLength > 1;
            float2 elbow = arm ? p[0] + back / palmLength * (palmLength * ForearmLengths) : p[0];
            float armRadius = palmWidth * ForearmRadius,
                armRadiusSquared = armRadius * armRadius,
                reach = envelopeRadius;
            if (arm)
            {
                minX = math.min(minX, elbow.x);
                minY = math.min(minY, elbow.y);
                maxX = math.max(maxX, elbow.x);
                maxY = math.max(maxY, elbow.y);
                reach = math.max(envelopeRadius, armRadius);
            }
            int x0 = math.clamp((int)math.floor(minX - reach), 0, Width - 1),
                y0 = math.clamp((int)math.floor(minY - reach), 0, Height - 1);
            int x1 = math.clamp((int)math.ceil(maxX + reach), 0, Width - 1),
                y1 = math.clamp((int)math.ceil(maxY + reach), 0, Height - 1);
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                int index = y * Width + x;
                var q = new float2(x + .5f, y + .5f);
                float distance = float.PositiveInfinity;
                for (int b = 0; b < Bones.Length; b += 2)
                {
                    int end = Bones[b + 1];
                    float d = SegmentDistanceSquared(q, p[Bones[b]], p[end]);
                    distance = math.min(distance, d);
                    // Landmarks 4, 8, 12, 16 and 20 end the distal phalanges. A nail can differ from skin in colour.
                    if (end % 4 == 0 && d <= tipRadiusSquared)
                        Seed[index] = FingertipCore;
                }
                bool inside =
                    distance <= envelopeRadiusSquared
                    || InPalm(q, p)
                    || arm && SegmentDistanceSquared(q, p[0], elbow) <= armRadiusSquared;
                Envelope[index] = (byte)(inside ? 1 : 0);
                if (distance > seedRadiusSquared)
                    continue;
                Seed[index] |= SkeletonSeed;
                Chroma(index * 3, out float a, out float c);
                ChromaA.Add(a);
                ChromaB.Add(c);
            }
            if (ChromaA.Length < 12)
                return;
            ChromaA.Sort();
            ChromaB.Sort();
            int lo = ChromaA.Length / 4,
                hi = ChromaA.Length * 3 / 4;
            float a0 = ChromaA[lo] - 7,
                a1 = ChromaA[hi] + 7,
                b0 = ChromaB[lo] - 7,
                b1 = ChromaB[hi] + 7;
            int head = 0,
                tail = 0;
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                int index = y * Width + x;
                if (Envelope[index] == 0)
                    continue;
                Chroma(index * 3, out float a, out float b);
                bool seeded = Seed[index] != 0;
                Accepted[index] = (byte)(seeded || a >= a0 && a <= a1 && b >= b0 && b <= b1 ? 1 : 0);
                if (seeded)
                {
                    Result[index] = 255;
                    Queue[tail++] = index;
                }
            }
            while (head < tail)
            {
                int i = Queue[head++],
                    x = i % Width,
                    y = i / Width;
                if (x > 0)
                    Visit(i - 1, ref tail);
                if (x + 1 < Width)
                    Visit(i + 1, ref tail);
                if (y > 0)
                    Visit(i - Width, ref tail);
                if (y + 1 < Height)
                    Visit(i + Width, ref tail);
            }
            Range[0] = a0;
            Range[1] = a1;
            Range[2] = b0;
            Range[3] = b1;
            // The mask can only have grown inside the box above; the band around it reaches two pixels further.
            int px0 = math.max(0, x0 - 2),
                py0 = math.max(0, y0 - 2),
                px1 = math.min(Width - 1, x1 + 2),
                py1 = math.min(Height - 1, y1 + 2);
            for (int y = py0; y <= py1; y++)
            for (int x = px0; x <= px1; x++)
            {
                int around = 0;
                for (int dy = -2; dy <= 2; dy++)
                {
                    int yy = y + dy;
                    if (yy < 0 || yy >= Height)
                        continue;
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        int xx = x + dx;
                        if (xx >= 0 && xx < Width && Result[yy * Width + xx] != 0)
                            around++;
                    }
                }
                int index = y * Width + x;
                Packed[index * 2] = Result[index];
                Packed[index * 2 + 1] = (Seed[index] & FingertipCore) != 0 ? (byte)255 : (byte)(around * 255 / 25);
            }
        }

        void Visit(int i, ref int tail)
        {
            if (Accepted[i] != 0 && Result[i] == 0)
            {
                Result[i] = 255;
                Queue[tail++] = i;
            }
        }

        static float SegmentDistanceSquared(float2 q, float2 a, float2 b)
        {
            float2 d = b - a;
            float length = math.lengthsq(d);
            float t = length < .001f ? 0 : math.saturate(math.dot(q - a, d) / length);
            return math.lengthsq(q - a - t * d);
        }

        static bool InPalm(float2 q, NativeArray<float2> p)
        {
            bool inside = false;
            for (int i = 0, j = Palm.Length - 1; i < Palm.Length; j = i++)
            {
                float2 a = p[Palm[i]],
                    b = p[Palm[j]];
                if ((a.y > q.y) != (b.y > q.y) && q.x < (b.x - a.x) * (q.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
        }

        static float Lab(float v) => v > .008856f ? math.pow(v, 1f / 3) : 7.787f * v + 16f / 116;

        void Chroma(int i, out float a, out float b)
        {
            float r = LinearRgb[Rgb[i]],
                g = LinearRgb[Rgb[i + 1]],
                blue = LinearRgb[Rgb[i + 2]];
            float x = Lab((.4124564f * r + .3575761f * g + .1804375f * blue) / .95047f);
            float y = Lab(.2126729f * r + .7151522f * g + .072175f * blue);
            float z = Lab((.0193339f * r + .119192f * g + .9503041f * blue) / 1.08883f);
            a = 500 * (x - y);
            b = 200 * (y - z);
        }
    }

    /// <summary>The arrays of HandMaskJob, kept from frame to frame and made anew only when the picture's size changes. Main thread only.</summary>
    public sealed class HandMaskBuffers : IDisposable
    {
        public NativeArray<byte> Result,
            Envelope,
            Seed,
            Accepted,
            Packed;
        public NativeArray<int> Queue;
        public NativeList<float> ChromaA,
            ChromaB;
        public NativeArray<float> Range;
        public NativeArray<float2> Landmarks;
        public NativeArray<float> LinearRgb;

        public void Ensure(int size)
        {
            if (!LinearRgb.IsCreated)
            {
                LinearRgb = new NativeArray<float>(256, Allocator.Persistent);
                for (int i = 0; i < 256; i++)
                {
                    float v = i / 255f;
                    LinearRgb[i] = v <= .04045f ? v / 12.92f : (float)Math.Pow((v + .055f) / 1.055f, 2.4);
                }
                Landmarks = new NativeArray<float2>(21, Allocator.Persistent);
                Range = new NativeArray<float>(4, Allocator.Persistent);
                ChromaA = new NativeList<float>(1024, Allocator.Persistent);
                ChromaB = new NativeList<float>(1024, Allocator.Persistent);
            }
            if (Result.IsCreated && Result.Length == size)
                return;
            Release();
            Result = new NativeArray<byte>(size, Allocator.Persistent);
            Envelope = new NativeArray<byte>(size, Allocator.Persistent);
            Seed = new NativeArray<byte>(size, Allocator.Persistent);
            Accepted = new NativeArray<byte>(size, Allocator.Persistent);
            Queue = new NativeArray<int>(size, Allocator.Persistent);
            Packed = new NativeArray<byte>(size * 2, Allocator.Persistent);
        }

        /// <summary>Builds the mask of the picture for the hand's 21 points into Result, now (valid until the next call).</summary>
        public void Build(NativeArray<byte> rgb, int width, int height, UnityEngine.Vector2[] points, bool forearm) =>
            Job(rgb, width, height, points, forearm).Run();

        /// <summary>
        /// The same on a job thread: Result is valid once the handle has completed, until the next call. The picture
        /// and these arrays must be left alone until then.
        /// </summary>
        public JobHandle Schedule(
            NativeArray<byte> rgb,
            int width,
            int height,
            UnityEngine.Vector2[] points,
            bool forearm
        ) => Job(rgb, width, height, points, forearm).Schedule();

        HandMaskJob Job(NativeArray<byte> rgb, int width, int height, UnityEngine.Vector2[] points, bool forearm)
        {
            Ensure(width * height);
            for (int i = 0; i < 21; i++)
                Landmarks[i] =
                    points != null && points.Length == 21
                        ? new float2(points[i].x, points[i].y)
                        : new float2(float.NaN, float.NaN);
            return new HandMaskJob
            {
                Rgb = rgb,
                Landmarks = Landmarks,
                LinearRgb = LinearRgb,
                Width = width,
                Height = height,
                Forearm = forearm,
                Result = Result,
                Envelope = Envelope,
                Seed = Seed,
                Accepted = Accepted,
                Queue = Queue,
                ChromaA = ChromaA,
                ChromaB = ChromaB,
                Packed = Packed,
                Range = Range,
            };
        }

        void Release()
        {
            if (Result.IsCreated)
                Result.Dispose();
            if (Envelope.IsCreated)
                Envelope.Dispose();
            if (Seed.IsCreated)
                Seed.Dispose();
            if (Accepted.IsCreated)
                Accepted.Dispose();
            if (Queue.IsCreated)
                Queue.Dispose();
            if (Packed.IsCreated)
                Packed.Dispose();
        }

        public void Dispose()
        {
            Release();
            if (LinearRgb.IsCreated)
                LinearRgb.Dispose();
            if (Landmarks.IsCreated)
                Landmarks.Dispose();
            if (Range.IsCreated)
                Range.Dispose();
            if (ChromaA.IsCreated)
                ChromaA.Dispose();
            if (ChromaB.IsCreated)
                ChromaB.Dispose();
        }
    }
}
