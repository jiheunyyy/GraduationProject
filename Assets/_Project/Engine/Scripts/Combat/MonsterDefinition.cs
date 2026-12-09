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
                yield return "A monster ID and a name are required.";
            if (!prefab)
                yield return "A base model is required.";
            if (!combatProfile)
                yield return "A combat profile is required.";
            else
                foreach (var error in combatProfile.ValidationErrors())
                    yield return error;
            if (experienceReward < 0)
                yield return "The experience must be 0 or more.";
            if (goldReward < 0)
                yield return "The gold reward must be 0 or more.";
        }

        public BossBattleRules BuildRules(
            PlayerBattleSettings player,
            bool captured = false,
            BattleElements elements = null
        )
        {
            var errors = new List<string>(ValidationErrors());
            if (errors.Count > 0)
                throw new InvalidOperationException(displayName + ": " + string.Join("\n", errors));
            return combatProfile.BuildRules(player, captured, elements);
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
