using System;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    [Serializable]
    public sealed class MaterialFeedback
    {
        public FloorMaterial material;
        public AudioClip movementLoop;
        public int[] vibrationMilliseconds;
        public float[] vibrationAmplitudes;

        public MaterialFeedback(FloorMaterial material, int[] durations, float[] amplitudes)
        {
            this.material = material;
            vibrationMilliseconds = durations;
            vibrationAmplitudes = amplitudes;
        }
    }

    [CreateAssetMenu(menuName = "AR Hunt/Game Settings")]
    public sealed class GameSettings : ScriptableObject
    {
        [Header("화면 문구")]
        [Tooltip("이 게임의 화면에 나오는 문구입니다. 코드는 여기 적힌 문구만 보여 줍니다.")]
        public UiText text;

        [Header("보스전 시스템 테스트")]
        public MonsterDefinition testBoss;
        public MonsterDefinition huntTarget;

        // huntTarget is the authored choice (the asset's field). Once a session has bound a target - a runtime copy
        // this object made and must release - that copy is the one hunted, whatever is written to the field
        // afterwards: models and rules already built on it must not be mixed with another monster's. A new target
        // goes through ReplaceHuntTarget (VerifyFieldIsolation holds this).
        [NonSerialized]
        MonsterDefinition runtimeHuntTarget;
        public MonsterDefinition HuntTarget => runtimeHuntTarget ? runtimeHuntTarget : huntTarget;

        public void ReplaceHuntTarget(MonsterDefinition definition)
        {
            if (!definition)
                throw new ArgumentNullException(nameof(definition));
            var errors = new System.Collections.Generic.List<string>(definition.ValidationErrors());
            if (!definition.huntProfile)
                errors.Add("A hunt profile is required.");
            if (
                definition.hunt == null
                || !float.IsFinite(definition.hunt.modelReferenceDiameter)
                || definition.hunt.modelReferenceDiameter <= 0
                || !float.IsFinite(definition.hunt.modelScaleMultiplier)
                || definition.hunt.modelScaleMultiplier <= 0
            )
                errors.Add("Check the size settings of the hunt model.");
            if (errors.Count > 0)
                throw new InvalidOperationException(string.Join("\n", errors));
            definition.portrait?.Validate(definition.Portrait);
            var next = definition.CreateRuntimeCopy();
            var old = runtimeHuntTarget;
            runtimeHuntTarget = next;
            huntTarget = next;
            if (old)
                old.ReleaseRuntimeCopy();
        }

        /// <summary>One owned snapshot for preparation, models, rules and captured combat throughout this session.</summary>
        public GameSettings CreateHuntSessionCopy()
        {
            var copy = Instantiate(this);
            copy.hideFlags = HideFlags.HideAndDontSave;
            copy.runtimeHuntTarget = HuntTarget.CreateRuntimeCopy();
            copy.huntTarget = copy.runtimeHuntTarget;
            return copy;
        }

        public void ReleaseHuntSessionCopy()
        {
            if (hideFlags != HideFlags.HideAndDontSave)
                return;
            if (runtimeHuntTarget)
                runtimeHuntTarget.ReleaseRuntimeCopy();
            Destroy(this);
        }

        public HuntCreatureSettings HuntTargetSettings =>
            HuntTarget
                ? HuntTarget.hunt
                    ?? throw new InvalidOperationException(
                        $"Hunt Target '{HuntTarget.name}' has no Hunt Profile."
                    )
                : throw new InvalidOperationException("Assign a Hunt Target.");

        /// <summary>Data assets the opening screen, hunt and battles need. Checked once at startup so a missing
        /// reference fails before play instead of at the first capture or boss button.</summary>
        public void ValidateDataAssets()
        {
            if (!huntTarget)
                throw new InvalidOperationException("GameSettings: assign a Hunt Target.");
            if (!testBoss)
                throw new InvalidOperationException("GameSettings: assign a Test Boss.");
            if (!attackSpells)
                throw new InvalidOperationException("GameSettings: assign an Attack Spell Database.");
            if (!itemLoadout)
                throw new InvalidOperationException("GameSettings: assign an Item Loadout.");
            if (!handRecognition)
                throw new InvalidOperationException("GameSettings: assign the Hand Recognition settings.");
            if (!text)
                throw new InvalidOperationException("GameSettings: assign a UI Text.");
            if (questsEnabled && !questDatabase)
                throw new InvalidOperationException("GameSettings: assign a Quest Database.");
            var errors = attackSpells.ValidationErrors(playerBattle.maximumCombo);
            if (errors.Count > 0)
                throw new InvalidOperationException(
                    attackSpells.name
                        + ":"
                        + System.Environment.NewLine
                        + string.Join(System.Environment.NewLine, errors)
                );
        }

        public PlayerBattleSettings playerBattle = new PlayerBattleSettings();
        public AttackSpellDatabase attackSpells;
        public ItemLoadout itemLoadout;
        public QuestDatabase questDatabase;
        public HandRecognitionSettings handRecognition;

        [Header("게임판 (m / 제곱미터)")]
        [Min(0.01f)]
        public float cellSize = 0.1f;

        [Min(0)]
        public float mergeHeightTolerance = 0.05f;

        [Min(0)]
        public float walkableDistance = 1f;

        [Min(0)]
        public float boundsMargin = 0.1f;
        public Vector2 desktopFloorSize = new Vector2(6, 6);
        public bool desktopMaterialZones = true;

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

        [Header("공통 준비 / 성능")]
        public float confirmationSeconds = 10;

        [Range(15, 60)]
        public int mobileFrameRate = 30;

        [Min(.1f)]
        public float idleDepthInterval = .5f;

        public float overlappingDirectionDegrees
        {
            get => HuntTargetSettings.overlappingDirectionDegrees;
            set => HuntTargetSettings.overlappingDirectionDegrees = value;
        }

        public float escapePathSampleLength
        {
            get => HuntTargetSettings.escapePathSampleLength;
            set => HuntTargetSettings.escapePathSampleLength = value;
        }

        public float minimumEscapeDistance
        {
            get => HuntTargetSettings.minimumEscapeDistance;
            set => HuntTargetSettings.minimumEscapeDistance = value;
        }

        [Tooltip(
            "놀랐을 때 첫 이동 방향이 소리 반대 방향 좌우 이 각도 안인 길만 도망 후보입니다. 플레이어(소리 위치) 곁을 지나가는 길은 막힌 길로 보고, 남은 길 중 굴 방향이 소리 반대 방향과 가장 잘 맞는 굴(덫 포함)로 도망갑니다."
        )]
        public float escapeConeDegrees
        {
            get => HuntTargetSettings.escapeConeDegrees;
            set => HuntTargetSettings.escapeConeDegrees = value;
        }

        [Tooltip(
            "두더지에서 볼 때 물건 방향 좌우 이 각도 안에 있고 물건보다 먼 굴은 목적지로 고르지 않습니다(다른 선택지가 없을 때만 허용)."
        )]
        public float obstacleBlockDegrees
        {
            get => HuntTargetSettings.obstacleBlockDegrees;
            set => HuntTargetSettings.obstacleBlockDegrees = value;
        }

        [Tooltip(
            "놀라서 덫 굴로 향하던 두더지가 덫 반경에 들어갈 때 숨이 이 값 이하이면 성공. 초과면 지나쳐 계속 이동합니다."
        )]
        public float trapCaptureBreath
        {
            get => HuntTargetSettings.trapCaptureBreath;
            set => HuntTargetSettings.trapCaptureBreath = value;
        }

        [Tooltip(
            "도망 굴의 방향 차이가 이 각도 이내면 소리에서 더 먼 굴을 고릅니다. 같은 쪽의 가까운 굴이 그 너머의 덫을 가리지 않게 합니다."
        )]
        public float escapeDirectionTieDegrees
        {
            get => HuntTargetSettings.escapeDirectionTieDegrees;
            set => HuntTargetSettings.escapeDirectionTieDegrees = value;
        }

        public float normalSpeed
        {
            get => HuntTargetSettings.normalSpeed;
            set => HuntTargetSettings.normalSpeed = value;
        }

        public float exhaustedSpeedMultiplier
        {
            get => HuntTargetSettings.exhaustedSpeedMultiplier;
            set => HuntTargetSettings.exhaustedSpeedMultiplier = value;
        }

        public float fullBreathSeconds
        {
            get => HuntTargetSettings.fullBreathSeconds;
            set => HuntTargetSettings.fullBreathSeconds = value;
        }

        public float scareBreathLoss
        {
            get => HuntTargetSettings.scareBreathLoss;
            set => HuntTargetSettings.scareBreathLoss = value;
        }

        public float exhaustedThreshold
        {
            get => HuntTargetSettings.exhaustedThreshold;
            set => HuntTargetSettings.exhaustedThreshold = value;
        }

        public float startledPauseSeconds
        {
            get => HuntTargetSettings.startledPauseSeconds;
            set => HuntTargetSettings.startledPauseSeconds = value;
        }

        public float destinationRetrySeconds
        {
            get => HuntTargetSettings.destinationRetrySeconds;
            set => HuntTargetSettings.destinationRetrySeconds = value;
        }

        public float recoveryDelaySeconds
        {
            get => HuntTargetSettings.recoveryDelaySeconds;
            set => HuntTargetSettings.recoveryDelaySeconds = value;
        }

        [Header("굴 배치 / 디버그")]
        [Min(.05f)]
        public float debugRefreshSeconds = .25f;

        [Header("음성 놀래키기")]
        [Tooltip("등록한 놀래킬 말과 들은 말의 자모 유사도가 이 값 이상이면 인정합니다. 낮을수록 넓게 허용")]
        [Range(.3f, 1)]
        public float voiceSimilarity = .6f;

        public float stompRange
        {
            get => HuntTargetSettings.stompRange;
            set => HuntTargetSettings.stompRange = value;
        }

        [Header("장애물 / 빛")]
        public float obstacleRadius = 0.3f;
        public float obstacleMinimumHeight = 0.1f;

        [Header("현실 물건 인식 · 물건은 상자 버튼으로 직접 등록 (자동 등록은 2026-10-31 삭제)")]
        [Tooltip(
            "상자 버튼으로 등록할 때 + 주변 이 반경(m) 안의 솟은 깊이 점으로 물건 외곽선을 그립니다. 못 찾으면 원으로 표시합니다."
        )]
        [Min(.05f)]
        public float obstacleOutlineSearchRadius = .4f;

        [Tooltip("외곽선에 쓰는 깊이 점의 최소 바닥 위 높이(m). 작은 물건도 잡히도록 자동 인식 기준보다 낮습니다.")]
        [Min(.01f)]
        public float obstacleOutlineMinimumHeight = .06f;

        [Tooltip("외곽선을 만들 때 모아 두는 최근 깊이 프레임 시간(초).")]
        [Min(.1f)]
        public float obstacleOutlineSeconds = .5f;

        [Tooltip("실제 손·물건이 굴과 두더지 앞에 오면 가려지게 합니다(AR 깊이 가림).")]
        public bool arOcclusion = true;

        [Header("손 전경 가림 · 바닥 색상 판정과 독립")]
        [Tooltip("손 전경 가림 표시만 제어합니다. 꺼도 가위바위보 입력 인식은 계속합니다.")]
        public bool handForeground = true;

        [Range(128, 640)]
        public int handImageLongEdge = 320;

        [Range(.033f, .2f)]
        public float handFrameInterval = .05f;

        [Tooltip("손이 보이지 않는 동안의 인식 간격(초). 손이 다시 보이면 위 간격으로 돌아갑니다. 발열을 줄입니다.")]
        [Range(.05f, .5f)]
        public float handIdleFrameInterval = .15f;

        [Tooltip("손목 뒤로 팔뚝까지 가립니다(손과 이어진 같은 색만).")]
        public bool handForearm = true;

        [Tooltip("인식이 늦은 만큼 손이 움직인 쪽으로 가림을 밀어 그립니다. 0이면 끕니다.")]
        [Range(0, 1.5f)]
        public float handMotionPrediction = 1f;

        [Tooltip(
            "손 가장자리를 화면 해상도의 카메라 색으로 다시 판정합니다(GPU). 끄면 낮은 해상도 마스크를 그대로 씁니다."
        )]
        public bool handEdgeRefine = true;

        [Tooltip(
            "가장자리 판정에서 손 색 범위를 이만큼 넓힙니다. 화면에 그려진 카메라 색과 인식에 쓴 색의 작은 차이를 흡수합니다."
        )]
        [Range(0, 10)]
        public float handEdgeSlack = 3f;

        [Range(.08f, .4f)]
        public float handMaskMaximumAge = .2f;

        [Tooltip("가림을 켤 때 굴 모델을 실제 바닥보다 이만큼 띄워 바닥 깊이 잡음에 깜빡이지 않게 합니다(m).")]
        [Range(0, .05f)]
        public float holeOcclusionLift = .015f;
        public UnityEngine.XR.ARSubsystems.EnvironmentDepthMode arOcclusionDepthMode = UnityEngine
            .XR
            .ARSubsystems
            .EnvironmentDepthMode
            .Medium;

        [Range(0, 255)]
        public int obstacleDepthConfidence = 128;

        [Min(.01f)]
        public float obstacleSampleInterval = .15f;

        [Min(.01f)]
        public float obstacleMinimumDepth = .25f,
            obstacleScanRange = 3;

        [Min(.01f)]
        public float obstacleMaximumHeight = 1.2f;

        [Min(.01f)]
        public float obstacleConfidenceTimeTolerance = .03f,
            obstacleCameraTimeTolerance = .1f;

        [Tooltip("높이 지도에서 제외할 플레이어 바닥 위치 주변 반경(m). 폰을 든 사람의 다리를 물건으로 오인하지 않게")]
        [Min(0)]
        public float obstaclePlayerExclusionRadius = .5f;

        [Min(1)]
        public int obstacleScanColumns = 80,
            obstacleScanRows = 60;

        [Min(.01f)]
        public float obstacleClusterCell = .1f,
            obstacleMaximumWidth = .8f;

        [Min(1)]
        public int obstacleMinimumSamples = 5,
            obstacleStableFrames = 3,
            obstacleMaximumCandidates = 24;

        [Min(.01f)]
        public float obstacleMatchDistance = .25f,
            obstacleHitGap = .4f,
            obstacleExpirySeconds = .75f;

        [Tooltip(
            "스캔 때의 높이보다 obstacleMinimumHeight 이상 높아진 상태가 이 시간 이상 유지되어야 새 물건으로 봅니다."
        )]
        [Min(.1f)]
        public float obstacleChangePersistSeconds = 1;

        [Tooltip("최근 관측 중 이 비율 이상이 높아져 있어야 합니다. 순간 잡음 제거")]
        [Range(.5f, 1)]
        public float obstacleChangeFraction = .75f;

        [Tooltip("붙어 있는 변화 칸(10cm)이 이 개수 이상이어야 물건으로 봅니다.")]
        [Min(1)]
        public int obstacleChangeMinimumCells = 3;

        [Tooltip("스캔 때 이 프레임 수 이상 본 칸만 비교합니다. 그 밖의 칸은 기존 환경으로 학습")]
        [Min(1)]
        public int obstacleReferenceFrames = 3;
        public int flashUses = 2;

        public float surfaceWaitSeconds
        {
            get => HuntTargetSettings.surfaceWaitSeconds;
            set => HuntTargetSettings.surfaceWaitSeconds = value;
        }

        public float noFlashEmergenceSeconds
        {
            get => HuntTargetSettings.noFlashEmergenceSeconds;
            set => HuntTargetSettings.noFlashEmergenceSeconds = value;
        }
        public float flashRange = 2;

        public float emergenceSeconds
        {
            get => HuntTargetSettings.emergenceSeconds;
            set => HuntTargetSettings.emergenceSeconds = value;
        }

        public float submergeSeconds
        {
            get => HuntTargetSettings.submergeSeconds;
            set => HuntTargetSettings.submergeSeconds = value;
        }

        public float recoveredBreath
        {
            get => HuntTargetSettings.recoveredBreath;
            set => HuntTargetSettings.recoveredBreath = value;
        }

        [Tooltip("화면 중앙 판정 사각형의 가로·세로 비율")]
        public Vector2 flashCentralViewportSize = new Vector2(0.4f, 0.4f);
        public bool skipOpening;

        [Header("실제 손전등 / 화면 효과")]
        [Min(.01f)]
        public float torchPulseSeconds = .25f;

        [Min(.01f)]
        public float torchTestSeconds = 2;

        [Min(.1f)]
        public float torchConfirmationTimeout = 1;

        [Min(.01f)]
        public float screenFlashSeconds = .12f;
        public bool torchScreenOnly;

        [Header("게임 필드 조명 · 스캔 조명 측정")]
        [Tooltip(
            "방향은 고정하고, 스캔에서 안정된 밝기·색감을 제한적으로 반영해요. 같은 배치의 다시하기에는 유지돼요."
        )]
        public bool fieldLightingEnabled = true;

        [Tooltip("고정 방향광 세기")]
        [Min(0)]
        public float defaultLightIntensity = 1f;

        [Tooltip("관측된 바닥 위 그림자 진하기(0 없음 ~ 1 검정)")]
        [Range(0, 1)]
        public float shadowStrength = .85f;

        [Header("바이옴 (3단계) · 같은 재질이 넓게 깔린 곳에 가상 패치")]
        [Tooltip("끄면 패치 표시·바이옴 소리·(5단계) 속도·바이옴 전용 오브젝트가 모두 꺼집니다.")]
        public bool biomesEnabled = true;

        [Tooltip("검증용 임시 정의 A/B. 실제 바이옴은 에셋을 추가해 끼웁니다.")]
        public BiomeDefinition[] biomeDefinitions;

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
        public InteractiveObjectDefinition[] objectDefinitions;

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

        [Header("퀘스트·점수 (확장 5단계)")]
        public bool questsEnabled = true;

        [Header("감지 센서 (확장 4단계)")]
        public bool sensorsEnabled = true;

        [Range(0, 4)]
        public int sensorLimit = 2;

        [Tooltip("진입 반경(m): 이 안으로 들어오면 알림")]
        [Min(.1f)]
        public float sensorEnterRadius = .35f;

        [Tooltip("이탈 여유(m): 진입 반경 + 이 값 밖으로 나가야 다시 알릴 수 있음")]
        [Min(0)]
        public float sensorExitMargin = .1f;

        [Min(0)]
        public float sensorSpacing = .3f;

        [Range(0, 1)]
        public float sensorVolume = .7f;
        public AudioClip sensorClip;

        [Header("2D UI 효과음 (비어 있으면 임시 소리)")]
        public AudioClip scareClip,
            successClip,
            failureClip,
            flashClip;

        [Range(0, 1)]
        public float uiVolume = .3f;

        public AudioClip emergeClip
        {
            get => HuntTargetSettings.emergeClip;
            set => HuntTargetSettings.emergeClip = value;
        }

        public float emergeVolume
        {
            get => HuntTargetSettings.emergeVolume;
            set => HuntTargetSettings.emergeVolume = value;
        }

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

        [Header("소리 / 진동 패턴")]
        [Range(0, 1)]
        public float movementVolume = 0.35f;
        public float audioNearDistance = 0.2f,
            audioFarDistance = 3f;

        [Tooltip("거리 감쇠 곡선의 지수. 클수록 가까울 때와 멀 때의 크기 차이가 커집니다(2 = 기존).")]
        [Range(1, 5)]
        public float audioFalloffPower = 3;

        [Tooltip("audioFarDistance보다 멀어도 이 비율만큼은 들리게 합니다(완전히 끊기지 않게).")]
        [Range(0, .5f)]
        public float audioMinimumGain = .05f;
        public float audioCrossfadeSeconds = 0.3f;
        public float hapticNearDistance = 0.2f,
            hapticFarDistance = 3;

        [Range(0, 1)]
        public float maximumHapticAmplitude = 0.85f;
        public MaterialFeedback[] materials =
        {
            new MaterialFeedback(FloorMaterial.Water, new[] { 100, 140, 100, 160 }, new[] { .25f, .55f, .25f, 0f }),
            new MaterialFeedback(FloorMaterial.Wood, new[] { 45, 240 }, new[] { 1f, 0f }),
            new MaterialFeedback(
                FloorMaterial.Grass,
                new[] { 20, 65, 25, 95, 18, 180 },
                new[] { .3f, 0f, .4f, 0f, .25f, 0f }
            ),
            new MaterialFeedback(FloorMaterial.Earth, new[] { 180, 220 }, new[] { .65f, 0f }),
            new MaterialFeedback(
                FloorMaterial.Sand,
                new[] { 12, 22, 12, 22, 12, 22, 12, 160 },
                new[] { .4f, 0f, .4f, 0f, .4f, 0f, .4f, 0f }
            ),
            new MaterialFeedback(
                FloorMaterial.Stone,
                new[] { 25, 70, 25, 70, 25, 230 },
                new[] { .9f, 0f, .9f, 0f, .9f, 0f }
            ),
        };

        [Header("PC 조작 / 확인 화면")]
        public float desktopMoveSpeed = 1.5f;
        public float desktopEyeHeight = 1.2f;

        [Range(-75, 80)]
        public float desktopInitialPitch = 15;
        public float mouseSensitivity = 0.12f;
        public float desktopReach = 7;
        public float undergroundAudioHeight = -0.08f;

        [Header("굴 / 두더지 표시 크기 (m, 경로 회피 반경과 별도)")]
        [Min(.01f)]
        public float holeVisualDiameter = .2f;

        public float contactShadowDiameter
        {
            get => HuntTargetSettings.contactShadowDiameter;
            set => HuntTargetSettings.contactShadowDiameter = value;
        }
        public bool debugInitiallyVisible;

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

        public MaterialFeedback Feedback(FloorMaterial material)
        {
            if (materials != null)
                foreach (var entry in materials)
                    if (entry != null && entry.material == material)
                        return entry;
            return null;
        }

        public HuntRules CreateHuntRules(int holes)
        {
            var rules = new HuntRules
            {
                HoleRadius = otherHoleAvoidanceRadius,
                ObstacleRadius = obstacleRadius,
                HolePlacementExclusionRadius = holePlacementExclusionDiameter * .5f,
                DirectionOverlap = overlappingDirectionDegrees,
                EscapeSampleLength = escapePathSampleLength,
                EscapeTieDegrees = escapeDirectionTieDegrees,
                UnderfootDistance = HuntTargetSettings.underfootDistance,
                PlayerPassMargin = HuntTargetSettings.playerPassMargin,
                MinimumEscapeDistance = minimumEscapeDistance,
                EscapeConeDegrees = escapeConeDegrees,
                ObstacleBlockDegrees = obstacleBlockDegrees,
                TrapCaptureBreath = trapCaptureBreath,
                Speed = normalSpeed,
                ExhaustedMultiplier = exhaustedSpeedMultiplier,
                BreathSeconds = fullBreathSeconds,
                ScareLoss = scareBreathLoss,
                Threshold = exhaustedThreshold,
                PauseSeconds = startledPauseSeconds,
                RetrySeconds = destinationRetrySeconds,
                RecoverySeconds = recoveryDelaySeconds,
                StompRange = stompRange,
                ObstacleLimit = ObstacleLimitForHoles(holes),
            };
            rules.Validate();
            return rules;
        }

        /// <summary>Session hook: a product may supply the round's items (owned stock). Null keeps the fixed loadout.</summary>
        [NonSerialized]
        public Func<HuntInventory> inventorySource;

        HuntInventory CreateHuntInventory() => inventorySource?.Invoke() ?? itemLoadout.CreateInventory();

        public RoundRules CreateRoundRules()
        {
            var rules = new RoundRules
            {
                Confirmation = confirmationSeconds,
                Emergence = emergenceSeconds,
                Submerge = submergeSeconds,
                WaitForLight = surfaceWaitSeconds,
                NoLightEmergence = noFlashEmergenceSeconds,
                LightUses = flashUses,
                LightRange = flashRange,
                RestoredBreath = recoveredBreath,
                CentralViewport = flashCentralViewportSize,
                InventoryFactory = itemLoadout
                    ? CreateHuntInventory
                    : throw new InvalidOperationException("Assign an Item Loadout."),
                Sensors = new SensorRules
                {
                    Limit = sensorsEnabled ? sensorLimit : 0,
                    EnterRadius = sensorEnterRadius,
                    ExitRadius = sensorEnterRadius + sensorExitMargin,
                    MinimumSpacing = sensorSpacing,
                },
            };
            rules.Validate(exhaustedThreshold);
            return rules;
        }

        public void ValidateFoundation()
        {
            if (
                recommendedScanArea < minimumArea
                || float.IsNaN(recommendedScanArea)
                || float.IsInfinity(recommendedScanArea)
                || maximumScanArea > 0 && maximumScanArea < recommendedScanArea
                || float.IsNaN(maximumScanArea)
                || float.IsInfinity(maximumScanArea)
                || cellSize < 0.01f
                || float.IsNaN(cellSize)
                || float.IsInfinity(cellSize)
                || desktopFloorSize.x < cellSize * 2
                || desktopFloorSize.y < cellSize * 2
                || float.IsNaN(desktopFloorSize.x)
                || float.IsNaN(desktopFloorSize.y)
                || float.IsInfinity(desktopFloorSize.x)
                || float.IsInfinity(desktopFloorSize.y)
                || normalSpeed <= 0
                || desktopEyeHeight <= 0
                || audioFarDistance <= audioNearDistance
            )
                throw new InvalidOperationException(
                    "GameSettings: check cell size, floor size, speed, eye height and audio distances."
                );
            // The switch hold must be shorter than the shortest biome traverse, even at the tired speed, or a patch could pass unheard.
            if (
                biomesEnabled
                && soundSwitchHoldSeconds >= biomeMinimumTraverseSeconds / Mathf.Max(1, exhaustedSpeedMultiplier)
            )
                throw new InvalidOperationException(
                    "GameSettings: soundSwitchHoldSeconds must be below biomeMinimumTraverseSeconds / exhaustedSpeedMultiplier."
                );
            // Stage 5: a biome may slow the mole to a crawl or speed it up, but never stop it or make a patch unhearable.
            if (biomeDefinitions != null)
                foreach (var b in biomeDefinitions)
                    if (b && (b.speedMultiplier < .25f || b.speedMultiplier > 3 || float.IsNaN(b.speedMultiplier)))
                        throw new InvalidOperationException(
                            $"GameSettings: biome '{b.Id}' speedMultiplier must be within 0.25~3."
                        );
        }
    }
}
