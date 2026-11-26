using System;
using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    [CreateAssetMenu(menuName = "AR Hunt/Combat/Monster")]
    public sealed class MonsterDefinition : ScriptableObject
    {
        public string id,
            displayName;
        public GameObject prefab;
        public GameObject portraitPrefab;
        public MonsterPortraitSettings portrait = new MonsterPortraitSettings();
        public MonsterHuntProfile huntProfile;
        public MonsterCombatProfile combatProfile;

        [Min(0)]
        public int experienceReward;

        [Min(0)]
        public int goldReward;
        public HuntCreatureSettings hunt => huntProfile ? huntProfile.settings : null;
        public GameObject Portrait => portraitPrefab ? portraitPrefab : prefab;

        public IEnumerable<string> ValidationErrors()
        {
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(displayName))
                yield return "몬스터 ID와 이름이 필요합니다.";
            if (!prefab)
                yield return "기본 모델이 필요합니다.";
            if (!combatProfile)
                yield return "전투 설정이 필요합니다.";
            else
                foreach (var error in combatProfile.ValidationErrors())
                    yield return error;
            if (experienceReward < 0)
                yield return "경험치는 0 이상이어야 합니다.";
            if (goldReward < 0)
                yield return "골드 보상은 0 이상이어야 합니다.";
        }

        public BossBattleRules BuildRules(PlayerBattleSettings player, bool captured = false)
        {
            var errors = new List<string>(ValidationErrors());
            if (errors.Count > 0)
                throw new InvalidOperationException(displayName + ": " + string.Join("\n", errors));
            return combatProfile.BuildRules(player, captured);
        }

        public MonsterDefinition CreateRuntimeCopy()
        {
            var copy = Instantiate(this);
            copy.hideFlags = HideFlags.HideAndDontSave;
            if (huntProfile)
            {
                copy.huntProfile = Instantiate(huntProfile);
                copy.huntProfile.hideFlags = HideFlags.HideAndDontSave;
            }
            if (combatProfile)
            {
                copy.combatProfile = Instantiate(combatProfile);
                copy.combatProfile.hideFlags = HideFlags.HideAndDontSave;
            }
            return copy;
        }

        public void ReleaseRuntimeCopy()
        {
            if (hideFlags != HideFlags.HideAndDontSave)
                throw new InvalidOperationException("Only runtime snapshots may be released.");
            if (huntProfile)
                Destroy(huntProfile);
            if (combatProfile)
                Destroy(combatProfile);
            Destroy(this);
        }

        public static string RelativePath(Transform t, Transform root) => MonsterCombatProfile.RelativePath(t, root);
    }
}
