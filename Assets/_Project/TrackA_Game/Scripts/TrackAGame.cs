using MoleHunt.Shared;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MoleHunt.TrackA
{
    public sealed class TrackAGame : MonoBehaviour
    {
        public Camera playerCamera;
        public Transform[] holes;
        public DirectionalBeacon beacon;
        public Transform trapMarker;
        public Transform debugMarker;
        public float trapReach = 4;
        public float trapLifetime = 12;
        public int seed = 25;
        public MoleSimulation Simulation { get; private set; }
        DesktopExplorer explorer;
        int selected = -1;
        bool reveal;
        int lastCaptures;
        string message = "Listen, predict the next hole, then set a trap.";
        float messageUntil = 8;
        float elapsed;

        void Start()
        {
            var positions = new Vector3[holes.Length];
            for (int i = 0; i < holes.Length; i++) positions[i] = holes[i].position + Vector3.down * 0.12f;
            Simulation = new MoleSimulation(positions, seed);
            explorer = playerCamera.GetComponent<DesktopExplorer>();
            beacon.listener = playerCamera.transform;
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            Simulation.Tick(Time.deltaTime);
            beacon.transform.position = Simulation.Position;
            selected = -1;
            if (Physics.Raycast(playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f)), out var hit, trapReach))
            {
                var hole = hit.collider.GetComponent<HoleTarget>();
                if (hole) selected = hole.index;
            }
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.hKey.wasPressedThisFrame) reveal = !reveal;
                if (keyboard.rKey.wasPressedThisFrame)
                {
                    Simulation.Reset(); lastCaptures = 0; elapsed = 0;
                    Notify("New session. Listen for the hidden mole.");
                }
                if (explorer.Captured && !explorer.CapturedThisFrame &&
                    (keyboard.eKey.wasPressedThisFrame || (Mouse.current?.leftButton.wasPressedThisFrame ?? false)))
                {
                    if (selected >= 0) { Simulation.PlaceTrap(selected, trapLifetime); Notify($"Trap set at hole {selected + 1}. Catch on its next arrival."); }
                    else Notify("Aim at a hole within 4 m to set a trap.");
                }
            }
            if (Simulation.Captures > lastCaptures)
            {
                lastCaptures = Simulation.Captures;
                Notify(lastCaptures >= 3 ? "Three captures! Demo goal complete. Keep hunting or press R." : "Caught! The next hunt starts after a short pause.");
            }
            trapMarker.gameObject.SetActive(Simulation.TrapHole >= 0);
            if (Simulation.TrapHole >= 0) trapMarker.position = holes[Simulation.TrapHole].position + Vector3.up * 0.16f;
            debugMarker.gameObject.SetActive(reveal);
            debugMarker.position = Simulation.Position + Vector3.up * 0.35f;
        }

        void Notify(string text) { message = text; messageUntil = Time.time + 5; }

        void OnGUI()
        {
            if (Simulation == null) return;
            float scale = DemoGui.Begin(960, 600);
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            DemoGui.Panel(new Rect(18, 18, 530, 136));
            DemoGui.Label(new Rect(34, 27, 500, 35), "TRACK A  /  UNDERGROUND HUNT", 25, new Color(0.36f, 0.94f, 0.8f));
            DemoGui.Label(new Rect(34, 68, 500, 28), $"CAPTURES  {Simulation.Captures} / 3     TIME  {elapsed:0}s", 21);
            string trap = Simulation.TrapHole < 0 ? "Trap ready" : $"Trap: hole {Simulation.TrapHole + 1}  /  {Simulation.TrapRemaining:0.0}s remaining";
            DemoGui.Label(new Rect(34, 108, 500, 30), trap);
            DemoGui.Panel(new Rect(18, height - 106, width - 36, 88));
            DemoGui.Label(new Rect(34, height - 99, width - 65, 28), "WASD move  |  Mouse look  |  E / Click trap  |  Esc cursor  |  R reset  |  H debug", 17);
            DemoGui.Label(new Rect(34, height - 62, width - 65, 35), explorer.Captured
                ? (Time.time < messageUntil ? message : "Turn toward the loudest pulses. Predict an adjacent hole. One trap lasts 12 seconds.")
                : "Click the game view to start looking around. Use headphones.", 18, new Color(0.95f, 0.85f, 0.52f));
            DemoGui.Label(new Rect(width / 2 - 9, height / 2 - 18, 30, 35), "+", 26, selected >= 0 ? Color.cyan : Color.white);
            if (selected >= 0) DemoGui.Label(new Rect(width / 2 - 125, height / 2 + 28, 300, 32), $"HOLE {selected + 1}   [E] SET TRAP", 19);
            for (int i = 0; i < holes.Length; i++)
            {
                var point = playerCamera.WorldToScreenPoint(holes[i].position + Vector3.up * 0.2f);
                if (point.z > 0) DemoGui.Label(new Rect(point.x / scale - 10, (Screen.height - point.y) / scale - 18, 55, 30), (i + 1).ToString(), 22);
            }
            if (reveal)
            {
                DemoGui.Panel(new Rect(width - 340, 18, 322, 145));
                DemoGui.Label(new Rect(width - 325, 28, 295, 135), $"DEBUG / not a blind trial\nNext hole: {Simulation.Destination + 1}\nBearing: {beacon.Angle:0} deg / {beacon.Distance:0.0} m\nGain estimate: {beacon.EstimatedGain:0.00}", 18);
            }
            DemoGui.End();
        }
    }
}
