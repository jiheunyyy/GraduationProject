using ArHunt;
using ArHunt.Core;

namespace SignalHunter
{
    public sealed partial class SignalHunterApp
    {
        /// <summary>
        /// What Signal Hunter decides for the engine (see IGameRules). Most answers come from the hunter the game
        /// runs on (see SignalHunterHunter); the rest are the game's own charges, rewards and settings.
        /// </summary>
        sealed class Rules : GameRules
        {
            readonly SignalHunterApp game;

            public Rules(SignalHunterApp game) => this.game = game;

            public override bool ChoosesMonster => true;

            public override MonsterDefinition SelectMonster(FloorGrid grid, int seed) =>
                game.Hunter.SelectMonster(grid, seed);

            public override bool CanStartHunt(HuntRound round) => game.Hunter.CanStartHunt;

            public override string HuntRetryHint =>
                !game.Progress.CanSpend
                    ? game.StorageHint
                    : game.ChargeHint(game.Progress.ExplorationCharges(Now), "AP");

            public override string HuntRetryText => game.Words.common.retry;

            public override HuntInventory HuntSupplies() => game.Hunter.Supplies();

            // Shown once the field is confirmed: what the floor is, and whom it favours (the choice itself stays a draw).
            public override string FieldNote => game.Hunter.FieldNote;

            public override string HuntResultText(string roundId) => game.RewardText(RewardIds.Round(roundId));

            public override bool DebugToggleOffered => DeveloperTools;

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
                !game.Progress.CanSpend ? game.StorageHint : game.ChargeHint(game.Progress.BossCharges(Now), "BP");

            public override string BossRetryText => game.Words.common.retry;

            public override string BattleResultText(string encounterId) =>
                game.RewardText(RewardIds.Battle(encounterId));
        }
    }
}
