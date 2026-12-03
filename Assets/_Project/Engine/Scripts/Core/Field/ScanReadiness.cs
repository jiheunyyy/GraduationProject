using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>Which guidance the scan card owes the player. The screen words it (UiText.scan).</summary>
    public enum ScanHint
    {
        /// <summary>Less floor than a hunt needs.</summary>
        ScanWider,

        /// <summary>Some burrows are ready and a larger set is being tried.</summary>
        PreparedChecking,

        /// <summary>Some burrows are ready and more floor would allow more.</summary>
        PreparedCanGrow,

        /// <summary>Every burrow the floor allows is ready.</summary>
        PreparedDone,

        /// <summary>The first set of burrows is being tried.</summary>
        Checking,

        /// <summary>Enough floor, but no set of burrows fits it yet.</summary>
        ScanSideways,
    }

    /// <summary>State of one burrow dot on the scan bar (expansion plan decision 4).</summary>
    public enum ScanDotState
    {
        Locked,
        Allowed,
        Prepared,
    }

    /// <summary>
    /// The one scan progress bar: it shows readiness, not square metres (decision 4). Its fill follows the scanned
    /// area but never passes the next count's tick until that count's layout is actually prepared, so an area that
    /// is large enough on paper does not look unlocked. Pure functions, so the HUD's rules are testable.
    /// </summary>
    public static class ScanReadiness
    {
        /// <summary>Bar fill as an area value (same axis as the ticks), clamped just below the next unprepared step.</summary>
        public static float BarValue(
            float area,
            int preparedCount,
            int targetCount,
            HoleCountRule rule,
            float maximumArea
        )
        {
            float value = Mathf.Clamp(area, 0, maximumArea);
            if (targetCount > preparedCount)
            {
                // The first step not yet prepared: hold just under its tick.
                float hold = rule.AreaFor(Mathf.Max(HoleCountRule.FirstCount, preparedCount + 1));
                if (hold > 0)
                    value = Mathf.Min(value, Mathf.Max(0, hold - maximumArea * .01f));
            }
            return value;
        }

        /// <summary>Dot i (0-based: dot 0‥2 belong to the first count) is prepared, allowed by area but not prepared, or locked.</summary>
        public static ScanDotState DotState(int index, int preparedCount, int targetCount)
        {
            if (index < preparedCount)
                return ScanDotState.Prepared;
            if (index < targetCount)
                return ScanDotState.Allowed;
            return ScanDotState.Locked;
        }

        /// <summary>Which guidance the scan card owes the player; the screen words it.</summary>
        public static ScanHint HintFor(
            float area,
            float minimumArea,
            int preparedCount,
            int targetCount,
            bool searching
        )
        {
            if (area + .0001f < minimumArea)
                return ScanHint.ScanWider;
            if (preparedCount > 0 && targetCount > preparedCount)
                return searching ? ScanHint.PreparedChecking : ScanHint.PreparedCanGrow;
            if (preparedCount > 0)
                return ScanHint.PreparedDone;
            if (searching)
                return ScanHint.Checking;
            return ScanHint.ScanSideways;
        }
    }
}
