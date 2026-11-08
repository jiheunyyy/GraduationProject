using System;

namespace MoleHunt.Prototype
{
    public enum EncounterMode { Captured, Boss }
    public enum EncounterOutcome { Won, Lost, Abandoned }
    public sealed class MonsterEncounter
    {
        public readonly string Id, SourceRoundId;
        public readonly EncounterMode Mode;
        public readonly MonsterDefinition Monster;
        public readonly int BossStage;
        public bool Completed { get; private set; }
        public EncounterOutcome Outcome { get; private set; }
        public int EarnedExperience => Completed && Outcome==EncounterOutcome.Won ? Monster.experienceReward : 0;
        public MonsterEncounter(MonsterDefinition definition,EncounterMode mode,string sourceRoundId=null,int bossStage=0,int? experienceReward=null)
        {
            if(!definition)throw new ArgumentNullException(nameof(definition));
            if(mode==EncounterMode.Captured && string.IsNullOrEmpty(sourceRoundId))throw new ArgumentException("포획한 라운드 ID가 필요합니다.");
            Id=Guid.NewGuid().ToString("N");SourceRoundId=sourceRoundId;Mode=mode;Monster=definition.CreateRuntimeCopy();
            BossStage=bossStage;
            if(experienceReward.HasValue)Monster.experienceReward=experienceReward.Value;
        }
        public bool Complete(EncounterOutcome outcome)
        {if(Completed)return false;Outcome=outcome;Completed=true;return true;}
        public void Dispose()=>Monster.ReleaseRuntimeCopy();
    }
}
