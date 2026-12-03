using System;
using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    public enum MonsterModelAnimation
    {
        MolePrototype,
        Procedural,
        PrefabAnimator,
    }

    [Serializable]
    public sealed class PlayerBattleSettings
    {
        [Min(1)]
        public int health = 100;

        [Range(0, 100)]
        public float damageReductionPercent;

        [Min(1)]
        public int maximumCombo = 5;

        [Min(BossBattleRules.MinimumAttackSeconds)]
        public float attackSeconds = .65f;

        [Min(0), Tooltip("무기가 모든 마법 피해에 더하는 비율(%). 제품이 장착 상태에서 채웁니다.")]
        public float attackBonusPercent;

        [Min(0), Tooltip("무기가 elementAttackBonusId 속성의 마법 피해에만 더하는 비율(%).")]
        public float elementAttackBonusPercent;
        public string elementAttackBonusId;
    }

    [Serializable]
    public sealed class MonsterSurface
    {
        [Tooltip("모델 루트 기준 Renderer 경로. 빈 경로는 루트 자신.")]
        public string rendererPath;
        public BossPart part = BossPart.Body;
        public bool splitHead;

        [Tooltip(
            "한 메시 안에서 뼈로 나누는 부위. 적어 둔 뼈와 그 아래 뼈에 붙은 면은 그 부위가 되고, 나머지 면은 위의 부위를 따릅니다. 비우면 표면 전체가 위의 부위입니다."
        )]
        public MonsterBonePart[] boneParts = Array.Empty<MonsterBonePart>();
    }

    /// <summary>A bone whose skin, with that of the bones under it, is one part of the monster.</summary>
    [Serializable]
    public sealed class MonsterBonePart
    {
        public string bone;
        public BossPart part = BossPart.Hand;
    }

    [Serializable]
    public sealed class MonsterMotion
    {
        [Tooltip("기존 두더지 자세 / 일반 절차형 움직임 / 프리팹 Animator. Animator도 전투 시간에 맞춰 진행합니다.")]
        public MonsterModelAnimation animation = MonsterModelAnimation.MolePrototype;
        public bool enabled = true;
        public Vector3 translation = new Vector3(.24f, .025f, .07f);
        public Vector3 translationSpeed = new Vector3(1.2f, 3, .8f);
        public Vector3 rotation = new Vector3(0, 7, 2);
        public Vector3 rotationSpeed = new Vector3(0, .9f, 1.5f);
        public Vector3 armRotation = new Vector3(12, 0, 8);
        public Vector3 armSpeed = new Vector3(2.8f, 0, 2);
        public string leftArmPath,
            rightArmPath;

        [Tooltip("MolePrototype 모드에서만 사용하는 기존 두더지의 기본 자세.")]
        public bool useMoleRestPose = true;

        [Tooltip(
            "PrefabAnimator 모드: 제자리에 붙잡아 둘 뼈(보통 골반)의 경로. 클립이 몸을 옮기거나 뛰어올려도 모델은 선 자리에 남습니다. 비우면 클립대로 움직입니다."
        )]
        public string pinPath;

        [Min(0), Tooltip("붙잡은 뼈가 위로 올라갈 수 있는 한도(m). 아래로 웅크리는 것은 막지 않습니다.")]
        public float pinRise = .2f;
    }

    [Serializable]
    public sealed class MonsterAttackPresentation
    {
        public string attackId;
        public string animationTrigger;
        public GameObject effectPrefab;
        public AudioClip sound;
    }

    [CreateAssetMenu(menuName = "AR Hunt/Combat/Combat Profile")]
    public sealed class MonsterCombatProfile : ScriptableObject
    {
        public bool counterattacks = true;
        public GameObject prefab;

        [Min(1)]
        public int health = 400;

        [Header("배치 (m)")]
        [Min(.1f)]
        public float height = 1.5f;

        [Min(.1f)]
        public float spawnDistance = 2.8f;

        [Min(0)]
        public float cameraHeightOffset = 1.6f;

        [Header("부위 판정 / 피해 / 공격 차단")]
        public MonsterPartRule[] parts = Array.Empty<MonsterPartRule>();
        public MonsterSurface[] surfaces = Array.Empty<MonsterSurface>();

        [Range(0, 1)]
        public float headHeightFraction = .65f;

        [Header("반격 패턴 (목록에서 가중치로 선택)")]
        public MonsterAttackRule[] attacks = Array.Empty<MonsterAttackRule>();

        [Tooltip(
            "공격 ID별 연출. 예고가 시작될 때 Animator 트리거·이펙트 프리팹·음원을 재생합니다. 비워 둔 항목은 건너뜁니다."
        )]
        public MonsterAttackPresentation[] attackPresentations = Array.Empty<MonsterAttackPresentation>();

        [Min(BossBattleRules.MinimumResultSeconds)]
        public float interruptedSeconds = 1.1f;

        [Min(0), Tooltip("공격을 차단당한 뒤 다시 차단당하지 않고 버티는 턴 수. 0이면 매 턴 차단할 수 있습니다.")]
        public int interruptRestTurns;
        public MonsterMotion movement = new MonsterMotion();

        [Header("피격 표현")]
        public Color hitColor = new Color(1, .3f, .2f);

        [Min(0)]
        public float hitFlashSeconds = .22f;

        [Min(.01f)]
        public float surfaceRefreshSeconds = .1f;

        public IEnumerable<string> ValidationErrors()
        {
            if (!prefab)
                yield return "모델 프리팹이 필요합니다.";
            if (health < 1 || height <= 0 || spawnDistance <= 0 || cameraHeightOffset < 0)
                yield return "체력과 배치 값을 확인하세요.";
            if (!BossBattleRules.ValidDuration(interruptedSeconds, BossBattleRules.MinimumResultSeconds))
                yield return "공격 차단 결과 시간의 최소값을 확인하세요.";
            var seen = new HashSet<BossPart>();
            foreach (var p in parts ?? Array.Empty<MonsterPartRule>())
                if (
                    p == null
                    || !Enum.IsDefined(typeof(BossPart), p.part)
                    || p.part == BossPart.Miss
                    || !seen.Add(p.part)
                    || float.IsNaN(p.multiplier)
                    || float.IsInfinity(p.multiplier)
                    || p.multiplier < 0
                )
                    yield return "부위 설정이 중복되거나 올바르지 않습니다.";
            if (seen.Count == 0)
                yield return "피해를 판정할 부위 설정이 필요합니다.";
            if (counterattacks && (attacks == null || attacks.Length == 0))
                yield return "반격 패턴이 필요합니다.";
            var attackIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var a in attacks ?? Array.Empty<MonsterAttackRule>())
            {
                if (a == null)
                {
                    yield return "빈 공격 패턴입니다.";
                    continue;
                }
                if (a.id != null && a.id.Length > 0 && (string.IsNullOrWhiteSpace(a.id) || !attackIds.Add(a.id)))
                    yield return "공격 패턴 ID가 비어 있거나 중복됩니다.";
                string label = "공격 패턴 '" + a.name + "': ";
                if (a.kind != MonsterAttackKind.CameraDirection || string.IsNullOrWhiteSpace(a.name) || a.damage < 1)
                    yield return label + "kind/name/damage를 확인하세요.";
                if (
                    !BossBattleRules.ValidDuration(a.tellSeconds, BossBattleRules.MinimumTellSeconds)
                    || !BossBattleRules.ValidDuration(a.resultSeconds, BossBattleRules.MinimumResultSeconds)
                )
                    yield return label + "tellSeconds/resultSeconds를 확인하세요.";
                if (!float.IsFinite(a.dodgeAngle) || a.dodgeAngle < 1 || a.dodgeAngle >= 180)
                    yield return label + "dodgeAngle은 유한한 1 이상 180 미만 값이어야 합니다.";
                if (!float.IsFinite(a.weight) || a.weight <= 0)
                    yield return label + "weight는 유한한 양수여야 합니다.";
                if (
                    !float.IsFinite(a.leftWeight)
                    || !float.IsFinite(a.centreWeight)
                    || !float.IsFinite(a.rightWeight)
                    || a.leftWeight < 0
                    || a.centreWeight < 0
                    || a.rightWeight < 0
                    || (double)a.leftWeight + a.centreWeight + a.rightWeight <= 0
                )
                    yield return label
                        + "leftWeight/centreWeight/rightWeight는 유한한 음이 아닌 값이며 합계가 양수여야 합니다.";
            }
            var presentationIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var visual in attackPresentations ?? Array.Empty<MonsterAttackPresentation>())
                if (
                    visual == null
                    || string.IsNullOrWhiteSpace(visual.attackId)
                    || !attackIds.Contains(visual.attackId)
                    || !presentationIds.Add(visual.attackId)
                )
                    yield return "공격 연출은 등록된 공격 ID를 한 번씩만 참조해야 합니다.";
            if (movement == null)
                yield return "movement 설정이 필요합니다.";
            else
            {
                if (!Enum.IsDefined(typeof(MonsterModelAnimation), movement.animation))
                    yield return "movement.animation이 올바르지 않습니다.";
                if (
                    movement.animation == MonsterModelAnimation.PrefabAnimator
                    && !string.IsNullOrEmpty(movement.pinPath)
                    && (!prefab || !prefab.transform.Find(movement.pinPath))
                )
                    yield return "movement.pinPath를 찾을 수 없습니다: " + movement.pinPath;
                if (movement.animation != MonsterModelAnimation.PrefabAnimator)
                {
                    if (
                        !Finite(movement.translation)
                        || !Finite(movement.translationSpeed)
                        || !Finite(movement.rotation)
                        || !Finite(movement.rotationSpeed)
                        || !Finite(movement.armRotation)
                        || !Finite(movement.armSpeed)
                    )
                        yield return "movement의 위치·회전·속도는 유한한 값이어야 합니다.";
                    if (
                        !string.IsNullOrEmpty(movement.leftArmPath)
                        && (!prefab || !prefab.transform.Find(movement.leftArmPath))
                    )
                        yield return "movement.leftArmPath를 찾을 수 없습니다: " + movement.leftArmPath;
                    if (
                        !string.IsNullOrEmpty(movement.rightArmPath)
                        && (!prefab || !prefab.transform.Find(movement.rightArmPath))
                    )
                        yield return "movement.rightArmPath를 찾을 수 없습니다: " + movement.rightArmPath;
                }
            }
            var paths = new HashSet<string>();
            if (surfaces == null || surfaces.Length == 0)
                yield return "피격 표면 설정이 필요합니다.";
            foreach (var s in surfaces ?? Array.Empty<MonsterSurface>())
            {
                if (s == null)
                {
                    yield return "빈 표면 설정입니다.";
                    continue;
                }
                var t = prefab
                    ? (string.IsNullOrEmpty(s.rendererPath) ? prefab.transform : prefab.transform.Find(s.rendererPath))
                    : null;
                if (!paths.Add(s.rendererPath ?? "") || !t || !t.GetComponent<Renderer>() || !seen.Contains(s.part))
                    yield return "표면 경로 또는 부위를 확인하세요: " + s.rendererPath;
                if (s.splitHead && !seen.Contains(BossPart.Head))
                    yield return "머리 분할 표면에는 머리 피해 설정이 필요합니다: " + s.rendererPath;
                var skin = t ? t.GetComponent<SkinnedMeshRenderer>() : null;
                foreach (var b in s.boneParts ?? Array.Empty<MonsterBonePart>())
                    if (
                        b == null
                        || string.IsNullOrEmpty(b.bone)
                        || !seen.Contains(b.part)
                        || !skin
                        || !Array.Exists(skin.bones, bone => bone && bone.name == b.bone)
                    )
                        yield return "뼈 부위 설정을 확인하세요: " + s.rendererPath + " / " + b?.bone;
                // The triangles' bone weights are read on the device too, which an import without Read/Write refuses.
                if (s.boneParts != null && s.boneParts.Length > 0 && skin && (!skin.sharedMesh || !skin.sharedMesh.isReadable))
                    yield return "뼈로 부위를 나누는 모델은 임포트 설정의 Read/Write가 켜져 있어야 합니다: " + s.rendererPath;
            }
            if (prefab)
                foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
                {
                    string path = RelativePath(r.transform, prefab.transform);
                    if (!paths.Contains(path))
                        yield return "부위가 지정되지 않은 Renderer: " + path;
                    var mesh =
                        r is SkinnedMeshRenderer skin ? skin.sharedMesh
                        : r is MeshRenderer ? r.GetComponent<MeshFilter>()?.sharedMesh
                        : null;
                    if (!HasHitTriangles(mesh))
                        yield return "피격 표면에 삼각형 메시가 필요합니다: "
                            + (string.IsNullOrEmpty(path) ? "<root>" : path);
                }
        }

        static bool HasHitTriangles(Mesh mesh)
        {
            if (!mesh || mesh.vertexCount < 3)
                return false;
            for (int i = 0; i < mesh.subMeshCount; i++)
                if (mesh.GetTopology(i) == MeshTopology.Triangles && mesh.GetIndexCount(i) >= 3)
                    return true;
            return false;
        }

        static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);

        public BossBattleRules BuildRules(PlayerBattleSettings player, bool captured = false)
        {
            if (
                player == null
                || !BossBattleRules.ValidDuration(player.attackSeconds, BossBattleRules.MinimumAttackSeconds)
            )
                throw new ArgumentException("플레이어 공격 시간의 최소값을 확인하세요.");
            if (
                !float.IsFinite(player.damageReductionPercent)
                || player.damageReductionPercent < 0
                || player.damageReductionPercent > 100
            )
                throw new ArgumentException("Invalid player damage reduction");
            var errors = new List<string>(ValidationErrors());
            if (errors.Count > 0)
                throw new InvalidOperationException(string.Join("\n", errors));
            // Copy nested values: asset edits affect the next battle only.
            var copy = JsonUtility.FromJson<MonsterDefinitionData>(JsonUtility.ToJson(this));
            return new BossBattleRules
            {
                counterattacks = counterattacks && !captured,
                bossHealth = health,
                playerHealth = player.health,
                maximumCombo = player.maximumCombo,
                damageReductionPercent = player.damageReductionPercent,
                attackBonusPercent = Mathf.Max(0, player.attackBonusPercent),
                elementAttackBonusPercent = Mathf.Max(0, player.elementAttackBonusPercent),
                elementAttackBonusId = player.elementAttackBonusId,
                attackSeconds = player.attackSeconds,
                resultSeconds = interruptedSeconds,
                interruptRestTurns = Mathf.Max(0, interruptRestTurns),
                parts = copy.parts,
                attacks = copy.attacks,
            };
        }

        [Serializable]
        sealed class MonsterDefinitionData
        {
            public MonsterPartRule[] parts;
            public MonsterAttackRule[] attacks;
        }

        public static string RelativePath(Transform t, Transform root)
        {
            string path = t == root ? "" : t.name;
            while (t != root && t.parent != root)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }
            return path;
        }
    }
}
