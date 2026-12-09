using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>The six bonus quests (expansion plan §3). Three need the capture to count; three lock in the moment they happen.</summary>
    public enum QuestKind
    {
        PerfectHunt,
        CleverHunter,
        CarefulDrive,
        AllAsPlanned,
        MyWay,
        TrustedMyGut,
    }

    public sealed class Quest
    {
        public readonly QuestKind Kind;

        /// <summary>AllAsPlanned: the biome ids to visit (1‥3). Empty for the other kinds.</summary>
        public readonly string[] BiomeIds;
        public readonly string Id,
            Name,
            Description;
        public readonly int Points,
            Experience,
            StimulusLimit,
            RequiredCount,
            AllowedLightUses;
        public readonly bool RequiresCapture;
        readonly IEnumerable<BiomeDefinition> definitions;

        public Quest(
            QuestKind kind,
            string[] biomeIds = null,
            IEnumerable<BiomeDefinition> definitions = null,
            QuestDefinition data = null
        )
        {
            Kind = kind;
            BiomeIds = biomeIds ?? Array.Empty<string>();
            this.definitions = definitions;
            Id = data ? data.id : kind.ToString();
            Name = data ? data.displayName : "알 수 없는 퀘스트";
            Description = data
                ? data
                    .description.Replace("{limit}", data.stimulusLimit.ToString())
                    .Replace("{count}", data.requiredCount.ToString())
                    .Replace("{lights}", data.allowedLightUses.ToString())
                : "";
            Points = data ? data.points : 0;
            Experience = data ? data.experience : 0;
            RequiredCount = data ? data.requiredCount : 1;
            AllowedLightUses = data ? data.allowedLightUses : 0;
            StimulusLimit = data ? data.stimulusLimit : 0;
            RequiresCapture = data && data.requiresCapture;
        }

        public string BiomeName(string id, string unknown = null) =>
            QuestCatalog.BiomeName(id, definitions, unknown);

        public string BiomeNames => QuestCatalog.BiomeNames(BiomeIds, definitions);

        public override string ToString() => Name + (BiomeIds.Length > 0 ? " (" + BiomeNames + ")" : "");
    }

    /// <summary>What a field makes possible, for the selection (plan §3 선정).</summary>
    public struct QuestCapabilities
    {
        public bool ObjectsUsable,
            ObstaclesAllowed,
            SensorsAllowed;

        /// <summary>Distinct biome ids actually placed on the field.</summary>
        public string[] BiomeIds;
        public IEnumerable<BiomeDefinition> BiomeDefinitions;
    }
}
