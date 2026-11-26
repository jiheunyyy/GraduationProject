using System;
using UnityEngine;

namespace ArHunt.Core
{
    [Serializable]
    public sealed class ObjectPresentationSettings
    {
        [Header("소리 볼륨")]
        [Range(0, 1)]
        public float touchVolume = .6f,
            effectVolume = .6f,
            unavailableVolume = .25f;

        [Header("접지 그림자 (오브젝트 루트 기준 m)")]
        public bool automaticShadowBounds = true;

        [Min(.01f)]
        public float shadowScale = 1;
        public Vector2 shadowSize = new Vector2(.2f, .2f);
        public Vector2 shadowCenter;

        [Header("소진")]
        public Color depletedColor = new Color(.5f, .5f, .5f, 1);

        [Header("종 / 흔들기 (속도: rad/s, 각도: 도)")]
        [Min(.01f)]
        public float ringSeconds = 1.2f;
        public float ringSpeed = Mathf.PI * 6,
            ringAngle = 18;

        [Min(.01f)]
        public float wobbleSeconds = .9f;
        public float wobbleSpeed = Mathf.PI * 8,
            wobbleAngle = 7;

        [Min(0)]
        public float swingDamping = 2;

        [Header("넘어짐")]
        [Min(.01f)]
        public float toppleSeconds = .3f;
        public float toppleAngle = 80;

        [Header("점프")]
        [Min(.01f)]
        public float crouchSeconds = .08f,
            flightSeconds = .36f,
            landingSeconds = .14f;

        [Min(0)]
        public float jumpHeightRatio = .65f;
        public Vector3 crouchScale = new Vector3(.06f, -.12f, .06f);

        [Header("먹이 / 열매")]
        [Min(0)]
        public float foodVisibleSeconds = 3;

        [Min(1)]
        public int maximumVisibleStock = 3;

        [Min(.01f)]
        public float shakeSeconds = .4f;
        public float shakeSpeed = 40,
            shakeAngle = 6;

        [Min(.01f)]
        public float spillSeconds = .65f;

        [Min(0)]
        public float spillArcMinimumHeight = .12f,
            spillArcHeightRatio = .8f;

        [Min(.01f)]
        public float dropSeconds = .55f;

        [Min(0)]
        public float dropStartDistanceRatio = .25f,
            dropStartHeightRatio = .9f;

        public static float Swing(float age, float seconds, float speed, float angle, float damping)
        {
            seconds = Mathf.Max(.01f, seconds);
            return age >= seconds
                ? 0
                : Mathf.Sin(age * speed) * angle * Mathf.Pow(1 - age / seconds, Mathf.Max(0, damping));
        }

        public float JumpHeight(float age, float height)
        {
            float t = Mathf.Clamp01((age - crouchSeconds) / Mathf.Max(.01f, flightSeconds));
            return 4 * t * (1 - t) * height * jumpHeightRatio;
        }

        public float Crouch(float age)
        {
            if (age < crouchSeconds)
                return Mathf.Sin(age / Mathf.Max(.01f, crouchSeconds) * Mathf.PI);
            float landing = age - crouchSeconds - flightSeconds;
            return landing >= 0 && landing < landingSeconds
                ? Mathf.Sin(landing / Mathf.Max(.01f, landingSeconds) * Mathf.PI)
                : 0;
        }
    }
}
