using System;
using UnityEngine;

namespace ArHunt
{
    [Serializable]
    public sealed class TrapPresentationSettings
    {
        [Tooltip("덫 배치 보정의 기준 굴 지름(m). 실제 굴 지름에 비례해 크기를 조절합니다.")]
        [Min(.01f)]
        public float referenceBurrowDiameter = .75f;
        public Vector3 localOffset = new Vector3(.12f, 0, .12f);
        public Vector3 eulerOffset = new Vector3(0, 135, 0);

        public void Validate()
        {
            if (
                !float.IsFinite(referenceBurrowDiameter)
                || referenceBurrowDiameter <= 0
                || !Finite(localOffset)
                || !Finite(eulerOffset)
            )
                throw new ArgumentException("덫 모델 기준 크기·위치·회전을 확인하세요.");
        }

        static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
    }
}
