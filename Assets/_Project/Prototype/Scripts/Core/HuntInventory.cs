using System;
using System.Collections.Generic;

namespace MoleHunt.Prototype.Core
{
    public enum HuntItemEffect { Freeze, Reveal }

    public sealed class HuntItemDefinition
    {
        public readonly string Id, Name, Description;
        public readonly HuntItemEffect Effect;
        public readonly float Duration;
        public HuntItemDefinition(string id, string name, string description, HuntItemEffect effect, float duration)
        { Id = id; Name = name; Description = description; Effect = effect; Duration = duration; }
    }

    public static class HuntItemCatalog
    {
        public static readonly IReadOnlyList<HuntItemDefinition> All = Array.AsReadOnly(new[] {
            new HuntItemDefinition("freeze", "두더지 멈추기", "5초 동안 움직임을 멈춰요", HuntItemEffect.Freeze, 5),
            new HuntItemDefinition("reveal", "위치 공개", "10초 동안 위치를 보여줘요", HuntItemEffect.Reveal, 10)
        });
    }

    /// <summary>Per-round prototype supplies; crafting/rewards can grant items through Add.</summary>
    public sealed class HuntInventory
    {
        readonly Dictionary<string, int> counts = new Dictionary<string, int>();
        public HuntInventory() { foreach (var item in HuntItemCatalog.All) Add(item.Id, 1); }
        public int Count(string id) => id != null && counts.TryGetValue(id, out int count) ? count : 0;
        public void Add(string id, int count)
        {
            if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count));
            foreach (var item in HuntItemCatalog.All)
                if (item.Id == id) { counts[id] = checked(Count(id) + count); return; }
            throw new ArgumentException("Unknown item", nameof(id));
        }
        internal bool TryUse(string id, HuntSimulation simulation)
        {
            if (Count(id) == 0) return false;
            foreach (var item in HuntItemCatalog.All)
            {
                if (item.Id != id) continue;
                switch (item.Effect)
                {
                    case HuntItemEffect.Freeze:
                        if (simulation.FreezeRemaining > 0) return false;
                        simulation.Freeze(item.Duration); break;
                    case HuntItemEffect.Reveal:
                        if (simulation.RevealRemaining > 0) return false;
                        simulation.Reveal(item.Duration); break;
                    default: return false;
                }
                counts[id]--; return true;
            }
            return false;
        }
    }
}
