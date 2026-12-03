using System;
using System.Collections.Generic;

namespace ArHunt.Core
{
    /// <summary>
    /// What a hunt item does. Freeze: the monster stops for the duration. Reveal: its place is shown for the duration.
    /// Lure: a monster within the range comes to where the player stood when the item was used and stays there for
    /// the duration.
    /// </summary>
    public enum HuntItemEffect
    {
        Freeze,
        Reveal,
        Lure,
    }

    public sealed class HuntItemDefinition
    {
        public readonly string Id,
            Name,
            Description;
        public readonly HuntItemEffect Effect;
        public readonly float Duration;

        /// <summary>How far the effect reaches, in metres. Only a lure has one.</summary>
        public readonly float Range;

        public HuntItemDefinition(
            string id,
            string name,
            string description,
            HuntItemEffect effect,
            float duration,
            float range = 0
        )
        {
            Id = id;
            Name = name;
            Description = description;
            Effect = effect;
            Duration = duration;
            Range = range;
        }
    }

    /// <summary>Per-round prototype supplies; crafting/rewards can grant items through Add.</summary>
    public sealed class HuntInventory
    {
        readonly Dictionary<string, int> counts = new Dictionary<string, int>();
        public IReadOnlyList<HuntItemDefinition> Items { get; }

        public HuntInventory(IEnumerable<HuntItemDefinition> definitions = null)
        {
            Items = new List<HuntItemDefinition>(definitions ?? Array.Empty<HuntItemDefinition>()).AsReadOnly();
        }

        /// <summary>Seconds the item's effect still runs (it cannot be used again meanwhile). A lure on its way has no
        /// clock yet, so it reports the whole stay.</summary>
        public float Remaining(HuntItemDefinition item, HuntSimulation simulation) =>
            item.Effect switch
            {
                HuntItemEffect.Freeze => simulation.FreezeRemaining,
                HuntItemEffect.Reveal => simulation.RevealRemaining,
                HuntItemEffect.Lure => simulation.LureDwelling ? simulation.LureDwellRemaining
                : simulation.LureActive ? item.Duration
                : 0,
                _ => 0,
            };

        /// <summary>
        /// What to tell the player about the last TryUse, or null: why the item was not used (it is kept), or that it
        /// was used and nothing answered (it is spent).
        /// </summary>
        public string LastNote { get; private set; }

        public int Count(string id) => id != null && counts.TryGetValue(id, out int count) ? count : 0;

        public void Add(string id, int count)
        {
            if (count <= 0)
                throw new ArgumentOutOfRangeException(nameof(count));
            foreach (var item in Items)
                if (item.Id == id)
                {
                    counts[id] = checked(Count(id) + count);
                    return;
                }
            throw new ArgumentException("Unknown item", nameof(id));
        }

        internal bool TryUse(string id, HuntSimulation simulation)
        {
            LastNote = null;
            if (Count(id) == 0)
                return false;
            foreach (var item in Items)
            {
                if (item.Id != id)
                    continue;
                switch (item.Effect)
                {
                    case HuntItemEffect.Freeze:
                        if (simulation.FreezeRemaining > 0)
                            return false;
                        simulation.Freeze(item.Duration);
                        break;
                    case HuntItemEffect.Reveal:
                        if (simulation.RevealRemaining > 0)
                            return false;
                        simulation.Reveal(item.Duration);
                        break;
                    case HuntItemEffect.Lure:
                        if (!TryLure(item, simulation))
                            return false;
                        break;
                    default:
                        return false;
                }
                counts[id]--;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Calls the monster to where the player stands. Kept (false) when it could not have worked for a reason the
        /// player can see or mend: a call already running, a monster that is startled or out of breath, a spot the
        /// monster cannot reach. Spent (true) when it was sounded and no monster was within its range: telling that
        /// for free would make the item a way to find the monster.
        /// </summary>
        bool TryLure(HuntItemDefinition item, HuntSimulation simulation)
        {
            if (simulation.LureActive)
            {
                LastNote = "이미 몬스터를 부르고 있어요.";
                return false;
            }
            if (simulation.Lure(simulation.Player.Ground, item.Range, item.Duration, out string ignored))
                return true;
            switch (ignored)
            {
                case RoundEventReason.Distance:
                    LastNote = "소리가 닿는 곳에 몬스터가 없었어요.";
                    return true;
                case RoundEventReason.Startled:
                    LastNote = "몬스터가 놀라 있어요. 잠시 뒤에 사용해 주세요.";
                    return false;
                case RoundEventReason.Exhausted:
                    LastNote = "몬스터가 지쳐서 올 수 없어요.";
                    return false;
                default:
                    LastNote = "여기로는 몬스터가 올 수 없어요. 게임판 안에서 사용해 주세요.";
                    return false;
            }
        }
    }
}
