using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>
    /// Why a scan sample was accepted or dropped. Shape and colour are judged separately (plan stage 2): a sample
    /// whose colour is unusable still proves there is floor at that point, so it may still become an observation.
    /// </summary>
    public readonly struct FloorSampleVerdict
    {
        /// <summary>Depth/height/range checks passed: the point is floor and may be recorded.</summary>
        public readonly bool Shape;

        /// <summary>The 3×3 colour patch is uniform enough to classify (only meaningful when Shape is true).</summary>
        public readonly bool Color;
        public readonly string Reason;

        public FloorSampleVerdict(bool shape, bool color, string reason)
        {
            Shape = shape;
            Color = color;
            Reason = reason;
        }
    }

    public static class FloorSampleFilter
    {
        /// <summary>
        /// Pure version of the per-sample checks in ArFloorScanner.Read. Shape fails on low depth confidence, distance
        /// outside the scan range, a non-finite point, a point above the floor height tolerance or outside the scan
        /// extent. Colour fails only on the patch spread. Shape and colour are independent: a busy pattern on real floor
        /// keeps the floor.
        /// </summary>
        public static FloorSampleVerdict Evaluate(
            int depthConfidence,
            int minimumConfidence,
            float distance,
            float minimumDistance,
            float range,
            Vector3 boardPoint,
            float cameraDistance,
            float heightTolerance,
            float extent,
            float colorSpread,
            float maximumSpread
        )
        {
            if (depthConfidence < minimumConfidence)
                return new FloorSampleVerdict(false, false, "depth confidence");
            if (float.IsNaN(distance) || distance < minimumDistance || distance > range)
                return new FloorSampleVerdict(false, false, "distance");
            if (!DepthObjectDetector.Finite(boardPoint) || float.IsNaN(cameraDistance) || cameraDistance > range)
                return new FloorSampleVerdict(false, false, "range");
            if (Mathf.Abs(boardPoint.y) > heightTolerance)
                return new FloorSampleVerdict(false, false, "height");
            if (Mathf.Abs(boardPoint.x) > extent || Mathf.Abs(boardPoint.z) > extent)
                return new FloorSampleVerdict(false, false, "extent");
            bool color = !float.IsNaN(colorSpread) && colorSpread <= maximumSpread;
            return new FloorSampleVerdict(true, color, color ? "ok" : "colour spread");
        }
    }
}
