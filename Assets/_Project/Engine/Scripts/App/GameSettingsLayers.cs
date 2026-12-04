using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    // The two layers laid over a prepared field, biomes and touch objects, with the rule objects their placement is
    // given.
    public sealed partial class GameSettings
    {
        [Header("바이옴 (3단계) · 같은 재질이 넓게 깔린 곳에 가상 패치")]
        [Tooltip("끄면 패치 표시·바이옴 소리·(5단계) 속도·바이옴 전용 오브젝트가 모두 꺼집니다.")]
        public bool biomesEnabled = true;

        [Tooltip("검증용 임시 정의 A/B. 실제 바이옴은 에셋을 추가해 끼웁니다.")]
        public BiomeAsset[] biomeDefinitions;

        [Tooltip("같은 재질 영역이 이 면적(㎡) 이상이면 보강 대상")]
        [Min(0)]
        public float biomeRegionMinimumArea = 2f;

        [Tooltip("또는 관측 면적의 이 비율 이상이면 보강 대상")]
        [Range(0, 1)]
        public float biomeRegionMinimumShare = .4f;

        [Tooltip("굴 표시 반지름에 더하는 제외 여유(m)")]
        [Min(0)]
        public float biomeHoleMargin = .3f;

        [Tooltip("패치끼리 최소 간격(m)")]
        [Min(0)]
        public float biomePatchGap = .3f;

        [Range(1, 8)]
        public int biomePatchesPerRegion = 2;

        [Range(1, 16)]
        public int biomeMaximumPatches = 4;

        [Tooltip("영역 면적 대비 패치가 차지할 수 있는 최대 비율")]
        [Range(0, 1)]
        public float biomeCoverageShare = .35f;

        [Tooltip("일반 속도로 예상 경로가 패치 안에 연속으로 머무는 최소 시간(초)")]
        [Min(.5f)]
        public float biomeMinimumTraverseSeconds = 3f;

        [Tooltip("패치 기본 면적(㎡). 큰 영역에서는 영역 면적 비율에 따라 증가")]
        [Min(.05f)]
        public float biomePatchTargetArea = .8f;

        [Tooltip("같은 바닥색 영역 면적 대비 패치 하나의 목표 비율")]
        [Range(0, 1)]
        public float biomePatchAreaShare = .175f;

        [Min(.05f)]
        public float biomeMaximumPatchArea = 3f;

        [Min(1)]
        public int biomeMinimumWidthCells = 3;

        [Header("바이옴 모양 / 인접 배치")]
        [Min(.01f)]
        public float biomeStretchMinimum = 1.15f,
            biomeStretchMaximum = 1.45f;

        [Min(.01f)]
        public float biomeNoiseWorldSize = .4f;

        [Min(0)]
        public float biomeNoiseStrength = 2.5f,
            biomeRouteAttraction = 3,
            biomeSameTypeDistance = .5f;

        [Min(1)]
        public int biomeAttemptsPerPatch = 6;

        [Tooltip("굴 사이 경로에서 이 거리(m) 안은 만점")]
        [Min(0)]
        public float biomeRouteNear = .2f;

        [Tooltip("경로에서 이 거리(m) 밖은 후보에서 제외")]
        [Min(.1f)]
        public float biomeRouteBand = 1f;

        [Tooltip(
            "새 소리 슬롯이 이 시간 이상 유지돼야 전환 (칸 경계 왕복 방지). 숨 찬 속도의 최소 통과 시간보다 짧아야 합니다."
        )]
        [Min(0)]
        public float soundSwitchHoldSeconds = .4f;

        [Tooltip("패치 가장자리 페이드 폭(m). 셀 크기의 5~45% 범위로 적용합니다.")]
        [UnityEngine.Serialization.FormerlySerializedAs("biomeEdgeWidth")]
        [Range(0, .05f)]
        public float biomeFeatherWidth = .02f;
        public BiomeDecorationSettings biomeDecorations = new BiomeDecorationSettings();

        [Tooltip("5단계: 바이옴 속도 배율을 이동 소리 피치에도 반영")]
        public bool biomeSpeedAffectsPitch = true;

        [Tooltip("속도 0.5배일 때 피치")]
        [Range(.5f, 1)]
        public float biomePitchMinimum = .85f;

        [Tooltip("속도 1.5배일 때 피치")]
        [Range(1, 2)]
        public float biomePitchMaximum = 1.2f;
        public BiomeSettings BiomeRules =>
            new BiomeSettings
            {
                RegionMinimumArea = biomeRegionMinimumArea,
                RegionMinimumShare = biomeRegionMinimumShare,
                HoleExclusionRadius = holeVisualDiameter * .5f + biomeHoleMargin,
                ObstacleRadius = obstacleRadius,
                PatchGap = biomePatchGap,
                PatchesPerRegion = biomePatchesPerRegion,
                MaximumPatches = biomeMaximumPatches,
                MinimumWidthCells = biomeMinimumWidthCells,
                CoverageShare = biomeCoverageShare,
                MinimumTraverseSeconds = biomeMinimumTraverseSeconds,
                PatchTargetArea = biomePatchTargetArea,
                PatchAreaShare = biomePatchAreaShare,
                MaximumPatchArea = biomeMaximumPatchArea,
                RouteNear = biomeRouteNear,
                RouteBand = biomeRouteBand,
                StretchMinimum = biomeStretchMinimum,
                StretchMaximum = biomeStretchMaximum,
                NoiseWorldSize = biomeNoiseWorldSize,
                NoiseStrength = biomeNoiseStrength,
                RouteAttraction = biomeRouteAttraction,
                SameBiomeDistance = biomeSameTypeDistance,
                AttemptsPerPatch = biomeAttemptsPerPatch,
                MoleSpeed = normalSpeed,
            };

        [Header("터치 오브젝트 (4단계) · 쫓기·끌기")]
        [Tooltip("끄면 배치·터치·Usable 판정이 모두 꺼지고 터치 전용 입력을 고를 수 없습니다.")]
        public bool objectsEnabled = true;

        [Tooltip("정의 에셋. 임시 2종으로 시작해 10종을 추가합니다.")]
        public InteractiveObjectAsset[] objectDefinitions;

        [Tooltip("관측 면적 이 넓이(㎡)당 오브젝트 1개 (최소 2, 최대 objectMaximum)")]
        [Min(.5f)]
        public float objectAreaPerObject = 2f;

        [Range(2, 16)]
        public int objectMaximum = 8;

        [Tooltip("이 면적(㎡) 이상인 바이옴 패치에는 쫓기·끌기 하나씩 2개")]
        [Min(.1f)]
        public float objectDoublePatchArea = .8f;

        [Tooltip("굴 중심에서 이 거리(m) 안에는 놓지 않음")]
        [Min(0)]
        public float objectHoleMargin = .5f;

        [Tooltip("오브젝트끼리 최소 간격(m)")]
        [Min(0)]
        public float objectSpacing = .8f;

        [Tooltip("현실 장애물에서 이 거리(m) 안에는 놓지 않음 / 플레이 중 이 안에 장애물이 등록되면 Blocked")]
        [Min(0)]
        public float objectObstacleMargin = .6f;

        [Tooltip("경로에서 이 거리(m) 안은 경로 위라 제외")]
        [Min(0)]
        public float objectRouteNear = .2f;

        [Tooltip("경로에서 이 거리(m)까지 만점")]
        [Min(0)]
        public float objectRouteFull = .5f;

        [Tooltip("경로에서 이 거리(m) 밖은 후보 제외")]
        [Min(.1f)]
        public float objectRouteBand = .8f;

        [Tooltip("플레이어와 오브젝트 최대 터치 거리(m). 0이면 무제한")]
        [Min(0)]
        public float objectTouchRange = 0;

        [Tooltip("같은 오브젝트 재탭 무시 시간(초)")]
        [Min(0)]
        public float objectRetapSeconds = .25f;

        [Tooltip("끌렸을 때 두더지 위치에서 나는 소리. 비어 있으면 임시 톤")]
        public AudioClip lureCueClip;

        [Range(0, 1)]
        public float lureCueVolume = .5f;
        public InteractiveObjectSettings ObjectRules =>
            new InteractiveObjectSettings
            {
                AreaPerObject = objectAreaPerObject,
                Maximum = objectMaximum,
                DoublePatchArea = objectDoublePatchArea,
                HoleMargin = objectHoleMargin,
                HoleVisualRadius = holeVisualDiameter * .5f,
                Spacing = objectSpacing,
                ObstacleMargin = objectObstacleMargin,
                RouteNear = objectRouteNear,
                RouteFull = objectRouteFull,
                RouteBand = objectRouteBand,
            };
    }
}
