using System;

namespace ArHunt.Core
{
    /// <summary>
    /// The IDs of the progress ledger. Every grant and every spend is applied once per ID, and the IDs are saved
    /// with the player (grantedSources): their spelling is part of the save format and must not change.
    /// </summary>
    public static class RewardIds
    {
        public const string RoundPrefix = "round:",
            BattlePrefix = "battle:";

        /// <summary>What a new hunter starts with; one per save.</summary>
        public const string StartingSupplies = "start";

        /// <summary>A captured round's experience.</summary>
        public static string Round(string roundId) => RoundPrefix + roundId;

        /// <summary>A won battle's experience, gold and loot.</summary>
        public static string Battle(string encounterId) => BattlePrefix + encounterId;

        public static bool IsBattle(string id) => id != null && id.StartsWith(BattlePrefix, StringComparison.Ordinal);

        public static string Seen(string roundId) => "seen:" + roundId;

        public static string Captured(string roundId) => "captured:" + roundId;

        public static string Defeated(string encounterId) => "defeated:" + encounterId;

        public static string ExplorationSpend(string roundId) => "spend:" + roundId;

        public static string BossSpend(string encounterId) => "bossSpend:" + encounterId;

        public static string BossStage(string encounterId) => "bossStage:" + encounterId;

        /// <summary>One use of an item in a round; the unique part keeps two uses of the same item apart.</summary>
        public static string ItemUse(string roundId, string unique) => "use:" + roundId + ":" + unique;

        public static string Craft(string operationId) => "craft:" + operationId;

        public static string TestInstall(string installId) => "test-install:" + installId;

        public static string TestCodex(string monsterId) => "test-codex:" + monsterId;
    }
}
