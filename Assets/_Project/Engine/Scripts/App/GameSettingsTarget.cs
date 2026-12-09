using System;
using UnityEngine;

namespace ArHunt
{
    // The hunted monster: which one, the copy a session hunts, and its own values under the settings' names.
    public sealed partial class GameSettings
    {
        [Header("몰이 대상")]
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

        // The target's values under the settings' own names, so that what reads or tunes them need not ask which
        // monster is hunted. They are saved with the monster, not with this asset.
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

        public float stompRange
        {
            get => HuntTargetSettings.stompRange;
            set => HuntTargetSettings.stompRange = value;
        }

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

        public float contactShadowDiameter
        {
            get => HuntTargetSettings.contactShadowDiameter;
            set => HuntTargetSettings.contactShadowDiameter = value;
        }
    }
}
