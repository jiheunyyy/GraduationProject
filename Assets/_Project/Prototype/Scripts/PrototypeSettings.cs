using System;
using MoleHunt.Prototype.Core;
using UnityEngine;

namespace MoleHunt.Prototype
{
    public enum StompInputMode { MicrophoneWithMotion, BackDoubleTap }

    [Serializable]
    public sealed class MaterialFeedback
    {
        public FloorMaterial material;
        public AudioClip movementLoop;
        public int[] vibrationMilliseconds;
        public float[] vibrationAmplitudes;
        public MaterialFeedback(FloorMaterial material, int[] durations, float[] amplitudes)
        { this.material = material; vibrationMilliseconds = durations; vibrationAmplitudes = amplitudes; }
    }

    [CreateAssetMenu(menuName = "Mole Hunt/Prototype Settings")]
    public sealed class PrototypeSettings : ScriptableObject
    {
        [Header("게임판 (m / 제곱미터)")]
        [Min(0.01f)] public float cellSize = 0.1f;
        [Min(0)] public float mergeHeightTolerance = 0.05f;
        [Min(0)] public float walkableDistance = 1f;
        [Min(0)] public float boundsMargin = 0.1f;
        public Vector2 desktopFloorSize = new Vector2(6, 6);
        public bool desktopMaterialZones = true;
        [Range(0, 1)] public float minimumObservationConfidence = 0.7f;
        [Range(0, 1)] public float minimumColorConfidence = 0.6f;
        [Min(0)] public float minimumArea = 4;
        public float fourHoleArea = 6;
        public float fiveHoleArea = 9;
        public int smallBoardHoleCount = 3, mediumBoardHoleCount = 4, largeBoardHoleCount = 5;
        public int smallBoardObstacleLimit = 2, largeBoardObstacleLimit = 3;
        [Min(0)] public float holeEdgeMargin = 0.3f;
        [Min(0)] public float holeSpacing = 2;
        [Min(0)] public float otherHoleAvoidanceRadius = 0.4f;
        [Min(.001f)] public float holePlacementExclusionDiameter = .2f;

        [Header("두더지 행동 / 숨")]
        public float confirmationSeconds = 3;
        public float overlappingDirectionDegrees = 45;
        public float escapePathSampleLength = 0.5f;
        [Min(0)] public float minimumEscapeDistance = 1.5f;
        [Tooltip("놀랐을 때 소리 반대 방향 좌우 이 각도 안의 굴 중 경로가 가장 긴 굴로 도망갑니다. 안에 굴이 없으면 방향이 가장 잘 맞는 굴.")]
        [Range(0, 180)] public float escapeConeDegrees = 60;
        [Tooltip("소리 반대 방향 좌우 이 각도 안에 덫 굴이 있으면 거리와 상관없이 덫으로 도망갑니다.")]
        [Range(0, 180)] public float trapEscapeConeDegrees = 30;
        [Tooltip("두더지에서 볼 때 물건 방향 좌우 이 각도 안에 있고 물건보다 먼 굴은 목적지로 고르지 않습니다(다른 선택지가 없을 때만 허용).")]
        [Range(0, 180)] public float obstacleBlockDegrees = 30;
        [Tooltip("놀라서 덫 굴로 향하던 두더지가 덫 반경에 들어갈 때 숨이 이 값 이하이면 성공. 초과면 지나쳐 계속 이동합니다.")]
        [Range(.01f, 1)] public float trapCaptureBreath = .5f;
        [Tooltip("도망 방향의 최선 각도와 이 각도 이내면 경로가 짧은 굴을 선택합니다.")]
        [Range(0, 180)] public float escapeDirectionTieDegrees = 5;
        [Min(0.001f)] public float normalSpeed = 0.1f;
        public float exhaustedSpeedMultiplier = 2;
        public float fullBreathSeconds = 100;
        [Range(0, 1)] public float scareBreathLoss = 0.2f;
        [Range(0, 1)] public float exhaustedThreshold = 0.25f;
        public float startledPauseSeconds = 2.5f;
        public float destinationRetrySeconds = 1;
        public float recoveryDelaySeconds = 3;
        [Header("굴 배치 / 디버그")]
        public int behaviourSeed = 17;
        [Min(1)] public int placementAttempts = 120;
        [Min(.05f)] public float debugRefreshSeconds = .25f;

