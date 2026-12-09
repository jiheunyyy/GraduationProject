using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    public sealed class RoundSettlement
    {
        HuntRound scoredRound;
        bool recordSaved;
        float nextRecordRetry;
        public RoundScore LastScore { get; private set; }
        public RoundRecord LastRecord { get; private set; }
        public int LastRank { get; private set; }
        public bool LastPersonalBest { get; private set; }
        public event System.Action<string, int> ExperienceRewardReady;

        public void Settle(
            HuntRound round,
            QuestSet quests,
            GameSettings settings,
            RecordStore records,
            int seed,
            string inputMethodName,
            float now
        )
        {
            if (round == null)
                return;
            // The score is fixed once, when the round ends (decision 13); the result screen only shows it.
            if (round.Finished && !ReferenceEquals(scoredRound, round))
            {
                scoredRound = round;
                LastScore = RoundScore.Compute(
                    settings.questsEnabled ? quests : null,
                    round.Events,
                    round.Phase == RoundPhase.Won,
                    database: settings.questDatabase
                );

                Debug.Log($"[Score] {LastScore}");
                LastRecord = RoundRecord.From(
                    round.RoundId,
                    round.Events,
                    LastScore,
                    round.Elapsed,
                    round.Simulation?.Navigation.Holes.Count ?? 0,
                    inputMethodName,
                    seed,
                    System.DateTimeOffset.Now
                );
                recordSaved = records.Add(LastRecord);
                nextRecordRetry = now + 2;
                try
                {
                    ExperienceRewardReady?.Invoke(round.RoundId, LastScore.Experience);
                }
                catch (System.Exception error)
                {
                    Debug.LogException(error);
                }
                LastRank = RecordRanking.Rank(records.Records, LastRecord);
                LastPersonalBest = RecordRanking.IsPersonalBest(records.Records, LastRecord);
                Debug.Log(
                    $"[Record] {(recordSaved ? "saved" : "NOT saved: " + records.LastError)} · {LastRecord.EndedText} · {RoundRecord.Clock(LastRecord.playSeconds)} · rank {LastRank}{(LastPersonalBest ? " (personal best)" : "")} · {records.Path}"
                );
            }
        }

        /// <summary>
        /// The score is final either way; an unsaved record keeps retrying the disk every two seconds. Runs every
        /// frame regardless of the game state (opening screen, preparation, play), so a record that could not be
        /// saved when the round ended still reaches the disk after the player has left the result screen.
        /// </summary>
        public void Retry(RecordStore records, float now)
        {
            if (recordSaved || LastRecord == null || records == null || now < nextRecordRetry)
                return;
            nextRecordRetry = now + 2;
            recordSaved = records.Retry();
            if (recordSaved)
                Debug.Log("[Record] saved on retry · " + records.Path);
            else
                Debug.LogWarning("[Record] retry failed: " + records.LastError);
        }
    }
}
