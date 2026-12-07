using ArHunt.Core;

namespace ArHunt.Editor
{
    /// <summary>
    /// The running game's rules with one decision fixed for a verification. Everything else is still asked of the
    /// game, so the case runs on the real rules but for the one it sets. See VerificationScope.OverrideRules.
    /// </summary>
    public sealed class GameRulesOverride : IGameRules
    {
        readonly IGameRules game;

        /// <summary>The monster every newly confirmed field gets. Null lets the game choose again.</summary>
        public MonsterDefinition Monster;

        public GameRulesOverride(IGameRules game) => this.game = game;

        public bool ChoosesMonster => Monster || game.ChoosesMonster;

        public MonsterDefinition SelectMonster(FloorGrid grid, int seed) =>
            Monster ? Monster : game.SelectMonster(grid, seed);

        public bool CanStartHunt(HuntRound round) => game.CanStartHunt(round);

        public HuntInventory HuntSupplies() => game.HuntSupplies();

        public PlayerBattleSettings PlayerRules(PlayerBattleSettings basis) => game.PlayerRules(basis);

        public bool SpellAvailable(AttackSpellDefinition spell) => game.SpellAvailable(spell);

        public BattleElements BattleElementRules(MonsterDefinition monster, int stage) =>
            game.BattleElementRules(monster, stage);

        public LootTable BattleDrops(MonsterDefinition monster, int stage) => game.BattleDrops(monster, stage);

        public bool CameraSignsAllowed => game.CameraSignsAllowed;
        public bool CanRetryBoss => game.CanRetryBoss;
    }
}
