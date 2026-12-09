using System;
using UnityEngine;

namespace ArHunt
{
    [Serializable]
    public sealed class HuntCreatureSettings
    {
        [Header("이동 / 도망")]
        public float overlappingDirectionDegrees = 45,
            escapePathSampleLength = .5f,
            minimumEscapeDistance = 1.5f;
        public float escapeConeDegrees = 90,
            obstacleBlockDegrees = 30,
            escapeDirectionTieDegrees = 30;

        [Min(0)]
        public float underfootDistance = .4f,
            playerPassMargin = .05f;

        [Min(.001f)]
        public float normalSpeed = .1f;
        public float exhaustedSpeedMultiplier = 2,
            destinationRetrySeconds = 1;

        [Header("숨 / 자극 / 포획")]
        public float fullBreathSeconds = 100,
            scareBreathLoss = .2f,
            exhaustedThreshold = .25f;
        public float startledPauseSeconds = 2.5f,
            recoveryDelaySeconds = 3,
            trapCaptureBreath = .5f,
            stompRange = .8f;

        [Header("지상 등장")]
        public float surfaceWaitSeconds = 5,
            noFlashEmergenceSeconds = 1.5f;
        public float emergenceSeconds = .6f,
            submergeSeconds = .5f,
            recoveredBreath = .6f;

        [Header("모델 (프리팹 원본 단위)")]
        [Min(.01f)]
        public float modelReferenceDiameter = .75f;

        [Min(.01f)]
        public float modelScaleMultiplier = 1;
        public Vector3 modelEuler;
        public float hiddenHeight = -.84f,
            surfaceHeight = -.505f;
        public Vector3 emergenceStretch = new Vector3(.08f, -.05f, .08f);

        [Header("접지 그림자 (m)")]
        [Tooltip("접지 그림자의 실제 지름. 모델 크기는 modelReferenceDiameter와 modelScaleMultiplier로 조절합니다.")]
        [UnityEngine.Serialization.FormerlySerializedAs("moleVisualDiameter")]
        [Min(.01f)]
        public float contactShadowDiameter = .168f;
        public bool clipToBurrow = true;

        [Header("지상 등장 소리")]
        public AudioClip emergeClip;

        [Range(0, 1)]
        public float emergeVolume = .6f;
    }
}
