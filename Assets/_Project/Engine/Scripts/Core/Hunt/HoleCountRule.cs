using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>
    /// Burrow count by valid floor area (expansion plan decision 1): below the first step nothing, then 3 at the first
    /// step and one more per step (3 / 6 / 9 / 12 / 15 ㎡ → 3 … 7). The count is a fixed target for that area band,
    /// never reduced to make placement easier; the field preparer unlocks a count only once a valid layout exists.
    /// </summary>
    public struct HoleCountRule
    {
        /// <summary>Area (㎡) at which each count becomes possible: AreaSteps[0] → 3 burrows, [1] → 4, …</summary>
        public float[] AreaSteps;
        public const int FirstCount = 3;
        public static HoleCountRule Default => new HoleCountRule { AreaSteps = new[] { 3f, 6f, 9f, 12f, 15f } };
        public int MaximumCount => FirstCount - 1 + (AreaSteps?.Length ?? 0);

        public int CountFor(float area)
        {
            const float epsilon = .0001f;
            if (AreaSteps == null || AreaSteps.Length == 0 || float.IsNaN(area) || area + epsilon < AreaSteps[0])
                return 0;
            int count = FirstCount - 1;
            foreach (float step in AreaSteps)
                if (area + epsilon >= step)
                    count++;
            return count;
        }

        /// <summary>The area the given count needs; 0 for counts below the first.</summary>
        public float AreaFor(int count) =>
            count < FirstCount || count > MaximumCount ? 0 : AreaSteps[count - FirstCount];

        /// <summary>
        /// Minimum distance between burrows for a count on an area: a fixed 2 m cannot hold seven burrows in 15 ㎡, so
        /// the spacing follows the room each burrow has (factor × √(area / count)), clamped to [minimum, maximum].
        /// This is the rule, not a relaxation: a layout that cannot keep it is rejected.
        /// </summary>
        public static float SpacingFor(int count, float area, float factor, float minimum, float maximum)
        {
            if (count <= 0 || area <= 0)
                return maximum;
            return Mathf.Clamp(factor * Mathf.Sqrt(area / count), minimum, maximum);
        }

        /// <summary>
        /// Clearance between a burrow and the edge of the scanned floor: the full margin on a field of the recommended
        /// area or larger, proportionally less on a smaller one, never below the burrow's own footprint. A rule by area,
        /// like the spacing, so the minimum field can still hold its three burrows.
        /// </summary>
        public static float EdgeMarginFor(float area, float margin, float minimum, float recommendedArea)
        {
            if (recommendedArea <= 0 || area <= 0)
                return margin;
            return Mathf.Clamp(margin * area / recommendedArea, Mathf.Min(minimum, margin), margin);
        }
    }
}
