using System;
using System.Collections.Generic;
using System.Linq;

namespace ArHunt.Core
{
    public sealed class PlayerProgress
    {
        readonly int[] thresholds;
        readonly int baseHealth,
            healthPerLevel;

        // Mirrors Data.grantedSources for O(1) duplicate checks; the list stays the serialized form.
        readonly HashSet<string> granted;
        public PlayerProgressData Data { get; }

        /// <summary>The charge rules this model spends and refills by.</summary>
        public ChargeRules Charges { get; }
        public int Level => 1 + thresholds.Skip(1).Count(x => Data.totalExperience >= x);
        public bool AtMaxLevel => Level == thresholds.Length;
        public int ExperienceIntoLevel => Data.totalExperience - thresholds[Level - 1];
        public int ExperienceToNextLevel => AtMaxLevel ? 0 : thresholds[Level] - thresholds[Level - 1];
        public int Health => (int)Math.Min(int.MaxValue, (long)baseHealth + (long)(Level - 1) * healthPerLevel);

        public PlayerProgress(
            PlayerProgressData data,
            int[] levels,
            int health = 100,
            int perLevel = 10,
            ChargeRules? charges = null
        )
        {
            Charges = charges ?? ChargeRules.Default;
            bool fresh = data == null;
            if (levels == null || levels.Length == 0 || levels[0] != 0 || health < 1 || perLevel < 0)
                throw new ArgumentException("Invalid progression rules");
            for (int i = 1; i < levels.Length; i++)
                if (levels[i] <= levels[i - 1])
                    throw new ArgumentException("Thresholds must increase");
            thresholds = (int[])levels.Clone();
            baseHealth = health;
            healthPerLevel = perLevel;
            Data = data ?? new PlayerProgressData();
            if (
                Data.formatVersion < 1
                || Data.formatVersion > PlayerProgressData.CurrentVersion
                || Data.totalExperience < 0
                || Data.gold < 0
                || Data.bossStagesCleared < 0
            )
                throw new ArgumentException("Invalid progress data");
            Data.grantedSources = Data.grantedSources ?? new List<string>();
            Data.codex = Data.codex ?? new List<MonsterCodexEntry>();
            Data.knownRecipeIds = Data.knownRecipeIds ?? new List<string>();
            Data.craftedSpellIds = Data.craftedSpellIds ?? new List<string>();
            Data.explorationCharges = Data.explorationCharges ?? new ActionCharges();
            Data.bossCharges = Data.bossCharges ?? new ActionCharges();
            Data.inventory = Data.inventory ?? new PlayerInventoryData();
            Data.inventory.NormalizeAndValidate();
            // A new hunter starts with every charge the rules allow.
            if (fresh)
                Data.explorationCharges.current = Data.bossCharges.current = Charges.Maximum;
            if (
                Data.codex.Any(x =>
                    x == null
                    || string.IsNullOrWhiteSpace(x.monsterId)
                    || x.seen < 0
                    || x.captured < 0
                    || x.defeated < 0
                )
                || Data.codex.Select(x => x.monsterId).Distinct().Count() != Data.codex.Count
            )
                throw new ArgumentException("Invalid codex data");
            Data.formatVersion = PlayerProgressData.CurrentVersion;
            granted = new HashSet<string>(
                Data.grantedSources.Where(x => !string.IsNullOrWhiteSpace(x)),
                StringComparer.Ordinal
            );
        }

        public bool Granted(string sourceId) => !string.IsNullOrWhiteSpace(sourceId) && granted.Contains(sourceId);

        public ExperienceGrant Apply(ProgressEvent e, bool replay = false)
        {
            if (
                string.IsNullOrWhiteSpace(e.Id)
                || e.Value < 0
                || e.Gold < 0
                || ((e.Gold != 0 || !(e.Loot?.IsEmpty ?? true)) && e.Kind != ProgressEventKind.Experience)
                || !Enum.IsDefined(typeof(ProgressEventKind), e.Kind)
            )
                throw new ArgumentException("Invalid reward");
            int before = Level,
                old = Data.totalExperience;
            long oldGold = Data.gold;
            var loot = LootReward.Empty;
            if (granted.Contains(e.Id))
                return new ExperienceGrant(false, 0, before, before);
            if (e.Kind == ProgressEventKind.ExplorationSpend || e.Kind == ProgressEventKind.BossSpend)
            {
                var charges = e.Kind == ProgressEventKind.BossSpend ? Data.bossCharges : Data.explorationCharges;
                // Replaying an older event against a newer refill clock must not read as a backwards clock and
                // pull the refill reference into the past (that would mint extra charges on the next refresh).
                long time = replay ? Math.Max(e.Time, charges.lastRefillUtc) : e.Time;
                if (!charges.TrySpend(time, Charges) && !replay)
                    return new ExperienceGrant(false, 0, before, before);
            }
            else if (e.Kind == ProgressEventKind.Experience)
            {
                // Experience and currency share one event ID, pending entry and saved snapshot.
                Data.totalExperience = (int)Math.Min(int.MaxValue, (long)old + e.Value);
                Data.gold += Math.Min((long)e.Gold, long.MaxValue - Data.gold);
                loot = (e.Loot ?? LootReward.Empty).Grant(Data);
            }
            else if (e.Kind == ProgressEventKind.BossStage)
                Data.bossStagesCleared = Math.Max(Data.bossStagesCleared, e.Value);
            else if (e.Kind == ProgressEventKind.ItemUse)
            {
                // MonsterId carries the item ID. The effect already happened in the hunt; this is its ledger entry.
                if (string.IsNullOrWhiteSpace(e.MonsterId))
                    throw new ArgumentException("Item ID required");
                var stack = Data.inventory.items.Find(i => i.id == e.MonsterId);
                if (stack == null)
                {
                    if (!replay)
                        return new ExperienceGrant(false, 0, before, before);
                }
                else
                {
                    stack.quantity--;
                    if (stack.quantity <= 0)
                        Data.inventory.items.Remove(stack);
                }
            }
            else if (
                e.Kind == ProgressEventKind.Seen
                || e.Kind == ProgressEventKind.Captured
                || e.Kind == ProgressEventKind.Defeated
            )
            {
                if (string.IsNullOrWhiteSpace(e.MonsterId))
                    throw new ArgumentException("Monster ID required");
                var entry = Data.codex.Find(x => x.monsterId == e.MonsterId);
                if (entry == null)
                {
                    entry = new MonsterCodexEntry
                    {
                        monsterId = e.MonsterId,
                        firstSeenUtc = DateTimeOffset.FromUnixTimeSeconds(e.Time).UtcDateTime.ToString("O"),
                    };
                    Data.codex.Add(entry);
                }
                if (e.Kind == ProgressEventKind.Seen)
                    entry.seen++;
                else if (e.Kind == ProgressEventKind.Captured)
                    entry.captured++;
                else
                    entry.defeated++;
            }
            else
                throw new ArgumentException($"No rule for the progress event kind {e.Kind}");
            Data.grantedSources.Add(e.Id);
            granted.Add(e.Id);
            return new ExperienceGrant(true, Data.totalExperience - old, before, Level, Data.gold - oldGold, loot);
        }
    }
}
