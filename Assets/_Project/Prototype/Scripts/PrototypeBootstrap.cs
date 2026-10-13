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
        public FoundationSimulation Simulation { get; private set; }
        public FloorGrid Grid { get; private set; }
        public bool Desktop { get; private set; }
        public bool Ready => Desktop || arInput.Tracking;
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
            Vector2 half = settings.desktopFloorSize * .5f - Vector2.one * settings.previewInset;
            half = Vector2.Max(half, Vector2.one * settings.cellSize * .5f);
            Simulation = new FoundationSimulation(Inputs, half);
            if (Desktop) desktopInput.Initialize(settings, Frame);
            boardView.Initialize(Grid, settings.debugInitiallyVisible);
            audioOutput.Initialize(settings);
        }

        void Update()
        {
            if (Desktop)
            {
                desktopInput.Poll(Frame, Inputs, hud.PointerOverPanel);
                Simulation.Player = desktopInput.Pose;
                if (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame) ToggleDebug();
            }
            else
            {
                arInput.Poll();
                Simulation.Player = arInput.Pose;
            }
            // Tracking pause here is limited to the integration probe. Final game policy is a later decision.
            Simulation.Tick(Ready ? Time.deltaTime : 0, settings.normalSpeed);
            if (Simulation.InputCount != lastInputCount)
            {
                lastInputCount = Simulation.InputCount;
                var input = Simulation.LastInput;
                string name = input.Kind == PrototypeInputKind.Stomp ? "발 구르기" :
                    input.Kind == PrototypeInputKind.ObstacleRequested ? "장애물 등록 요청" : "빛 사용 요청";
                LastInputLabel = $"{name} 수신 · ({input.GroundPosition.x:F2}, {input.GroundPosition.y:F2})m · {input.Source}";
                boardView.ShowRequest(input.GroundPosition);
            }
            audioOutput.Present(Frame, Simulation.Motion.Position, Simulation.Motion.Moving, Ready);
            boardView.Present(Simulation.Motion, Ready);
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
