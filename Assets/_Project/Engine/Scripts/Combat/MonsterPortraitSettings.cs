using System;
using UnityEngine;

namespace ArHunt
{
    [Serializable]
    public sealed class MonsterPortraitSettings
    {
        [Tooltip("켜면 몬스터별 얼굴 구도를 사용합니다. 끄면 기존 전체 모델 자동 구도입니다.")]
        public bool customFraming;

        [Tooltip("초상화 프리팹 루트 기준 얼굴/머리 본 경로. 빈 값은 루트.")]
        public string anchorPath;

        [Tooltip("기준 본의 로컬 좌표로 지정하는 얼굴 중심 보정.")]
        public Vector3 localOffset;

        [Tooltip("카메라 회전. (0,180,0)은 모델의 +Z 쪽에서 정면을 봅니다.")]
        public Vector3 cameraEuler = new Vector3(0, 180, 0);

        [Min(.001f), Tooltip("화면에 담을 세로 범위의 절반(m). 작을수록 얼굴이 커집니다.")]
        public float halfHeight = .2f;

        [Min(.02f), Tooltip("얼굴 중심에서 카메라까지 거리(m). 확대는 halfHeight로 조절합니다.")]
        public float distance = 2;

        public MonsterPortraitSettings Copy() => (MonsterPortraitSettings)MemberwiseClone();

        public void Validate(GameObject prefab)
        {
            if (!customFraming)
                return;
            if (!prefab || !string.IsNullOrEmpty(anchorPath) && !prefab.transform.Find(anchorPath))
                throw new ArgumentException("Check the portrait's anchorPath: " + anchorPath);
            if (
                !Finite(localOffset)
                || !Finite(cameraEuler)
                || !float.IsFinite(halfHeight)
                || halfHeight <= 0
                || !float.IsFinite(distance)
                || distance < .02f
            )
                throw new ArgumentException("Check the portrait's localOffset/cameraEuler/halfHeight/distance.");
        }

        static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
    }
}
