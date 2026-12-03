using System.Collections.Generic;
using ArHunt.Core;

namespace ArHunt
{
    /// <summary>
    /// What a prepared field lets a quest ask for: the biomes on it, whether its objects can be used, whether an
    /// obstacle or a sensor may be installed. Quests are chosen only among those the field can satisfy.
    /// </summary>
    internal static class FieldQuestCapabilities
    {
        public static QuestCapabilities Of(
            PreparedField field,
            GameSettings settings,
            bool biomesEnabled,
            bool objectsEnabled
        )
        {
            var ids = new List<string>();
            if (biomesEnabled && field?.Biomes != null)
                foreach (var patch in field.Biomes.Patches)
                {
                    var d = field.Biomes.Definitions[patch.Biome];
                    if (d && !ids.Contains(d.Id))
                        ids.Add(d.Id);
                }
            return new QuestCapabilities
            {
                ObjectsUsable = objectsEnabled && field?.Objects != null && field.Objects.Usable,
                ObstaclesAllowed = settings.ObstacleLimitForHoles(field?.HoleCount ?? 0) > 0,
                SensorsAllowed =
                    settings.sensorsEnabled && settings.sensorLimit > 0 && SensorSpotExists(field, settings),
                BiomeIds = ids.ToArray(),
                BiomeDefinitions = settings.biomeDefinitions,
            };
        }

        /// <summary>A walkable cell on the field lies within the sensor's enter radius of some burrow-to-burrow route (plan §3 선정).</summary>
        static bool SensorSpotExists(PreparedField field, GameSettings settings)
        {
            if (field?.Grid == null || field.Holes.Length < 2)
                return false;
            var nav = new HuntNavigation(
                field.Grid,
                field.Holes,
                settings.otherHoleAvoidanceRadius,
                settings.obstacleRadius
            );
            var routes = new List<HuntPath>();
            for (int a = 0; a < field.Holes.Length; a++)
            for (int b = a + 1; b < field.Holes.Length; b++)
            {
                var p = nav.Find(field.Holes[a], b);
                if (p != null)
                    routes.Add(p);
            }
            for (int i = 0; i < field.Grid.Count; i++)
            {
                if (!field.Grid[i].Walkable)
                    continue;
                var c = field.Grid.Centre(i);
                foreach (var r in routes)
                    for (int k = 1; k < r.Points.Count; k++)
                        if (
                            HuntNavigation.DistanceToSegment(c, r.Points[k - 1], r.Points[k])
                            <= settings.sensorEnterRadius
                        )
                            return true;
            }
            return false;
        }
    }
}
