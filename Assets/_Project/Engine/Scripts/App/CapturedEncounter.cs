using System;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// Owns the hunt-start snapshot of the monster and starts the captured round's battle. That a round had its
    /// one attempt is remembered by the battle controller alone (BossBattleController.CapturedTried).
    /// </summary>
    public sealed class CapturedEncounter : IDisposable
    {
        MonsterDefinition capturedMonster;
        public Func<HuntRound, bool> Hold { get; set; }
        public event Action<string> Unavailable;

        public void Remember(MonsterDefinition target)
        {
            var next = target.CreateRuntimeCopy();
            Dispose();
            capturedMonster = next;
        }

        public void Dispose()
        {
            if (capturedMonster)
                capturedMonster.ReleaseRuntimeCopy();
            capturedMonster = null;
        }

        /// <summary>
        /// Whether a won round still has its battle ahead: there is a monster to fight and the one attempt has not
        /// been made (the catch is being shown, or the screen is going dark). The hunt result waits for this.
        /// </summary>
        public bool Pending(HuntRound round, BossBattleController boss) =>
            boss
            && round != null
            && round.Phase == RoundPhase.Won
            && capturedMonster
            && !boss.CapturedTried(round.RoundId);

        public bool TryBegin(HuntRound round, BossBattleController boss)
        {
            if (
                !boss
                || boss.Active
                || round == null
                || round.Phase != RoundPhase.Won
                || boss.CapturedTried(round.RoundId)
                || !capturedMonster
            )
                return false;
            if (Hold != null && Hold(round))
                return false;
            // A failed attempt (invalid combat data) is logged once; the round continues to the ordinary result
            // screen.
            bool started = false;
            try
            {
                started = boss.BeginCaptured(capturedMonster, round.RoundId);
            }
            catch (System.Exception error)
            {
                Debug.LogException(error);
            }
            if (!started)
            {
                try
                {
                    Unavailable?.Invoke(round.RoundId);
                }
                catch (System.Exception error)
                {
                    Debug.LogException(error);
                }
            }
            return started;
        }

    }
}
