using System;
using System.Collections.Generic;
using System.Linq;

namespace ArHunt.Core
{
    public enum ProgressEventKind
    {
        Experience,
        Seen,
        Captured,
        Defeated,
        BossStage,
        ExplorationSpend,
        BossSpend,
        ItemUse,
    }

    public readonly struct ProgressEvent
    {
        public readonly string Id,
            MonsterId;
        public readonly int Value;
        public readonly long Time;
        public readonly ProgressEventKind Kind;
        public readonly int Gold;
        public readonly LootReward Loot;

        public ProgressEvent(
            string id,
            ProgressEventKind kind,
            int value,
            long time,
            string monsterId = null,
            int gold = 0,
            LootReward loot = null
        )
        {
            Id = id;
            Kind = kind;
            Value = value;
            Time = time;
            MonsterId = monsterId;
            Gold = gold;
            Loot = loot ?? LootReward.Empty;
        }
    }

    public readonly struct ExperienceGrant
    {
        public readonly bool Changed;
        public readonly int Experience,
            LevelBefore,
            LevelAfter;
        public readonly long Gold;
        public readonly LootReward Loot;
        public bool LeveledUp => LevelAfter > LevelBefore;

        public ExperienceGrant(bool changed, int xp, int before, int after, long gold = 0, LootReward loot = null)
        {
            Changed = changed;
            Experience = xp;
            LevelBefore = before;
            LevelAfter = after;
            Gold = gold;
            Loot = loot ?? LootReward.Empty;
        }
    }
}
