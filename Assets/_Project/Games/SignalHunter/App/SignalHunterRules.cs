using ArHunt;
using ArHunt.Core;

namespace SignalHunter
{
    /// <summary>
    /// What Signal Hunter decides for the engine (see IGameRules). Most answers come from the hunter the game
    /// runs on (see IHunter); the rest are the game's own charges, rewards and settings.
    /// </summary>
    internal sealed class SignalHunterRules : GameRules
    {
        readonly SignalHunterApp game;

        public SignalHunterRules(SignalHunterApp game) => this.game = game;

        static long Now => SignalHunterApp.Now;

        public override bool ChoosesMonster => true;

        public override MonsterDefinition SelectMonster(FloorGrid grid, int seed) =>
            game.Hunter.SelectMonster(grid, seed);

        public override bool CanStartHunt(HuntRound round) => game.Hunter.CanStartHunt;

        public override string HuntRetryHint =>
            !game.Progress.CanSpend
                ? game.StorageHint
                : game.ChargeHint(game.Progress.ExplorationCharges(Now), game.Words.common.ap);

        public override string HuntRetryText => game.Words.common.retry;

        public override HuntInventory HuntSupplies() => game.Hunter.Supplies();

        // Shown once the field is confirmed: what the floor is, and whom it favours (the choice itself stays a draw).
        public override string FieldNote => game.Hunter.FieldNote;

        public override string HuntResultText(string roundId) => game.RewardText(RewardIds.Round(roundId));

        public override bool DebugToggleOffered => SignalHunterApp.DeveloperTools;

        public override PlayerBattleSettings PlayerRules(PlayerBattleSettings basis) =>
            game.EquippedPlayerRules(basis);

        public override bool SpellAvailable(AttackSpellDefinition spell) => game.Hunter.Knows(spell);

        public override BattleElements BattleElementRules(MonsterDefinition monster, int stage) =>
            game.Hunter.Elements(monster, stage);

        public override LootTable BattleDrops(MonsterDefinition monster, int stage) =>
            game.Hunter.Drops(monster, stage);

        public override bool CameraSignsAllowed => !game.ManualSigns;
        public override bool CanRetryBoss => game.Hunter.CanRetryBoss;

        public override string BossRetryHint =>
            !game.Progress.CanSpend ? game.StorageHint : game.ChargeHint(game.Progress.BossCharges(Now), game.Words.common.bp);

        public override string BossRetryText => game.Words.common.retry;

        public override string BattleResultText(string encounterId) =>
            game.RewardText(RewardIds.Battle(encounterId));
    }
}
