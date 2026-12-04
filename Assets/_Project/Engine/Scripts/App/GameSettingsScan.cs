using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    // The AR floor scan, and the rules that read a floor material out of the camera's colours.
    public sealed partial class GameSettings
    {
        [Header("AR 바닥 스캔 / 좌표 진단")]
        [Min(.05f)]
        public float floorScanInterval = .2f;

        [Range(8, 80)]
        public int floorScanColumns = 40;

        [Range(8, 60)]
        public int floorScanRows = 30;

        [Min(.2f)]
        public float floorScanRange = 3;

        [Range(0, 255)]
        public int floorDepthConfidence = 192;

        [Min(.001f)]
        public float floorFrameTolerance = .05f;

        [Min(1)]
        public int floorStableFrames = 2;

        [Tooltip(
            "스캔 첫 프레임 뒤 이 시간 동안은 바닥 높이 soft 보정을 미룹니다. ToF 없는 폰의 움직임 기반 깊이는 처음 몇 초 치우쳐 있어, 그 값으로 보드를 옮기면 수렴 뒤 바닥이 허용 높이를 벗어납니다"
        )]
        [Min(0)]
        public float floorFollowDelaySeconds = 8;

        [Min(1)]
        public float floorScanExtent = 20;

        [Range(.01f, 1)]
        public float floorColorSpread = .15f;
        public bool virtualMaterialZones;

        [Tooltip(
            "게임 시작 전 둘러봐야 하는 방향 수(30° 12칸 중). 기존 가구를 미리 기록해 새 물건과 구분합니다. 0이면 안내만 하지 않음"
        )]
        [Range(0, 12)]
        public int scanLookAroundSectors = 8;

        [Tooltip("이보다 빠르게 돌면 둘러보기로 세지 않고 천천히 하라고 안내합니다.")]
        [Min(10)]
        public float scanMaximumTurnDegreesPerSecond = 60;

        [Header("재질 색 분류 · 카메라 색 규칙(재질 인식 아님)")]
        [Tooltip("이보다 채도가 낮으면 흰색·회색으로 보고 돌로 분류합니다.")]
        [Range(0, 1)]
        public float lowSaturationThreshold = 0.2f;

        [Tooltip("갈색·주황 계열 중 이보다 어두우면 흙(짙은 갈색), 밝으면 나무(마루·원목)로 분류합니다.")]
        [Range(0, 1)]
        public float earthBrightnessThreshold = 0.42f;
        public FloorColorRule ColorRule => new FloorColorRule(lowSaturationThreshold, earthBrightnessThreshold);

        [Header("색 판정 안정화 (2단계) · 밝기 단계 · 화이트밸런스 · 칸별 투표")]
        [Tooltip("프레임 평균 휘도가 이 값 이하로 내려가면 Dark")]
        [Range(0, 1)]
        public float brightnessDarkEnter = .18f;

        [Tooltip("Dark에서 이 값 이상으로 올라와야 Normal로 복귀 (히스테리시스)")]
        [Range(0, 1)]
        public float brightnessDarkExit = .24f;

        [Tooltip("프레임 평균 휘도가 이 값 이상이면 Bright")]
        [Range(0, 1)]
        public float brightnessBrightEnter = .76f;

        [Tooltip("Bright에서 이 값 이하로 내려와야 Normal로 복귀")]
        [Range(0, 1)]
        public float brightnessBrightExit = .70f;

        [Tooltip("Gray-world 화이트밸런스. 기본 OFF: 단색 바닥에서 색을 지울 수 있어 최종 조정에서 비교 후 켭니다.")]
        public bool grayWorldEnabled;

        [Range(.2f, 1)]
        public float grayWorldGainMin = .6f;

        [Range(1, 3)]
        public float grayWorldGainMax = 1.6f;

        [Tooltip("프레임당 배율 갱신 비율")]
        [Range(.01f, 1)]
        public float grayWorldUpdateRate = .1f;

        [Tooltip("Bright 프레임에서 V가 이 값 이상이고")]
        [Range(.5f, 1)]
        public float blownHighlightValue = .95f;

        [Tooltip("S가 이 값 이하이면 날아감 의심 → 판정 불가")]
        [Range(0, .5f)]
        public float blownHighlightSaturation = .08f;

        [Tooltip("Dark·Bright 프레임의 판정 신뢰도 배율")]
        [Range(.1f, 1)]
        public float brightnessConfidenceScale = .7f;

        [Tooltip("칸마다 보관하는 최근 투표 수")]
        [Range(1, 32)]
        public int materialVoteWindow = 8;

        [Tooltip("확정에 필요한 최소 투표 수")]
        [Range(1, 32)]
        public int materialMinimumVotes = 3;

        [Tooltip("1위 점수가 총점의 이 비율 이상이어야 확정")]
        [Range(.34f, 1)]
        public float materialTopShare = .6f;

        [Tooltip("1위와 2위 점수 차가 총점의 이 비율 이상이어야 확정")]
        [Range(0, 1)]
        public float materialMargin = .2f;

        [Tooltip("총점(신뢰도 합)이 이 값 이상이어야 확정 (0점짜리 표 세 개로 확정 방지)")]
        [Min(0)]
        public float materialMinimumWeight = 1f;

        [Tooltip("Dark가 이 시간 이상 이어지면 스캔 화면에 어두움 안내")]
        [Min(.5f)]
        public float darkWarningSeconds = 3f;

        public FloorAnalysisRule AnalysisRule(bool brightnessAdaptation = true) =>
            new FloorAnalysisRule(
                blownHighlightValue,
                blownHighlightSaturation,
                brightnessAdaptation ? brightnessConfidenceScale : 1
            );

        public MaterialVoteRule VoteRule =>
            new MaterialVoteRule(
                materialVoteWindow,
                materialMinimumVotes,
                materialTopShare,
                materialMargin,
                materialMinimumWeight
            );
    }
}
