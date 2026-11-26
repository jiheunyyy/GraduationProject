using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// What lies on the field besides the burrows, as the rest of the game reaches it: the switches and commands
    /// forwarded to <see cref="FieldLayers"/> and to the objects' runtime, and the quests the layers make possible.
    /// </summary>
    public sealed partial class HuntSession
    {
        /// <summary>Runtime feature toggle: patches, biome sound and (stage 5) speed together. The layout is kept so ON shows it again.</summary>
        public bool BiomesEnabled
        {
            get => Layers != null && Layers.BiomesEnabled;
            set => Layers.BiomesEnabled = value;
        }

        QuestCapabilities Capabilities(PreparedField field)
        {
            var ids = new List<string>();
            if (BiomesEnabled && field?.Biomes != null)
                foreach (var patch in field.Biomes.Patches)
                {
                    var d = field.Biomes.Definitions[patch.Biome];
                    if (d && !ids.Contains(d.Id))
                        ids.Add(d.Id);
                }
            return new QuestCapabilities
            {
                ObjectsUsable = ObjectsEnabled && field?.Objects != null && field.Objects.Usable,
                ObstaclesAllowed = settings.ObstacleLimitForHoles(field?.HoleCount ?? 0) > 0,
                SensorsAllowed = settings.sensorsEnabled && settings.sensorLimit > 0 && SensorSpotExists(field),
                BiomeIds = ids.ToArray(),
                BiomeDefinitions = settings.biomeDefinitions,
            };
        }

        /// <summary>A walkable cell on the field lies within the sensor's enter radius of some burrow-to-burrow route (plan §3 선정).</summary>
        bool SensorSpotExists(PreparedField field)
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

        public bool ObjectsEnabled
        {
            get => Layers != null && Layers.ObjectsEnabled;
            set => Layers.ObjectsEnabled = value;
        }

        /// <summary>An object placed on a biome patch is inactive while biomes are off: hidden, untouchable, not counted. Its state is kept.</summary>
        public bool ObjectActive(int index) => objectRuntime.ObjectActive(index);

        public string TouchObject(int index, Vector2 screen) => objectRuntime.TouchObject(index, screen);

        public int UsableObjects(InteractiveEffect effect) => objectRuntime.UsableObjects(effect);

        /// <summary>Speed multiplier of the biome patch at a board position; 1 outside patches or with biomes off.</summary>
        public float BiomeSpeedScale(Vector2 position) => Layers.SpeedScaleAt(position);

        /// <summary>Debug: regenerate with the seed the current layout was made with (must give the same layout), or with a new one.</summary>
        public bool RegenerateBiomes(bool sameSeed)
        {
            if (Grid == null || Placement?.Holes == null)
                return false;
            Layers.Rebuild(Grid, Placement, Layers.NextSeed(sameSeed, LayoutSeed), true);
            return true;
        }
    }
}
