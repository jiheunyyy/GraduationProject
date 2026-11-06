using System.Collections.Generic;
using MoleHunt.Prototype.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MoleHunt.Prototype
{
    [DefaultExecutionOrder(-200)]
    public sealed class PrototypeBootstrap : MonoBehaviour
    {
        public PrototypeSettings settings;
        public Transform boardRoot;
        public GameObject desktopRig;
        public GameObject arRig;
        public GameObject arSession;
        public DesktopInputAdapter desktopInput;
        public ArInputAdapter arInput;
        public PrototypeAudioOutput audioOutput;
        public PrototypeBoardView boardView;
        public PrototypeHud hud;
        public PrototypeInputQueue Inputs { get; private set; }
        public HuntRound Round { get; private set; }
        public HuntSimulation Simulation => Round?.Simulation;
        public FloorGrid Grid { get; private set; }
        public bool Desktop { get; private set; }
        public bool Ready => Simulation != null && (Desktop || arInput.Tracking);
        public string SetupMessage { get; private set; }
        /// <summary>The guaranteed layout (expansion stage 2) and its HolePlacementResult view for older readers.</summary>
        public FieldPreparer Preparer { get; private set; }
        public PreparedField Prepared => Preparer?.Prepared;
        public HolePlacementResult Placement => Prepared?.Placement;
        PreparedField appliedField;
        public BoardFrame Frame => new BoardFrame(boardRoot.position, boardRoot.eulerAngles.y);
        public string LastInputLabel { get; private set; } = "아직 수신한 입력이 없어요.";
        public PhoneVoiceInput Sensors { get; private set; }
        public PrototypeTorchOutput Torch { get; private set; }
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
            set { biomesEnabled = value; BiomeView.Show(Grid, Biomes, BiomeLift, biomesEnabled, settings.biomeEdgeWidth, DecorationBlocked); soundSlot.Reset(); PresentObjects(0); Round?.SetBiomes(biomesEnabled ? Biomes : null); }
        }
        HolePlacementResult biomesPlacementFor; int biomeShuffle;
        // Stage 4: touchable objects, their runtime states, the touch router and the input-method gate.
        public InteractiveObjectLayout Objects { get; private set; }
        readonly List<InteractiveObjectState> objectStates = new List<InteractiveObjectState>();
        // Touches whose stimulus is still in the input queue: confirmed when the round reads the queue, refunded when it is dropped.
        readonly List<InteractiveObjectState> unconfirmedTouches = new List<InteractiveObjectState>();
        public IReadOnlyList<InteractiveObjectState> ObjectStates => objectStates;
        public InteractiveObjectView ObjectView { get; private set; }
        public TouchInputRouter Touch { get; private set; }
        // Stage 4: which installation the phone placement flow registers next, the sensor markers, and resync bookkeeping.
        public InstallationKind PendingInstallation { get; private set; } = InstallationKind.Obstacle;
        // Stage 5: the field's two quests (chosen once per applied field, kept on a retry), the biome visit tracker per round, the score at the end.
        public QuestSet Quests { get; private set; }
        public BiomeVisitTracker BiomeVisits => Round?.Visits;
        public RoundScore LastScore { get; private set; }
        /// <summary>One settled result per round. A future level service can deduplicate by round ID.</summary>
        public event System.Action<string,int> ExperienceRewardReady;
        // Stage 6: the device's records; the finished round is saved the moment its score is fixed, before any reveal.
        public RecordStore Records { get; private set; }
        public RoundRecord LastRecord { get; private set; }
        public int LastRank { get; private set; }
        public bool LastPersonalBest { get; private set; }
        public string InputMethodName => "voice";
        HuntRound scoredRound; bool recordSaved; float nextRecordRetry;
        QuestCapabilities Capabilities(PreparedField field)
        {
            var ids = new List<string>();
            if (biomesEnabled && field?.Biomes != null) foreach (var patch in field.Biomes.Patches) { var d = field.Biomes.Definitions[patch.Biome]; if (d && !ids.Contains(d.Id)) ids.Add(d.Id); }
            return new QuestCapabilities
            {
                ObjectsUsable = objectsEnabled && field?.Objects != null && field.Objects.Usable,
                ObstaclesAllowed = settings.ObstacleLimitForHoles(field?.HoleCount ?? 0) > 0,
                SensorsAllowed = settings.sensorsEnabled && settings.sensorLimit > 0 && SensorSpotExists(field),
                BiomeIds = ids.ToArray(), BiomeDefinitions = settings.biomeDefinitions
            };
        }
        /// <summary>A walkable cell on the field lies within the sensor's enter radius of some burrow-to-burrow route (plan §3 선정).</summary>
        bool SensorSpotExists(PreparedField field)
        {
            if (field?.Grid == null || field.Holes.Length < 2) return false;
            var nav = new HuntNavigation(field.Grid, field.Holes, settings.otherHoleAvoidanceRadius, settings.obstacleRadius);
            var routes = new List<HuntPath>();
            for (int a = 0; a < field.Holes.Length; a++) for (int b = a + 1; b < field.Holes.Length; b++) { var p = nav.Find(field.Holes[a], b); if (p != null) routes.Add(p); }
            for (int i = 0; i < field.Grid.Count; i++)
            {
                if (!field.Grid[i].Walkable) continue;
                var c = field.Grid.Centre(i);
                foreach (var r in routes) for (int k = 1; k < r.Points.Count; k++) if (HuntNavigation.DistanceToSegment(c, r.Points[k - 1], r.Points[k]) <= settings.sensorEnterRadius) return true;
            }
            return false;
        }
        /// <summary>Live progress of the quests for the HUD; the final judgement is LastScore.</summary>
        public QuestProgress[] QuestProgress => Quests == null || Round == null ? System.Array.Empty<QuestProgress>()
            : QuestJudge.Evaluate(Quests, Round.Events, Round.Phase == RoundPhase.Won);
        void TickQuests()
        {
            if (Round == null) return;
            // The score is fixed once, when the round ends (decision 13); the result screen only shows it.
            if (Round.Finished && !ReferenceEquals(scoredRound, Round))
            {
                scoredRound = Round;
                LastScore = RoundScore.Compute(settings.questsEnabled ? Quests : null, Round.Events, Round.Phase == RoundPhase.Won, database: settings.questDatabase);

                Debug.Log($"[Score] {LastScore}");
                LastRecord = RoundRecord.From(Round.RoundId, Round.Events, LastScore, Round.Elapsed, Simulation?.Navigation.Holes.Count ?? 0, InputMethodName, Prepared?.Seed ?? 0, System.DateTimeOffset.Now);
                recordSaved = Records.Add(LastRecord); nextRecordRetry = Time.unscaledTime + 2;
                try { ExperienceRewardReady?.Invoke(Round.RoundId,LastScore.Experience); } catch(System.Exception error) { Debug.LogException(error); }
                LastRank = RecordRanking.Rank(Records.Records, LastRecord); LastPersonalBest = RecordRanking.IsPersonalBest(Records.Records, LastRecord);
                Debug.Log($"[Record] {(recordSaved ? "saved" : "NOT saved: " + Records.LastError)} · {LastRecord.EndedText} · {RoundRecord.Clock(LastRecord.playSeconds)} · rank {LastRank}{(LastPersonalBest ? " (personal best)" : "")} · {Records.Path}");
            }
        }
        /// <summary>
        /// The score is final either way; an unsaved record keeps retrying the disk every two seconds. Runs every
        /// frame regardless of the game state (opening screen, preparation, play), so a record that could not be
        /// saved when the round ended still reaches the disk after the player has left the result screen.
        /// </summary>
        void RetryRecordSave()
        {
            if (recordSaved || LastRecord == null || Records == null || Time.unscaledTime < nextRecordRetry) return;
            nextRecordRetry = Time.unscaledTime + 2; recordSaved = Records.Retry();
            if (recordSaved) Debug.Log("[Record] saved on retry · " + Records.Path); else Debug.LogWarning("[Record] retry failed: " + Records.LastError);
        }
        public DetectionSensorView SensorView { get; private set; }
        bool wasTracking = true, wasPaused;
        public void BeginInstallation(InstallationKind kind) { PendingInstallation = kind; Depth.BeginPlacement(); }
        /// <summary>Removes a sensor by id (phone card / PC V key); handled by the round like any other input.</summary>
        public bool ReleaseSensor(int id)
        {
            var sensor = Round?.Detection?.Find(id);
            if (sensor == null || Round.Phase != RoundPhase.Playing) return false;
            if (Depth) Depth.ForgetOutline(sensor.Position);
            var pose = Desktop ? desktopInput.Pose : arInput.Pose;
            Inputs.Submit(PrototypeInput.ReleaseSensor(Desktop ? PrototypeInputSource.Desktop : PrototypeInputSource.PhoneButton, id, pose, Time.realtimeSinceStartupAsDouble));
            return true;
        }
        public bool ReleaseNearestSensor()
        {
            if (Round?.Detection == null) return false;
            var pose = Desktop ? desktopInput.Pose : arInput.Pose; int best = -1; float bestDistance = float.PositiveInfinity;
            foreach (var s in Round.Detection.Sensors) { float d = Vector2.Distance(s.Position, pose.Ground); if (d < bestDistance) { bestDistance = d; best = s.Id; } }
            return best >= 0 && ReleaseSensor(best);
        }
        /// <summary>Sensors: markers, continuous occupancy audio, and resync after a tracking gap or pause (decision 10).</summary>
        void TickSensors()
        {
            var field = Round?.Detection;
            bool tracking = Desktop || arInput.Tracking, paused = GameplayPaused;
            if (Simulation != null && ((tracking && !wasTracking) || (!paused && wasPaused))) Round.ResyncTrackers();
            wasTracking = tracking; wasPaused = paused;
            audioOutput.PresentSensors(Frame, field, tracking && !paused && !MaterialTrial.Running && !Round.Finished && Round.Phase != RoundPhase.Ready && Round.Phase != RoundPhase.Confirming);
            if (field == null) { SensorView.Present(null, 0, BiomeLift); return; }
            // LastDetectionTime is on the simulation clock (segment times), so the blink compares against the same clock.
            SensorView.Present(field, Round.Simulation != null ? Round.Simulation.Elapsed : 0, BiomeLift);
        }
        bool objectsEnabled; int blockedRevision = -1; bool roundTicked;
        const int ObjectSeedSalt = 0x0B1EC7;
        public string LastObjectEvent { get; private set; } = "";
        public bool ObjectsEnabled
        {
            get => objectsEnabled;
            set { objectsEnabled = value; ObjectView.Show(Objects, BiomeLift, objectsEnabled); ObjectView.ResetClocks(); PresentObjects(0); }
        }
        /// <summary>An object placed on a biome patch is inactive while biomes are off: hidden, untouchable, not counted. Its state is kept.</summary>
        public bool ObjectActive(int index) => Objects != null && index >= 0 && index < Objects.Objects.Count
            && (biomesEnabled || Objects.Objects[index].FloorTag == null || !Objects.Objects[index].FloorTag.StartsWith("biome:"));
        public bool ObjectsUsable => Objects != null && Objects.UsableWhere(ObjectActive);
        /// <summary>The hunt starts only with a registered voice word (the touch-only mode was removed 2026-11-01).</summary>
        public bool InputReady => Sensors != null && Sensors.VoiceReady;
        float BiomeLift => boardView.HoleLift + .002f;
        /// <summary>Reserve the complete decoration footprint around burrows, touch targets and object animations.</summary>
        bool DecorationBlocked(Vector2 point, float radius)
        {
            if (Placement?.Holes != null)
                foreach (var hole in Placement.Holes)
                    if (VisualFootprint.Overlaps(point, radius, hole, settings.holeVisualDiameter * .5f, .12f)) return true;
            if (Objects == null) return false;
            for (int i = 0; i < Objects.Objects.Count; i++)
            {
                var definition = Objects.DefinitionOf(i); if (definition == null) continue;
                if (VisualFootprint.Overlaps(point, radius, Objects.Objects[i].Position, VisualFootprint.ObjectRadius(definition))) return true;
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
            if (field == null) { ClearLayers(); appliedField = null; Quests = null; return; }
            if (ReferenceEquals(appliedField, field)) return;
            appliedField = field; biomesPlacementFor = field.Placement;
            Quests = settings.questsEnabled ? QuestSet.Select(Capabilities(field), field.Seed ^ 0x9E57, database: settings.questDatabase) : new QuestSet(System.Array.Empty<Quest>(), field.Seed);
            Debug.Log($"[Quest] {string.Join(" / ", (object[])Quests.Quests)}");
            Biomes = field.Biomes; Objects = field.Objects; ResetObjectStates();
            BiomeView.Show(field.Grid, Biomes, BiomeLift, biomesEnabled, settings.biomeEdgeWidth, DecorationBlocked);
            ObjectView.Show(Objects, BiomeLift, objectsEnabled); ObjectView.ResetClocks(); PresentObjects(0);
            soundSlot.Reset();
        }
        /// <summary>Debug "같은 시드 / 새 시드": recomputes the layers on the current burrows (the prepared field keeps its own).</summary>
        void RebuildLayers(FloorGrid grid, HolePlacementResult placement, int seed, bool force = false)
        {
            if (grid == null || placement?.Holes == null) { ClearLayers(); return; }
            if (!force && Biomes != null && ReferenceEquals(Grid, grid) && placement.SameLayoutAs(biomesPlacementFor)) return;
            appliedField = null;
            var rules = Rules(placement.ActualCount);
            var navigation = new HuntNavigation(grid, placement.Holes, rules.HoleRadius, rules.ObstacleRadius);
            Biomes = biomeProvider.Create(grid, navigation, settings.biomeDefinitions, settings.BiomeRules, seed ^ BiomeSeedSalt);
            biomesPlacementFor = placement;
            Debug.Log($"[Biome] seed={Biomes.Seed} {Biomes.Summary}");
            // Objects after the biomes: patches get their own objects, the rest goes on plain floor. The biome view
            // is drawn once the objects exist so its decorations keep out of their touch targets.
            Objects = InteractiveObjectSpawner.Create(grid, navigation, biomesEnabled ? Biomes : null, settings.objectDefinitions, settings.ObjectRules, seed ^ ObjectSeedSalt);
            ResetObjectStates();
            BiomeView.Show(grid, Biomes, BiomeLift, biomesEnabled, settings.biomeEdgeWidth, DecorationBlocked);
            Debug.Log($"[Object] seed={Objects.Seed} usable={Objects.Usable} {Objects.Summary}");
            ObjectView.Show(Objects, BiomeLift, objectsEnabled); ObjectView.ResetClocks(); PresentObjects(0);
            soundSlot.Reset();
            // The round judges biome visits against the biomes it is told about: the rebuilt layout, not the prepared one.
            Round?.SetBiomes(biomesEnabled ? Biomes : null);
        }
        /// <summary>Speed multiplier of the biome patch at a board position; 1 outside patches or with biomes off.</summary>
        public float BiomeSpeedScale(Vector2 position)
        {
            if (!biomesEnabled || Biomes == null || Grid == null) return 1;
            var definition = Biomes.DefinitionAt(Grid, position);
            return definition ? definition.speedMultiplier : 1;
        }
        void ClearLayers()
        {
            Biomes = null; biomesPlacementFor = null; BiomeView.Show(null, null, 0, false);
            Objects = null; objectStates.Clear(); ObjectView.Show(null, 0, false); soundSlot.Reset();
        }
        void ResetObjectStates()
        {
            objectStates.Clear(); unconfirmedTouches.Clear(); blockedRevision = -1;
            if (Objects != null) for (int i = 0; i < Objects.Objects.Count; i++) objectStates.Add(new InteractiveObjectState(Objects.DefinitionOf(i)));
            ObjectView.ResetClocks(); PresentObjects(0);
        }
        /// <summary>Visibility and animation of the objects: also right after a toggle, a rebuild or a reset, with no simulation yet.</summary>
        void PresentObjects(float dt)
        {
            if (Objects != null && objectStates.Count == Objects.Objects.Count)
                ObjectView.Present(objectStates, dt, ObjectActive,
                    Round?.Phase == RoundPhase.Playing && Simulation.LureActive ? (Vector2?)Simulation.LureSourcePosition : null);
        }
        /// <summary>A touched object (from TouchInputRouter): checks its state, then sends its stimulus into the input queue.</summary>
        public string TouchObject(int index, Vector2 screen)
        {
            if (Objects == null || index < 0 || index >= Objects.Objects.Count || index >= objectStates.Count) return "없는 오브젝트";
            // Only a playing round reacts (the router already gates on this; a direct call must not spend a use for nothing).
            if (Round == null || Round.Phase != RoundPhase.Playing) return LastObjectEvent = "플레이 중이 아니라 반응 없음";
            if (!ObjectActive(index)) return LastObjectEvent = "바이옴이 꺼져 있어 비활성";
            var placement = Objects.Objects[index]; var definition = Objects.DefinitionOf(index); var state = objectStates[index];
            var pose = Desktop ? desktopInput.Pose : arInput.Pose;
            if (settings.objectTouchRange > 0 && Vector2.Distance(pose.Ground, placement.Position) > settings.objectTouchRange)
                return ShowObjectFeedback(index, "조금 더 가까이 와 주세요", $"{definition.Id}: 너무 멀어요 ({Vector2.Distance(pose.Ground, placement.Position):F1}m)");
            if (!state.Touch(Time.realtimeSinceStartupAsDouble, settings.objectRetapSeconds))
            {
                audioOutput.PlayAt(Frame, placement.Position, null, 0, .25f);
                string message = state.Status == InteractiveObjectStatus.Cooldown ? $"{Mathf.CeilToInt(state.CooldownRemaining)}초 뒤 사용 가능"
                    : state.Status == InteractiveObjectStatus.Depleted ? "모두 사용했어요" : "지금은 사용할 수 없어요";
                return ShowObjectFeedback(index, message, $"{definition.Id}: {state.Status}");
            }
            var kind = definition.effect == InteractiveEffect.Lure ? PrototypeInputKind.LureAt : PrototypeInputKind.ScareAt;
            Inputs.Submit(new PrototypeInput(kind, PrototypeInputSource.Object, placement.Position, pose, Time.realtimeSinceStartupAsDouble, definition.radius, definition.lureDurationSeconds, -1, definition.lureDwellSeconds));
            unconfirmedTouches.Add(state);
            audioOutput.PlayAt(Frame, placement.Position, definition.touchClip, 0);
            // An omitted secondary sound is intentional (bell/snowman), not a request for a debug tone.
            if (definition.effectClip) audioOutput.PlayAt(Frame, placement.Position, definition.effectClip, 1);
            boardView.ShowRequest(placement.Position);
            return ShowObjectFeedback(index, definition.usesPerRound > 0 ? $"사용했어요 · 남은 횟수 {state.UsesLeft}회" : "사용했어요",
                $"{definition.Id}: {kind} 반경 {definition.radius:F1}m");
        }
        string ShowObjectFeedback(int index, string message, string diagnostic)
        { ObjectView.ShowFeedback(index, message); return LastObjectEvent = diagnostic; }
        void TickObjects()
        {
            if (Objects == null) return;
            if (Simulation == null) { PresentObjects(0); return; }
            // Same clock as the round: tracking loss, the material trial, a frozen game, diagnostics and obstacle placement all stop it.
            float dt = roundTicked && !GameplayPaused ? Time.deltaTime : 0;
            foreach (var state in objectStates) state.Tick(dt);
            // A real obstacle registered on top of an object blocks it; releasing that obstacle gives it back with its
            // remaining uses and cooldown (stage 1). Re-evaluated whenever the navigation's obstacle set changes.
            if (Simulation.Navigation.Revision != blockedRevision)
            {
                blockedRevision = Simulation.Navigation.Revision;
                var obstacles = Simulation.Navigation.Obstacles;
                for (int i = 0; i < objectStates.Count; i++)
                {
                    bool covered = false;
                    foreach (var o in obstacles) if (Vector2.Distance(o, Objects.Objects[i].Position) < settings.objectObstacleMargin) { covered = true; break; }
                    if (covered) objectStates[i].Block(); else objectStates[i].Unblock();
                }
            }
            PresentObjects(dt);
        }
        /// <summary>Asks the round to unregister an obstacle (stage 1); handled in the simulation like any other input.</summary>
        public bool ReleaseObstacle(int installationId)
        {
            var obstacle = Simulation?.Navigation.ObstacleById(installationId);
            if (obstacle == null || Round.Phase != RoundPhase.Playing) return false;
            if (Depth) Depth.ForgetOutline(obstacle.Value.Position);
            var pose = Desktop ? desktopInput.Pose : arInput.Pose;
            Inputs.Submit(PrototypeInput.Release(Desktop ? PrototypeInputSource.Desktop : PrototypeInputSource.PhoneButton, installationId, pose, Time.realtimeSinceStartupAsDouble));
            return true;
        }
        /// <summary>PC: the obstacle nearest the player (X key).</summary>
        public bool ReleaseNearestObstacle()
        {
            if (Simulation == null) return false;
            var pose = Desktop ? desktopInput.Pose : arInput.Pose; int best = -1; float bestDistance = float.PositiveInfinity;
            var nav = Simulation.Navigation;
            for (int i = 0; i < nav.Obstacles.Count; i++) { float d = Vector2.Distance(nav.Obstacles[i], pose.Ground); if (d < bestDistance) { bestDistance = d; best = nav.ObstacleIds[i]; } }
            return best >= 0 && ReleaseObstacle(best);
        }
        /// <summary>Objects that can still be used this round, by kind (the HUD note when one kind runs out).</summary>
        public int UsableObjects(InteractiveEffect effect)
        {
            int n = 0;
            if (Objects == null) return 0;
            for (int i = 0; i < objectStates.Count; i++)
                if (ObjectActive(i) && Objects.Objects[i].Usable && Objects.DefinitionOf(i).effect == effect && objectStates[i].Status != InteractiveObjectStatus.Depleted && objectStates[i].Status != InteractiveObjectStatus.Blocked) n++;
            return n;
        }
        /// <summary>Debug: regenerate with the seed the current layout was made with (must give the same layout).</summary>
        public bool RegenerateBiomes(bool sameSeed)
        {
            if (Grid == null || Placement?.Holes == null) return false;
            // A separate counter: the burrow layout's own shuffle must not move when only the biomes are rerolled.
            int seed = sameSeed && Biomes != null ? Biomes.Seed ^ BiomeSeedSalt : LayoutSeed + ++biomeShuffle * 31;
            RebuildLayers(Grid, Placement, seed, true);
            return true;
        }
        public PhoneDepthInput Depth { get; private set; }
        public PrototypeHapticOutput Haptics { get; private set; }
        public VirtualMaterialTrial MaterialTrial { get; private set; }
        public ArFloorScanner FloorScanner { get; private set; }
        public bool Opening { get; private set; }
        UnityEngine.XR.ARFoundation.ARSession arSessionComponent;
        /// <summary>The ARSession component on the AR Session object; its enabled flag pauses and resumes the ARCore session.</summary>
        UnityEngine.XR.ARFoundation.ARSession ArSession => arSessionComponent ? arSessionComponent : arSessionComponent = arSession.GetComponent<UnityEngine.XR.ARFoundation.ARSession>();
        public bool DiagnosticsOpen { get; private set; }
        public ArHandForeground HandForeground { get; private set; }
        public BossBattleController Boss { get; private set; }
        MonsterDefinition activeHuntMonster, capturedMonster;
        HuntRound capturedBattleRound;
        public MonsterDefinition ActiveHuntMonster => activeHuntMonster;
        public bool TryBeginCapturedBattle()
        {
            if(BossActive || Round==null || Round.Phase!=RoundPhase.Won || ReferenceEquals(capturedBattleRound,Round) || !capturedMonster)return false;
            if(!Boss.BeginCaptured(capturedMonster,Round.RoundId))return false;
            capturedBattleRound=Round;return true;
        }
        void OnDestroy()
        { if(activeHuntMonster)activeHuntMonster.ReleaseRuntimeCopy();if(capturedMonster)capturedMonster.ReleaseRuntimeCopy(); }
        public bool BossActive => Boss && Boss.Active;
        bool freezeBeforeDiagnostics;
        public PrototypeFlowHud FlowHud { get; private set; }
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
            if (Grid == null || Round != null && Round.Phase != RoundPhase.Ready) return false;
            layoutShuffle++;
            if (Desktop) { Preparer.RunNow(Grid, LayoutSeed); Restart(); return true; }
            // Same floor, same count, another seed; the search runs over the next frames and only a valid, different
            // layout replaces the current one (decision 7). Works while scanning and on a confirmed field alike.
            return Preparer.Reshuffle(Grid, LayoutSeed);
        }

        void Awake()
        {
            settings.ValidateFoundation();
            // Platform selects adapters only; both use the same Core assembly.
            Desktop = Application.isEditor || Application.platform != RuntimePlatform.Android;
            if (!Desktop) Application.targetFrameRate = settings.mobileFrameRate;
            desktopRig.SetActive(Desktop);
            arRig.SetActive(!Desktop);
            // The AR Session object is activated once, below, after the opening decides whether the ARSession
            // component starts. Deactivating the object while ARSession is checking ARCore availability kills its
            // Initialize coroutine; the static ARSession.state then stays CheckingAvailability and the next enable
            // makes ARSession disable itself (pausing the ARCore session right after the camera opened).
            Inputs = new PrototypeInputQueue();
            Grid = Desktop ? DesktopFloorProvider.Create(settings) : null;
            if (Desktop && settings.desktopMaterialZones) Grid = Grid.WithVirtualMaterials();
            if (Desktop) desktopInput.Initialize(settings, Frame);
            boardView.SetViewer((Desktop ? desktopInput.playerCamera : arInput.playerCamera).transform);
            boardView.HoleLift = Desktop || !settings.arOcclusion ? 0 : settings.holeOcclusionLift;
            activeHuntMonster=settings.huntTarget.CreateRuntimeCopy();
            boardView.ConfigureTarget(activeHuntMonster);
            boardView.Initialize(Grid, settings.debugInitiallyVisible, settings.moleVisualDiameter);
            gameObject.AddComponent<MolePortrait>().Initialize(activeHuntMonster.Portrait);
            Lighting = gameObject.AddComponent<FieldLighting>();
            Lighting.Initialize(settings, Desktop ? null : arInput.playerCamera.GetComponent<UnityEngine.XR.ARFoundation.ARCameraManager>(), boardRoot);
            Lighting.SetGrid(Grid);
            BiomeView = new GameObject("Biome patches").AddComponent<BiomeView>();
            BiomeView.transform.SetParent(boardRoot, false); BiomeView.Initialize();
            biomesEnabled = settings.biomesEnabled;
            ObjectView = new GameObject("Touch objects").AddComponent<InteractiveObjectView>();
            ObjectView.transform.SetParent(boardRoot, false); ObjectView.Initialize();
            ObjectView.SetFeedbackCamera(Desktop ? desktopInput.playerCamera : arInput.playerCamera);
            objectsEnabled = settings.objectsEnabled;
            Touch = gameObject.AddComponent<TouchInputRouter>(); Touch.Initialize(this);
            Preparer = new FieldPreparer(settings);
            Records = new RecordStore(); Records.Load();
            if (Records.LastError != null) Debug.LogWarning("[Record] " + Records.LastError);
            SensorView = new GameObject("Detection sensors").AddComponent<DetectionSensorView>();
            SensorView.transform.SetParent(boardRoot, false); SensorView.Initialize(boardView, p => Depth ? Depth.OutlineAt(p) : null);
            audioOutput.Initialize(settings);
            audioOutput.SetBiomes(settings.biomeDefinitions);
            audioOutput.Listener = (Desktop ? desktopInput.playerCamera : arInput.playerCamera).transform;
            Sensors = gameObject.AddComponent<PhoneVoiceInput>();
            Sensors.Initialize(this);
            Torch = gameObject.AddComponent<PrototypeTorchOutput>();
            Torch.Initialize(settings, Desktop ? null : arInput.playerCamera.GetComponent<UnityEngine.XR.ARFoundation.ARCameraManager>());
            Depth = gameObject.AddComponent<PhoneDepthInput>();
            Depth.Initialize(this);
            boardView.ObstacleOutline = Depth.OutlineAt;
            Haptics = gameObject.AddComponent<PrototypeHapticOutput>();
            Haptics.Initialize(settings);
            Haptics.MovementAudio = audioOutput;
            FloorScanner = gameObject.AddComponent<ArFloorScanner>();
            FloorScanner.Initialize(this);
            HandForeground = gameObject.AddComponent<ArHandForeground>();
            HandForeground.Initialize(this);
            Boss = gameObject.AddComponent<BossBattleController>(); Boss.Initialize(this);
            gameObject.AddComponent<FieldPerformance>().Initialize(this);
            MaterialTrial = gameObject.AddComponent<VirtualMaterialTrial>();
            MaterialTrial.Initialize(this);
            if (!Desktop) boardView.SetCameraBackground(true);
            if (!Desktop)
            {
                Screen.orientation = ScreenOrientation.Portrait;
                hud.enabled = false;
                var phoneHud = gameObject.AddComponent<PhoneTestHud>(); phoneHud.app = this; phoneHud.scanTab = true; phoneHud.enabled = false;
            }
            Opening = !settings.skipOpening;
            // The opening is opaque and needs no tracking: the AR session (camera + tracking) waits for the scan.
            // Only the ARSession component is toggled (never the object): disabling a component keeps its coroutines.
            if (!Desktop) { ArSession.enabled = !Opening; arSession.SetActive(true); }
            FlowHud = gameObject.AddComponent<PrototypeFlowHud>(); FlowHud.app = this;
            Restart();
            UpdateHudVisibility();
        }

        void Start() { if (!Opening) BeginScanning(); }
        /// <summary>Settings "게임 종료": drop the current field and round and go back to the opening screen.</summary>
        public void ReturnToOpening()
        {
            if (BossActive) { Boss.Exit(); return; }
            if (Opening) return;
            if (DiagnosticsOpen) SetDiagnostics(false);
            boardView.SetDebug(false);
            if (Desktop) Restart(); else { arInput.ReleaseBoard(); NewScan(); }
            Opening = true; Lighting.ClearMeasurement(); DiscardInputs("처음으로");
            if (!Desktop) { ArSession.enabled = false; Debug.Log("[AR] session paused on the opening screen"); }
            UpdateHudVisibility();
        }
        public void BeginScanning()
        {
            Lighting.BeginScanMeasurement();
            Opening = false; DiscardInputs("스캔 시작"); Sensors.FreezeGame = false;
            if (!Desktop && !ArSession.enabled) { ArSession.enabled = true; Debug.Log("[AR] session resumed for the scan"); }
            UpdateHudVisibility();
        }
        public void SetDiagnostics(bool open)
        {
            if (Opening || open == DiagnosticsOpen) return;
            if (open) { freezeBeforeDiagnostics = Sensors.FreezeGame; Sensors.FreezeGame = true; }
            else Sensors.FreezeGame = freezeBeforeDiagnostics;
            if (Desktop) desktopInput.ReleasePointer();
            DiagnosticsOpen = open; DiscardInputs("시험 화면 전환"); MaterialTrial.Stop(); Haptics.Stop("시험 화면 전환");
            Torch.Stop("시험 화면 전환"); audioOutput.PauseOutputs();
            var testHud = GetComponent<PhoneTestHud>();
            if (!testHud) { testHud = gameObject.AddComponent<PhoneTestHud>(); testHud.app = this; testHud.scanTab = true; }
            testHud.enabled = open; UpdateHudVisibility();
        }
        public void UpdateHudVisibility()
        { hud.enabled = !BossActive && !Opening && !DiagnosticsOpen && (Desktop || Simulation != null); }

        public void Restart()
        {
            bool rerollBiomes = Simulation != null && Biomes != null;
            // Rebuilding scan candidates also calls Restart; only an actual round restart exits debug.
            if (Simulation != null) boardView.SetDebug(false);
            // A confirmed scan owns a fixed layout; a new round must not require unseen floor.
            var confirmedHoles = !Desktop && FloorScanner.Frozen ? Round?.PreparedHoles : null;
            if (MaterialTrial) MaterialTrial.Stop();
            if (Torch) Torch.Stop("새 판 준비");
            if (Depth) Depth.NewRound();
            if (Haptics) Haptics.Stop("새 판 준비");
            DiscardInputs("새 판 준비"); lastInputCount = 0; LastInputLabel = "아직 수신한 입력이 없어요.";
            Round = null;
            // The sensor markers belong to the round that just ended; TickSensors does not run before the next one starts.
            if (SensorView) SensorView.Clear();
            boardView.ClearRound(); audioOutput.Silence();
            if (!Desktop && (!arInput.BoardPlaced || Grid == null))
            {
                Preparer.Reset(); FloorScanner.EvaluatePlayArea(null, null);
                ClearLayers();
                SetupMessage = "바닥을 더 넓게 스캔해 주세요"; return;
            }
            int count = settings.HoleCountForArea(Grid.ObservedArea);
            // PC: the whole search at once on the desktop floor, kept across retries like a confirmed phone field (quests stay);
            // N re-rolls it. The phone keeps whatever the scan has prepared.
            if (confirmedHoles == null && Desktop && (Prepared == null || !ReferenceEquals(Prepared.Grid, Grid))) Preparer.RunNow(Grid, LayoutSeed);
            var holes = Placement?.Holes;
            string placement = Placement?.Diagnostic ?? Preparer.LastFailure ?? "배치 없음";
            if (confirmedHoles != null)
            {
                holes = new Vector2[confirmedHoles.Count];
                for (int i = 0; i < holes.Length; i++) holes[i] = confirmedHoles[i];
                placement = "확정한 굴 배치 유지";
            }
            if (holes != null) count = holes.Length;
            Debug.Log($"[BoardSetup] area={Grid.ObservedArea:F2}, {placement}");
            SetupMessage = count == 0 ? $"최소 {settings.minimumArea:F1}㎡가 필요해요. 바닥을 더 넓게 스캔해 주세요" :
                holes == null ? placement + " · 빈 부분을 이어서 비춰 주세요" :
                $"바닥 {Grid.ObservedArea:F2}㎡ · 굴 {count}개 · 시작할 수 있어요";
            Round = new HuntRound(Grid, holes, Rules(count), settings.CreateRoundRules(), Inputs,
                Seed + roundNumber, SetupMessage);
            FloorScanner.EvaluatePlayArea(Grid, holes);
            // PC prepares its field here (Awake → Restart); on the phone a confirmed layout is kept, so the layers are too.
            if (Desktop) ApplyPrepared(Prepared);
            else if (confirmedHoles == null) { ApplyPrepared(null); }
            if (rerollBiomes && Prepared != null && Placement != null)
            {
                int retrySeed = LayoutSeed + ++biomeShuffle * 31;
                RebuildLayers(Grid, Placement, retrySeed, true);
                var field = new PreparedField(Grid, holes, Biomes, Objects, retrySeed, Prepared.Spacing,
                    Prepared.EdgeMargin, Prepared.Coverage, Prepared.Score, Prepared.Total, "Retry biome shuffle");
                Quests = settings.questsEnabled ? QuestSet.Select(Capabilities(field), retrySeed ^ 0x9E57, database: settings.questDatabase)
                    : new QuestSet(System.Array.Empty<Quest>(), retrySeed);
            }
            // After the layers: the round judges biome visits against the biomes shown (a rebuilt layout included), not the prepared ones.
            Round.SetBiomes(biomesEnabled ? Biomes : null);
            ResetObjectStates();
            soundSlot.Reset();
        }

        public bool StartRound()
        {
            if (Opening || (!Desktop && (!arInput.Tracking || !InputReady || !FlowHud.ScanConfirmed || !FloorScanner.PlayAreaReady)) || Round == null || !Round.Start()) return false;
            if(capturedMonster)capturedMonster.ReleaseRuntimeCopy();
            capturedMonster=activeHuntMonster.CreateRuntimeCopy();
            roundNumber++;
            if (Preparer.CancelSearch()) Debug.Log("[Field] search cancelled: the round started on the current layout");
            Debug.Log($"[BoardSetup] game started: area={Grid.ObservedArea:F2}, holes={Simulation.Navigation.Holes.Count}");
            if (!DiagnosticsOpen) Sensors.FreezeGame = false;
            if (!Desktop) { FloorScanner.Freeze(); FloorScanner.LogMaterialSummary(Grid, true); }
            UpdateHudVisibility();
            boardView.SetHoles(Simulation.Navigation.Holes, Simulation.TrapHole, settings.holeVisualDiameter * .5f);
            return true;
        }

        public bool GameplayPaused => Sensors.FreezeGame || (Depth && Depth.PlacementPaused) || (hud && (hud.Releasing || hud.InventoryOpen));
        /// <summary>
        /// Whether the microphone should be listening this frame. The diagnostics screen always may; the opening and
        /// the settings screen never (the recogniser stops there and resumes when they close); otherwise enrolment,
        /// the preparation screen's voice test (not in touch-only) and the audible part of a running round.
        /// </summary>
        public bool ShouldListen()
        {
            if (DiagnosticsOpen) return true;
            if (Opening || FlowHud.SettingsOpen) return false;
            if (Sensors.Enrolling) return true;
            if (FlowHud.VoiceTesting) return true;
            return !GameplayPaused && Round != null && (Round.Phase == RoundPhase.Playing || Round.Phase == RoundPhase.Confirming && Round.Remaining <= 2);
        }
        /// <summary>
        /// Drops the queued inputs and tells the depth adapter, so a hand registration it is waiting on is not
        /// left pending forever (the round will never judge a request that left the queue unread).
        /// </summary>
        public void DiscardInputs(string reason)
        {
            Inputs.Clear();
            if (Depth) Depth.DiscardRequests(reason);
            RefundTouches(reason);
        }
        /// <summary>Object touches whose stimulus left the queue unread get their use back (the player saw no effect).</summary>
        void RefundTouches(string reason)
        {
            if (unconfirmedTouches.Count == 0) return;
            foreach (var state in unconfirmedTouches) state.Refund();
            Debug.Log($"[Object] {unconfirmedTouches.Count} touch(es) refunded · {reason}");
            unconfirmedTouches.Clear(); PresentObjects(0);
        }

        void Update()
        {
            UpdateHudVisibility();
            if (BossActive) { DiscardInputs("보스전"); if (!Desktop) Sensors.SetDemand(false); return; }
            RetryRecordSave();
            if (!Desktop) Sensors.SetDemand(ShouldListen());
            if (Opening)
            {
                DiscardInputs("첫 화면");
                if (Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame) BeginScanning();
                return;
            }
            // Field preparation runs here, once per frame: a snapshot the flow HUD asked for is applied first (it steps the preparer itself).
            if (!Desktop && Simulation == null && arInput.Tracking && !DiagnosticsOpen)
            {
                if (snapshotRequested) { snapshotRequested = false; PrepareScannedBoard(); }
                else StepPreparer();
            }
            if (Desktop)
            {
                desktopInput.Poll(Frame, Inputs, DiagnosticsOpen || hud.PointerOverPanel);
                if (Round != null) Round.Player = desktopInput.Pose;
                if (Keyboard.current != null && Keyboard.current.xKey.wasPressedThisFrame && !Opening && !DiagnosticsOpen) ReleaseNearestObstacle();
                if (Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame && !Opening && !DiagnosticsOpen && Round != null && Round.Phase == RoundPhase.Playing) desktopInput.RequestSensorAtCentre(Frame, Inputs);
                if (Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame && !Opening && !DiagnosticsOpen) ReleaseNearestSensor();
                if (Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame)
                {
                    SetDiagnostics(!DiagnosticsOpen);
                }
                if (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame) ToggleDebug();
                if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) Restart();
                if (Keyboard.current != null && Keyboard.current.nKey.wasPressedThisFrame && !Opening && !DiagnosticsOpen) { Restart(); ShuffleLayout(); }
                if (Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame) StartRound();
            }
            else
            {
                arInput.Poll();
                // AR planes are tracking data, not evidence that our floor scan accepted a cell.
                arInput.HidePlanes();
                boardView.ShowScanProgress(FloorScanner, arInput.Tracking && !FloorScanner.Frozen);
                boardRoot.gameObject.SetActive(arInput.Tracking);

                if (Round != null) Round.Player = arInput.Pose;
            }
            Sensors.Poll();
            bool torchTracking = Desktop || UnityEngine.XR.ARFoundation.ARSession.state == UnityEngine.XR.ARFoundation.ARSessionState.SessionTracking;
            if (Round == null) { Torch.Present(null, torchTracking); Haptics.Present(null, Grid, false, true, Time.realtimeSinceStartupAsDouble); DiscardInputs("판 없음"); return; }
            // Do not deliver stale sensor events after a tracking pause.
            roundTicked = false;
            if (!Desktop && !arInput.Tracking) DiscardInputs("AR 추적 끊김");
            else if (!MaterialTrial.Running && !Sensors.FreezeGame)
            {
                roundTicked = true;
                // Stage 5: the biome under the mole scales its speed; the delegate reads the live layout, so regeneration needs nothing more.
                if (Simulation != null && Simulation.SpeedScale == null) Simulation.SpeedScale = BiomeSpeedScale;
                bool managingTools = Depth.PlacementPaused || (hud && (hud.Releasing || hud.InventoryOpen));
                Round.Tick(managingTools ? 0 : Time.deltaTime, managingTools);
                // The round drained the queue: the touches in it were delivered, unless the placement-only tick skipped them.
                if (managingTools) RefundTouches("설치 중"); else unconfirmedTouches.Clear();
            }
            else DiscardInputs(MaterialTrial.Running ? "재질 시험 중" : "게임 정지");
            Sensors.PresentVoiceResult();
            Torch.Present(Round, torchTracking);
            if (Simulation == null) return;
            if (Round.InputCount != lastInputCount)
            {
                lastInputCount = Round.InputCount;
                var input = Round.LastInput;
                string name = input.Kind == PrototypeInputKind.Stomp ? "놀래키기" :
                    input.Kind == PrototypeInputKind.ObstacleRequested ? "장애물 등록 요청" :
                    input.Kind == PrototypeInputKind.ScareAt ? "오브젝트 쫓기" : input.Kind == PrototypeInputKind.LureAt ? "오브젝트 끌기" :
                    input.Kind == PrototypeInputKind.SensorRequested ? "감지 센서 설치" : input.Kind == PrototypeInputKind.SensorReleaseRequested ? "감지 센서 해제" :
                    input.Kind == PrototypeInputKind.ObstacleReleaseRequested ? "장애물 해제" : "빛 사용 요청";
                LastInputLabel = $"{name} 수신 · ({input.GroundPosition.x:F2}, {input.GroundPosition.y:F2})m · {input.Source}";
                if (input.Kind != PrototypeInputKind.ObstacleRequested) boardView.ShowRequest(input.GroundPosition);
            }
            // Sound: the biome of the mole's cell when there is one, else its real material; held briefly against border flapping.
            int requested = MoleSoundResolver.Slot(Grid, biomesEnabled ? Biomes : null, Simulation.Motion.Position);
            int slot = soundSlot.Update(requested, Time.realtimeSinceStartupAsDouble, settings.soundSwitchHoldSeconds);
            audioOutput.MovementPitch = settings.biomeSpeedAffectsPitch ? MoleSoundResolver.PitchFor(Simulation.ScaleAt(Simulation.Motion.Position), settings.biomePitchMinimum, settings.biomePitchMaximum) : 1;
            audioOutput.PresentSlot(Frame, Simulation.Motion.Position, Round.Audible && !MaterialTrial.Running && !GameplayPaused, Ready, slot);
            audioOutput.PresentCues(Round, Frame);
            TickObjects(); TickSensors(); TickQuests();
            if(TryBeginCapturedBattle())return;
            Haptics.Present(Round, Grid, Ready, MaterialTrial.Running || GameplayPaused, Time.realtimeSinceStartupAsDouble);
            boardView.Present(Simulation, Ready, settings.obstacleRadius, Round.SurfaceAmount,
                Round.Phase == RoundPhase.Confirming, Round.Phase == RoundPhase.Playing, Round.Phase);
            boardView.ShowStompRange(Round.Player.Ground, settings.stompRange, Ready && Round.Phase == RoundPhase.Playing);
        }

        /// <summary>New observations: take the snapshot and let the preparer work on it (the search itself runs per frame in StepPreparer).</summary>
        public void PrepareScannedBoard(bool resetLayout = false)
        {
            if (Desktop || !arInput.Tracking || FloorScanner.Frozen) return;
            Grid = FloorScanner.RefreshSnapshot();
            if (Grid != null && settings.virtualMaterialZones) Grid = Grid.WithVirtualMaterials();
            else if (Grid != null && settings.materialSmoothingRadius > 0) Grid = Grid.WithSmoothedMaterials(settings.materialSmoothingRadius);
            FloorScanner.LogMaterialSummary(Grid);
            var viewClock = System.Diagnostics.Stopwatch.StartNew();
            boardView.SetGrid(Grid); Lighting.SetGrid(Grid);
            viewClock.Stop(); pendingViewMs = viewClock.Elapsed.TotalMilliseconds;
            if (resetLayout) Preparer.Reset();
            StepPreparer();
        }
        /// <summary>
        /// One frame of field preparation while scanning (expansion stage 2): advances the candidate search by the
        /// budget, and when the guaranteed layout changes, rebuilds the round on it and shows it.
        /// </summary>
        void StepPreparer()
        {
            if (Desktop || Grid == null) return;
            // A second step in the same frame (a direct PrepareScannedBoard from 게임 시작 or the scan panel) applies the
            // snapshot but spends no search budget, and its time joins the frame's total: one frame, one count.
            bool sameFrame = Time.frameCount == preparerFrame;
            preparerClock.Restart();
            try { StepPreparerCore(sameFrame ? 0 : settings.holeSearchBudgetMs); }
            finally
            {
                // The snapshot's mesh work (board view, lighting) done just before this step belongs to the same frame.
                preparerClock.Stop(); double ms = preparerClock.Elapsed.TotalMilliseconds + pendingViewMs; pendingViewMs = 0;
                if (sameFrame) PreparerFrameMs += ms;
                else { preparerFrame = Time.frameCount; preparerFrameSlow = false; PreparerFrameMs = ms; PreparerFrames++; }
                if (PreparerFrameMs > PreparerFrameMaxMs) PreparerFrameMaxMs = PreparerFrameMs;
                // Every frame over the budget line counts, not just a new maximum: repeated stutter must be visible.
                if (PreparerFrameMs > PreparerSlowFrameMs && !preparerFrameSlow)
                {
                    preparerFrameSlow = true; PreparerSlowFrames++;
                    if (Time.unscaledTime >= nextSlowFrameLog) { nextSlowFrameLog = Time.unscaledTime + 2; Debug.Log($"[Field] slow preparation frame {PreparerFrameMs:F1} ms · over {PreparerSlowFrameMs:F0} ms {PreparerSlowFrames}/{PreparerFrames} frames · max {PreparerFrameMaxMs:F1} ms (search {Preparer.SearchingCount}, revalidations {Preparer.Revalidations})"); }
                }
            }
        }
        void StepPreparerCore(double budgetMs)
        {
            var before = Prepared;
            // On a confirmed (frozen) field only a reshuffle may finish; the count never grows there.
            Preparer.Update(Grid, LayoutSeed, budgetMs, allowGrow: !FloorScanner.Frozen);
            SetupMessage = Preparer.Status;
            // The round lives on the prepared field's grid: it is rebuilt only when that field changes (or none exists yet on this floor).
            var roundGrid = Prepared?.Grid ?? Grid;
            bool roundStale = RoundStale(Round?.Grid, roundGrid, before, Prepared);
            if (roundStale)
            {
                Round = new HuntRound(roundGrid, Prepared?.Holes, Rules(Prepared?.HoleCount ?? 0), settings.CreateRoundRules(), Inputs, Seed + roundNumber, SetupMessage);
                Round.SetBiomes(biomesEnabled ? Prepared?.Biomes : null);
            }
            // Coverage of the prepared routes on the latest floor: once per (latest floor, field).
            if (!ReferenceEquals(coverageGrid, Grid) || !ReferenceEquals(coverageField, Prepared))
            { coverageGrid = Grid; coverageField = Prepared; FloorScanner.EvaluatePlayArea(Grid, Prepared?.Holes); }
            // While scanning the burrows stay hidden (decision 4); a confirmed field shows every change at once.
            if (!ReferenceEquals(before, Prepared) && FloorScanner.Frozen && FlowHud.FieldShown) ShowPrepared();
        }
        /// <summary>A scan-time round is rebuilt only when the field it stands on changed, never because the latest floor grew (review fix 4).</summary>
        public static bool RoundStale(FloorGrid roundGrid, FloorGrid fieldGrid, PreparedField before, PreparedField now) => roundGrid == null || !ReferenceEquals(roundGrid, fieldGrid) || !ReferenceEquals(before, now);
        FloorGrid coverageGrid; PreparedField coverageField;
        readonly System.Diagnostics.Stopwatch preparerClock = new System.Diagnostics.Stopwatch();
        double pendingViewMs;
        bool snapshotRequested; int preparerFrame = -1; bool preparerFrameSlow;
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
            if (Prepared != null) boardView.SetHoles(Prepared.Holes, -1, settings.holeVisualDiameter * .5f);
            ApplyPrepared(Prepared);
        }
        /// <summary>Back to scanning: the burrows and layers leave the floor again (the prepared field itself is kept).</summary>
        public void HideBoardForScan() { boardView.ClearRound(); ApplyPrepared(null); }
        /// <summary>결정 on the scan card: the shown prepared field is frozen as the game board (preview and start share it).</summary>
        public bool ConfirmShownBoard(PreparedField shown)
        {
            if (Desktop || !arInput.Tracking || FloorScanner.Frozen || shown == null || Grid == null || Round == null || !Round.CanStart) return false;
            if (!ReferenceEquals(shown, Prepared)) return false;
            string why = HoleCandidateSearch.Revalidate(shown, Grid, settings.RevalidationSettings(shown, Grid.ObservedArea));
            if (why != null) { Debug.Log("[Field] confirm refused: " + why); return false; }
            FloorScanner.EvaluatePlayArea(Grid, shown.Holes);
            if (FloorScanner.PlayCoverage < settings.requiredRouteCoverage || Grid.ObservedArea + .0001f < settings.minimumArea) return false;
            // The game board is the snapshot the layout was made on (decision 5): burrows, biomes, speed, sound and
            // visits all read one grid. Newer floor is only used again by the next re-validation or re-placement.
            Grid = shown.Grid;
            boardView.SetGrid(Grid); Lighting.SetGrid(Grid);
            Lighting.LockMeasurement();
            FloorScanner.FreezeSnapshot(Grid);
            Round = new HuntRound(Grid, shown.Holes, Rules(shown.HoleCount), settings.CreateRoundRules(), Inputs, Seed + roundNumber, SetupMessage);
            Round.SetBiomes(biomesEnabled ? shown.Biomes : null);
            // The field itself stays off the floor through the word step; the start card shows it (ShowPrepared).
            boardView.ClearRound(); ApplyPrepared(null);
            return true;
        }
        /// <summary>
        /// The board moved vertically (floor correction): the observations' x/z stay valid, so they are kept; only the
        /// per-frame evidence, the floor estimator and the depth height map start over (device test 2026-10-31: two
        /// height corrections after a tracking loss each threw 6 m² of scan away).
        /// </summary>
        public void RebaseScanHeight(float heightDelta = 0)
        {
            if (Desktop) return;
            FloorScanner.RebaseAfterShift(heightDelta); Depth.ClearBaseline();
            Debug.Log("[FloorScan] board height changed; observations kept, evidence and height map restarted");
        }
        public void NewScan()
        {
            if (Desktop) return;
            boardView.SetDebug(false);
            FlowHud.ResetConfirmation();
            // Keep the established AR map and floor origin: a new scan only discards game observations.
            arInput.HidePlanes();
            boardView.ClearScanProgress();
            Debug.Log("[FloorScan] reset observations; keeping AR session and board anchor");
            Grid = null; boardView.SetGrid(null); Lighting.SetGrid(null); ClearLayers();
            FloorScanner.ResetScan(); Depth.ClearBaseline(); Restart();
        }
        public void ToggleDebug() => boardView.SetDebug(!boardView.DebugVisible);

        /// <summary>
        /// Debug: what the floor under the crosshair was recognised as. While scanning this is the live camera
        /// probe; once a board exists it is the stored cell the screen centre points at.
        /// </summary>
        public bool TryCrosshairFloor(out Color color, out FloorMaterial material)
        {
            color = Color.clear; material = FloorMaterial.Earth;
            if (!Desktop && Simulation == null && FloorScanner.HasProbe)
            { color = FloorScanner.ProbeColor; material = FloorScanner.ProbeMaterial; return true; }
            if (Grid == null) return false;
            var camera = Desktop ? desktopInput.playerCamera : arInput.playerCamera;
            var ray = camera.ViewportPointToRay(new Vector3(.5f, .5f, 0));
            if (!new Plane(Vector3.up, boardRoot.position).Raycast(ray, out float distance)) return false;
            var point = Frame.GroundPoint(ray.GetPoint(distance));
            int index = Grid.Index(point);
            if (index < 0 || !Grid[index].Observed) return false;
            color = Grid[index].Color; material = Grid.MaterialAt(point);
            return true;
        }
        public void TestHaptics(FloorMaterial material)
        {
            Sensors.FreezeGame = true; DiscardInputs("진동 시험");
            audioOutput.StopMovement();
            Haptics.Test(material);
        }
        public void SubmitButton(PrototypeInputKind kind)
        {
            if (!Ready) return;
            if (!Desktop) { arInput.Submit(kind, Inputs); return; }
            if (kind == PrototypeInputKind.ObstacleRequested)
            {
                if (Round.Phase == RoundPhase.Playing && !Sensors.FreezeGame)
                    desktopInput.RequestObstacleAtCentre(Frame, Inputs);
                return;
            }
            var pose = desktopInput.Pose;
            Inputs.Submit(new PrototypeInput(kind, PrototypeInputSource.Desktop, pose.Ground, pose, Time.realtimeSinceStartupAsDouble));
        }
    }
}
