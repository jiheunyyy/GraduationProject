using System;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    // One round: its timing, the light, the voice, the sensors, and the rules built from them and from the target.
    public sealed partial class GameSettings
    {
        [Header("라운드")]
        public float confirmationSeconds = 10;
        public int flashUses = 2;
        public float flashRange = 2;

        [Tooltip("화면 중앙 판정 사각형의 가로·세로 비율")]
        public Vector2 flashCentralViewportSize = new Vector2(0.4f, 0.4f);

        [Header("음성 놀래키기")]
        [Tooltip("등록한 놀래킬 말과 들은 말의 자모 유사도가 이 값 이상이면 인정합니다. 낮을수록 넓게 허용")]
        [Range(.3f, 1)]
        public float voiceSimilarity = .6f;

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
    }
}
