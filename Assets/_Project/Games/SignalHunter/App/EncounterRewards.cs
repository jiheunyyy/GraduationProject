using System;
using ArHunt;
using ArHunt.Core;

namespace SignalHunter
{
    /// <summary>Translates hunt and battle outcomes into the events the progress store applies once per ID.</summary>
    public sealed class EncounterRewards
    {
        readonly Action<ProgressEvent> record;
        string pendingRoundId, pendingMonster;
        int pendingExperience;

        public EncounterRewards(Action<ProgressEvent> record) => this.record = record;

        public void StartHunt(string roundId, string monsterId, bool spendCharge, long now)
        {
            ClearCapture();
            if (spendCharge)
                record(new ProgressEvent(RewardIds.ExplorationSpend(roundId), ProgressEventKind.ExplorationSpend, 0, now));
            record(new ProgressEvent(RewardIds.Seen(roundId), ProgressEventKind.Seen, 0, now, monsterId));
        }

        public void HoldCapture(string roundId, string monsterId, int experience)
        {
            pendingRoundId = roundId;
            pendingMonster = monsterId;
            pendingExperience = experience;
        }

        public void ClearCapture()
        {
            pendingRoundId = null;
            pendingMonster = null;
            pendingExperience = 0;
        }

        // A captured hunt pays when its battle is won or cannot start; a loss discards only that round.
        public void GrantCapture(string roundId, long now)
        {
            if (pendingRoundId == null || pendingRoundId != roundId)
                return;
            record(new ProgressEvent(RewardIds.Round(roundId), ProgressEventKind.Experience, pendingExperience, now));
            record(new ProgressEvent(RewardIds.Captured(roundId), ProgressEventKind.Captured, 0, now, pendingMonster));
            ClearCapture();
        }

        public void CompleteBattle(BattleCompletion battle, long now)
        {
            bool captured = battle.mode == EncounterMode.Captured;
            if (battle.outcome != EncounterOutcome.Won)
            {
                if (captured && pendingRoundId == battle.sourceRoundId)
                    ClearCapture();
                return;
            }

            if (captured)
                GrantCapture(battle.sourceRoundId, now);
            else if (battle.bossStage > 0)
                record(
                    new ProgressEvent(RewardIds.BossStage(battle.encounterId), ProgressEventKind.BossStage, battle.bossStage, now)
                );

            record(
                new ProgressEvent(
                    RewardIds.Battle(battle.encounterId),
                    ProgressEventKind.Experience,
                    battle.experience,
                    now,
                    gold: battle.gold,
                    loot: battle.loot
                )
            );
            if (captured)
                record(
                    new ProgressEvent(RewardIds.Defeated(battle.encounterId), ProgressEventKind.Defeated, 0, now, battle.monsterId)
                );
        }
    }
}
