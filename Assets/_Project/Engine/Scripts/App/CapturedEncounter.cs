using System;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>Owns the hunt-start snapshot and the one battle attempt for the captured round.</summary>
    public sealed class CapturedEncounter : IDisposable
    {
        MonsterDefinition capturedMonster;
        HuntRound capturedBattleRound;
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
            capturedBattleRound = null;
        }

        public bool TryBegin(HuntRound round, BossBattleController boss)
        {
            if (
                (boss && boss.Active)
                || round == null
                || round.Phase != RoundPhase.Won
                || ReferenceEquals(capturedBattleRound, round)
                || !capturedMonster
            )
                return false;
            if (Hold != null && Hold(round))
                return false;
            // One attempt per captured round. A failed attempt (invalid combat data) is logged once and the
            // round continues to the ordinary result screen instead of retrying every frame.
            capturedBattleRound = round;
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
