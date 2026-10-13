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
        public HuntSimulation Simulation { get; private set; }
        public FloorGrid Grid { get; private set; }
        public bool Desktop { get; private set; }
        public bool Ready => Simulation != null && (Desktop || arInput.Tracking);
        public string SetupMessage { get; private set; }
        public BoardFrame Frame => new BoardFrame(boardRoot.position, boardRoot.eulerAngles.y);
        public string LastInputLabel { get; private set; } = "아직 수신한 입력이 없습니다.";
        int lastInputCount;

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
            if (Desktop) desktopInput.Initialize(settings, Frame);
            boardView.Initialize(Grid, settings.debugInitiallyVisible);
            audioOutput.Initialize(settings);
            Restart();
        }

        public void Restart()
        {
            Inputs.Clear(); lastInputCount = 0; LastInputLabel = "아직 수신한 입력이 없습니다.";
            Simulation = null;
            if (Grid == null) { SetupMessage = "AR 관측 격자: 8단계 연결 예정 · 행동 시험은 PC에서 실행"; return; }
            int count = settings.HoleCountForArea(Grid.ObservedArea);
            var holes = HoleLayout.TryCreate(Grid, count, settings.holeEdgeMargin, settings.holeSpacing,
                settings.otherHoleAvoidanceRadius, settings.obstacleRadius, settings.behaviourSeed, settings.placementAttempts);
            if (holes == null) { SetupMessage = "굴 배치 불가: 바닥을 더 넓게 설정하세요."; return; }
            var navigation = new HuntNavigation(Grid, holes, settings.otherHoleAvoidanceRadius, settings.obstacleRadius);
            Simulation = new HuntSimulation(navigation, settings.CreateHuntRules(count), Inputs, 0, settings.behaviourSeed);
            SetupMessage = "2단계 행동 시험 · 굴 도착 후 R로 다시 시험";
            boardView.SetHoles(holes, Simulation.TrapHole, settings.otherHoleAvoidanceRadius);
        }

        void Update()
        {
            if (Desktop)
            {
                desktopInput.Poll(Frame, Inputs, hud.PointerOverPanel);
                if (Simulation != null) Simulation.Player = desktopInput.Pose;
                if (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame) ToggleDebug();
                if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) Restart();
            }
            else
            {
                arInput.Poll();
                if (Simulation != null) Simulation.Player = arInput.Pose;
            }
            if (Simulation == null) { Inputs.Clear(); return; }
            // Do not deliver stale sensor events after a tracking pause.
            if (!Ready) Inputs.Clear();
            else Simulation.Tick(Time.deltaTime);
            if (Simulation.InputCount != lastInputCount)
            {
                lastInputCount = Simulation.InputCount;
                var input = Simulation.LastInput;
                string name = input.Kind == PrototypeInputKind.Stomp ? "발 구르기" :
                    input.Kind == PrototypeInputKind.ObstacleRequested ? "장애물 등록 요청" : "빛 사용 요청";
                LastInputLabel = $"{name} 수신 · ({input.GroundPosition.x:F2}, {input.GroundPosition.y:F2})m · {input.Source}";
                boardView.ShowRequest(input.GroundPosition);
            }
            audioOutput.Present(Frame, Simulation.Motion.Position, Simulation.Moving, Ready);
            boardView.Present(Simulation, Ready, settings.obstacleRadius);
        }

        public void ToggleDebug() => boardView.SetDebug(!boardView.DebugVisible);
        public void SubmitButton(PrototypeInputKind kind)
        {
            if (!Ready) return;
            if (!Desktop) { arInput.Submit(kind, Inputs); return; }
            var pose = desktopInput.Pose;
            Inputs.Submit(new PrototypeInput(kind, PrototypeInputSource.Desktop, pose.Ground, pose, Time.realtimeSinceStartupAsDouble));
        }
    }
}