        [Header("발 구르기 / 센서")]
        public StompInputMode inputMode = StompInputMode.MicrophoneWithMotion;
        [Min(0.1f)] public float stompSensitivity = 1;
        [Range(1, 2)] public int stompRequiredImpacts = 2;
        public float consecutiveInputSeconds = 0.5f;
        public float motionEvidenceSeconds = 0.15f;
        public float stompRange = 2f;
        public float ambientWindowSeconds = 3;
        public float sensorWarmupSeconds = 1;
        public float minimumImpactRms = .008f;
        public float impactNoiseRatio = 3;
        public float motionThresholdG = .10f;
        [Range(.1f, 1)] public float motionThresholdDiscount = .65f;
        public float minimumImpactSeconds = .01f;
        public float maximumImpactSeconds = .16f;
        public float impactQuietSeconds = .035f;
        public float impactCooldownSeconds = .12f;
        public float backTapThresholdG = .7f;
        public float backTapMaximumSeconds = .10f;
        [Range(.1f, 1)] public float backTapAxisRatio = .65f;

        public ImpactRules CreateImpactRules(float sensitivity, int count)
        {
            var rules = new ImpactRules { Sensitivity = sensitivity, RequiredImpacts = count,
                AmbientSeconds = ambientWindowSeconds, WarmupSeconds = sensorWarmupSeconds,
                MinimumRms = minimumImpactRms, NoiseRatio = impactNoiseRatio,
                MotionThreshold = motionThresholdG, MotionDiscount = motionThresholdDiscount,
                MinimumDuration = minimumImpactSeconds, MaximumDuration = maximumImpactSeconds,
                QuietSeconds = impactQuietSeconds, Cooldown = impactCooldownSeconds,
                BackThreshold = backTapThresholdG, BackMaximumDuration = backTapMaximumSeconds,
                BackAxisRatio = backTapAxisRatio, PairSeconds = consecutiveInputSeconds, EvidenceSeconds = motionEvidenceSeconds };
            rules.Validate(); return rules;
        }

        [Header("장애물 / 빛")]
        public float obstacleRadius = 0.3f;
        public float obstacleMinimumHeight = 0.1f;
        [Header("현실 물건 인식 · 폰 시험 전 임시값")]
        public bool automaticObstacleRegistration = true;
        [Range(0, 255)] public int obstacleDepthConfidence = 128;
        [Min(.01f)] public float obstacleSampleInterval = .15f, obstacleSoundSampleInterval = .08f;
        [Min(.01f)] public float obstacleSoundPrioritySeconds = 1;
        [Min(.01f)] public float obstacleMinimumDepth = .25f, obstacleScanRange = 3;
        [Min(.01f)] public float obstacleMaximumHeight = 1.2f;
        [Min(.01f)] public float obstacleConfidenceTimeTolerance = .03f, obstacleCameraTimeTolerance = .1f;
        [Tooltip("자동 등록에서 제외할 플레이어 바닥 위치 주변 반경. 폰을 든 사람의 다리 오인식 방지")]
        [Min(0)] public float obstaclePlayerExclusionRadius = .5f;
        [Min(1)] public int obstacleScanColumns = 80, obstacleScanRows = 60;
        [Min(.01f)] public float obstacleClusterCell = .1f, obstacleMaximumWidth = .8f;
        [Min(1)] public int obstacleMinimumSamples = 5, obstacleStableFrames = 3, obstacleMaximumCandidates = 24;
        [Min(.01f)] public float obstacleMatchDistance = .25f, obstacleHitGap = .4f, obstacleExpirySeconds = .75f;
        public int flashUses = 2;
        public float surfaceWaitSeconds = 5;
        public float noFlashEmergenceSeconds = 1.5f;
        public float flashRange = 2;
        [Min(.01f)] public float emergenceSeconds = .6f;
        [Min(.01f)] public float submergeSeconds = .5f;
        [Range(0, 1)] public float recoveredBreath = 0.6f;
        [Tooltip("화면 중앙 판정 사각형의 가로·세로 비율")]
        public Vector2 flashCentralViewportSize = new Vector2(0.4f, 0.4f);
        public bool skipOpening;
        [Header("실제 손전등 / 화면 효과")]
        [Min(.01f)] public float torchPulseSeconds = .25f;
        [Min(.01f)] public float torchTestSeconds = 2;
        [Min(.1f)] public float torchConfirmationTimeout = 1;
        [Min(.01f)] public float screenFlashSeconds = .12f;
        public bool torchScreenOnly;
        [Header("2D UI 효과음 (비어 있으면 임시 소리)")]
        public AudioClip scareClip, successClip, failureClip, flashClip;
        [Range(0, 1)] public float uiVolume = .3f;

