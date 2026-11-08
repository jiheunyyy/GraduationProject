namespace MoleHunt.Prototype
{
    /// <summary>Value result; remains valid after the encounter's runtime assets are released.</summary>
    public sealed class BattleCompletion
    {
        public readonly string encounterId, sourceRoundId, monsterId, monsterName;
        public readonly EncounterMode mode;
        public readonly EncounterOutcome outcome;
        public readonly int experience, bossStage;
        public BattleCompletion(MonsterEncounter encounter)
        {
            encounterId=encounter.Id;sourceRoundId=encounter.SourceRoundId;
            monsterId=encounter.Monster.id;monsterName=encounter.Monster.displayName;
            mode=encounter.Mode;outcome=encounter.Outcome;experience=encounter.EarnedExperience;
            bossStage=encounter.BossStage;
        }
    }
}
