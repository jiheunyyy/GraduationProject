using System;
using System.Collections.Generic;
using MoleHunt.Prototype.Core;
using UnityEngine;

namespace MoleHunt.Prototype
{
    public enum MonsterModelAnimation { MolePrototype, Procedural, PrefabAnimator }
    [Serializable] public sealed class PlayerBattleSettings
    {
        [Min(1)] public int health=100;
        [Min(1)] public int maximumCombo=5;
        [Min(BossBattleRules.MinimumAttackSeconds)] public float attackSeconds=.65f;
    }
    [Serializable] public sealed class MonsterSurface
    {
        [Tooltip("모델 루트 기준 Renderer 경로. 빈 경로는 루트 자신.")]
        public string rendererPath;
        public BossPart part=BossPart.Body;
        public bool splitHead;
    }
    [Serializable] public sealed class MonsterMotion
    {
        [Tooltip("기존 두더지 자세 / 일반 절차형 움직임 / 프리팹 Animator. Animator도 전투 시간에 맞춰 진행합니다.")]
        public MonsterModelAnimation animation=MonsterModelAnimation.MolePrototype;
        public bool enabled=true;
        public Vector3 translation=new Vector3(.24f,.025f,.07f);
        public Vector3 translationSpeed=new Vector3(1.2f,3,.8f);
        public Vector3 rotation=new Vector3(0,7,2);
        public Vector3 rotationSpeed=new Vector3(0,.9f,1.5f);
        public Vector3 armRotation=new Vector3(12,0,8);
        public Vector3 armSpeed=new Vector3(2.8f,0,2);
        public string leftArmPath, rightArmPath;
        [Tooltip("MolePrototype 모드에서만 사용하는 기존 두더지의 기본 자세.")]
        public bool useMoleRestPose=true;
    }
    [CreateAssetMenu(menuName="Mole Hunt/Combat/Combat Profile")]
    public sealed class MonsterCombatProfile : ScriptableObject
    {
        public bool counterattacks=true;
        public GameObject prefab;
        [Min(1)] public int health=400;
        [Header("배치 (m)")]
        [Min(.1f)] public float height=1.5f;
        [Min(.1f)] public float spawnDistance=2.8f;
        [Min(0)] public float cameraHeightOffset=1.6f;
        [Header("부위 판정 / 피해 / 공격 차단")]
        public MonsterPartRule[] parts=Array.Empty<MonsterPartRule>();
        public MonsterSurface[] surfaces=Array.Empty<MonsterSurface>();
        [Range(0,1)] public float headHeightFraction=.65f;
        [Header("반격 패턴 (목록에서 가중치로 선택)")]
        public MonsterAttackRule[] attacks=Array.Empty<MonsterAttackRule>();
        [Min(BossBattleRules.MinimumResultSeconds)] public float interruptedSeconds=1.1f;
        public MonsterMotion movement=new MonsterMotion();
        [Header("피격 표현")]
        public Color hitColor=new Color(1,.3f,.2f);
        [Min(0)] public float hitFlashSeconds=.22f;
        [Min(.01f)] public float surfaceRefreshSeconds=.1f;

        public IEnumerable<string> ValidationErrors()
        {
            if(!prefab) yield return "모델 프리팹이 필요합니다.";
            if(health<1 || height<=0 || spawnDistance<=0 || cameraHeightOffset<0) yield return "체력과 배치 값을 확인하세요.";
            if(!BossBattleRules.ValidDuration(interruptedSeconds,BossBattleRules.MinimumResultSeconds)) yield return "공격 차단 결과 시간의 최소값을 확인하세요.";
            var seen=new HashSet<BossPart>();
            foreach(var p in parts ?? Array.Empty<MonsterPartRule>())
                if(p==null || !Enum.IsDefined(typeof(BossPart),p.part) || p.part==BossPart.Miss || !seen.Add(p.part)
                    || float.IsNaN(p.multiplier) || float.IsInfinity(p.multiplier) || p.multiplier<0) yield return "부위 설정이 중복되거나 올바르지 않습니다.";
            if(seen.Count==0) yield return "피해를 판정할 부위 설정이 필요합니다.";
            if(counterattacks && (attacks==null || attacks.Length==0)) yield return "반격 패턴이 필요합니다.";
            foreach(var a in attacks ?? Array.Empty<MonsterAttackRule>())
                if(a==null || a.kind!=MonsterAttackKind.CameraDirection || string.IsNullOrWhiteSpace(a.name) || a.damage<1 || a.weight<=0 || !BossBattleRules.ValidDuration(a.tellSeconds,BossBattleRules.MinimumTellSeconds) || !BossBattleRules.ValidDuration(a.resultSeconds,BossBattleRules.MinimumResultSeconds) || a.dodgeAngle<1 || a.dodgeAngle>=180 || a.leftWeight<0 || a.centreWeight<0 || a.rightWeight<0 || a.leftWeight+a.centreWeight+a.rightWeight<=0)
                    yield return "공격 패턴의 방식·피해·시간·각도·가중치를 확인하세요.";
            var paths=new HashSet<string>();
            if(surfaces==null || surfaces.Length==0) yield return "피격 표면 설정이 필요합니다.";
            foreach(var s in surfaces ?? Array.Empty<MonsterSurface>())
            {
                if(s==null) { yield return "빈 표면 설정입니다."; continue; }
                var t=prefab ? (string.IsNullOrEmpty(s.rendererPath) ? prefab.transform : prefab.transform.Find(s.rendererPath)) : null;
                if(!paths.Add(s.rendererPath ?? "") || !t || !t.GetComponent<Renderer>() || !seen.Contains(s.part)) yield return "표면 경로 또는 부위를 확인하세요: "+s.rendererPath;
                if(s.splitHead && !seen.Contains(BossPart.Head)) yield return "머리 분할 표면에는 머리 피해 설정이 필요합니다: "+s.rendererPath;
            }
            if(prefab) foreach(var r in prefab.GetComponentsInChildren<Renderer>(true))
            {
                string path=RelativePath(r.transform,prefab.transform);
                if(!paths.Contains(path)) yield return "부위가 지정되지 않은 Renderer: "+path;
                if(!(r is SkinnedMeshRenderer) && !r.GetComponent<MeshFilter>()) yield return "메시가 없는 Renderer: "+path;
            }
        }
        public BossBattleRules BuildRules(PlayerBattleSettings player, bool captured=false)
        {
            if(player==null || !BossBattleRules.ValidDuration(player.attackSeconds,BossBattleRules.MinimumAttackSeconds)) throw new ArgumentException("플레이어 공격 시간의 최소값을 확인하세요.");
            var errors=new List<string>(ValidationErrors());
            if(errors.Count>0) throw new InvalidOperationException(string.Join("\n",errors));
            // Copy nested values: asset edits affect the next battle only.
            var copy=JsonUtility.FromJson<MonsterDefinitionData>(JsonUtility.ToJson(this));
            return new BossBattleRules { counterattacks=counterattacks && !captured, bossHealth=health, playerHealth=player.health, maximumCombo=player.maximumCombo,
                attackSeconds=player.attackSeconds, resultSeconds=interruptedSeconds, parts=copy.parts, attacks=copy.attacks };
        }
        [Serializable] sealed class MonsterDefinitionData { public MonsterPartRule[] parts; public MonsterAttackRule[] attacks; }
        public static string RelativePath(Transform t,Transform root)
        { string path=t==root ? "" : t.name; while(t!=root && t.parent!=root) { t=t.parent; path=t.name+"/"+path; } return path; }
    }
}
