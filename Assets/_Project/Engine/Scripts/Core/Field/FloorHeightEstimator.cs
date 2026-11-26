using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>Each vote is a distinct 10cm horizontal cell in the CURRENT depth frame.</summary>
    public sealed class FloorHeightEstimator
    {
        readonly Dictionary<Vector3Int, Vector3> samples = new Dictionary<Vector3Int, Vector3>();
        readonly int[] bins = new int[100];
        int stable;
        float reference;
        public int StableFrames => stable;

        /// <summary>Consecutive supported frames needed before a correction is reported.</summary>
        public int RequiredFrames = 8;

        /// <summary>
        /// Frame-to-frame change of the measured floor height that still counts as the same floor. Depth from motion
        /// (phones without a ToF sensor) wobbles by a few centimetres while it converges; a wobble inside the scan's
        /// own ±5 cm height tolerance must not restart the support count, otherwise a wrong board height is never fixed.
        /// </summary>
        public float Jitter = .03f;

        /// <summary>Why the last TryCorrection refused (diagnostics); empty when it allowed a correction.</summary>
        public string LastReason { get; private set; } = "";

        // Wide view for a badly placed board (device log 2026-10-31: a phantom ARCore plane 0.74 m under the real
        // floor pulled the board down and every depth point sat 1–1.5 m above it): 5 cm bins from -2 m to +2.5 m.
        const float WideMin = -2f,
            WideMax = 2.5f,
            WideBin = .05f;
        readonly Dictionary<Vector3Int, Vector3> wideSamples = new Dictionary<Vector3Int, Vector3>();
        readonly int[] wideBins = new int[(int)((WideMax - WideMin) / WideBin) + 1];

        public void BeginFrame()
        {
            samples.Clear();
            System.Array.Clear(bins, 0, bins.Length);
            wideSamples.Clear();
            System.Array.Clear(wideBins, 0, wideBins.Length);
        }

        public void Reset()
        {
            BeginFrame();
            stable = 0;
            reference = 0;
        }

        public void Add(Vector3 point)
        {
            if (point.y > WideMin && point.y < WideMax)
            {
                int wide = Mathf.Clamp(Mathf.FloorToInt((point.y - WideMin) / WideBin), 0, wideBins.Length - 1);
                var wideKey = new Vector3Int(Mathf.FloorToInt(point.x * 10), wide, Mathf.FloorToInt(point.z * 10));
                if (!wideSamples.ContainsKey(wideKey))
                {
                    wideSamples.Add(wideKey, point);
                    wideBins[wide]++;
                }
            }
            if (point.y <= -.4f || point.y >= .6f)
                return;
            int bin = Mathf.Clamp(Mathf.FloorToInt((point.y + .4f) * 100), 0, 99);
            var key = new Vector3Int(Mathf.FloorToInt(point.x * 10), bin, Mathf.FloorToInt(point.z * 10));
            if (samples.ContainsKey(key))
                return;
            samples.Add(key, point);
            bins[bin]++;
        }

        /// <summary>
        /// Soft floor following: once the floor in the depth points has stayed off the board height long enough,
        /// move the board <paramref name="offset"/> onto it (bounded by <paramref name="limit"/>) and restart the
        /// evidence, since later samples are measured from the moved board. Collected cells stay valid: only height moves.
        /// </summary>
        public bool TryFollow(ref float offset, float limit, out float step)
        {
            step = 0;
            if (!TryCorrection(offset, out float correction))
                return false;
            // A support window can be biased while a phone's depth settles. Take at
            // most 4 cm on that evidence; the next window measures from the new height.
            const float maxStep = .04f;
            float next = Mathf.Clamp(offset + Mathf.Clamp(correction, -maxStep, maxStep), -limit, limit);
            step = next - offset;
            offset = next;
            Reset();
            return Mathf.Abs(step) > .0001f;
        }

        /// <summary>
        /// Where the depth points put the floor relative to the board this frame, anywhere from -2 m to +2.5 m: the
        /// lowest 15 cm band holding at least 35 % of the densest band's cells, with 30+ distinct 10 cm cells spread over
        /// 0.6 × 0.6 m. One frame only; the caller decides how many agreeing frames it wants before acting.
        /// </summary>
        public bool TryWideFloor(out float height)
        {
            height = 0;
            int peak = 0,
                chosen = -1;
            for (int i = 1; i < wideBins.Length - 1; i++)
                peak = Mathf.Max(peak, wideBins[i - 1] + wideBins[i] + wideBins[i + 1]);
            if (peak < 30)
                return false;
            for (int i = 1; i < wideBins.Length - 1; i++)
                if (wideBins[i - 1] + wideBins[i] + wideBins[i + 1] >= Mathf.Max(30, peak * .35f))
                {
                    chosen = i;
                    break;
                }
            if (chosen < 0)
                return false;
            var cells = new HashSet<Vector2Int>();
            Vector2 min = Vector2.one * float.PositiveInfinity,
                max = Vector2.one * float.NegativeInfinity;
            float sum = 0;
            int count = 0;
            foreach (var sample in wideSamples)
            {
                if (Mathf.Abs(sample.Key.y - chosen) > 1)
                    continue;
                var key = new Vector2Int(sample.Key.x, sample.Key.z);
                if (!cells.Add(key))
                    continue;
                Vector2 p = new Vector2(sample.Value.x, sample.Value.z);
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
                sum += sample.Value.y;
                count++;
            }
            if (count < 30 || max.x - min.x < .6f || max.y - min.y < .6f)
                return false;
            height = sum / count;
            return true;
        }

        public bool TryCorrection(float cumulative, out float offset)
        {
            offset = 0;
            int peak = 0,
                chosen = -1;
            for (int i = 1; i < 99; i++)
                peak = Mathf.Max(peak, bins[i - 1] + bins[i] + bins[i + 1]);
            if (peak < 30)
            {
                stable = 0;
                LastReason = $"few points ({peak})";
                return false;
            }
            for (int i = 1; i < 99; i++)
                if (bins[i - 1] + bins[i] + bins[i + 1] >= Mathf.Max(30, peak * .35f))
                {
                    chosen = i;
                    break;
                }
            if (chosen < 0)
            {
                stable = 0;
                LastReason = "no band";
                return false;
            }
            var cells = new HashSet<Vector2Int>();
            Vector2 min = Vector2.one * float.PositiveInfinity,
                max = Vector2.one * float.NegativeInfinity;
            float sum = 0;
            int count = 0;
            foreach (var sample in samples)
            {
                if (Mathf.Abs(sample.Key.y - chosen) > 1)
                    continue;
                var key = new Vector2Int(sample.Key.x, sample.Key.z);
                if (!cells.Add(key))
                    continue;
                Vector2 p = new Vector2(sample.Value.x, sample.Value.z);
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
                sum += sample.Value.y;
                count++;
            }
            if (count < 30 || max.x - min.x < .6f || max.y - min.y < .6f)
            {
                stable = 0;
                LastReason = $"narrow ({count} cells, {max.x - min.x:F1}x{max.y - min.y:F1}m)";
                return false;
            }
            offset = sum / count;
            if (Mathf.Abs(offset) <= .03f)
            {
                stable = 0;
                LastReason = "on floor";
                return false;
            }
            if (Mathf.Abs(offset) > .2f || Mathf.Abs(cumulative + offset) > .2f)
            {
                stable = 0;
                LastReason = $"too far ({offset * 100:+0;-0}cm)";
                return false;
            }
            // Small jitter retains support; a different height needs its own consecutive supporting frames.
            if (stable == 0)
            {
                reference = offset;
                stable = 1;
            }
            else if (Mathf.Abs(offset - reference) > Jitter)
            {
                LastReason = $"jump {(offset - reference) * 100:+0;-0}cm";
                reference = offset;
                stable = 1;
                return false;
            }
            else
            {
                reference = Mathf.Lerp(reference, offset, .5f);
                stable++;
            }
            if (stable >= Mathf.Max(1, RequiredFrames))
            {
                LastReason = "";
                return true;
            }
            LastReason = $"support {stable}/{RequiredFrames}";
            return false;
        }
    }
}
