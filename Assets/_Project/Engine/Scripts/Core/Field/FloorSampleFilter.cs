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

    /// <summary>One depth sample of a scan, as the filter judges it.</summary>
    public readonly struct FloorSample
    {
        public readonly int DepthConfidence;

        /// <summary>Metres along the camera ray to the point.</summary>
        public readonly float Distance;

        /// <summary>The point in board coordinates: y is its height over the board.</summary>
        public readonly Vector3 BoardPoint;

        /// <summary>Metres from the camera to the point.</summary>
        public readonly float CameraDistance;

        /// <summary>How much the colours of the 3×3 patch around the sample differ.</summary>
        public readonly float ColorSpread;

        public FloorSample(int depthConfidence, float distance, Vector3 boardPoint, float cameraDistance, float colorSpread)
        {
            DepthConfidence = depthConfidence;
            Distance = distance;
            BoardPoint = boardPoint;
            CameraDistance = cameraDistance;
            ColorSpread = colorSpread;
        }
    }

    /// <summary>What a sample has to stay within to count as floor (shape) and to have its colour read.</summary>
    public readonly struct FloorSampleLimits
    {
        public readonly int MinimumConfidence;
        public readonly float MinimumDistance;

        /// <summary>The farthest a sample may be, in metres.</summary>
        public readonly float Range;

        /// <summary>How far above or below the board a floor point may be, in metres.</summary>
        public readonly float HeightTolerance;

        /// <summary>Half the side of the scanned square around the board's centre, in metres.</summary>
        public readonly float Extent;
        public readonly float MaximumSpread;

        public FloorSampleLimits(
            int minimumConfidence,
            float minimumDistance,
            float range,
            float heightTolerance,
            float extent,
            float maximumSpread
        )
        {
            MinimumConfidence = minimumConfidence;
            MinimumDistance = minimumDistance;
            Range = range;
            HeightTolerance = heightTolerance;
            Extent = extent;
            MaximumSpread = maximumSpread;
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
        public static FloorSampleVerdict Evaluate(in FloorSample sample, in FloorSampleLimits limits)
        {
            if (sample.DepthConfidence < limits.MinimumConfidence)
                return new FloorSampleVerdict(false, false, "depth confidence");
            if (float.IsNaN(sample.Distance) || sample.Distance < limits.MinimumDistance || sample.Distance > limits.Range)
                return new FloorSampleVerdict(false, false, "distance");
            if (
                !DepthObjectDetector.Finite(sample.BoardPoint)
                || float.IsNaN(sample.CameraDistance)
                || sample.CameraDistance > limits.Range
            )
                return new FloorSampleVerdict(false, false, "range");
            if (Mathf.Abs(sample.BoardPoint.y) > limits.HeightTolerance)
                return new FloorSampleVerdict(false, false, "height");
            if (Mathf.Abs(sample.BoardPoint.x) > limits.Extent || Mathf.Abs(sample.BoardPoint.z) > limits.Extent)
                return new FloorSampleVerdict(false, false, "extent");
            bool color = !float.IsNaN(sample.ColorSpread) && sample.ColorSpread <= limits.MaximumSpread;
            return new FloorSampleVerdict(true, color, color ? "ok" : "colour spread");
        }
    }
}
