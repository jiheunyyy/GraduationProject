using System;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>What the field's layers need to know about the session at the moment they act.</summary>
    public readonly struct FieldLayerContext
    {
        /// <summary>The grid the board is on.</summary>
        public readonly FloorGrid Grid;

        /// <summary>The floor snapshot the layout was confirmed on (phone), or null.</summary>
        public readonly FloorGrid ConfirmedGround;

        /// <summary>The burrow layout of the prepared field, or null.</summary>
        public readonly HolePlacementResult Placement;
        public readonly HuntRound Round;

        /// <summary>How far above the floor the layers are drawn.</summary>
        public readonly float Lift;

        public FieldLayerContext(
            FloorGrid grid,
            FloorGrid confirmedGround,
            HolePlacementResult placement,
            HuntRound round,
            float lift
        )
        {
            Grid = grid;
            ConfirmedGround = confirmedGround;
            Placement = placement;
            Round = round;
            Lift = lift;
        }
    }

    /// <summary>
    /// What lies on a field besides its burrows: biome patches and interactive objects. Holds the two layouts and
    /// whether each layer is switched on, and keeps their views, the objects' runtime and the round in step
    /// whenever a layout or a switch changes. The session tells it which field to show; it asks the session only
    /// for the context above.
    /// </summary>
    public sealed class FieldLayers
    {
        const int BiomeSeedSalt = HoleCandidateSearch.BiomeSeedSalt;
        const int ObjectSeedSalt = HoleCandidateSearch.ObjectSeedSalt;

        /// <summary>The clear band a decoration keeps: the same one between two decorations and around a burrow.</summary>
        float DecorationGap => settings.biomeDecorations.footprintGap;

        readonly GameSettings settings;
        readonly BiomeView biomeView;
        readonly InteractiveObjectView objectView;
        readonly FieldObjectRuntime objectRuntime;
        readonly Func<FieldLayerContext> context;
        readonly Action changed;
        readonly IBiomeLayoutProvider biomeProvider = new RuleBasedBiomeLayoutProvider();

        bool biomesEnabled;
        bool objectsEnabled;

        // The prepared field whose layers are shown, and the burrow layout the biomes were made for.
        PreparedField applied;
        HolePlacementResult placementFor;
        int shuffle;

        /// <param name="changed">Called whenever the biomes under the hunt target may have changed.</param>
        public FieldLayers(
            GameSettings settings,
            BiomeView biomeView,
            InteractiveObjectView objectView,
            FieldObjectRuntime objectRuntime,
            Func<FieldLayerContext> context,
            Action changed
        )
        {
            this.settings = settings;
            this.biomeView = biomeView;
            this.objectView = objectView;
            this.objectRuntime = objectRuntime;
            this.context = context;
            this.changed = changed;
            biomesEnabled = settings.biomesEnabled;
            objectsEnabled = settings.objectsEnabled;
        }

        /// <summary>Virtual biome patches of the current field (null when no field exists).</summary>
        public BiomeLayout Biomes { get; private set; }

        /// <summary>Touchable objects of the current field (null when no field exists).</summary>
        public InteractiveObjectLayout Objects { get; private set; }

        /// <summary>The biomes that count right now: the layout while the layer is on, otherwise none.</summary>
        public BiomeLayout ActiveBiomes => biomesEnabled ? Biomes : null;

        /// <summary>Runtime feature toggle: patches, biome sound and (stage 5) speed together. The layout is kept so ON shows it again.</summary>
        public bool BiomesEnabled
        {
            get => biomesEnabled;
            set
            {
                biomesEnabled = value;
                var c = context();
                biomeView.Show(
                    c.Grid,
                    Biomes,
                    c.Lift,
                    biomesEnabled,
                    settings.biomeFeatherWidth,
                    DecorationBlocked,
                    settings.biomeDecorations,
                    c.ConfirmedGround
                );
                changed();
                objectRuntime.Present(0);
                c.Round?.SetBiomes(ActiveBiomes);
            }
        }

        public bool ObjectsEnabled
        {
            get => objectsEnabled;
            set
            {
                objectsEnabled = value;
                var c = context();
                objectView.Show(Objects, c.Lift, objectsEnabled, c.ConfirmedGround ?? c.Grid);
                objectView.ResetClocks();
                objectRuntime.Present(0);
            }
        }

        /// <summary>Whether the layers shown are already those of this prepared field.</summary>
        public bool Shows(PreparedField field) => ReferenceEquals(applied, field);

        /// <summary>Shows the layers a prepared field already carries (data computed during the search; nothing is recomputed here).</summary>
        public void Show(PreparedField field)
        {
            applied = field;
            placementFor = field.Placement;
            Biomes = field.Biomes;
            Objects = field.Objects;
            objectRuntime.Reset();
            var c = context();
            biomeView.Show(
                field.Grid,
                Biomes,
                c.Lift,
                biomesEnabled,
                settings.biomeFeatherWidth,
                DecorationBlocked,
                settings.biomeDecorations,
                c.ConfirmedGround
            );
            objectView.Show(Objects, c.Lift, objectsEnabled, c.ConfirmedGround ?? field.Grid);
            objectView.ResetClocks();
            objectRuntime.Present(0);
            changed();
            // As in Rebuild: the round judges biome visits against the biomes on the floor.
            c.Round?.SetBiomes(ActiveBiomes);
        }

        /// <summary>
        /// Debug "같은 시드 / 새 시드": recomputes the layers on the given burrows (the prepared field keeps its own).
        /// Same grid and layout as before → kept as they are, unless forced.
        /// </summary>
        public void Rebuild(FloorGrid grid, HolePlacementResult placement, int seed, bool force = false)
        {
            if (grid == null || placement?.Holes == null)
            {
                Clear();
                return;
            }
            var c = context();
            if (!force && Biomes != null && ReferenceEquals(c.Grid, grid) && placement.SameLayoutAs(placementFor))
                return;
            applied = null;
            var rules = settings.CreateHuntRules(placement.ActualCount);
            var navigation = new HuntNavigation(grid, placement.Holes, rules.HoleRadius, rules.ObstacleRadius);
            Biomes = biomeProvider.Create(
                grid,
                navigation,
                settings.biomeDefinitions,
                settings.BiomeRules,
                seed ^ BiomeSeedSalt
            );
            placementFor = placement;
            Debug.Log($"[Biome] seed={Biomes.Seed} {Biomes.Summary}");
            // Objects after the biomes: patches get their own objects, the rest goes on plain floor. The biome view
            // is drawn once the objects exist so its decorations keep out of their touch targets.
            Objects = InteractiveObjectSpawner.Create(
                grid,
                navigation,
                ActiveBiomes,
                settings.objectDefinitions,
                settings.ObjectRules,
                seed ^ ObjectSeedSalt
            );
            objectRuntime.Reset();
            biomeView.Show(
                grid,
                Biomes,
                c.Lift,
                biomesEnabled,
                settings.biomeFeatherWidth,
                DecorationBlocked,
                settings.biomeDecorations,
                c.ConfirmedGround
            );
            Debug.Log($"[Object] seed={Objects.Seed} usable={Objects.Usable} {Objects.Summary}");
            objectView.Show(Objects, c.Lift, objectsEnabled, c.ConfirmedGround ?? grid);
            objectView.ResetClocks();
            objectRuntime.Present(0);
            changed();
            // The round judges biome visits against the biomes it is told about: the rebuilt layout, not the prepared one.
            c.Round?.SetBiomes(ActiveBiomes);
        }

        /// <summary>
        /// The seed for recomputing the layers: the one the current biomes were made with (which must give the same
        /// layout again), or a new one. A separate counter: the burrow layout's own shuffle must not move when only
        /// the biomes are rerolled.
        /// </summary>
        public int NextSeed(bool sameSeed, int layoutSeed) =>
            sameSeed && Biomes != null ? Biomes.Seed ^ BiomeSeedSalt : layoutSeed + ++shuffle * 31;

        public void Clear()
        {
            applied = null;
            Biomes = null;
            placementFor = null;
            biomeView.Show(null, null, 0, false);
            Objects = null;
            objectRuntime.Clear();
            objectView.Show(null, 0, false);
            changed();
        }

        /// <summary>Speed multiplier of the biome patch at a board position; 1 outside patches or with biomes off.</summary>
        public float SpeedScaleAt(Vector2 position)
        {
            if (!biomesEnabled || Biomes == null)
                return 1;
            var grid = context().Grid;
            if (grid == null)
                return 1;
            var definition = Biomes.DefinitionAt(grid, position);
            return definition ? definition.speedMultiplier : 1;
        }

        /// <summary>Reserve the complete decoration footprint around burrows, touch targets and object animations.</summary>
        bool DecorationBlocked(Vector2 point, float radius)
        {
            var placement = context().Placement;
            if (placement?.Holes != null)
                foreach (var hole in placement.Holes)
                    if (VisualFootprint.Overlaps(point, radius, hole, settings.holeVisualDiameter * .5f, DecorationGap))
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
    }
}
