using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// A touchable object as it is saved and shown: the rules' definition, and with it the model, the sounds, the
    /// contents of a container and the box a touch is tested against.
    /// </summary>
    [CreateAssetMenu(menuName = "AR Hunt/Interactive Object Definition")]
    public sealed class InteractiveObjectAsset : InteractiveObjectDefinition
    {
        [Header("오브젝트별 연출")]
        public ObjectPresentationSettings presentation = new ObjectPresentationSettings();

        [Tooltip("모델 프리팹. 비어 있으면 임시 도형(쫓기: 빨간 원기둥, 끌기: 초록 구)")]
        public GameObject prefab;

        [Tooltip(
            "열매·먹이 프리팹(DropFruit·SpillFood). 나무와 분리된 모델이라 세 나무가 같은 연출을 쓴다. 비어 있으면 임시 구"
        )]
        public GameObject fruitPrefab;

        [Tooltip("흔들 부위의 이름. 종처럼 지지대가 고정된 모델에서만 지정")]
        public string motionTarget;

        [Tooltip("통 안쪽 채움면 높이와 가로·세로 크기(m). 높이 0이면 채움면 없음")]
        public float containerFillHeight;
        public Vector2 containerInteriorSize;
        public bool roundContainer;
        public float containerYaw;
        public float stockBaseHeight;
        public Vector3 stockSpacing;

        [Tooltip("개별 내용물의 통 내부 위치와 회전. 비어 있으면 일정 간격 배치")]
        public Vector3[] stockPositions;
        public Vector3[] stockEulerAngles;
        public AudioClip touchClip,
            effectClip;

        [Header("터치 영역 (오브젝트 루트 기준 m)")]
        public bool automaticTouchBounds = true;

        [Min(0)]
        public float touchPadding = .025f;
        public Vector3 touchCenter = new Vector3(0, .1f, 0);
        public Vector3 touchSize = new Vector3(.2f, .2f, .2f);

        protected override float ModelRadius(bool swept) => PrefabFootprint.Radius(prefab, swept);

        protected override float? FoodModelRadius => fruitPrefab ? PrefabFootprint.Radius(fruitPrefab) : (float?)null;
    }
}
