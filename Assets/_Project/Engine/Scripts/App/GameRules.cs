using ArHunt.Core;

namespace ArHunt
{
    /// <summary>
    /// What a game decides for the engine: which monster hides in a field, whether a hunt or a boss fight may start,
    /// what the player brings into them. The session asks its rules at each
    /// such point and never learns which game answers.
    /// </summary>
    public interface IGameRules
    {
        /// <summary>Whether the game picks the monster of a newly scanned field itself.</summary>
        bool ChoosesMonster { get; }

        /// <summary>The monster hiding in a newly confirmed field. Null keeps the current one.</summary>
        MonsterDefinition SelectMonster(FloorGrid grid, int seed);

        bool CanStartHunt(HuntRound round);

        /// <summary>Items a round starts with (owned stock in a product). Null keeps the fixed loadout.</summary>
        HuntInventory HuntSupplies();

        /// <summary>The player's battle values after the game's own additions (equipment, level).</summary>
        PlayerBattleSettings PlayerRules(PlayerBattleSettings basis);

        bool SpellAvailable(AttackSpellDefinition spell);

        /// <summary>Element strengths of a fight. Null fights without elements.</summary>
        BattleElements BattleElementRules(MonsterDefinition monster, int stage);

        /// <summary>What a won fight may drop. Null drops nothing.</summary>
        LootTable BattleDrops(MonsterDefinition monster, int stage);

        /// <summary>Whether camera gestures may feed battle combos; button input and hand rendering are independent.</summary>
        bool CameraSignsAllowed { get; }

        bool CanRetryBoss { get; }
    }

    /// <summary>
    /// The engine's own answers, which a scene without a game runs on: everything is allowed, nothing is added.
    /// A game derives from it and overrides only what it decides.
    /// </summary>
    public class GameRules : IGameRules
    {
        public static readonly IGameRules Default = new GameRules();

        public virtual bool ChoosesMonster => false;

        public virtual MonsterDefinition SelectMonster(FloorGrid grid, int seed) => null;

        public virtual bool CanStartHunt(HuntRound round) => true;

        public virtual HuntInventory HuntSupplies() => null;

        public virtual PlayerBattleSettings PlayerRules(PlayerBattleSettings basis) => basis;

        public virtual bool SpellAvailable(AttackSpellDefinition spell) => true;

        public virtual BattleElements BattleElementRules(MonsterDefinition monster, int stage) => null;

        public virtual LootTable BattleDrops(MonsterDefinition monster, int stage) => null;

        public virtual bool CameraSignsAllowed => true;
        public virtual bool CanRetryBoss => true;
    }
}
