using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>Scare and Lure are implemented (stage 4). The others reserve their place but need code to work.</summary>
    public enum InteractiveEffect
    {
        Scare,
        Lure,
        Block,
        Slow,
        Reveal,
    }

    /// <summary>Shared touch animations: a model picks one instead of shipping its own clips.</summary>
    public enum InteractiveAnimation
    {
        Topple,
        Jump,
        DropFruit,
        SpillFood,
        Ring,
        Wobble,
    }

    /// <summary>
    /// A touchable object kind (plan stage 4). New scare/lure variants are assets + prefabs only; a new effect
    /// needs code. Floor tags: "real:<FloorMaterial>" or "biome:<id>"; empty = anywhere outside biome patches.
    /// </summary>
    [CreateAssetMenu(menuName = "AR Hunt/Interactive Object Definition")]
    public sealed class InteractiveObjectDefinition : ScriptableObject
    {
        [Header("오브젝트별 연출")]
        public ObjectPresentationSettings presentation = new ObjectPresentationSettings();
        public string id;
        public string displayName;

        [Tooltip("모델 프리팹. 비어 있으면 임시 도형(쫓기: 빨간 원기둥, 끌기: 초록 구)")]
        public GameObject prefab;

        [Tooltip(
            "열매·먹이 프리팹(DropFruit·SpillFood). 나무와 분리된 모델이라 세 나무가 같은 연출을 쓴다. 비어 있으면 임시 구"
        )]
        public GameObject fruitPrefab;
        public InteractiveEffect effect = InteractiveEffect.Scare;
        public InteractiveAnimation animation = InteractiveAnimation.Topple;

        [Tooltip("흔들 부위의 이름. 종처럼 지지대가 고정된 모델에서만 지정")]
        public string motionTarget;

        [Min(.1f)]
        public float foodScale = 1;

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

        [Tooltip("효과 반경(m): 이 안의 두더지만 반응")]
        [Min(.1f)]
        public float radius = 1f;

        [Tooltip("터치 뒤 다시 쓸 수 있을 때까지(초)")]
        [Min(0)]
        public float cooldownSeconds = 8f;

        [Tooltip("라운드당 사용 횟수. 0이면 무제한")]
        [Min(0)]
        public int usesPerRound = 3;

        [Tooltip("끌기 이동 제한 시간(초). 0이면 도착할 때까지 유인하며, 양수이면 시간이 지나면 포기한다")]
        [Min(0)]
        public float lureDurationSeconds = 0f;

        [Tooltip("끌기 도착 뒤 오브젝트 앞에 머무는 시간(초). 머문 뒤 다시 평소처럼 굴을 고른다")]
        [Min(0)]
        public float lureDwellSeconds = HuntInput.DefaultLureDwellSeconds;
        public AudioClip touchClip,
            effectClip;

        [Tooltip("배치 가능한 바닥 태그. 비어 있으면 바이옴 밖 어디든.")]
        public string[] floorTags;

        [Min(0)]
        public float weight = 1;

        [Header("터치 영역 (오브젝트 루트 기준 m)")]
        public bool automaticTouchBounds = true;

        [Min(0)]
        public float touchPadding = .025f;
        public Vector3 touchCenter = new Vector3(0, .1f, 0);
        public Vector3 touchSize = new Vector3(.2f, .2f, .2f);

        [Tooltip("모델 높이(m). 임시 도형과 연출 크기에 쓴다.")]
        [Min(.05f)]
        public float height = .2f;

        public string Id => string.IsNullOrEmpty(id) ? name : id;
        public bool IsCommon => floorTags == null || floorTags.Length == 0;

        public bool Allows(string tag)
        {
            if (IsCommon)
                return tag != null && tag.StartsWith("real:");
            foreach (var t in floorTags)
                if (t == tag)
                    return true;
            return false;
        }

        public bool BiomeOnly
        {
            get
            {
                if (IsCommon)
                    return false;
                foreach (var t in floorTags)
                    if (!t.StartsWith("biome:"))
                        return false;
                return true;
            }
        }
    }
}
