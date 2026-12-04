using System;
using ArHunt.Core;

namespace ArHunt
{
    public enum EncounterMode
    {
        Captured,
        Boss,
    }

    public enum EncounterOutcome
    {
        Won,
        Lost,
        Abandoned,
    }

    public sealed class MonsterEncounter
    {
        public readonly string Id,
            SourceRoundId;
        public readonly EncounterMode Mode;
        public readonly MonsterDefinition Monster;
        public readonly int BossStage;

        /// <summary>What a win pays: the caller's amounts (a boss stage's), else the monster's own.</summary>
        public readonly int ExperienceReward,
            GoldReward;
        public readonly LootTable Drops;
        readonly LootReward rolledLoot;
        public LootReward EarnedLoot => Completed && Outcome == EncounterOutcome.Won ? rolledLoot : LootReward.Empty;
        public bool Completed { get; private set; }
        public EncounterOutcome Outcome { get; private set; }
        public int EarnedExperience => Completed && Outcome == EncounterOutcome.Won ? ExperienceReward : 0;
        public int EarnedGold => Completed && Outcome == EncounterOutcome.Won ? GoldReward : 0;

        public MonsterEncounter(
            MonsterDefinition definition,
            EncounterMode mode,
            string sourceRoundId = null,
            int bossStage = 0,
            int? experienceReward = null,
            int? goldReward = null,
            LootTable drops = null
        )
        {
            if (!definition)
                throw new ArgumentNullException(nameof(definition));
            if (mode == EncounterMode.Captured && string.IsNullOrEmpty(sourceRoundId))
                throw new ArgumentException("The ID of the round that made the catch is required.");
            if (experienceReward < 0 || goldReward < 0)
                throw new ArgumentException("Rewards cannot be negative.");
            Id = Guid.NewGuid().ToString("N");
            SourceRoundId = sourceRoundId;
            Mode = mode;
            Drops = drops ?? LootTable.Empty;
            rolledLoot = Drops.Roll(new Random(BitConverter.ToInt32(Guid.Parse(Id).ToByteArray(), 0)));
            Monster = definition.CreateRuntimeCopy();
            BossStage = bossStage;
            ExperienceReward = experienceReward ?? definition.experienceReward;
            GoldReward = goldReward ?? definition.goldReward;
        }

        public bool Complete(EncounterOutcome outcome)
        {
            if (Completed)
                return false;
            Outcome = outcome;
            Completed = true;
            return true;
        }

        public void Dispose() => Monster.ReleaseRuntimeCopy();
    }
}
