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

        public override bool ChoosesMonster => true;

        public override MonsterDefinition SelectMonster(FloorGrid grid, int seed) =>
            game.Hunter.SelectMonster(grid, seed);

        public override bool CanStartHunt(HuntRound round) => game.Hunter.CanStartHunt;

        public override HuntInventory HuntSupplies() => game.Hunter.Supplies();

        // Shown once the field is confirmed: what the floor is, and whom it favours (the choice itself stays a draw).

        public override PlayerBattleSettings PlayerRules(PlayerBattleSettings basis) =>
            game.EquippedPlayerRules(basis);

        public override bool SpellAvailable(AttackSpellDefinition spell) => game.Hunter.Knows(spell);

        public override BattleElements BattleElementRules(MonsterDefinition monster, int stage) =>
            game.Hunter.Elements(monster, stage);

        public override LootTable BattleDrops(MonsterDefinition monster, int stage) =>
            game.Hunter.Drops(monster, stage);

        public override bool CameraSignsAllowed => !game.ManualSigns;
        public override bool CanRetryBoss => game.Hunter.CanRetryBoss;
    }
}
