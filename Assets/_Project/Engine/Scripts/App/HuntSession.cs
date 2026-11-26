using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    [DefaultExecutionOrder(-200)]
    public sealed class HuntSession : MonoBehaviour
    {
        public GameSettings settings;
        public ArHunt.GameIdentity gameIdentity;
        public ArHunt.IGameFrontEnd FrontEnd { get; set; }
        public System.Func<FloorGrid, int, MonsterDefinition> SelectMonster;
        public System.Func<HuntRound, bool> CanStartHunt;
        public event System.Action<HuntRound> HuntStarted;
        public System.Func<PlayerBattleSettings, PlayerBattleSettings> PlayerRules;
        public System.Func<MonsterDefinition, int, LootTable> BattleDrops;
        public System.Func<MonsterDefinition, int, BattleElements> BattleElementRules;
        public System.Func<AttackSpellDefinition, bool> SpellAvailable;

        /// <summary>Whether camera gestures may feed battle combos. Null allows them; button input and hand rendering are independent.</summary>
        public System.Func<bool> CameraSignsAllowed;
        public System.Func<string, string> BattleResultText;
        public System.Func<string, string> HuntResultText;
        public System.Func<bool> CanRetryBoss;
        public System.Func<string> BossRetryHint;
        public System.Func<string> HuntRetryHint,
            HuntRetryText,
            BossRetryText;
        public System.Action<string> BossRestarted;

        /// <summary>Items a round starts with (owned stock in a product). Null or a null result keeps the fixed loadout.</summary>
        public System.Func<HuntInventory> HuntInventorySource;

        /// <summary>Optional product wording for shared prompts, keyed by the default text. Null result keeps the default.</summary>
        public System.Func<string, string> Wording;

        /// <summary>Credit lines for assets only this product uses; appended to the shared credits in settings.</summary>
        public string ExtraCredits;

        /// <summary>A product's complete credits, shown instead of the shared text plus ExtraCredits (a product with its own font and art lists what it really ships).</summary>
        public string ProductCredits;

        /// <summary>A line or two a product shows while the player checks the field before the hunt (what the floor is, what that means).</summary>
        public System.Func<string> FieldNote;
        public event System.Action<HuntRound, string> HuntItemUsed;

        /// <summary>The player gave the hunt up from settings (any time between leaving the opening screen and the result). Raised before the session returns to the opening screen.</summary>
        public event System.Action HuntAbandoned;

        public void AbandonHunt()
        {
            if (Opening || BossActive)
                return;
            try
            {
                HuntAbandoned?.Invoke();
            }
            catch (System.Exception error)
            {
                Debug.LogException(error);
            }
            ReturnToOpening();
        }

        /// <summary>A won round whose captured battle could not start (round ID). The hunt result stands on its own.</summary>
        public event System.Action<string> CapturedBattleUnavailable;
        public string StorageDirectory => gameIdentity ? gameIdentity.StorageDirectory : RecordStore.DefaultDirectory;

        public string PreferenceKey(string name) =>
            (gameIdentity ? gameIdentity.preferencePrefix : "MoleHunt") + "." + name;

        public Transform boardRoot;
        public GameObject desktopRig;
        public GameObject arRig;
        public GameObject arSession;
        public DesktopInputAdapter desktopInput;
        public ArInputAdapter arInput;
        public AudioOutput audioOutput;
        public BoardView boardView;
        public HuntHud hud;
        public HuntInputQueue Inputs { get; private set; }
        FieldLifecycle fields;
        public HuntRound Round => fields?.Round;
        public HuntSimulation Simulation => Round?.Simulation;
        public FloorGrid Grid
        {
            get => fields?.Grid;
            private set => fields.Observe(value);
        }
        public bool Desktop { get; private set; }
        public bool Ready => Simulation != null && (Desktop || arInput.Tracking);
        public string SetupMessage => fields?.Message;

        /// <summary>The guaranteed layout (expansion stage 2) and its HolePlacementResult view for older readers.</summary>
        public FieldPreparer Preparer => fields?.Preparer;
        public PreparedField Prepared => Preparer?.Prepared;
        public HolePlacementResult Placement => Prepared?.Placement;
        PreparedField appliedField;
        public BoardFrame Frame => new BoardFrame(boardRoot.position, boardRoot.eulerAngles.y);
        public string LastInputLabel { get; private set; } = "아직 수신한 입력이 없어요.";
        public PhoneVoiceInput Sensors { get; private set; }
        public TorchOutput Torch { get; private set; }
        public FieldLighting Lighting { get; private set; }

        /// <summary>Virtual biome patches of the current field (null when the feature is off or no field exists).</summary>
        public BiomeLayout Biomes { get; private set; }
        public BiomeView BiomeView { get; private set; }
        readonly IBiomeLayoutProvider biomeProvider = new RuleBasedBiomeLayoutProvider();
        readonly SoundSlotStabilizer soundSlot = new SoundSlotStabilizer();
        public int SoundSlot => soundSlot.Current;
        bool biomesEnabled;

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
        HolePlacementResult biomesPlacementFor;
        int biomeShuffle;

        // Stage 4: touchable objects, their runtime states, the touch router and the input-method gate.
        public InteractiveObjectLayout Objects { get; private set; }
        FieldObjectRuntime objectRuntime;
        public IReadOnlyList<InteractiveObjectState> ObjectStates => objectRuntime.States;
        public InteractiveObjectView ObjectView { get; private set; }
        public TouchInputRouter Touch { get; private set; }

        // Stage 4: which installation the phone placement flow registers next, the sensor markers, and resync bookkeeping.
        public ToolController Tools { get; private set; }
        public InstallationKind PendingInstallation => Tools.Installation;

        // Stage 5: the field's two quests (chosen once per applied field, kept on a retry), the biome visit tracker per round, the score at the end.
        public QuestSet Quests { get; private set; }
        public BiomeVisitTracker BiomeVisits => Round?.Visits;
        public RoundScore LastScore => settlement.LastScore;

        /// <summary>One settled result per round. A future level service can deduplicate by round ID.</summary>
        public event System.Action<string, int> ExperienceRewardReady
        {
            add => settlement.ExperienceRewardReady += value;
            remove => settlement.ExperienceRewardReady -= value;
        }

        // Stage 6: the device's records; the finished round is saved the moment its score is fixed, before any reveal.
        public RecordStore Records { get; private set; }
        public RoundRecord LastRecord => settlement.LastRecord;
        public int LastRank => settlement.LastRank;
        public bool LastPersonalBest => settlement.LastPersonalBest;
        public string InputMethodName => "voice";
        readonly RoundSettlement settlement = new RoundSettlement();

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

        /// <summary>Live progress of the quests for the HUD; the final judgement is LastScore.</summary>
        public QuestProgress[] QuestProgress =>
            Quests == null || Round == null
                ? System.Array.Empty<QuestProgress>()
                : QuestJudge.Evaluate(Quests, Round.Events, Round.Phase == RoundPhase.Won);

        void TickQuests() =>
            settlement.Settle(
                Round,
                Quests,
                settings,
                Records,
                Prepared?.Seed ?? 0,
                InputMethodName,
                Time.unscaledTime
            );

        void RetryRecordSave() => settlement.Retry(Records, Time.unscaledTime);

        public DetectionSensorView SensorView { get; private set; }
        bool wasTracking = true,
            wasPaused;

        public void BeginInstallation(InstallationKind kind) => Tools.BeginPlacement(kind);

        /// <summary>Removes a sensor by id (phone card / PC V key); handled by the round like any other input.</summary>
        public bool ReleaseSensor(int id)
        {
            var sensor = Round?.Detection?.Find(id);
            if (sensor == null || Round.Phase != RoundPhase.Playing)
                return false;
            if (Depth)
                Depth.ForgetOutline(sensor.Position);
            var pose = Desktop ? desktopInput.Pose : arInput.Pose;
            Inputs.Submit(
                HuntInput.ReleaseSensor(
                    Desktop ? HuntInputSource.Desktop : HuntInputSource.PhoneButton,
                    id,
                    pose,
                    Time.realtimeSinceStartupAsDouble
                )
            );
            return true;
        }

        public bool ReleaseNearestSensor()
        {
            if (Round?.Detection == null)
                return false;
            var pose = Desktop ? desktopInput.Pose : arInput.Pose;
            int best = -1;
            float bestDistance = float.PositiveInfinity;
            foreach (var s in Round.Detection.Sensors)
            {
                float d = Vector2.Distance(s.Position, pose.Ground);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = s.Id;
                }
            }
            return best >= 0 && ReleaseSensor(best);
        }

        /// <summary>Sensors: markers, continuous occupancy audio, and resync after a tracking gap or pause (decision 10).</summary>
        void TickSensors()
        {
            var field = Round?.Detection;
            bool tracking = Desktop || arInput.Tracking,
                paused = GameplayPaused;
            if (Simulation != null && ((tracking && !wasTracking) || (!paused && wasPaused)))
                Round.ResyncTrackers();
            wasTracking = tracking;
            wasPaused = paused;
            audioOutput.PresentSensors(
                Frame,
                field,
                tracking
                    && !paused
                    && !MaterialTrial.Running
                    && !Round.Finished
                    && Round.Phase != RoundPhase.Ready
                    && Round.Phase != RoundPhase.Confirming
            );
            if (field == null)
            {
                SensorView.Present(null, 0);
                return;
            }
            // LastDetectionTime is on the simulation clock (segment times), so the blink compares against the same clock.
            SensorView.Present(field, Round.Simulation != null ? Round.Simulation.Elapsed : 0);
        }

        bool objectsEnabled;
        bool roundTicked;
        const int ObjectSeedSalt = 0x0B1EC7;
        public string LastObjectEvent => objectRuntime.LastObjectEvent;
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

        public bool ObjectsUsable => objectRuntime.ObjectsUsable;

        public string TouchObject(int index, Vector2 screen) => objectRuntime.TouchObject(index, screen);

        public int UsableObjects(InteractiveEffect effect) => objectRuntime.UsableObjects(effect);

        /// <summary>The hunt starts only with a registered voice word (the touch-only mode was removed 2026-11-01).</summary>
        public bool InputReady => Sensors != null && Sensors.VoiceReady;
        float BiomeLift => boardView.HoleLift + .002f;

        // The chosen layout can predate the most recent vertical anchor correction.
        FloorGrid confirmedGround;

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

        const int BiomeSeedSalt = 0x5B10A3;

        /// <summary>
        /// Builds the virtual layers for a fixed field + burrow layout. Called wherever that pair is settled: phone
        /// confirm, phone re-layout after confirm, PC Restart. Same grid and layout → kept as it is.
        /// </summary>
        /// <summary>Shows the layers a prepared field already carries (data computed during the search; nothing is recomputed here).</summary>
        void ApplyPrepared(PreparedField field)
        {
            if (field == null)
            {
                ClearLayers();
                appliedField = null;
                Quests = null;
                return;
            }
            if (ReferenceEquals(appliedField, field))
                return;
            appliedField = field;
            biomesPlacementFor = field.Placement;
            Quests = settings.questsEnabled
                ? QuestSet.Select(Capabilities(field), field.Seed ^ 0x9E57, database: settings.questDatabase)
                : new QuestSet(System.Array.Empty<Quest>(), field.Seed);
            Debug.Log($"[Quest] {string.Join(" / ", (object[])Quests.Quests)}");
            Biomes = field.Biomes;
            Objects = field.Objects;
            objectRuntime.Reset();
            BiomeView.Show(
                field.Grid,
                Biomes,
                BiomeLift,
                biomesEnabled,
                settings.biomeFeatherWidth,
                DecorationBlocked,
                settings.biomeDecorations,
                confirmedGround
            );
            ObjectView.Show(Objects, BiomeLift, objectsEnabled, confirmedGround ?? field.Grid);
            ObjectView.ResetClocks();
            objectRuntime.Present(0);
            soundSlot.Reset();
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

        /// <summary>Asks the round to unregister an obstacle (stage 1); handled in the simulation like any other input.</summary>
        public bool ReleaseObstacle(int installationId)
        {
            var obstacle = Simulation?.Navigation.ObstacleById(installationId);
            if (obstacle == null || Round.Phase != RoundPhase.Playing)
                return false;
            if (Depth)
                Depth.ForgetOutline(obstacle.Value.Position);
            var pose = Desktop ? desktopInput.Pose : arInput.Pose;
            Inputs.Submit(
                HuntInput.Release(
                    Desktop ? HuntInputSource.Desktop : HuntInputSource.PhoneButton,
                    installationId,
                    pose,
                    Time.realtimeSinceStartupAsDouble
                )
            );
            return true;
        }

        /// <summary>PC: the obstacle nearest the player (X key).</summary>
        public bool ReleaseNearestObstacle()
        {
            if (Simulation == null)
                return false;
            var pose = Desktop ? desktopInput.Pose : arInput.Pose;
            int best = -1;
            float bestDistance = float.PositiveInfinity;
            var nav = Simulation.Navigation;
            for (int i = 0; i < nav.Obstacles.Count; i++)
            {
                float d = Vector2.Distance(nav.Obstacles[i], pose.Ground);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = nav.ObstacleIds[i];
                }
            }
            return best >= 0 && ReleaseObstacle(best);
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

        public PhoneDepthInput Depth { get; private set; }
        public HapticOutput Haptics { get; private set; }
        public VirtualMaterialTrial MaterialTrial { get; private set; }
        public ArFloorScanner FloorScanner { get; private set; }
        public bool Opening { get; private set; }
        UnityEngine.XR.ARFoundation.ARSession arSessionComponent;

        /// <summary>The ARSession component on the AR Session object; its enabled flag pauses and resumes the ARCore session.</summary>
        UnityEngine.XR.ARFoundation.ARSession ArSession =>
            arSessionComponent
                ? arSessionComponent
                : arSessionComponent = arSession.GetComponent<UnityEngine.XR.ARFoundation.ARSession>();
        public bool DiagnosticsOpen { get; private set; }
        public ArHandForeground HandForeground { get; private set; }
        public BossBattleController Boss { get; private set; }
        MonsterDefinition activeHuntMonster,
            capturedMonster;
        HuntRound capturedBattleRound;
        public MonsterDefinition ActiveHuntMonster => activeHuntMonster;

        /// <summary>A product may hold a caught monster's battle back for a moment (to show the catch, to fade): asked every frame until it answers false.</summary>
        public System.Func<HuntRound, bool> CapturedBattleHold;

        public bool TryBeginCapturedBattle()
        {
            if (
                BossActive
                || Round == null
                || Round.Phase != RoundPhase.Won
                || ReferenceEquals(capturedBattleRound, Round)
                || !capturedMonster
            )
                return false;
            if (CapturedBattleHold != null && CapturedBattleHold(Round))
                return false;
            // One attempt per captured round. A failed attempt (invalid combat data) is logged once and the
            // round continues to the ordinary result screen instead of retrying every frame.
            capturedBattleRound = Round;
            bool started = false;
            try
            {
                started = Boss.BeginCaptured(capturedMonster, Round.RoundId);
            }
            catch (System.Exception error)
            {
                Debug.LogException(error);
            }
            if (!started)
            {
                try
                {
                    CapturedBattleUnavailable?.Invoke(Round.RoundId);
                }
                catch (System.Exception error)
                {
                    Debug.LogException(error);
                }
            }
            return started;
        }

        /// <summary>Verification: put the session back on the given hunt target asset (a fresh runtime copy, fully rebound).</summary>
        public void RestoreHuntTarget(MonsterDefinition original)
        {
            if (!original)
                throw new System.ArgumentNullException(nameof(original));
            settings.ReplaceHuntTarget(original);
            BindHuntMonster();
            reselectMonster = true;
        }

        // The monster is chosen once per scan, when the field is confirmed (PC: when the field is prepared);
        // retries keep it, a new scan picks again. Scan previews never reselect.
        bool reselectMonster = true;

        void OnDestroy()
        {
            if (capturedMonster)
                capturedMonster.ReleaseRuntimeCopy();
            if (settings)
                settings.ReleaseHuntSessionCopy();
        }

        public bool BossActive => Boss && Boss.Active;
        public GamePauseState Pauses { get; private set; }
        public PreparationFlow Preparation { get; private set; }
        public FlowHud FlowHud { get; private set; }
        int lastInputCount;
        int roundNumber;

        // Each application session starts with a fresh seed; retries keep the existing session and layout seeds.
        readonly int sessionSeed = System.Environment.TickCount & 0x3FFFFFFF;
        int Seed => sessionSeed;

        // Each "굴 다시 배치" press tries a different layout for the same scanned field.
        int layoutShuffle;
        int LayoutSeed => Seed + roundNumber + layoutShuffle * 7919;

        HuntRules Rules(int holes) => settings.CreateHuntRules(holes);

        /// <summary>
        /// Pick a new random burrow layout on the current field. While scanning the preview simply re-rolls; on a
        /// confirmed field only a layout whose holes and routes are still scanned enough (requiredRouteCoverage) replaces the old one.
        /// </summary>
        public bool ShuffleLayout()
        {
            if (Grid == null || Round != null && Round.Phase != RoundPhase.Ready)
                return false;
            layoutShuffle++;
            if (Desktop)
            {
                Preparer.RunNow(Grid, LayoutSeed);
                Restart();
                return true;
            }
            // Same floor, same count, another seed; the search runs over the next frames and only a valid, different
            // layout replaces the current one (decision 7). Works while scanning and on a confirmed field alike.
            return Preparer.Reshuffle(Grid, LayoutSeed);
        }

        void BindHuntMonster()
        {
            activeHuntMonster = settings.HuntTarget;
            boardView.ConfigureTarget(activeHuntMonster);
            var portrait = GetComponent<MonsterPortrait>();
            if (portrait)
                portrait.Initialize(activeHuntMonster.Portrait, activeHuntMonster.portrait);
        }

        void Awake()
        {
            if (gameIdentity)
                gameIdentity.Validate();
            settings.ValidateFoundation();
            settings.ValidateDataAssets();
            settings = settings.CreateHuntSessionCopy();
            settings.inventorySource = () => HuntInventorySource?.Invoke();
            activeHuntMonster = settings.HuntTarget;
            Pauses = new GamePauseState(() => Tools?.Paused ?? false);
            Pauses.Set(PauseReason.Manual, true);
            Preparation = new PreparationFlow(this);
            // Platform selects adapters only; both use the same Core assembly.
            Desktop = Application.isEditor || Application.platform != RuntimePlatform.Android;
            if (!Desktop)
                Application.targetFrameRate = settings.mobileFrameRate;
            desktopRig.SetActive(Desktop);
            arRig.SetActive(!Desktop);
            // The AR Session object is activated once, below, after the opening decides whether the ARSession
            // component starts. Deactivating the object while ARSession is checking ARCore availability kills its
            // Initialize coroutine; the static ARSession.state then stays CheckingAvailability and the next enable
            // makes ARSession disable itself (pausing the ARCore session right after the camera opened).
            Inputs = new HuntInputQueue();
            fields = new FieldLifecycle(settings, Inputs);
            bool selectionErrorLogged = false;
            fields.BeforeReplace = (grid, seed, confirming) =>
            {
                if (SelectMonster == null || !confirming || !reselectMonster)
                    return;
                try
                {
                    var selected = SelectMonster(grid, seed);
                    if (!selected)
                        return;
                    settings.ReplaceHuntTarget(selected);
                }
                catch (System.Exception error)
                {
                    if (!selectionErrorLogged)
                    {
                        selectionErrorLogged = true;
                        Debug.LogWarning("몬스터 선택 실패. 현재 대상을 유지합니다: " + error.Message);
                    }
                    return;
                }
                reselectMonster = false;
                BindHuntMonster();
            };
            Grid = Desktop ? DesktopFloorProvider.Create(settings) : null;
            if (Desktop && settings.desktopMaterialZones)
                Grid = Grid.WithVirtualMaterials();
            if (Desktop)
                desktopInput.Initialize(settings, Frame);
            boardView.SetViewer((Desktop ? desktopInput.playerCamera : arInput.playerCamera).transform);
            boardView.HoleLift = Desktop || !settings.arOcclusion ? 0 : settings.holeOcclusionLift;
            gameObject.AddComponent<MonsterPortrait>();
            BindHuntMonster();
            boardView.Initialize(Grid, settings.debugInitiallyVisible, settings.contactShadowDiameter);
            Lighting = gameObject.AddComponent<FieldLighting>();
            Lighting.Initialize(
                settings,
                Desktop ? null : arInput.playerCamera.GetComponent<UnityEngine.XR.ARFoundation.ARCameraManager>(),
                boardRoot
            );
            Lighting.SetGrid(Grid);
            BiomeView = new GameObject("Biome patches").AddComponent<BiomeView>();
            BiomeView.transform.SetParent(boardRoot, false);
            BiomeView.Initialize();
            biomesEnabled = settings.biomesEnabled;
            ObjectView = new GameObject("Touch objects").AddComponent<InteractiveObjectView>();
            ObjectView.transform.SetParent(boardRoot, false);
            ObjectView.Initialize();
            ObjectView.SetFeedbackCamera(Desktop ? desktopInput.playerCamera : arInput.playerCamera);
            objectsEnabled = settings.objectsEnabled;
            objectRuntime = new FieldObjectRuntime(
                () =>
                    new FieldObjectContext(
                        Objects,
                        Round,
                        Desktop ? desktopInput.Pose : arInput.Pose,
                        BiomesEnabled,
                        settings.objectTouchRange,
                        settings.objectRetapSeconds,
                        settings.objectObstacleMargin
                    ),
                ObjectView,
                Inputs,
                (point, clip, channel, volume) => audioOutput.PlayAt(Frame, point, clip, channel, volume),
                boardView.ShowRequest
            );

            Touch = gameObject.AddComponent<TouchInputRouter>();
            Touch.Initialize(this);
            Records = new RecordStore(StorageDirectory);
            Records.Load();
            if (Records.LastError != null)
                Debug.LogWarning("[Record] " + Records.LastError);
            SensorView = new GameObject("Detection sensors").AddComponent<DetectionSensorView>();
            SensorView.transform.SetParent(boardRoot, false);
            SensorView.Initialize(boardView, p => Depth ? Depth.OutlineAt(p) : null);
            audioOutput.Initialize(settings);
            audioOutput.SetBiomes(settings.biomeDefinitions);
            audioOutput.Listener = (Desktop ? desktopInput.playerCamera : arInput.playerCamera).transform;
            Sensors = gameObject.AddComponent<PhoneVoiceInput>();
            Sensors.Initialize(this);
            Torch = gameObject.AddComponent<TorchOutput>();
            Torch.Initialize(
                settings,
                Desktop ? null : arInput.playerCamera.GetComponent<UnityEngine.XR.ARFoundation.ARCameraManager>()
            );
            Depth = gameObject.AddComponent<PhoneDepthInput>();
            Depth.Initialize(this);
            Tools = new ToolController(
                () =>
                    new ToolContext(
                        Round,
                        Desktop ? desktopInput.Pose : arInput.Pose,
                        Desktop ? desktopInput.playerCamera : arInput.playerCamera,
                        Frame,
                        !Opening && !BossActive && (Desktop || arInput.Tracking) && !Pauses.Suspended,
                        settings.obstacleScanRange,
                        settings.obstacleRadius
                    ),
                Inputs,
                Depth.MeasureOutline,
                Depth.RememberOutline,
                () => Depth.DepthTimestamp,
                DiscardInputs
            );
            Tools.ItemUsed = (round, id) => HuntItemUsed?.Invoke(round, id);
            boardView.ObstacleOutline = Depth.OutlineAt;
            Haptics = gameObject.AddComponent<HapticOutput>();
            Haptics.Initialize(settings);
            Haptics.MovementAudio = audioOutput;
            FloorScanner = gameObject.AddComponent<ArFloorScanner>();
            FloorScanner.Initialize(this);
            HandForeground = gameObject.AddComponent<ArHandForeground>();
            HandForeground.Initialize(this);
            Boss = gameObject.AddComponent<BossBattleController>();
            Boss.Initialize(this);
            gameObject.AddComponent<FieldPerformance>().Initialize(this);
            MaterialTrial = gameObject.AddComponent<VirtualMaterialTrial>();
            MaterialTrial.Initialize(this);
            if (!Desktop)
                boardView.SetCameraBackground(true);
            if (!Desktop)
            {
                Screen.orientation = ScreenOrientation.Portrait;
                hud.enabled = false;
                var phoneHud = gameObject.AddComponent<PhoneTestHud>();
                phoneHud.app = this;
                phoneHud.scanTab = true;
                phoneHud.enabled = false;
                FloorScanner.ProbeObserved += phoneHud.RecordFloorProbe;
            }
            Opening = !settings.skipOpening;
            // The opening is opaque and needs no tracking: the AR session (camera + tracking) waits for the scan.
            // Only the ARSession component is toggled (never the object): disabling a component keeps its coroutines.
            if (!Desktop)
            {
                ArSession.enabled = !Opening;
                arSession.SetActive(true);
            }
            FlowHud = gameObject.AddComponent<FlowHud>();
            FlowHud.app = this;
            Restart();
            UpdateHudVisibility();
        }

        /// <summary>Device only: a notification shade or system dialog takes focus without pausing the app. The hunt
        /// stops like audio and haptics already do; battle keeps its own focus flag. The editor loses focus on
        /// every click outside the Game view, so Desktop ignores it.</summary>
        void OnApplicationFocus(bool focused)
        {
            if (!Desktop && Pauses != null)
                Pauses.Set(PauseReason.Focus, !focused);
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && Tools != null)
            {
                DiscardInputs("앱 일시정지");
                Tools.Reset();
            }
        }

        void Start()
        {
            if (!Opening)
                BeginScanning();
        }

        /// <summary>Settings "게임 종료": drop the current field and round and go back to the opening screen.</summary>
        public void ReturnToOpening()
        {
            if (BossActive)
            {
                Boss.Exit();
                return;
            }
            if (Opening)
                return;
            if (DiagnosticsOpen)
                SetDiagnostics(false);
            boardView.SetDebug(false);
            if (Desktop)
                Restart();
            else
            {
                arInput.ReleaseBoard();
                NewScan();
            }
            // The opening screen starts paused (Awake); returning to it restores the same state so BeginScanning releases it again.
            Opening = true;
            Pauses.Set(PauseReason.Manual, true);
            Lighting.ClearMeasurement();
            DiscardInputs("처음으로");
            if (!Desktop)
            {
                ArSession.enabled = false;
                Debug.Log("[AR] session paused on the opening screen");
            }
            UpdateHudVisibility();
        }

        public void BeginBossArena()
        {
            Opening = false;
            DiscardInputs("토벌 시작");
            Pauses.Set(PauseReason.Manual, false);
            Lighting.ClearMeasurement();
            if (!Desktop)
                ArSession.enabled = true;
        }

        public void BeginScanning()
        {
            Lighting.BeginScanMeasurement();
            // A new scan may bring a new monster. PC has no confirmation step, so its prepared field is rebuilt here.
            reselectMonster = true;
            if (Desktop && SelectMonster != null && Round != null && Round.Phase == RoundPhase.Ready)
                Restart();
            Opening = false;
            DiscardInputs("스캔 시작");
            Pauses.Set(PauseReason.Manual, false);
            if (!Desktop && !ArSession.enabled)
            {
                ArSession.enabled = true;
                Debug.Log("[AR] session resumed for the scan");
            }
            UpdateHudVisibility();
        }

        public void SetDiagnostics(bool open)
        {
            if (Opening || open == DiagnosticsOpen)
                return;
            Pauses.Set(PauseReason.Diagnostics, open);
            Pauses.Set(PauseReason.HapticTest, false);
            if (Desktop)
                desktopInput.ReleasePointer();
            DiagnosticsOpen = open;
            DiscardInputs("시험 화면 전환");
            if (open)
                Tools.Reset();
            MaterialTrial.Stop();
            Haptics.Stop("시험 화면 전환");
            Torch.Stop("시험 화면 전환");
            audioOutput.PauseOutputs();
            var testHud = GetComponent<PhoneTestHud>();
            if (!testHud)
            {
                testHud = gameObject.AddComponent<PhoneTestHud>();
                testHud.app = this;
                testHud.scanTab = true;
            }
            testHud.enabled = open;
            UpdateHudVisibility();
        }

        public void UpdateHudVisibility()
        {
            hud.enabled = !BossActive && !Opening && !DiagnosticsOpen && (Desktop || Simulation != null);
        }

        public void SetDiagnosticGameplay(bool running)
        {
            if (!DiagnosticsOpen)
                return;
            Pauses.Set(PauseReason.Diagnostics, !running);
            if (running)
            {
                MaterialTrial.Stop();
                Haptics.Stop("시험 중 게임 재개");
                Pauses.Set(PauseReason.HapticTest, false);
            }
            DiscardInputs("게임 진행 전환");
        }

        public void ToggleDiagnosticGameplay() =>
            SetDiagnosticGameplay(
                Pauses.Contains(PauseReason.Diagnostics)
                    || Pauses.Contains(PauseReason.MaterialTrial)
                    || Pauses.Contains(PauseReason.HapticTest)
            );

        public void Restart()
        {
            bool rerollBiomes = Simulation != null && Biomes != null;
            // Rebuilding scan candidates also calls Restart; only an actual round restart exits debug.
            if (Simulation != null)
                boardView.SetDebug(false);
            // A confirmed scan owns a fixed layout; a new round must not require unseen floor.
            bool keptConfirmedHoles = !Desktop && FloorScanner.Frozen && Round?.PreparedHoles != null;
            if (MaterialTrial)
                MaterialTrial.Stop();
            if (Torch)
                Torch.Stop("새 판 준비");
            Tools.Reset();
            if (Depth)
                Depth.NewRound();
            if (Haptics)
                Haptics.Stop("새 판 준비");
            DiscardInputs("새 판 준비");
            lastInputCount = 0;
            LastInputLabel = "아직 수신한 입력이 없어요.";
            // The sensor markers belong to the round that just ended; TickSensors does not run before the next one starts.
            if (SensorView)
                SensorView.Clear();
            boardView.ClearRound();
            audioOutput.Silence();
            if (!fields.Restart(Desktop, arInput.BoardPlaced, FloorScanner.Frozen, LayoutSeed, Seed + roundNumber))
            {
                FloorScanner.EvaluatePlayArea(null, null);
                ClearLayers();
                return;
            }
            var holes = Round.PreparedHoles == null ? null : new List<Vector2>(Round.PreparedHoles).ToArray();
            FloorScanner.EvaluatePlayArea(Grid, holes);
            // PC prepares its field here (Awake → Restart); on the phone a confirmed layout is kept, so the layers are too.
            if (Desktop)
                ApplyPrepared(Prepared);
            else if (!keptConfirmedHoles)
            {
                ApplyPrepared(null);
            }
            if (rerollBiomes && Prepared != null && Placement != null)
            {
                int retrySeed = LayoutSeed + ++biomeShuffle * 31;
                RebuildLayers(Grid, Placement, retrySeed, true);
                var field = new PreparedField(
                    Grid,
                    holes,
                    Biomes,
                    Objects,
                    retrySeed,
                    Prepared.Spacing,
                    Prepared.EdgeMargin,
                    Prepared.Coverage,
                    Prepared.Score,
                    Prepared.Total,
                    "Retry biome shuffle"
                );
                Quests = settings.questsEnabled
                    ? QuestSet.Select(Capabilities(field), retrySeed ^ 0x9E57, database: settings.questDatabase)
                    : new QuestSet(System.Array.Empty<Quest>(), retrySeed);
            }
            // After the layers: the round judges biome visits against the biomes shown (a rebuilt layout included), not the prepared ones.
            Round.SetBiomes(biomesEnabled ? Biomes : null);
            objectRuntime.Reset();
            soundSlot.Reset();
        }

        public bool StartRound()
        {
            if (Round != null && Round.Phase == RoundPhase.Ready && CanStartHunt != null && !CanStartHunt(Round))
                return false;
            if (
                Opening
                || (
                    !Desktop
                    && (!arInput.Tracking || !InputReady || !Preparation.ScanConfirmed || !FloorScanner.PlayAreaReady)
                )
                || Round == null
                || !Round.Start()
            )
                return false;
            if (capturedMonster)
                capturedMonster.ReleaseRuntimeCopy();
            capturedMonster = activeHuntMonster.CreateRuntimeCopy();
            roundNumber++;
            if (Preparer.CancelSearch())
                Debug.Log("[Field] search cancelled: the round started on the current layout");
            Debug.Log(
                $"[BoardSetup] game started: area={Grid.PlayableArea:F2}, holes={Simulation.Navigation.Holes.Count}"
            );
            if (!DiagnosticsOpen)
                Pauses.Set(PauseReason.Manual, false);
            if (!Desktop)
            {
                FloorScanner.Freeze();
                FloorScanner.LogMaterialSummary(Grid, true);
            }
            UpdateHudVisibility();
            boardView.SetHoles(
                Simulation.Navigation.Holes,
                Simulation.TrapHole,
                settings.holeVisualDiameter * .5f,
                confirmedGround ?? Grid
            );
            HuntStarted?.Invoke(Round);
            return true;
        }

        public bool GameplayPaused => Pauses.Paused;

        /// <summary>
        /// Whether the microphone should be listening this frame. The diagnostics screen always may; the opening and
        /// the settings screen never (the recogniser stops there and resumes when they close); otherwise enrolment,
        /// the preparation screen's voice test (not in touch-only) and the audible part of a running round.
        /// </summary>
        public bool ShouldListen()
        {
            if (DiagnosticsOpen)
                return true;
            if (Opening || Pauses.Contains(PauseReason.Settings))
                return false;
            if (Sensors.Enrolling)
                return true;
            if (Sensors.Practicing)
                return true;
            return !GameplayPaused
                && Round != null
                && (Round.Phase == RoundPhase.Playing || Round.Phase == RoundPhase.Confirming && Round.Remaining <= 2);
        }

        /// <summary>
        /// Drops the queued inputs and tells the depth adapter, so a hand registration it is waiting on is not
        /// left pending forever (the round will never judge a request that left the queue unread).
        /// </summary>
        public void DiscardInputs(string reason)
        {
            Inputs.Clear(reason);
        }

        void DispatchDesktopCommands()
        {
            // Product menus own their opening navigation; Enter must not bypass a subpage into a hunt.
            if (Opening && FrontEnd != null)
                return;
            var context = new DesktopCommandContext(
                Opening,
                BossActive,
                DiagnosticsOpen,
                GameplayPaused,
                Round != null && Round.Phase == RoundPhase.Playing,
                FlowHud.RecordsOpen
            );
            foreach (var command in DesktopCommands.Poll(context))
            {
                switch (command)
                {
                    case DesktopCommand.BeginScan:
                        BeginScanning();
                        break;
                    case DesktopCommand.ReleaseObstacle:
                        ReleaseNearestObstacle();
                        break;
                    case DesktopCommand.ReleaseSensor:
                        ReleaseNearestSensor();
                        break;
                    case DesktopCommand.ToggleDiagnostics:
                        SetDiagnostics(!DiagnosticsOpen);
                        break;
                    case DesktopCommand.ToggleDebug:
                        ToggleDebug();
                        break;
                    case DesktopCommand.Restart:
                        Restart();
                        break;
                    case DesktopCommand.Shuffle:
                        Restart();
                        ShuffleLayout();
                        break;
                    case DesktopCommand.StartRound:
                        StartRound();
                        break;
                    default:
                        desktopInput.Submit(command, Frame, Inputs);
                        break;
                }
            }
        }

        void Update()
        {
            RetryRecordSave();
            UpdateHudVisibility();
            Tools.Tick();
            boardView.ShowPlacementPreview(
                Tools.PlacementPoint,
                settings.obstacleRadius,
                Tools.Mode == ToolMode.Placement && Tools.CanDeliver && Tools.HasPlacementPreview,
                Tools.PlacementValid && !Tools.RegistrationPending,
                Tools.PlacementOutline
            );
            if (BossActive)
            {
                DiscardInputs("보스전");
                if (!Desktop)
                    Sensors.SetDemand(false);
                return;
            }
            if (!Desktop)
                Sensors.SetDemand(ShouldListen());
            if (Opening)
            {
                DiscardInputs("첫 화면");
                DispatchDesktopCommands();
                return;
            }
            // Field preparation runs here, once per frame: a snapshot the flow HUD asked for is applied first (it steps the preparer itself).
            if (!Desktop && Simulation == null && arInput.Tracking && !DiagnosticsOpen)
            {
                if (snapshotRequested)
                {
                    snapshotRequested = false;
                    PrepareScannedBoard();
                }
                else
                    StepPreparer();
            }
            if (Desktop)
            {
                desktopInput.Poll(
                    Frame,
                    DiagnosticsOpen || hud.PointerOverPanel,
                    !DiagnosticsOpen && !GameplayPaused && !FlowHud.RecordsOpen
                );
                if (Round != null)
                    Round.Player = desktopInput.Pose;
                DispatchDesktopCommands();
            }
            else
            {
                arInput.Poll();
                // AR planes are tracking data, not evidence that our floor scan accepted a cell.
                arInput.HidePlanes();
                boardView.ShowScanProgress(FloorScanner, arInput.Tracking && !FloorScanner.Frozen);
                boardRoot.gameObject.SetActive(arInput.Tracking);

                if (Round != null)
                    Round.Player = arInput.Pose;
            }
            Preparation.Tick();
            Sensors.Poll();
            bool torchTracking =
                Desktop
                || UnityEngine.XR.ARFoundation.ARSession.state
                    == UnityEngine.XR.ARFoundation.ARSessionState.SessionTracking;
            if (Round == null)
            {
                Torch.Present(null, torchTracking);
                Haptics.Present(null, Grid, false, true, Time.realtimeSinceStartupAsDouble);
                DiscardInputs("판 없음");
                return;
            }
            // Do not deliver stale sensor events after a tracking pause.
            roundTicked = false;
            if (!Desktop && !arInput.Tracking)
                DiscardInputs("AR 추적 끊김");
            else if (!MaterialTrial.Running && !Pauses.Suspended)
            {
                roundTicked = true;
                // Stage 5: the biome under the mole scales its speed; the delegate reads the live layout, so regeneration needs nothing more.
                if (Simulation != null && Simulation.SpeedScale == null)
                    Simulation.SpeedScale = BiomeSpeedScale;
                bool managingTools = Tools.Paused;
                Round.Tick(managingTools ? 0 : Time.deltaTime, managingTools);
                roundTicked = !managingTools;
                // Each input reports completion or cancellation to its own sender.
            }
            else
                DiscardInputs(MaterialTrial.Running ? "재질 시험 중" : "게임 정지");
            Torch.Present(Round, torchTracking);
            if (Simulation == null)
                return;
            if (Round.InputCount != lastInputCount)
            {
                lastInputCount = Round.InputCount;
                var input = Round.LastInput;
                string name =
                    input.Kind == HuntInputKind.Stomp ? "놀래키기"
                    : input.Kind == HuntInputKind.ObstacleRequested ? "장애물 등록 요청"
                    : input.Kind == HuntInputKind.ScareAt ? "오브젝트 쫓기"
                    : input.Kind == HuntInputKind.LureAt ? "오브젝트 끌기"
                    : input.Kind == HuntInputKind.SensorRequested ? "감지 센서 설치"
                    : input.Kind == HuntInputKind.SensorReleaseRequested ? "감지 센서 해제"
                    : input.Kind == HuntInputKind.ObstacleReleaseRequested ? "장애물 해제"
                    : "빛 사용 요청";
                LastInputLabel =
                    $"{name} 수신 · ({input.GroundPosition.x:F2}, {input.GroundPosition.y:F2})m · {input.Source}";
                if (input.Kind != HuntInputKind.ObstacleRequested)
                    boardView.ShowRequest(input.GroundPosition);
            }
            // Sound: the biome of the mole's cell when there is one, else its real material; held briefly against border flapping.
            int requested = MovementSoundResolver.Slot(Grid, biomesEnabled ? Biomes : null, Simulation.Motion.Position);
            int slot = soundSlot.Update(requested, Time.realtimeSinceStartupAsDouble, settings.soundSwitchHoldSeconds);
            audioOutput.MovementPitch = settings.biomeSpeedAffectsPitch
                ? MovementSoundResolver.PitchFor(
                    Simulation.ScaleAt(Simulation.Motion.Position),
                    settings.biomePitchMinimum,
                    settings.biomePitchMaximum
                )
                : 1;
            audioOutput.PresentSlot(
                Frame,
                Simulation.Motion.Position,
                Round.Audible && !MaterialTrial.Running && !GameplayPaused,
                Ready,
                slot
            );
            audioOutput.PresentCues(Round, Frame);
            objectRuntime.Tick(roundTicked && !GameplayPaused ? Time.deltaTime : 0);
            TickSensors();
            TickQuests();
            if (TryBeginCapturedBattle())
                return;
            Haptics.Present(
                Round,
                Grid,
                Ready,
                MaterialTrial.Running || GameplayPaused,
                Time.realtimeSinceStartupAsDouble
            );
            boardView.Present(
                Simulation,
                Ready,
                settings.obstacleRadius,
                Round.SurfaceAmount,
                Round.Phase == RoundPhase.Confirming,
                Round.Phase == RoundPhase.Playing,
                Round.Phase
            );
            boardView.ShowStompRange(
                Round.Player.Ground,
                settings.stompRange,
                Ready && Round.Phase == RoundPhase.Playing
            );
        }

        /// <summary>New observations: take the snapshot and let the preparer work on it (the search itself runs per frame in StepPreparer).</summary>
        public void PrepareScannedBoard(bool resetLayout = false)
        {
            if (Desktop || !arInput.Tracking || FloorScanner.Frozen)
                return;
            Grid = FloorScanner.RefreshSnapshot();
            if (Grid != null && settings.virtualMaterialZones)
                Grid = Grid.WithVirtualMaterials();
            else if (Grid != null && settings.materialSmoothingRadius > 0)
                Grid = Grid.WithSmoothedMaterials(settings.materialSmoothingRadius);
            FloorScanner.LogMaterialSummary(Grid);
            var viewClock = System.Diagnostics.Stopwatch.StartNew();
            boardView.SetGrid(Grid);
            Lighting.SetGrid(Grid);
            viewClock.Stop();
            pendingViewMs = viewClock.Elapsed.TotalMilliseconds;
            if (resetLayout)
                Preparer.Reset();
            StepPreparer();
        }

        /// <summary>
        /// One frame of field preparation while scanning (expansion stage 2): advances the candidate search by the
        /// budget, and when the guaranteed layout changes, rebuilds the round on it and shows it.
        /// </summary>
        void StepPreparer()
        {
            if (Desktop || Grid == null)
                return;
            // A second step in the same frame (a direct PrepareScannedBoard from 게임 시작 or the scan panel) applies the
            // snapshot but spends no search budget, and its time joins the frame's total: one frame, one count.
            bool sameFrame = Time.frameCount == preparerFrame;
            preparerClock.Restart();
            try
            {
                StepPreparerCore(sameFrame ? 0 : settings.holeSearchBudgetMs);
            }
            finally
            {
                // The snapshot's mesh work (board view, lighting) done just before this step belongs to the same frame.
                preparerClock.Stop();
                double ms = preparerClock.Elapsed.TotalMilliseconds + pendingViewMs;
                pendingViewMs = 0;
                if (sameFrame)
                    PreparerFrameMs += ms;
                else
                {
                    preparerFrame = Time.frameCount;
                    preparerFrameSlow = false;
                    PreparerFrameMs = ms;
                    PreparerFrames++;
                }
                if (PreparerFrameMs > PreparerFrameMaxMs)
                    PreparerFrameMaxMs = PreparerFrameMs;
                // Every frame over the budget line counts, not just a new maximum: repeated stutter must be visible.
                if (PreparerFrameMs > PreparerSlowFrameMs && !preparerFrameSlow)
                {
                    preparerFrameSlow = true;
                    PreparerSlowFrames++;
                    if (Time.unscaledTime >= nextSlowFrameLog)
                    {
                        nextSlowFrameLog = Time.unscaledTime + 2;
                        Debug.Log(
                            $"[Field] slow preparation frame {PreparerFrameMs:F1} ms · over {PreparerSlowFrameMs:F0} ms {PreparerSlowFrames}/{PreparerFrames} frames · max {PreparerFrameMaxMs:F1} ms (search {Preparer.SearchingCount}, revalidations {Preparer.Revalidations})"
                        );
                    }
                }
            }
        }

        void StepPreparerCore(double budgetMs)
        {
            bool changed = fields.Step(LayoutSeed, Seed + roundNumber, budgetMs, FloorScanner.Frozen, biomesEnabled);
            // Coverage of the prepared routes on the latest floor: once per (latest floor, field).
            if (!ReferenceEquals(coverageGrid, Grid) || !ReferenceEquals(coverageField, Prepared))
            {
                coverageGrid = Grid;
                coverageField = Prepared;
                FloorScanner.EvaluatePlayArea(Grid, Prepared?.Holes);
            }
            // While scanning the burrows stay hidden (decision 4); a confirmed field shows every change at once.
            if (changed && FloorScanner.Frozen && Preparation.FieldShown)
                ShowPrepared();
        }

        /// <summary>A scan-time round is rebuilt only when the field it stands on changed, never because the latest floor grew (review fix 4).</summary>
        public static bool RoundStale(
            FloorGrid roundGrid,
            FloorGrid fieldGrid,
            PreparedField before,
            PreparedField now
        ) => FieldLifecycle.IsStale(roundGrid, fieldGrid, before, now);

        FloorGrid coverageGrid;
        PreparedField coverageField;
        readonly System.Diagnostics.Stopwatch preparerClock = new System.Diagnostics.Stopwatch();
        double pendingViewMs;
        bool snapshotRequested;
        int preparerFrame = -1;
        bool preparerFrameSlow;

        /// <summary>Flow HUD: the scan has new observations; the next Update applies a snapshot before stepping the preparer.</summary>
        public void RequestSnapshot() => snapshotRequested = true;

        /// <summary>Whole-frame cost of field preparation (search slice + revalidation + round + coverage), for the device check.</summary>
        public double PreparerFrameMs { get; private set; }
        public double PreparerFrameMaxMs { get; private set; }
        public const double PreparerSlowFrameMs = 8;

        /// <summary>Frames measured and frames over PreparerSlowFrameMs since the scene started (device check: repeated stutter vs one spike).</summary>
        public int PreparerFrames { get; private set; }
        public int PreparerSlowFrames { get; private set; }
        float nextSlowFrameLog;

        /// <summary>The prepared field (burrows, biomes, objects) on the floor: shown by the start card, not before (device test 2026-10-31).</summary>
        public void ShowPrepared()
        {
            boardView.ClearRound();
            if (Prepared != null)
                boardView.SetHoles(Prepared.Holes, -1, settings.holeVisualDiameter * .5f, confirmedGround ?? Grid);
            ApplyPrepared(Prepared);
        }

        /// <summary>Back to scanning: the burrows and layers leave the floor again (the prepared field itself is kept).</summary>
        public void HideBoardForScan()
        {
            boardView.ClearRound();
            ApplyPrepared(null);
        }

        /// <summary>결정 on the scan card: the shown prepared field is frozen as the game board (preview and start share it).</summary>
        public bool ConfirmShownBoard(PreparedField shown)
        {
            if (
                Desktop
                || !arInput.Tracking
                || FloorScanner.Frozen
                || shown == null
                || Grid == null
                || Round == null
                || !Round.CanStart
            )
                return false;
            if (!ReferenceEquals(shown, Prepared))
                return false;
            string why = HoleCandidateSearch.Revalidate(
                shown,
                Grid,
                settings.RevalidationSettings(shown, Grid.PlayableArea)
            );
            if (why != null)
            {
                Debug.Log("[Field] confirm refused: " + why);
                return false;
            }
            FloorScanner.EvaluatePlayArea(Grid, shown.Holes);
            if (
                FloorScanner.PlayCoverage < settings.requiredRouteCoverage
                || Grid.PlayableArea + .0001f < settings.minimumArea
            )
                return false;
            // The game board is the snapshot the layout was made on (decision 5): burrows, biomes, speed, sound and
            // visits all read one grid. Newer floor is only used again by the next re-validation or re-placement.
            confirmedGround = FloorScanner.RefreshSnapshot() ?? Grid;
            fields.Confirm(shown, Seed + roundNumber, biomesEnabled);
            boardView.SetGrid(Grid);
            Lighting.SetGrid(Grid);
            Lighting.LockMeasurement();
            FloorScanner.FreezeSnapshot(Grid);
            // The field itself stays off the floor through the word step; the start card shows it (ShowPrepared).
            boardView.ClearRound();
            ApplyPrepared(null);
            return true;
        }

        public void NewScan()
        {
            if (Desktop)
                return;
            confirmedGround = null;
            boardView.SetDebug(false);
            Preparation.Reset();
            // Keep the established AR map and floor origin: a new scan only discards game observations.
            arInput.HidePlanes();
            boardView.ClearScanProgress();
            Debug.Log("[FloorScan] reset observations; keeping AR session and board anchor");
            Grid = null;
            boardView.SetGrid(null);
            Lighting.SetGrid(null);
            ClearLayers();
            FloorScanner.ResetScan();
            Depth.ClearBaseline();
            Restart();
        }

        public void ToggleDebug() => boardView.SetDebug(!boardView.DebugVisible);

        /// <summary>
        /// Debug: what the floor under the crosshair was recognised as. While scanning this is the live camera
        /// probe; once a board exists it is the stored cell the screen centre points at.
        /// </summary>
        public bool TryCrosshairFloor(out Color color, out FloorMaterial material)
        {
            color = Color.clear;
            material = FloorMaterial.Earth;
            if (!Desktop && Simulation == null && FloorScanner.HasProbe)
            {
                color = FloorScanner.ProbeColor;
                material = FloorScanner.ProbeMaterial;
                return true;
            }
            if (Grid == null)
                return false;
            var camera = Desktop ? desktopInput.playerCamera : arInput.playerCamera;
            var ray = camera.ViewportPointToRay(new Vector3(.5f, .5f, 0));
            if (!new Plane(Vector3.up, boardRoot.position).Raycast(ray, out float distance))
                return false;
            var point = Frame.GroundPoint(ray.GetPoint(distance));
            int index = Grid.Index(point);
            if (index < 0 || !Grid[index].Observed)
                return false;
            color = Grid[index].Color;
            material = Grid.MaterialAt(point);
            return true;
        }

        public void TestHaptics(FloorMaterial material)
        {
            Pauses.Set(PauseReason.HapticTest, true);
            DiscardInputs("진동 시험");
            audioOutput.StopMovement();
            Haptics.Test(material);
        }

        public void SubmitButton(HuntInputKind kind)
        {
            if (!Ready)
                return;
            if (!Desktop)
            {
                arInput.Submit(kind, Inputs);
                return;
            }
            if (kind == HuntInputKind.ObstacleRequested)
            {
                if (Round.Phase == RoundPhase.Playing && !Pauses.Suspended)
                    desktopInput.RequestObstacleAtCentre(Frame, Inputs);
                return;
            }
            var pose = desktopInput.Pose;
            Inputs.Submit(
                new HuntInput(kind, HuntInputSource.Desktop, pose.Ground, pose, Time.realtimeSinceStartupAsDouble)
            );
        }
    }
}
