using MoleHunt.Shared;
using System.Collections.Generic;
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
        public Transform moleVisual;
        public BurrowCharacterMotion moleMotion;
        public float moleHiddenHeight = -0.45f;
        public float moleSurfaceHeight = 0.32f;
        public Material obstacleMaterial;
        public bool randomizeEachSession = true;
        public float trapReach = 4;
        public float trapLifetime = 12;
        public int seed = 25;
        public MoleSimulation Simulation { get; private set; }
        public BurrowNavigation Navigation { get; private set; }
        public int SessionSeed { get; private set; }
        readonly Dictionary<int, GameObject> obstacleObjects = new Dictionary<int, GameObject>();
        LineRenderer routeLine;
        DesktopExplorer explorer;
        int selected = -1;
        bool reveal;
        int lastCaptures;
        string message = "Listen, predict the next hole, then set a trap.";
        float messageUntil = 8;
        float elapsed;

        void Start()
        {
            explorer = playerCamera.GetComponent<DesktopExplorer>();
            beacon.listener = playerCamera.transform;
            Navigation = new BurrowNavigation();
            routeLine = new GameObject("Debug planned route").AddComponent<LineRenderer>();
            routeLine.transform.SetParent(transform, false);
            routeLine.sharedMaterial = debugMarker.GetComponent<Renderer>().sharedMaterial;
            routeLine.startWidth = routeLine.endWidth = 0.035f;
            routeLine.useWorldSpace = true;
            Restart(randomizeEachSession ? System.Guid.NewGuid().GetHashCode() : seed);
        }

        public void Restart(int layoutSeed)
        {
            SessionSeed = layoutSeed;
            Navigation.Clear();
            foreach (var obstacle in obstacleObjects.Values) Destroy(obstacle);
            obstacleObjects.Clear();
            var layout = BurrowNavigation.RandomHoles(holes.Length, layoutSeed);
            var positions = new Vector3[holes.Length];
            for (int i = 0; i < holes.Length; i++)
            {
                holes[i].position = layout[i];
                positions[i] = layout[i] + Vector3.down * 0.12f;
            }
            Simulation = new MoleSimulation(positions, layoutSeed, navigation: Navigation);
            lastCaptures = 0; elapsed = 0;
            if (moleVisual) moleVisual.gameObject.SetActive(false);
            if (moleMotion) moleMotion.ResetMotion();
            Notify("New random burrows. Listen for the hidden mole.");
        }

        public bool ToggleObstacle(Vector3 groundPoint)
        {
            int cell = BurrowNavigation.Cell(groundPoint);
            if (cell < 0) return false;
            if (obstacleObjects.TryGetValue(cell, out var existing))
            {
                Destroy(existing); obstacleObjects.Remove(cell); Navigation.SetObstacle(cell, false);
                Notify("Obstacle removed. Routes will be recalculated."); return true;
            }
            Vector3 p = BurrowNavigation.Point(cell);
            foreach (var hole in holes)
                if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(hole.position.x, hole.position.z)) < 1.1f)
                { Notify("Keep obstacles clear of burrow openings."); return false; }
            if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(Simulation.Position.x, Simulation.Position.z)) < 1.1f)
            { Notify("Cannot place an obstacle directly over the moving mole."); return false; }
            foreach (int occupied in obstacleObjects.Keys)
                if ((BurrowNavigation.Point(occupied) - p).sqrMagnitude < 0.99f)
                { Notify("Leave space between obstacles."); return false; }
            var obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obstacle.name = "Movable route obstacle " + cell;
            obstacle.transform.SetParent(transform, false);
            obstacle.transform.position = p + Vector3.up * 0.3f;
            obstacle.transform.localScale = new Vector3(0.8f, 0.6f, 0.8f);
            obstacle.GetComponent<Renderer>().sharedMaterial = obstacleMaterial;
            obstacleObjects.Add(cell, obstacle); Navigation.SetObstacle(cell, true);
            Notify("Obstacle placed. Blocking its route sends the mole to a different burrow.");
            return true;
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
                    Restart(randomizeEachSession ? System.Guid.NewGuid().GetHashCode() : seed);
                }
                if (explorer.Captured && keyboard.oKey.wasPressedThisFrame)
                {
                    var ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f));
                    if (Physics.Raycast(ray, out var obstacleHit, 7) && obstacleObjects.ContainsValue(obstacleHit.collider.gameObject))
                        ToggleObstacle(obstacleHit.collider.transform.position);
                    else if (new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float distance) && distance <= 7)
                        ToggleObstacle(ray.GetPoint(distance));
                    else Notify("Aim at the ground within 7 m to place an obstacle.");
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
            if (moleVisual)
            {
                float emergence = Simulation.Emergence;
                moleVisual.gameObject.SetActive(emergence > 0.001f);
                moleVisual.position = holes[Simulation.CurrentHole].position + Vector3.up * Mathf.Lerp(moleHiddenHeight, moleSurfaceHeight, emergence);
                moleVisual.localScale = new Vector3(1 + 0.08f * emergence, 1 - 0.05f * emergence, 1 + 0.08f * emergence);
                if (moleMotion) moleMotion.SetState(playerCamera.transform, Simulation.SurfaceProgress);
            }
            routeLine.enabled = reveal && Simulation.Moving;
            int remaining = Simulation.Path.Count - Simulation.Waypoint;
            routeLine.positionCount = remaining + 1;
            routeLine.SetPosition(0, new Vector3(Simulation.Position.x, 0.09f, Simulation.Position.z));
            for (int i = 0; i < remaining; i++)
            {
                Vector3 p = Simulation.Path[Simulation.Waypoint + i]; p.y = 0.09f;
                routeLine.SetPosition(i + 1, p);
            }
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
            DemoGui.Label(new Rect(34, height - 99, width - 65, 28), "WASD move | Mouse look | E trap | O obstacle +/- | Esc cursor | R randomize | H debug", 17);
            DemoGui.Label(new Rect(34, height - 62, width - 65, 35), explorer.Captured
                ? (Time.time < messageUntil ? message : Simulation.Blocked ? "No reachable burrow. Remove an obstacle to reopen the route." : "Listen and predict a burrow. Aim at the ground and press O to change the route.")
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
                DemoGui.Panel(new Rect(width - 340, 18, 322, 225));
                DemoGui.Label(new Rect(width - 325, 28, 295, 210), $"DEBUG / not a blind trial\nNext hole: {Simulation.Destination + 1}\nReachable: {Simulation.ReachableHoles} / {holes.Length - 1}\nObstacles: {Navigation.ObstacleCount} / Blocked: {Simulation.Blocked}\nBearing: {beacon.Angle:0} deg / {beacon.Distance:0.0} m\nSeed: {SessionSeed}\nHRTF: {beacon.HrtfActive}", 16);
            }
            DemoGui.End();
        }
    }
}
