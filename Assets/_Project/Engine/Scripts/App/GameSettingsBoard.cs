using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    // The floor grid and where burrows go on it, with the rule objects the placement search is given.
    public sealed partial class GameSettings
    {
        [Header("게임판 (m / 제곱미터)")]
        [Min(0.01f)]
        public float cellSize = 0.1f;

        [Min(0)]
        public float mergeHeightTolerance = 0.05f;

        [Min(0)]
        public float walkableDistance = 1f;

        [Min(0)]
        public float boundsMargin = 0.1f;

        [Range(0, 1)]
        public float minimumObservationConfidence = 0.7f;

        [Min(0)]
        public float minimumArea = 3;

        [Min(0)]
        public float recommendedScanArea = 12;

        [Tooltip(
            "인식한 바닥이 이 넓이(㎡)에 닿으면 그때까지 스캔한 영역(+여유 margin)을 게임판으로 고정합니다. 0이면 제한 없음."
        )]
        [Min(0)]
        public float maximumScanArea = 18;

        [Min(0)]
        public float maximumAreaMargin = .3f;

        [Tooltip(
            "결정에 필요한 굴·연결 길 관측 비율. 길은 스캔 안 된 여유 칸(가구 밑 등)을 지날 수 있어 100%는 요구하지 않습니다."
        )]
        [Range(.5f, 1)]
        public float requiredRouteCoverage = .8f;

        [Tooltip(
            "미확정 칸의 재질 보간 반경(m). 가까운 실측값의 거리·신뢰도를 반영하며 직접 판정과 색 경계는 유지. 0이면 끔."
        )]
        [Min(0)]
        public float materialSmoothingRadius = .3f;

        [Tooltip(
            "굴 개수가 늘어나는 면적(㎡): 첫 값에서 3개, 그다음부터 하나씩 (3/6/9/12/15 → 3~7개). 확장 계획 결정 1"
        )]
        public float[] holeAreaSteps = { 3, 6, 9, 12, 15 };

        [Tooltip("굴 간격 = 계수 × √(면적/개수), 아래 최소·holeSpacing 최대로 제한")]
        [Range(.5f, 1.5f)]
        public float holeSpacingFactor = .85f;

        [Min(.5f)]
        public float holeSpacingMinimum = 1f;

        [Tooltip(
            "굴과 바닥 가장자리 여유의 최소(m). 권장 면적보다 좁은 바닥에서는 holeEdgeMargin이 면적 비례로 줄어 이 값까지 내려갑니다"
        )]
        [Min(.05f)]
        public float holeEdgeMarginMinimum = .1f;

        [Header("굴 배치 후보 탐색 (확장 2단계)")]
        [Range(4, 64)]
        public int holeCandidates = 24;

        [Range(1, 8)]
        public int holeTopCandidates = 3;

        [Tooltip("스캔 중 프레임당 탐색에 쓰는 시간(ms)")]
        [Range(.5f, 16)]
        public float holeSearchBudgetMs = 2;

        [Tooltip("최고 점수와의 차가 이 비율 안이면 동점으로 보고 시드로 고릅니다")]
        [Range(0, .5f)]
        public float holeScoreTolerance = .05f;

        [Range(4, 200)]
        public int holeSampleAttempts = 40;
        public HoleScoreWeights holeScoreWeights = HoleScoreWeights.Default;
        public int smallBoardObstacleLimit = 2,
            largeBoardObstacleLimit = 3;

        [Min(0)]
        public float holeEdgeMargin = 0.3f;

        [Min(0)]
        public float holeSpacing = 2;

        [Min(0)]
        public float otherHoleAvoidanceRadius = 0.4f;

        [Min(.001f)]
        public float holePlacementExclusionDiameter = .2f;

        [Header("굴 / 두더지 표시 크기 (m, 경로 회피 반경과 별도)")]
        [Min(.01f)]
        public float holeVisualDiameter = .2f;

        public float HoleSpacingForArea(float area) => area < 4 ? Mathf.Min(holeSpacing, 1f) : holeSpacing;

        public HoleCountRule HoleRule =>
            new HoleCountRule
            {
                AreaSteps =
                    holeAreaSteps != null && holeAreaSteps.Length > 0 ? holeAreaSteps : HoleCountRule.Default.AreaSteps,
            };

        public int HoleCountForArea(float area) => HoleRule.CountFor(area);

        public float HoleSpacingFor(int count, float area) =>
            HoleCountRule.SpacingFor(count, area, holeSpacingFactor, holeSpacingMinimum, holeSpacing);

        public float HoleEdgeMarginFor(float area) =>
            HoleCountRule.EdgeMarginFor(area, holeEdgeMargin, holeEdgeMarginMinimum, recommendedScanArea);

        public HoleSearchSettings SearchSettings(float area, int count) =>
            new HoleSearchSettings
            {
                EdgeMargin = HoleEdgeMarginFor(area),
                Spacing = HoleSpacingFor(count, area),
                HoleRadius = otherHoleAvoidanceRadius,
                ObstacleRadius = obstacleRadius,
                FootprintRadius = holeVisualDiameter * .5f,
                RequiredCoverage = requiredRouteCoverage,
                Candidates = holeCandidates,
                TopCandidates = holeTopCandidates,
                SampleAttempts = holeSampleAttempts,
                Tolerance = holeScoreTolerance,
                Weights = holeScoreWeights,
            };

        /// <summary>Settings to re-check a prepared field with: the spacing and margin it was made under (a larger area must not retroactively demand more).</summary>
        public HoleSearchSettings RevalidationSettings(PreparedField field, float area)
        {
            var s = SearchSettings(area, field.HoleCount);
            s.Spacing = field.Spacing;
            s.EdgeMargin = field.EdgeMargin;
            return s;
        }

        public int ObstacleLimitForHoles(int count) =>
            count == 0 ? 0
            : count <= HoleCountRule.FirstCount ? smallBoardObstacleLimit
            : largeBoardObstacleLimit;
    }
}
