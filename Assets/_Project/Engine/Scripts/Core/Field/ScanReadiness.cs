using UnityEngine;

namespace ArHunt.Core
{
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

        /// <summary>The scan card's one-line guidance.</summary>
        public static string Hint(
            float area,
            float minimumArea,
            int preparedCount,
            int targetCount,
            bool searching,
            string failure,
            string coverageHint
        )
        {
            if (area + .0001f < minimumArea)
                return "바닥을 더 넓게 비춰 주세요";
            if (preparedCount > 0 && targetCount > preparedCount)
                return searching
                    ? $"굴 {preparedCount}개 준비 완료\n{targetCount}개 배치 확인 중"
                    : $"굴 {preparedCount}개 준비 완료\n더 스캔하면 굴이 늘어나요";
            if (preparedCount > 0)
                return $"굴 {preparedCount}개 준비 완료\n스캔 완료를 누르거나 더 스캔해 주세요";
            if (searching)
                return $"굴 {targetCount}개 배치 확인 중";
            return coverageHint ?? failure ?? "옆쪽 바닥도 비춰 주세요";
        }
    }
}
