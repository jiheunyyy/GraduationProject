using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>What lies on the field besides the burrows: biomes, interactive objects and the quests they make possible.</summary>
    public sealed partial class HuntSession
    {
        /// <summary>Runtime feature toggle: patches, biome sound and (stage 5) speed together. The layout is kept so ON shows it again.</summary>
        public bool BiomesEnabled
        {
            get => biomesEnabled;
            set
            {
                biomesEnabled = value;
                BiomeView.Show(
                    Grid,
                    Biomes,
                    BiomeLift,
                    biomesEnabled,
                    settings.biomeFeatherWidth,
                    DecorationBlocked,
                    settings.biomeDecorations,
                    confirmedGround
                );
                soundSlot.Reset();
                objectRuntime.Present(0);
                Round?.SetBiomes(biomesEnabled ? Biomes : null);
            }
        }

        QuestCapabilities Capabilities(PreparedField field)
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
            get => objectsEnabled;
            set
            {
                objectsEnabled = value;
                ObjectView.Show(Objects, BiomeLift, objectsEnabled, confirmedGround ?? Grid);
                ObjectView.ResetClocks();
                objectRuntime.Present(0);
            }
        }

        /// <summary>An object placed on a biome patch is inactive while biomes are off: hidden, untouchable, not counted. Its state is kept.</summary>
        public bool ObjectActive(int index) => objectRuntime.ObjectActive(index);

        public string TouchObject(int index, Vector2 screen) => objectRuntime.TouchObject(index, screen);

        public int UsableObjects(InteractiveEffect effect) => objectRuntime.UsableObjects(effect);

        /// <summary>Reserve the complete decoration footprint around burrows, touch targets and object animations.</summary>
        bool DecorationBlocked(Vector2 point, float radius)
        {
            if (Placement?.Holes != null)
                foreach (var hole in Placement.Holes)
                    if (VisualFootprint.Overlaps(point, radius, hole, settings.holeVisualDiameter * .5f, .12f))
                        return true;
            if (Objects == null)
                return false;
            for (int i = 0; i < Objects.Objects.Count; i++)
            {
                var definition = Objects.DefinitionOf(i);
                if (definition == null)
                    continue;
                if (
                    VisualFootprint.Overlaps(
                        point,
                        radius,
                        Objects.Objects[i].Position,
                        VisualFootprint.ObjectRadius(definition)
                    )
                )
                    return true;
            }
            return false;
        }

        /// <summary>Debug "같은 시드 / 새 시드": recomputes the layers on the current burrows (the prepared field keeps its own).</summary>
        void RebuildLayers(FloorGrid grid, HolePlacementResult placement, int seed, bool force = false)
        {
            if (grid == null || placement?.Holes == null)
            {
                ClearLayers();
                return;
            }
            if (!force && Biomes != null && ReferenceEquals(Grid, grid) && placement.SameLayoutAs(biomesPlacementFor))
                return;
            appliedField = null;
            var rules = Rules(placement.ActualCount);
            var navigation = new HuntNavigation(grid, placement.Holes, rules.HoleRadius, rules.ObstacleRadius);
            Biomes = biomeProvider.Create(
                grid,
                navigation,
                settings.biomeDefinitions,
                settings.BiomeRules,
                seed ^ BiomeSeedSalt
            );
            biomesPlacementFor = placement;
            Debug.Log($"[Biome] seed={Biomes.Seed} {Biomes.Summary}");
            // Objects after the biomes: patches get their own objects, the rest goes on plain floor. The biome view
            // is drawn once the objects exist so its decorations keep out of their touch targets.
            Objects = InteractiveObjectSpawner.Create(
                grid,
                navigation,
                biomesEnabled ? Biomes : null,
                settings.objectDefinitions,
                settings.ObjectRules,
                seed ^ ObjectSeedSalt
            );
            objectRuntime.Reset();
            BiomeView.Show(
                grid,
                Biomes,
                BiomeLift,
                biomesEnabled,
                settings.biomeFeatherWidth,
                DecorationBlocked,
                settings.biomeDecorations,
                confirmedGround
            );
            Debug.Log($"[Object] seed={Objects.Seed} usable={Objects.Usable} {Objects.Summary}");
            ObjectView.Show(Objects, BiomeLift, objectsEnabled, confirmedGround ?? grid);
            ObjectView.ResetClocks();
            objectRuntime.Present(0);
            soundSlot.Reset();
            // The round judges biome visits against the biomes it is told about: the rebuilt layout, not the prepared one.
            Round?.SetBiomes(biomesEnabled ? Biomes : null);
        }

        /// <summary>Speed multiplier of the biome patch at a board position; 1 outside patches or with biomes off.</summary>
        public float BiomeSpeedScale(Vector2 position)
        {
            if (!biomesEnabled || Biomes == null || Grid == null)
                return 1;
            var definition = Biomes.DefinitionAt(Grid, position);
            return definition ? definition.speedMultiplier : 1;
        }

        void ClearLayers()
        {
            Biomes = null;
            biomesPlacementFor = null;
            BiomeView.Show(null, null, 0, false);
            Objects = null;
            objectRuntime.Clear();
            ObjectView.Show(null, 0, false);
            soundSlot.Reset();
        }

        /// <summary>Objects that can still be used this round, by kind (the HUD note when one kind runs out).</summary>
        /// <summary>Debug: regenerate with the seed the current layout was made with (must give the same layout).</summary>
        public bool RegenerateBiomes(bool sameSeed)
        {
            if (Grid == null || Placement?.Holes == null)
                return false;
            // A separate counter: the burrow layout's own shuffle must not move when only the biomes are rerolled.
            int seed = sameSeed && Biomes != null ? Biomes.Seed ^ BiomeSeedSalt : LayoutSeed + ++biomeShuffle * 31;
            RebuildLayers(Grid, Placement, seed, true);
            return true;
        }
    }
}
