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
            // Stage 4 uses an explicitly synthetic board anchored on a detected plane.
            // Observed-area production scanning remains stage 8.
            Grid = DesktopFloorProvider.Create(settings);
            if (Desktop) desktopInput.Initialize(settings, Frame);
            boardView.Initialize(Grid, settings.debugInitiallyVisible);
            audioOutput.Initialize(settings);
            Sensors = gameObject.AddComponent<PhoneImpactInput>();
            Sensors.Initialize(this);
            Torch = gameObject.AddComponent<PrototypeTorchOutput>();
            Torch.Initialize(settings, Desktop ? null : arInput.playerCamera.GetComponent<UnityEngine.XR.ARFoundation.ARCameraManager>());
            Depth = gameObject.AddComponent<PhoneDepthInput>();
            Depth.Initialize(this);
            Haptics = gameObject.AddComponent<PrototypeHapticOutput>();
            Haptics.Initialize(settings);
            if (!Desktop) boardView.SetCameraBackground(true);
            if (!Desktop)
            {
                Screen.orientation = ScreenOrientation.LandscapeLeft;
                hud.enabled = false;
                gameObject.AddComponent<PhoneTestHud>().app = this;
            }
            Restart();
        }

        public void Restart()
        {
            if (Torch) Torch.Stop("새 판 준비");
            if (Depth) Depth.NewRound();
            if (Haptics) Haptics.Stop("새 판 준비");
            Inputs.Clear(); lastInputCount = 0; LastInputLabel = "아직 수신한 입력이 없습니다.";
            Round = null;
            boardView.ClearRound(); audioOutput.Silence();
            if (!Desktop && !arInput.BoardPlaced) { SetupMessage = "바닥을 비추고 테스트판 배치를 누르세요"; return; }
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
            if ((!Desktop && !arInput.Tracking) || Round == null || !Round.Start()) return false;
            boardView.SetHoles(Simulation.Navigation.Holes, Simulation.TrapHole, settings.otherHoleAvoidanceRadius);
            return true;
        }

        void Update()
        {
            if (Desktop)
            {
                desktopInput.Poll(Frame, Inputs, hud.PointerOverPanel);
                if (Round != null) Round.Player = desktopInput.Pose;
                if (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame) ToggleDebug();
                if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) Restart();
                if (Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame) StartRound();
            }
            else
            {
                arInput.Poll();
                boardRoot.gameObject.SetActive(arInput.Tracking);
                if (arInput.BoardPlaced && Round == null) Restart();
                if (Round != null) Round.Player = arInput.Pose;
            }
            Sensors.Poll();
            bool torchTracking = Desktop || UnityEngine.XR.ARFoundation.ARSession.state == UnityEngine.XR.ARFoundation.ARSessionState.SessionTracking;
            if (Round == null) { Torch.Present(null, torchTracking); Haptics.Present(null, Grid, false, true, Time.realtimeSinceStartupAsDouble); Inputs.Clear(); return; }
            // Do not deliver stale sensor events after a tracking pause.
            if (!Desktop && !arInput.Tracking) Inputs.Clear();
            else if (Desktop || !Sensors.FreezeGame || Round.Phase == RoundPhase.Confirming) Round.Tick(Time.deltaTime);
            else Inputs.Clear();
            Torch.Present(Round, torchTracking);
            Haptics.Present(Round, Grid, Ready, !Desktop && Sensors.FreezeGame, Time.realtimeSinceStartupAsDouble);
            if (Simulation == null) return;
            if (Round.InputCount != lastInputCount)
            {
                lastInputCount = Round.InputCount;
                var input = Round.LastInput;
                string name = input.Kind == PrototypeInputKind.Stomp ? "발 구르기" :
                    input.Kind == PrototypeInputKind.ObstacleRequested ? "장애물 등록 요청" : "빛 사용 요청";
                LastInputLabel = $"{name} 수신 · ({input.GroundPosition.x:F2}, {input.GroundPosition.y:F2})m · {input.Source}";
                boardView.ShowRequest(input.GroundPosition);
            }
            audioOutput.Present(Frame, Simulation.Motion.Position, Round.Audible && (Desktop || !Sensors.FreezeGame), Ready);
            audioOutput.PresentCues(Round);
            boardView.Present(Simulation, Ready, settings.obstacleRadius, Round.SurfaceAmount,
                Round.Phase == RoundPhase.Confirming, Round.Phase == RoundPhase.Playing);
        }

        public void ToggleDebug() => boardView.SetDebug(!boardView.DebugVisible);
        public void TestHaptics(FloorMaterial material)
        {
            Sensors.FreezeGame = true; Inputs.Clear();
            audioOutput.Source.Stop();
            Haptics.Test(material);
        }
        public void SubmitButton(PrototypeInputKind kind)
        {
            if (!Ready) return;
            if (!Desktop) { arInput.Submit(kind, Inputs); return; }
            var pose = desktopInput.Pose;
            Inputs.Submit(new PrototypeInput(kind, PrototypeInputSource.Desktop, pose.Ground, pose, Time.realtimeSinceStartupAsDouble));
        }
    }
}
