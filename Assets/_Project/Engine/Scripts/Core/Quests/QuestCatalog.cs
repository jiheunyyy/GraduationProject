using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    public static class QuestCatalog
    {
        public const int ScoreRuleVersion = 1;

        /// <summary>
        /// The area's display name. <paramref name="unknown"/> is what a screen calls an area the data no longer
        /// has; without it the name is the one the record file and the log use.
        /// </summary>
        public static string BiomeName(
            string id,
            IEnumerable<BiomeDefinition> definitions = null,
            string unknown = null
        )
        {
            if (definitions != null)
                foreach (var definition in definitions)
                    if (definition && definition.Id == id)
                        return string.IsNullOrWhiteSpace(definition.displayName)
                            ? definition.Id
                            : definition.displayName;
            return unknown ?? "알 수 없는 지역";
        }

        public static string BiomeNames(
            string[] ids,
            IEnumerable<BiomeDefinition> definitions = null,
            string unknown = null
        ) =>
            string.Join(
                ", ",
                Array.ConvertAll(ids ?? Array.Empty<string>(), id => BiomeName(id, definitions, unknown))
            );
    }
}
