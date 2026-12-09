using System;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    [CreateAssetMenu(menuName = "AR Hunt/Input/Hand Recognition Settings")]
    public sealed class HandRecognitionSettings : ScriptableObject
    {
        [Range(0, 1)]
        public float minimumConfidence = .7f;

        [Tooltip("Accept clear poses immediately and confirm uncertain poses on a second reading.")]
        public bool confirmByFrame;

        [Min(0)]
        public float holdSeconds = .25f,
            releaseSeconds = .15f;

        [Min(.01f)]
        public float maximumSampleGap = .3f;

        public HandGestureInput CreateInput()
        {
            if (
                !(
                    minimumConfidence >= 0
                    && minimumConfidence <= 1
                    && holdSeconds >= 0
                    && releaseSeconds >= 0
                    && maximumSampleGap > 0
                )
                || float.IsInfinity(holdSeconds)
                || float.IsInfinity(releaseSeconds)
                || float.IsInfinity(maximumSampleGap)
            )
                throw new InvalidOperationException("Check the hand recognition thresholds.");
            return new HandGestureInput(
                minimumConfidence,
                holdSeconds,
                releaseSeconds,
                maximumSampleGap,
                confirmByFrame
            );
        }
    }
}
