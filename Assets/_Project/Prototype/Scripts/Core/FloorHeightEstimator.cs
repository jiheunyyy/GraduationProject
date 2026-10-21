using System.Collections.Generic;
using UnityEngine;

namespace MoleHunt.Prototype.Core
{
    /// <summary>Each vote is a distinct 10cm horizontal cell in the CURRENT depth frame.</summary>
    public sealed class FloorHeightEstimator
    {
        readonly Dictionary<Vector3Int, Vector3> samples = new Dictionary<Vector3Int, Vector3>();
        readonly int[] bins = new int[100];
        int stable;
        float reference;
        public int StableFrames => stable;
        public void BeginFrame() { samples.Clear(); System.Array.Clear(bins, 0, bins.Length); }
        public void Reset() { BeginFrame(); stable = 0; reference = 0; }
        public void Add(Vector3 point)
        {
            if (point.y <= -.4f || point.y >= .6f) return;
            int bin = Mathf.Clamp(Mathf.FloorToInt((point.y + .4f) * 100), 0, 99);
            var key = new Vector3Int(Mathf.FloorToInt(point.x * 10), bin, Mathf.FloorToInt(point.z * 10));
            if (samples.ContainsKey(key)) return;
            samples.Add(key, point); bins[bin]++;
        }
        /// <summary>
        /// Soft floor following: once the floor in the depth points has stayed off the board height long enough,
        /// move the board <paramref name="offset"/> onto it (bounded by <paramref name="limit"/>) and restart the
        /// evidence, since later samples are measured from the moved board. Collected cells stay valid: only height moves.
        /// </summary>
        public bool TryFollow(ref float offset, float limit, out float step)
        {
            step = 0;
            if (!TryCorrection(offset, out float correction)) return false;
            float next = Mathf.Clamp(offset + correction, -limit, limit);
            step = next - offset; offset = next; Reset();
            return Mathf.Abs(step) > .0001f;
        }
        public bool TryCorrection(float cumulative, out float offset)
        {
            offset = 0;
            int peak = 0, chosen = -1;
            for (int i = 1; i < 99; i++) peak = Mathf.Max(peak, bins[i - 1] + bins[i] + bins[i + 1]);
            if (peak < 30) { stable = 0; return false; }
            for (int i = 1; i < 99; i++)
                if (bins[i - 1] + bins[i] + bins[i + 1] >= Mathf.Max(30, peak * .35f)) { chosen = i; break; }
            if (chosen < 0) { stable = 0; return false; }
            var cells = new HashSet<Vector2Int>();
            Vector2 min = Vector2.one * float.PositiveInfinity, max = Vector2.one * float.NegativeInfinity;
            float sum = 0; int count = 0;
            foreach (var sample in samples)
            {
                if (Mathf.Abs(sample.Key.y - chosen) > 1) continue;
                var key = new Vector2Int(sample.Key.x, sample.Key.z);
                if (!cells.Add(key)) continue;
                Vector2 p = new Vector2(sample.Value.x, sample.Value.z);
                min = Vector2.Min(min, p); max = Vector2.Max(max, p);
                sum += sample.Value.y; count++;
            }
            if (count < 30 || max.x - min.x < .6f || max.y - min.y < .6f)
            { stable = 0; return false; }
            offset = sum / count;
            if (Mathf.Abs(offset) <= .03f || Mathf.Abs(offset) > .2f || Mathf.Abs(cumulative + offset) > .2f)
            { stable = 0; return false; }
            if (stable == 0 || Mathf.Abs(offset - reference) > .015f) { reference = offset; stable = 1; }
            else stable++;
            return stable >= 8;
        }
    }
}
