using System;
using System.Collections.Generic;
using System.Linq;

namespace ArHunt.Core
{
    [Serializable]
    public sealed class MonsterCodexEntry
    {
        public string monsterId,
            firstSeenUtc;
        public int seen,
            captured,
            defeated;
    }

    [Serializable]
    public sealed class PlayerProgressData
    {
        public const int CurrentVersion = 4;
        public int formatVersion = CurrentVersion,
            totalExperience,
            bossStagesCleared;
        public long gold;
        public List<string> grantedSources = new List<string>(),
            knownRecipeIds = new List<string>(),
            craftedSpellIds = new List<string>();
        public List<MonsterCodexEntry> codex = new List<MonsterCodexEntry>();
        public ActionCharges explorationCharges = new ActionCharges(),
            bossCharges = new ActionCharges();
        public PlayerInventoryData inventory = new PlayerInventoryData();
    }
}
