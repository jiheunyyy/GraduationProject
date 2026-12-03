using ArHunt;
using ArHunt.Core;

namespace SignalHunter
{
    // Who the game runs on. Normally that is the saved hunter: the save and the catalog decide what may be entered,
    // what is fought with and what is earned. The shared verifications run the same session on an open hunter
    // instead, which has no save: nothing is locked, spent, earned or written. The game asks its hunter and does
    // not ask which of the two it is; VerificationMode is read in one place, the Hunter property.
    public sealed partial class SignalHunterApp
    {
        interface IHunter
        {
            /// <summary>Whether there is a save the menus may change (craft, equip, carry, unlock).</summary>
            bool Saves { get; }

            /// <summary>Whether the device is asked for its permissions and the camera is required for AR.</summary>
            bool NeedsDevice { get; }
            bool Fades { get; }
            bool Music { get; }

            /// <summary>Whether the guide teaches this hunter (the first-time cards and pointers).</summary>
            bool Guided { get; }

            // What the session asks.
            MonsterDefinition SelectMonster(FloorGrid grid, int seed);
            string FieldNote { get; }
            PlayerBattleSettings BattleRules(PlayerBattleSettings original);
            LootTable Drops(MonsterDefinition monster, int stage);
            BattleElements Elements(MonsterDefinition monster, int stage);
            bool Knows(AttackSpellDefinition spell);
            bool CanRetryBoss { get; }
            bool CanStartHunt { get; }
            HuntInventory Supplies();

            /// <summary>Why an exploration cannot be entered now, or null when it can.</summary>
            string ExplorationRefusal();

            /// <summary>Whether a boss stage is closed now; `why` is what to tell the player, null when nothing is said.</summary>
            bool StageRefused(int stage, out string why);

            // The save.
            void Record(ProgressEvent progressEvent);
            void Forget(params string[] resultPrefixes);
            void Tick();
            void Flush();
        }

        /// <summary>The shared verifications set this: the session then runs on the open hunter.</summary>
        public bool VerificationMode { get; set; }

        IHunter saved;
        static readonly IHunter open = new OpenHunter();
        IHunter Hunter => VerificationMode ? open : saved ??= new SavedHunter(this);

        sealed class OpenHunter : IHunter
        {
            public bool Saves => false;
            public bool NeedsDevice => false;
            public bool Fades => false;
            public bool Music => false;
            public bool Guided => false;

            public MonsterDefinition SelectMonster(FloorGrid grid, int seed) => null;

            public string FieldNote => null;

            public PlayerBattleSettings BattleRules(PlayerBattleSettings original) => original;

            public LootTable Drops(MonsterDefinition monster, int stage) => LootTable.Empty;

            public BattleElements Elements(MonsterDefinition monster, int stage) => BattleElements.Neutral;

            public bool Knows(AttackSpellDefinition spell) => true;

            public bool CanRetryBoss => true;
            public bool CanStartHunt => true;

            public HuntInventory Supplies() => null;

            public string ExplorationRefusal() => null;

            public bool StageRefused(int stage, out string why)
            {
                why = null;
                return false;
            }

            public void Record(ProgressEvent progressEvent) { }

            public void Forget(params string[] resultPrefixes) { }

            public void Tick() { }

            public void Flush() { }
        }

        sealed class SavedHunter : IHunter
        {
            readonly SignalHunterApp app;

            public SavedHunter(SignalHunterApp app) => this.app = app;

            ProgressStore Progress => app.Progress;
            SignalHunterCatalog Catalog => app.catalog;

            public bool Saves => true;
            public bool NeedsDevice => true;
            public bool Fades => true;
            public bool Music => true;
            public bool Guided => true;

            public MonsterDefinition SelectMonster(FloorGrid grid, int seed)
            {
                var chosen = Catalog.Select(grid, seed, app.FallbackMonster, out var how);
                app.floorTendency = Catalog.FloorTendency(how);
                return chosen;
            }

            public string FieldNote => app.floorTendency;

            public PlayerBattleSettings BattleRules(PlayerBattleSettings original) =>
                PlayerLoadout.BattleRules(original, Progress.Player, Catalog);

            public LootTable Drops(MonsterDefinition monster, int stage) => Catalog.DropsFor(monster.id, stage);

            public BattleElements Elements(MonsterDefinition monster, int stage) =>
                Catalog.BattleElementsFor(monster.id, stage, Progress.Player.Data.inventory);

            public bool Knows(AttackSpellDefinition spell) =>
                spell.Available(Progress.Player.Level, Progress.Player.Data.craftedSpellIds);

            // Spending is locked while the save cannot be written (unreadable, future version, pending writes):
            // a fresh in-memory profile would otherwise hand out the full budget again (see ProgressStore.CanSpend).
            public bool CanRetryBoss =>
                Progress.CanSpend && (!Catalog.chargesEnabled || Progress.BossCharges(Now).current > 0);

            public bool CanStartHunt =>
                Progress.CanSpend && (!Catalog.chargesEnabled || Progress.ExplorationCharges(Now).current > 0);

            public HuntInventory Supplies() => app.HuntSupplies();

            public string ExplorationRefusal()
            {
                var charges = Progress.ExplorationCharges(Now);
                return Catalog.chargesEnabled && charges.current == 0 ? app.ChargeHint(charges, "AP") : null;
            }

            public bool StageRefused(int stage, out string why)
            {
                why = null;
                if (stage > Progress.Player.Data.bossStagesCleared + 1)
                    return true;
                if (!Progress.CanSpend)
                {
                    why = app.StorageHint;
                    return true;
                }
                var charges = Progress.BossCharges(Now);
                if (Catalog.chargesEnabled && charges.current == 0)
                {
                    why = app.ChargeHint(charges, "BP");
                    return true;
                }
                return false;
            }

            public void Record(ProgressEvent progressEvent) => app.celebrations.NoteLevelUp(Progress.Apply(progressEvent));

            public void Forget(params string[] resultPrefixes) => Progress.ForgetResults(resultPrefixes);

            public void Tick() => app.TickSavedProgress();

            public void Flush() => Progress?.Retry();
        }
    }
}
