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
        public BoardFrame Frame => new BoardFrame(boardRoot.position, boardRoot.eulerAngles.y);
        public string LastInputLabel { get; private set; } = "아직 수신한 입력이 없습니다.";
        public PhoneImpactInput Sensors { get; private set; }
        public PrototypeTorchOutput Torch { get; private set; }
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

        void Awake()
        {
            settings.ValidateFoundation();
            // Platform selects adapters only; both use the same Core assembly.
            Desktop = Application.isEditor || Application.platform != RuntimePlatform.Android;
            desktopRig.SetActive(Desktop);
            arRig.SetActive(!Desktop);
            arSession.SetActive(!Desktop);
            Inputs = new PrototypeInputQueue();
            Grid = Desktop ? DesktopFloorProvider.Create(settings) : null;
            if (Desktop && settings.desktopMaterialZones) Grid = Grid.WithVirtualMaterials();
            if (Desktop) desktopInput.Initialize(settings, Frame);
            boardView.Initialize(Grid, settings.debugInitiallyVisible, settings.moleVisualDiameter);
            audioOutput.Initialize(settings);
            Sensors = gameObject.AddComponent<PhoneImpactInput>();
            Sensors.Initialize(this);
            Torch = gameObject.AddComponent<PrototypeTorchOutput>();
            Torch.Initialize(settings, Desktop ? null : arInput.playerCamera.GetComponent<UnityEngine.XR.ARFoundation.ARCameraManager>());
            Depth = gameObject.AddComponent<PhoneDepthInput>();
            Depth.Initialize(this);
            Haptics = gameObject.AddComponent<PrototypeHapticOutput>();
            Haptics.Initialize(settings);
            FloorScanner = gameObject.AddComponent<ArFloorScanner>();
            FloorScanner.Initialize(this);
            MaterialTrial = gameObject.AddComponent<VirtualMaterialTrial>();
            MaterialTrial.Initialize(this);
            if (!Desktop) boardView.SetCameraBackground(true);
            if (!Desktop)
            {
                Screen.orientation = ScreenOrientation.LandscapeLeft;
                hud.enabled = false;
                var phoneHud = gameObject.AddComponent<PhoneTestHud>(); phoneHud.app = this; phoneHud.scanTab = true; phoneHud.enabled = false;
            }
            Opening = !settings.skipOpening;
            FlowHud = gameObject.AddComponent<PrototypeFlowHud>(); FlowHud.app = this;
            Restart();
            UpdateHudVisibility();
        }

        void Start() { if (!Opening) BeginScanning(); }
        public void BeginScanning()
        {
            Opening = false; Inputs.Clear(); Sensors.FreezeGame = false;
            if (!Desktop && !Sensors.Running) Sensors.StartSensors();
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
            if (MaterialTrial) MaterialTrial.Stop();
            if (Torch) Torch.Stop("새 판 준비");
            if (Depth) Depth.NewRound();
            if (Haptics) Haptics.Stop("새 판 준비");
            Inputs.Clear(); lastInputCount = 0; LastInputLabel = "아직 수신한 입력이 없습니다.";
            Round = null;
            boardView.ClearRound(); audioOutput.Silence();
            if (!Desktop && (!arInput.BoardPlaced || Grid == null)) { SetupMessage = "바닥 기준점 배치 후 실제 바닥을 스캔하세요"; return; }
            int count = settings.HoleCountForArea(Grid.ObservedArea);
            var holes = HoleLayout.TryCreate(Grid, count, settings.holeEdgeMargin, settings.holeSpacing,
                settings.otherHoleAvoidanceRadius, settings.obstacleRadius, settings.behaviourSeed + roundNumber, settings.placementAttempts);
            SetupMessage = count == 0 ? $"최소 {settings.minimumArea:F1}㎡가 필요합니다. 바닥을 더 넓게 스캔해주세요" :
                holes == null ? "굴 간격·가장자리·연결 조건을 만족하지 못했습니다. 바닥을 더 넓게 스캔해주세요" :
                $"바닥 {Grid.ObservedArea:F2}㎡ · 굴 {count}개 · 시작할 수 있습니다";
            Round = new HuntRound(Grid, holes, settings.CreateHuntRules(count), settings.CreateRoundRules(), Inputs,
                settings.behaviourSeed + roundNumber, SetupMessage);
            roundNumber++;
        }

        public bool StartRound()
        {
            if (Opening || (!Desktop && !arInput.Tracking) || Round == null || !Round.Start()) return false;
            if (!DiagnosticsOpen) Sensors.FreezeGame = false;
            if (!Desktop) FloorScanner.Freeze();
            UpdateHudVisibility();
            boardView.SetHoles(Simulation.Navigation.Holes, Simulation.TrapHole, settings.holeVisualDiameter * .5f);
            return true;
        }

        void Update()
        {
            UpdateHudVisibility();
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
                boardRoot.gameObject.SetActive(arInput.Tracking);

                if (Round != null) Round.Player = arInput.Pose;
            }
            Sensors.Poll();
            bool torchTracking = Desktop || UnityEngine.XR.ARFoundation.ARSession.state == UnityEngine.XR.ARFoundation.ARSessionState.SessionTracking;
            if (Round == null) { Torch.Present(null, torchTracking); Haptics.Present(null, Grid, false, true, Time.realtimeSinceStartupAsDouble); Inputs.Clear(); return; }
            // Do not deliver stale sensor events after a tracking pause.
            if (!Desktop && !arInput.Tracking) Inputs.Clear();
            else if (!MaterialTrial.Running && !Sensors.FreezeGame) Round.Tick(Time.deltaTime);
            else Inputs.Clear();
            Torch.Present(Round, torchTracking);
            Haptics.Present(Round, Grid, Ready, MaterialTrial.Running || Sensors.FreezeGame, Time.realtimeSinceStartupAsDouble);
            if (Simulation == null) return;
            if (Round.InputCount != lastInputCount)
            {
                lastInputCount = Round.InputCount;
                var input = Round.LastInput;
                string name = input.Kind == PrototypeInputKind.Stomp ? "발 구르기" :
                    input.Kind == PrototypeInputKind.ObstacleRequested ? "장애물 등록 요청" : "빛 사용 요청";
                LastInputLabel = $"{name} 수신 · ({input.GroundPosition.x:F2}, {input.GroundPosition.y:F2})m · {input.Source}";
                if (input.Kind != PrototypeInputKind.ObstacleRequested) boardView.ShowRequest(input.GroundPosition);
            }
            audioOutput.Present(Frame, Simulation.Motion.Position, Round.Audible && !MaterialTrial.Running && !Sensors.FreezeGame, Ready, Grid.MaterialAt(Simulation.Motion.Position));
            audioOutput.PresentCues(Round);
            boardView.Present(Simulation, Ready, settings.obstacleRadius, Round.SurfaceAmount,
                Round.Phase == RoundPhase.Confirming, Round.Phase == RoundPhase.Playing);
            boardView.ShowStompRange(Round.Player.Ground, settings.stompRange, Ready && Round.Phase == RoundPhase.Playing);
        }

        public void PrepareScannedBoard()
        {
            if (Desktop || !arInput.Tracking || FloorScanner.Frozen) return;
            Grid = FloorScanner.Snapshot();
            if (Grid != null && settings.virtualMaterialZones) Grid = Grid.WithVirtualMaterials();
            boardView.SetGrid(Grid);
            Restart();
        }
        public void NewScan()
        {
            if (Desktop) return;
            Grid = null; boardView.SetGrid(null); FloorScanner.ResetScan(); Restart();
        }
        public void ToggleDebug() => boardView.SetDebug(!boardView.DebugVisible);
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
