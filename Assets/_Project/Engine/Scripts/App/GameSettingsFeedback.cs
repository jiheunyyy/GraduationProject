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

    // What the player is given back: the torch and the field's light, the sounds, and the vibration of each floor.
    public sealed partial class GameSettings
    {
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

        [Header("2D UI 효과음 (비어 있으면 임시 소리)")]
        public AudioClip scareClip,
            successClip,
            failureClip,
            flashClip;

        [Range(0, 1)]
        public float uiVolume = .3f;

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
        public float undergroundAudioHeight = -0.08f;

        public MaterialFeedback Feedback(FloorMaterial material)
        {
            if (materials != null)
                foreach (var entry in materials)
                    if (entry != null && entry.material == material)
                        return entry;
            return null;
        }
    }
}