        [Header("AR 바닥 스캔 / 좌표 진단")]
        [Min(.05f)] public float floorScanInterval = .2f;
        [Range(8, 80)] public int floorScanColumns = 40;
        [Range(8, 60)] public int floorScanRows = 30;
        [Min(.2f)] public float floorScanRange = 3;
        [Range(0, 255)] public int floorDepthConfidence = 192;
        [Min(.001f)] public float floorFrameTolerance = .05f;
        [Min(1)] public int floorStableFrames = 2;
        [Min(1)] public float floorScanExtent = 20;
        [Range(.01f, 1)] public float floorColorSpread = .15f;
        public bool virtualMaterialZones;

        [Header("재질 색 분류 · 실제 색 연결됨 / 폰 좌표 검증 대기")]
        [Range(0, 30)] public float materialHueAmbiguityDegrees = 5;
        [Range(0, 1)] public float lowSaturationThreshold = 0.22f;
        [Range(0, 1)] public float sandBrightnessThreshold = 0.65f;
        public float waterHue = 220, brickHue = 0, grassHue = 120, earthHue = 40;

        [Header("소리 / 진동 패턴")]
        [Range(0, 1)] public float movementVolume = 0.35f;
        public float audioNearDistance = 0.2f, audioFarDistance = 8;
        public float audioCrossfadeSeconds = 0.3f;
        public float hapticNearDistance = 0.2f, hapticFarDistance = 3;
        [Range(0, 1)] public float maximumHapticAmplitude = 0.85f;
        public MaterialFeedback[] materials = {
            new MaterialFeedback(FloorMaterial.Water, new[] { 100, 140, 100, 160 }, new[] { .25f, .55f, .25f, 0f }),
            new MaterialFeedback(FloorMaterial.Brick, new[] { 45, 240 }, new[] { 1f, 0f }),
            new MaterialFeedback(FloorMaterial.Grass, new[] { 20, 65, 25, 95, 18, 180 }, new[] { .3f, 0f, .4f, 0f, .25f, 0f }),
            new MaterialFeedback(FloorMaterial.Earth, new[] { 180, 220 }, new[] { .65f, 0f }),
            new MaterialFeedback(FloorMaterial.Sand, new[] { 12, 22, 12, 22, 12, 22, 12, 160 }, new[] { .4f, 0f, .4f, 0f, .4f, 0f, .4f, 0f }),
            new MaterialFeedback(FloorMaterial.Stone, new[] { 25, 70, 25, 70, 25, 230 }, new[] { .9f, 0f, .9f, 0f, .9f, 0f })
        };

