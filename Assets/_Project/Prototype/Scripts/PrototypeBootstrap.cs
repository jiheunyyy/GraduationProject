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
        public HolePlacementResult Placement { get; private set; }
        public BoardFrame Frame => new BoardFrame(boardRoot.position, boardRoot.eulerAngles.y);
        public string LastInputLabel { get; private set; } = "아직 수신한 입력이 없습니다.";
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
            set { biomesEnabled = value; BiomeView.Show(Grid, Biomes, BiomeLift, biomesEnabled, settings.biomeEdgeWidth); soundSlot.Reset(); PresentObjects(0); }
        }
        HolePlacementResult biomesPlacementFor; int biomeShuffle;
        // Stage 4: touchable objects, their runtime states, the touch router and the input-method gate.
        public InteractiveObjectLayout Objects { get; private set; }
        readonly List<InteractiveObjectState> objectStates = new List<InteractiveObjectState>();
        public IReadOnlyList<InteractiveObjectState> ObjectStates => objectStates;
        public InteractiveObjectView ObjectView { get; private set; }
        public TouchInputRouter Touch { get; private set; }
        bool objectsEnabled; int blockedRevision = -1; bool roundTicked;
        const int ObjectSeedSalt = 0x0B1EC7, TouchOnlyPref = 1;
        const string TouchOnlyKey = "MoleHunt.TouchOnly";
        public string LastObjectEvent { get; private set; } = "";
        public bool ObjectsEnabled
        {
            get => objectsEnabled;
            set { objectsEnabled = value; if (!value) TouchOnly = false; ObjectView.Show(Objects, BiomeLift, objectsEnabled); ObjectView.ResetClocks(); PresentObjects(0); }
        }
        /// <summary>Input method: touch-only skips the microphone and needs usable objects to start (InputGate).</summary>
        public bool TouchOnly
        {
            get => touchOnly;
            set { touchOnly = value && objectsEnabled; PlayerPrefs.SetInt(TouchOnlyKey, touchOnly ? 1 : 0); PlayerPrefs.Save(); }
        }
        bool touchOnly;
        /// <summary>An object placed on a biome patch is inactive while biomes are off: hidden, untouchable, not counted. Its state is kept.</summary>
        public bool ObjectActive(int index) => Objects != null && index >= 0 && index < Objects.Objects.Count
            && (biomesEnabled || Objects.Objects[index].FloorTag == null || !Objects.Objects[index].FloorTag.StartsWith("biome:"));
        public bool ObjectsUsable => Objects != null && Objects.UsableWhere(ObjectActive);
        public bool InputReady => InputGate.Ready(touchOnly, objectsEnabled, ObjectsUsable, Sensors != null && Sensors.VoiceReady);
        public string InputBlockReason => !touchOnly ? null : !objectsEnabled ? "오브젝트 기능이 꺼져 있습니다"
            : Objects == null ? "필드를 확정하면 터치할 물건을 놓습니다" : !ObjectsUsable ? "터치할 물건을 놓을 자리가 부족합니다 · 굴 배치를 바꾸거나 말로 놀래키기를 쓰십시오" : null;
        float BiomeLift => boardView.HoleLift + .002f;
        const int BiomeSeedSalt = 0x5B10A3;
        /// <summary>
        /// Builds the virtual layers for a fixed field + burrow layout. Called wherever that pair is settled: phone
        /// confirm, phone re-layout after confirm, PC Restart. Same grid and layout → kept as it is.
        /// </summary>
        void RebuildLayers(FloorGrid grid, HolePlacementResult placement, int seed, bool force = false)
        {
            if (grid == null || placement?.Holes == null) { ClearLayers(); return; }
            if (!force && Biomes != null && ReferenceEquals(Grid, grid) && placement.SameLayoutAs(biomesPlacementFor)) return;
            var rules = Rules(placement.ActualCount);
            var navigation = new HuntNavigation(grid, placement.Holes, rules.HoleRadius, rules.ObstacleRadius);
            Biomes = biomeProvider.Create(grid, navigation, settings.biomeDefinitions, settings.BiomeRules, seed ^ BiomeSeedSalt);
            biomesPlacementFor = placement;
            Debug.Log($"[Biome] seed={Biomes.Seed} {Biomes.Summary}");
            BiomeView.Show(grid, Biomes, BiomeLift, biomesEnabled, settings.biomeEdgeWidth);
            // Objects after the biomes: patches get their own objects, the rest goes on plain floor.
            Objects = InteractiveObjectSpawner.Create(grid, navigation, biomesEnabled ? Biomes : null, settings.objectDefinitions, settings.ObjectRules, seed ^ ObjectSeedSalt);
            ResetObjectStates();
            Debug.Log($"[Object] seed={Objects.Seed} usable={Objects.Usable} {Objects.Summary}");
            ObjectView.Show(Objects, BiomeLift, objectsEnabled); ObjectView.ResetClocks(); PresentObjects(0);
            soundSlot.Reset();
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
            objectStates.Clear(); blockedRevision = -1;
            if (Objects != null) for (int i = 0; i < Objects.Objects.Count; i++) objectStates.Add(new InteractiveObjectState(Objects.DefinitionOf(i)));
            ObjectView.ResetClocks(); PresentObjects(0);
        }
        /// <summary>Visibility and animation of the objects: also right after a toggle, a rebuild or a reset, with no simulation yet.</summary>
        void PresentObjects(float dt) { if (Objects != null && objectStates.Count == Objects.Objects.Count) ObjectView.Present(objectStates, dt, ObjectActive); }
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
                return LastObjectEvent = $"{definition.Id}: 너무 멀어요 ({Vector2.Distance(pose.Ground, placement.Position):F1}m)";
            if (!state.Touch(Time.realtimeSinceStartupAsDouble, settings.objectRetapSeconds))
            {
                audioOutput.PlayAt(Frame, placement.Position, null, 0, .25f);
                return LastObjectEvent = $"{definition.Id}: {state.Status}{(state.Status == InteractiveObjectStatus.Cooldown ? $" {state.CooldownRemaining:F0}s" : "")}";
            }
            var kind = definition.effect == InteractiveEffect.Lure ? PrototypeInputKind.LureAt : PrototypeInputKind.ScareAt;
            Inputs.Submit(new PrototypeInput(kind, PrototypeInputSource.Object, placement.Position, pose, Time.realtimeSinceStartupAsDouble, definition.radius, definition.lureDurationSeconds));
            audioOutput.PlayAt(Frame, placement.Position, definition.touchClip, 0);
            audioOutput.PlayAt(Frame, placement.Position, definition.effectClip, 1);
            boardView.ShowRequest(placement.Position);
            return LastObjectEvent = $"{definition.Id}: {kind} 반경 {definition.radius:F1}m";
        }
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
            if (Simulation == null || Round.Phase != RoundPhase.Playing || Simulation.Navigation.ObstacleById(installationId) == null) return false;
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
        public bool DiagnosticsOpen { get; private set; }
        bool freezeBeforeDiagnostics;
        public PrototypeFlowHud FlowHud { get; private set; }
        int lastInputCount;
        int roundNumber;
        // Time-based by default so mole choices and layouts differ between launches; fixedSeed replays them.
        readonly int sessionSeed = System.Environment.TickCount & 0x3FFFFFFF;
        int Seed => (FlowHud ? FlowHud.FixedSeed : settings.fixedSeed) ? settings.behaviourSeed : sessionSeed;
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
            if (Desktop || Grid == null || Round != null && Round.Phase != RoundPhase.Ready) return false;
            if (!FloorScanner.Frozen) { layoutShuffle++; PrepareScannedBoard(true); return true; }
            var previous = Placement;
            int desired = settings.HoleCountForArea(Grid.ObservedArea);
            for (int attempt = 0; attempt < 8; attempt++)
            {
                layoutShuffle++;
                var candidate = CreateLayout(desired);
                if (candidate.Holes == null || candidate.SameLayoutAs(previous)) continue;
                FloorScanner.EvaluatePlayArea(Grid, candidate.Holes);
                if (FloorScanner.PlayCoverage < settings.requiredRouteCoverage) continue;
                Placement = candidate;
                Round = new HuntRound(Grid, candidate.Holes, Rules(candidate.ActualCount), settings.CreateRoundRules(),
                    Inputs, Seed + roundNumber, candidate.Summary);
                boardView.ClearRound();
                boardView.SetHoles(candidate.Holes, -1, settings.holeVisualDiameter * .5f);
                RebuildLayers(Grid, candidate, LayoutSeed);
                return true;
            }
            FloorScanner.EvaluatePlayArea(Grid, previous?.Holes);
            return false;
        }

        void Awake()
        {
            settings.ValidateFoundation();
            // Platform selects adapters only; both use the same Core assembly.
            Desktop = Application.isEditor || Application.platform != RuntimePlatform.Android;
            if (!Desktop) Application.targetFrameRate = settings.mobileFrameRate;
            desktopRig.SetActive(Desktop);
            arRig.SetActive(!Desktop);
            arSession.SetActive(!Desktop);
            Inputs = new PrototypeInputQueue();
            Grid = Desktop ? DesktopFloorProvider.Create(settings) : null;
            if (Desktop && settings.desktopMaterialZones) Grid = Grid.WithVirtualMaterials();
            if (Desktop) desktopInput.Initialize(settings, Frame);
            boardView.SetViewer((Desktop ? desktopInput.playerCamera : arInput.playerCamera).transform);
            boardView.Initialize(Grid, settings.debugInitiallyVisible, settings.moleVisualDiameter);
            gameObject.AddComponent<MolePortrait>().Initialize(boardView.molePrefab);
            boardView.HoleLift = Desktop || !settings.arOcclusion ? 0 : settings.holeOcclusionLift;
            Lighting = gameObject.AddComponent<FieldLighting>();
            Lighting.Initialize(settings, Desktop ? null : arInput.playerCamera.GetComponent<UnityEngine.XR.ARFoundation.ARCameraManager>(), boardRoot);
            Lighting.SetGrid(Grid);
            BiomeView = new GameObject("Biome patches").AddComponent<BiomeView>();
            BiomeView.transform.SetParent(boardRoot, false); BiomeView.Initialize();
            biomesEnabled = settings.biomesEnabled;
            ObjectView = new GameObject("Touch objects").AddComponent<InteractiveObjectView>();
            ObjectView.transform.SetParent(boardRoot, false); ObjectView.Initialize();
            objectsEnabled = settings.objectsEnabled;
            touchOnly = objectsEnabled && PlayerPrefs.GetInt(TouchOnlyKey, 0) == TouchOnlyPref;
            Touch = gameObject.AddComponent<TouchInputRouter>(); Touch.Initialize(this);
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
            FlowHud = gameObject.AddComponent<PrototypeFlowHud>(); FlowHud.app = this;
            Restart();
            UpdateHudVisibility();
        }

        void Start() { if (!Opening) BeginScanning(); }
        /// <summary>Settings "게임 종료": drop the current field and round and go back to the opening screen.</summary>
        public void ReturnToOpening()
        {
            if (Opening) return;
            if (DiagnosticsOpen) SetDiagnostics(false);
            boardView.SetDebug(false);
            if (Desktop) Restart(); else { arInput.ReleaseBoard(); NewScan(); }
            Opening = true; Inputs.Clear();
            UpdateHudVisibility();
        }
        public void BeginScanning()
        {
            Opening = false; Inputs.Clear(); Sensors.FreezeGame = false;
            UpdateHudVisibility();
        }
        public void SetDiagnostics(bool open)
        {
            if (Opening || open == DiagnosticsOpen) return;
            if (open) { freezeBeforeDiagnostics = Sensors.FreezeGame; Sensors.FreezeGame = true; }
            else Sensors.FreezeGame = freezeBeforeDiagnostics;
            if (Desktop) desktopInput.ReleasePointer();
            DiagnosticsOpen = open; Inputs.Clear(); MaterialTrial.Stop(); Haptics.Stop("시험 화면 전환");
            Torch.Stop("시험 화면 전환"); audioOutput.PauseOutputs();
            var testHud = GetComponent<PhoneTestHud>();
            if (!testHud) { testHud = gameObject.AddComponent<PhoneTestHud>(); testHud.app = this; testHud.scanTab = true; }
            testHud.enabled = open; UpdateHudVisibility();
        }
        public void UpdateHudVisibility()
        { hud.enabled = !Opening && !DiagnosticsOpen && (Desktop || Simulation != null); }

        public void Restart()
        {
            // Rebuilding scan candidates also calls Restart; only an actual round restart exits debug.
            if (Simulation != null) boardView.SetDebug(false);
            // A confirmed scan owns a fixed layout; a new round must not require unseen floor.
            var confirmedHoles = !Desktop && FloorScanner.Frozen ? Round?.PreparedHoles : null;
            if (MaterialTrial) MaterialTrial.Stop();
            if (Torch) Torch.Stop("새 판 준비");
            if (Depth) Depth.NewRound();
            if (Haptics) Haptics.Stop("새 판 준비");
            Inputs.Clear(); lastInputCount = 0; LastInputLabel = "아직 수신한 입력이 없습니다.";
            Round = null;
            boardView.ClearRound(); audioOutput.Silence();
            if (!Desktop && (!arInput.BoardPlaced || Grid == null))
            {
                Placement = null; FloorScanner.EvaluatePlayArea(null, null);
                ClearLayers();
                SetupMessage = "바닥을 더 넓게 스캔하십시오"; return;
            }
            int count = settings.HoleCountForArea(Grid.ObservedArea);
            if (confirmedHoles == null)
                Placement = CreateLayout(count);
            var holes = Placement?.Holes;
            string placement = Placement?.Diagnostic ?? "배치 없음";
            if (confirmedHoles != null)
            {
                holes = new Vector2[confirmedHoles.Count];
                for (int i = 0; i < holes.Length; i++) holes[i] = confirmedHoles[i];
                placement = "확정한 굴 배치 유지";
            }
            if (holes != null) count = holes.Length;
            Debug.Log($"[BoardSetup] area={Grid.ObservedArea:F2}, {placement}");
            SetupMessage = count == 0 ? $"최소 {settings.minimumArea:F1}㎡가 필요합니다. 바닥을 더 넓게 스캔해주십시오" :
                holes == null ? placement + " · 빈 부분을 이어서 비춰주십시오" :
                $"바닥 {Grid.ObservedArea:F2}㎡ · 굴 {count}개 · 시작할 수 있습니다";
            Round = new HuntRound(Grid, holes, Rules(count), settings.CreateRoundRules(), Inputs,
                Seed + roundNumber, SetupMessage);
            FloorScanner.EvaluatePlayArea(Grid, holes);
            // PC prepares its field here (Awake → Restart); on the phone a confirmed layout is kept, so the layers are too.
            if (Desktop) RebuildLayers(Grid, Placement, LayoutSeed);
            else if (confirmedHoles == null) ClearLayers();
            ResetObjectStates();
            soundSlot.Reset();
        }

        public bool StartRound()
        {
            if (Opening || (!Desktop && (!arInput.Tracking || !InputReady || !FlowHud.ScanConfirmed || !FloorScanner.PlayAreaReady)) || Round == null || !Round.Start()) return false;
            roundNumber++;
            Debug.Log($"[BoardSetup] game started: area={Grid.ObservedArea:F2}, holes={Simulation.Navigation.Holes.Count}");
            if (!DiagnosticsOpen) Sensors.FreezeGame = false;
            if (!Desktop) { FloorScanner.Freeze(); FloorScanner.LogMaterialSummary(Grid, true); }
            UpdateHudVisibility();
            boardView.SetHoles(Simulation.Navigation.Holes, Simulation.TrapHole, settings.holeVisualDiameter * .5f);
            return true;
        }

        public bool GameplayPaused => Sensors.FreezeGame || (Depth && Depth.PlacementPaused);

        void Update()
        {
            UpdateHudVisibility();
            // Touch-only rounds never open the microphone; enrolment and diagnostics still can.
            if (!Desktop) Sensors.SetDemand(Sensors.Enrolling || DiagnosticsOpen ||
                !touchOnly && !Opening && !FlowHud.SettingsOpen && !GameplayPaused && Round != null &&
                (Round.Phase == RoundPhase.Playing || Round.Phase == RoundPhase.Confirming && Round.Remaining <= 2));
            if (Opening)
            {
                Inputs.Clear();
                if (Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame) BeginScanning();
                return;
            }
            if (Desktop)
            {
                desktopInput.Poll(Frame, Inputs, DiagnosticsOpen || hud.PointerOverPanel);
                if (Round != null) Round.Player = desktopInput.Pose;
                if (Keyboard.current != null && Keyboard.current.xKey.wasPressedThisFrame && !Opening && !DiagnosticsOpen) ReleaseNearestObstacle();
                if (Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame)
                {
                    SetDiagnostics(!DiagnosticsOpen);
                }
                if (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame) ToggleDebug();
                if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) Restart();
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
            if (Round == null) { Torch.Present(null, torchTracking); Haptics.Present(null, Grid, false, true, Time.realtimeSinceStartupAsDouble); Inputs.Clear(); return; }
            // Do not deliver stale sensor events after a tracking pause.
            roundTicked = false;
            if (!Desktop && !arInput.Tracking) Inputs.Clear();
            else if (!MaterialTrial.Running && !Sensors.FreezeGame)
            {
                roundTicked = true;
                // Stage 5: the biome under the mole scales its speed; the delegate reads the live layout, so regeneration needs nothing more.
                if (Simulation != null && Simulation.SpeedScale == null) Simulation.SpeedScale = BiomeSpeedScale;
                Round.Tick(Depth.PlacementPaused ? 0 : Time.deltaTime, Depth.PlacementPaused);
            }
            else Inputs.Clear();
            Sensors.PresentVoiceResult();
            Torch.Present(Round, torchTracking);
            if (Simulation == null) return;
            if (Round.InputCount != lastInputCount)
            {
                lastInputCount = Round.InputCount;
                var input = Round.LastInput;
                string name = input.Kind == PrototypeInputKind.Stomp ? "놀래키기" :
                    input.Kind == PrototypeInputKind.ObstacleRequested ? "장애물 등록 요청" :
                    input.Kind == PrototypeInputKind.ScareAt ? "오브젝트 쫓기" : input.Kind == PrototypeInputKind.LureAt ? "오브젝트 끌기" : "빛 사용 요청";
                LastInputLabel = $"{name} 수신 · ({input.GroundPosition.x:F2}, {input.GroundPosition.y:F2})m · {input.Source}";
                if (input.Kind != PrototypeInputKind.ObstacleRequested) boardView.ShowRequest(input.GroundPosition);
            }
            // Sound: the biome of the mole's cell when there is one, else its real material; held briefly against border flapping.
            int requested = MoleSoundResolver.Slot(Grid, biomesEnabled ? Biomes : null, Simulation.Motion.Position);
            int slot = soundSlot.Update(requested, Time.realtimeSinceStartupAsDouble, settings.soundSwitchHoldSeconds);
            audioOutput.MovementPitch = settings.biomeSpeedAffectsPitch ? MoleSoundResolver.PitchFor(Simulation.ScaleAt(Simulation.Motion.Position), settings.biomePitchMinimum, settings.biomePitchMaximum) : 1;
            audioOutput.PresentSlot(Frame, Simulation.Motion.Position, Round.Audible && !MaterialTrial.Running && !GameplayPaused, Ready, slot);
            audioOutput.PresentCues(Round, Frame);
            TickObjects();
            Haptics.Present(Round, Grid, Ready, MaterialTrial.Running || GameplayPaused, Time.realtimeSinceStartupAsDouble);
            boardView.Present(Simulation, Ready, settings.obstacleRadius, Round.SurfaceAmount,
                Round.Phase == RoundPhase.Confirming, Round.Phase == RoundPhase.Playing, Round.Phase);
            boardView.ShowStompRange(Round.Player.Ground, settings.stompRange, Ready && Round.Phase == RoundPhase.Playing);
        }

        public void PrepareScannedBoard(bool resetLayout = false)
        {
            if (Desktop || !arInput.Tracking || FloorScanner.Frozen) return;
            int previousObserved = Grid?.ObservedCount ?? 0;
            Grid = FloorScanner.RefreshSnapshot();
            if (Grid != null && settings.virtualMaterialZones) Grid = Grid.WithVirtualMaterials();
            else if (Grid != null && settings.materialSmoothingRadius > 0) Grid = Grid.WithSmoothedMaterials(settings.materialSmoothingRadius);
            FloorScanner.LogMaterialSummary(Grid);
            boardView.SetGrid(Grid); Lighting.SetGrid(Grid);
            int desired = settings.HoleCountForArea(Grid?.ObservedArea ?? 0);
            var previous = Placement;
            if (resetLayout || !HoleLayout.CanRetain(Grid, Placement, desired,
                settings.otherHoleAvoidanceRadius, settings.obstacleRadius))
                Placement = CreateLayout(desired);
            else if (Placement.Reduced && Grid.ObservedCount > previousObserved)
            {
                var improved = CreateLayout(desired);
                Placement = HoleLayout.PreferStandard(Placement, improved);
            }
            if (!resetLayout) PreferScannedRoutes(desired);
            bool changed = Placement == null || !Placement.SameLayoutAs(previous);
            SetupMessage = Placement?.Summary ?? "바닥을 더 비추십시오";
            Round = Grid == null ? null : new HuntRound(Grid, Placement?.Holes,
                Rules(Placement?.ActualCount ?? 0), settings.CreateRoundRules(), Inputs,
                Seed + roundNumber, SetupMessage);
            FloorScanner.EvaluatePlayArea(Grid, Placement?.Holes);
            if (changed)
            {
                boardView.ClearRound();
                if (Placement?.Holes != null)
                    boardView.SetHoles(Placement.Holes, -1, settings.holeVisualDiameter * .5f);
            }
        }
        HolePlacementResult CreateLayout(int desired) => HoleLayout.CreatePlayable(Grid, desired, settings.holeEdgeMargin,
            settings.holeSpacing, settings.holeVisualDiameter * .5f, settings.otherHoleAvoidanceRadius, settings.obstacleRadius,
            LayoutSeed, settings.placementAttempts);
        float RouteCoverage(HolePlacementResult placement, out Vector2 missing) =>
            HoleLayout.PlayCoverage(Grid, placement.Holes, settings.holeVisualDiameter * .5f,
                settings.otherHoleAvoidanceRadius, settings.obstacleRadius, out missing);
        float nextRouteSearch;
        /// <summary>
        /// Routes may cross the unscanned movement halo (often furniture or walls that can never be scanned), which
        /// stalls the route percentage. While it is below the requirement, try a few other layouts on the same board
        /// and keep one whose routes stay on scanned floor (same burrow count, clearly better coverage).
        /// </summary>
        void PreferScannedRoutes(int desired)
        {
            if (Grid == null || Placement?.Holes == null || Time.unscaledTime < nextRouteSearch) return;
            float coverage = RouteCoverage(Placement, out var missing);
            if (coverage >= settings.requiredRouteCoverage) return;
            nextRouteSearch = Time.unscaledTime + 2;
            int index = Grid.Index(missing);
            Debug.Log($"[RouteCoverage] {coverage:P0} < {settings.requiredRouteCoverage:P0} · missing ({missing.x:F2}, {missing.y:F2}) " +
                $"{(index < 0 ? "outside board" : Grid[index].Observed ? "observed" : Grid[index].Walkable ? "unscanned halo" : "blocked")}");
            var best = Placement; float bestCoverage = coverage;
            for (int attempt = 0; attempt < 6 && bestCoverage < settings.requiredRouteCoverage; attempt++)
            {
                layoutShuffle++;
                var candidate = CreateLayout(desired);
                if (candidate.Holes == null || candidate.ActualCount < best.ActualCount) continue;
                float c = RouteCoverage(candidate, out _);
                if (c > bestCoverage + .02f) { best = candidate; bestCoverage = c; }
            }
            if (best == Placement) return;
            Debug.Log($"[RouteCoverage] layout switched {coverage:P0} → {bestCoverage:P0}");
            Placement = best;
        }
        public bool ConfirmShownBoard(FloorGrid grid, HolePlacementResult placement, HuntRound round)
        {
            if (Desktop || !arInput.Tracking || FloorScanner.Frozen || grid == null
                || placement?.Holes == null || round == null || !round.CanStart) return false;
            FloorScanner.EvaluatePlayArea(grid, placement.Holes);
            if (FloorScanner.PlayCoverage < settings.requiredRouteCoverage || grid.ObservedArea + .0001f < settings.minimumArea) return false;
            bool changed = !placement.SameLayoutAs(Placement);
            Grid = grid; Placement = placement; Round = round;
            boardView.SetGrid(grid); Lighting.SetGrid(grid);
            if (changed)
            {
                boardView.ClearRound();
                boardView.SetHoles(placement.Holes, -1, settings.holeVisualDiameter * .5f);
            }
            FloorScanner.FreezeSnapshot(grid);
            RebuildLayers(grid, placement, LayoutSeed);
            return true;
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
            Sensors.FreezeGame = true; Inputs.Clear();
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
