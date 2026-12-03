using ArHunt.Core;

namespace ArHunt
{
    /// <summary>
    /// What a game decides for the engine: which monster hides in a field, whether a hunt or a boss fight may start,
    /// what the player brings into them and what a result is worth in words. The session asks its rules at each
    /// such point and never learns which game answers. A text answer of null leaves the screen's own wording.
    /// </summary>
    public interface IGameRules
    {
        /// <summary>Whether the game picks the monster of a newly scanned field itself.</summary>
        bool ChoosesMonster { get; }

        /// <summary>The monster hiding in a newly confirmed field. Null keeps the current one.</summary>
        MonsterDefinition SelectMonster(FloorGrid grid, int seed);

        bool CanStartHunt(HuntRound round);

        /// <summary>Why a hunt cannot start now.</summary>
        string HuntRetryHint { get; }

        /// <summary>The label of the button that starts the next hunt.</summary>
        string HuntRetryText { get; }

        /// <summary>Items a round starts with (owned stock in a product). Null keeps the fixed loadout.</summary>
        HuntInventory HuntSupplies();

        /// <summary>A line or two shown while the player checks the field before the hunt.</summary>
        string FieldNote { get; }

        /// <summary>What the finished round earned, for the result screen.</summary>
        string HuntResultText(string roundId);

        /// <summary>Whether the tool column offers the debug toggle, which shows the hidden monster and its route.</summary>
        bool DebugToggleOffered { get; }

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

        /// <summary>Why the boss cannot be fought again now.</summary>
        string BossRetryHint { get; }

        /// <summary>The label of the button that fights the boss again.</summary>
        string BossRetryText { get; }

        /// <summary>What the finished fight earned, for the result screen.</summary>
        string BattleResultText(string encounterId);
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

        public virtual string HuntRetryHint => null;
        public virtual string HuntRetryText => null;

        public virtual HuntInventory HuntSupplies() => null;

        public virtual string FieldNote => null;

        public virtual string HuntResultText(string roundId) => null;

        public virtual bool DebugToggleOffered => true;

        public virtual PlayerBattleSettings PlayerRules(PlayerBattleSettings basis) => basis;

        public virtual bool SpellAvailable(AttackSpellDefinition spell) => true;

        public virtual BattleElements BattleElementRules(MonsterDefinition monster, int stage) => null;

        public virtual LootTable BattleDrops(MonsterDefinition monster, int stage) => null;

        public virtual bool CameraSignsAllowed => true;
        public virtual bool CanRetryBoss => true;
        public virtual string BossRetryHint => null;
        public virtual string BossRetryText => null;

        public virtual string BattleResultText(string encounterId) => null;
    }
}