        [Header("PC 조작 / 확인 화면")]
        public float desktopMoveSpeed = 1.5f;
        public float desktopEyeHeight = 1.2f;
        [Range(-75, 80)] public float desktopInitialPitch = 15;
        public float mouseSensitivity = 0.12f;
        public float desktopReach = 7;
        public float undergroundAudioHeight = -0.08f;
        [Header("굴 / 두더지 표시 크기 (m, 경로 회피 반경과 별도)")]
        [Min(.01f)] public float holeVisualDiameter = .2f;
        [Min(.01f)] public float moleVisualDiameter = .14f;
        public bool debugInitiallyVisible;

        public int HoleCountForArea(float area)
        {
            const float epsilon = 0.0001f;
            if (area + epsilon < minimumArea) return 0;
            return area + epsilon >= fiveHoleArea ? largeBoardHoleCount :
                area + epsilon >= fourHoleArea ? mediumBoardHoleCount : smallBoardHoleCount;
        }
        public int ObstacleLimitForHoles(int count) => count == 0 ? 0 :
            count <= smallBoardHoleCount ? smallBoardObstacleLimit : largeBoardObstacleLimit;
        public MaterialFeedback Feedback(FloorMaterial material)
        {
            if (materials != null) foreach (var entry in materials) if (entry != null && entry.material == material) return entry;
            return null;
        }

        public HuntRules CreateHuntRules(int holes)
        {
            var rules = new HuntRules {
                HoleRadius = otherHoleAvoidanceRadius, ObstacleRadius = obstacleRadius,
                HolePlacementExclusionRadius = holePlacementExclusionDiameter * .5f,
                DirectionOverlap = overlappingDirectionDegrees, EscapeSampleLength = escapePathSampleLength,
                EscapeTieDegrees = escapeDirectionTieDegrees,
                MinimumEscapeDistance = minimumEscapeDistance, EscapeConeDegrees = escapeConeDegrees, TrapConeDegrees = trapEscapeConeDegrees,
                ObstacleBlockDegrees = obstacleBlockDegrees, TrapCaptureBreath = trapCaptureBreath,
                Speed = normalSpeed, ExhaustedMultiplier = exhaustedSpeedMultiplier, BreathSeconds = fullBreathSeconds,
                ScareLoss = scareBreathLoss, Threshold = exhaustedThreshold, PauseSeconds = startledPauseSeconds,
                RetrySeconds = destinationRetrySeconds, RecoverySeconds = recoveryDelaySeconds,
                StompRange = stompRange, ObstacleLimit = ObstacleLimitForHoles(holes)
            };
            rules.Validate(); return rules;
        }

        public RoundRules CreateRoundRules()
        {
            var rules = new RoundRules { Confirmation = confirmationSeconds, Emergence = emergenceSeconds,
                Submerge = submergeSeconds, WaitForLight = surfaceWaitSeconds, NoLightEmergence = noFlashEmergenceSeconds,
                LightUses = flashUses, LightRange = flashRange, RestoredBreath = recoveredBreath,
                CentralViewport = flashCentralViewportSize };
            rules.Validate(exhaustedThreshold); return rules;
        }

        public void ValidateFoundation()
        {
            if (cellSize < 0.01f || float.IsNaN(cellSize) || float.IsInfinity(cellSize)
                || desktopFloorSize.x < cellSize * 2 || desktopFloorSize.y < cellSize * 2
                || float.IsNaN(desktopFloorSize.x) || float.IsNaN(desktopFloorSize.y)
                || float.IsInfinity(desktopFloorSize.x) || float.IsInfinity(desktopFloorSize.y)
                || normalSpeed <= 0 || desktopEyeHeight <= 0 || audioFarDistance <= audioNearDistance)
                throw new InvalidOperationException("PrototypeSettings: check cell size, floor size, speed, eye height and audio distances.");
        }
    }
}
