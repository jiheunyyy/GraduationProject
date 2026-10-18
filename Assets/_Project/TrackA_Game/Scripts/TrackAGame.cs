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
        public BurrowSoilMotion[] holeSoil;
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
        float elapsed;
        int displayedTrapHole = -1;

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
            displayedTrapHole = -1;
            if (moleVisual) moleVisual.gameObject.SetActive(false);
            if (moleMotion) moleMotion.ResetMotion();
            if (holeSoil != null)
                foreach (var soil in holeSoil) if (soil) soil.ResetSoil();
            Notify("굴을 새로 배치했습니다. 숨어 있는 두더지의 소리를 들어보세요.");
        }

        public bool ToggleObstacle(Vector3 groundPoint)
        {
            int cell = BurrowNavigation.Cell(groundPoint);
            if (cell < 0) return false;
            if (obstacleObjects.TryGetValue(cell, out var existing))
            {
                Destroy(existing); obstacleObjects.Remove(cell); Navigation.SetObstacle(cell, false);
                Notify("장애물을 제거했습니다. 이동 경로를 다시 확인합니다."); return true;
            }
            Vector3 p = BurrowNavigation.Point(cell);
            foreach (var hole in holes)
                if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(hole.position.x, hole.position.z)) < 1.1f)
                { Notify("굴 입구에서 떨어진 곳에 장애물을 설치하세요."); return false; }
            if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(Simulation.Position.x, Simulation.Position.z)) < 1.1f)
            { Notify("이동 중인 두더지 바로 위에는 장애물을 설치할 수 없습니다."); return false; }
            foreach (int occupied in obstacleObjects.Keys)
                if ((BurrowNavigation.Point(occupied) - p).sqrMagnitude < 0.99f)
                { Notify("장애물 사이에 간격을 두세요."); return false; }
            var obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obstacle.name = "Movable route obstacle " + cell;
            obstacle.transform.SetParent(transform, false);
            obstacle.transform.position = p + Vector3.up * 0.3f;
            obstacle.transform.localScale = new Vector3(0.8f, 0.6f, 0.8f);
            obstacle.GetComponent<Renderer>().sharedMaterial = obstacleMaterial;
            obstacleObjects.Add(cell, obstacle); Navigation.SetObstacle(cell, true);
            Notify("장애물을 설치했습니다. 경로가 막히면 두더지가 다른 굴로 향합니다.");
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
                if (keyboard.qKey.wasPressedThisFrame) reveal = !reveal;
                if (keyboard.rKey.wasPressedThisFrame)
                {
                    Restart(randomizeEachSession ? System.Guid.NewGuid().GetHashCode() : seed);
                }
                if (explorer.Captured && keyboard.spaceKey.wasPressedThisFrame)
                {
                    var ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f));
                    if (Physics.Raycast(ray, out var obstacleHit, 7) && obstacleObjects.ContainsValue(obstacleHit.collider.gameObject))
                        ToggleObstacle(obstacleHit.collider.transform.position);
                    else if (new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float distance) && distance <= 7)
                        ToggleObstacle(ray.GetPoint(distance));
                    else Notify("7m 이내의 바닥을 조준한 뒤 스페이스바를 누르세요.");
                }
                if (explorer.Captured && !explorer.CapturedThisFrame &&
                    (Mouse.current?.leftButton.wasPressedThisFrame ?? false))
                {
                    if (selected >= 0) { Simulation.PlaceTrap(selected, trapLifetime); Notify($"{selected + 1}번 굴에 덫을 설치했습니다. 두더지가 도착하면 포획합니다."); }
                    else Notify("4m 이내의 굴을 조준한 뒤 좌클릭하세요.");
                }
            }
            if (Simulation.Captures > lastCaptures)
            {
                lastCaptures = Simulation.Captures;
                Notify(lastCaptures >= 3 ? "3회 포획 성공! 계속 탐색하거나 R로 굴을 다시 섞으세요." : "포획 성공! 잠시 후 다음 탐색이 시작됩니다.");
            }
            trapMarker.gameObject.SetActive(Simulation.TrapHole >= 0);
            if (Simulation.TrapHole >= 0) trapMarker.position = holes[Simulation.TrapHole].position + Vector3.up * 0.16f;
            if (Simulation.TrapHole != displayedTrapHole)
            {
                displayedTrapHole = Simulation.TrapHole;
                if (displayedTrapHole >= 0) PositionTrapClearOfHoles();
            }
            debugMarker.gameObject.SetActive(reveal);
            debugMarker.position = Simulation.Position + Vector3.up * 0.35f;
            if (moleVisual)
            {
                float emergence = Simulation.Emergence;
                moleVisual.gameObject.SetActive(emergence > 0.001f);
                moleVisual.position = holes[Simulation.CurrentHole].position + Vector3.up * Mathf.Lerp(moleHiddenHeight, moleSurfaceHeight, emergence);
                moleVisual.localScale = moleMotion
                    ? new Vector3(1 + 0.08f * emergence, 1 - 0.05f * emergence, 1 + 0.08f * emergence)
                    : Vector3.one;
                if (moleMotion) moleMotion.SetState(playerCamera.transform, Simulation.SurfaceProgress);
            }
            routeLine.enabled = reveal && Simulation.Moving;
            if (holeSoil != null)
                for (int i = 0; i < holeSoil.Length; i++)
                    if (holeSoil[i]) holeSoil[i].Present(i == Simulation.CurrentHole ? Simulation.Emergence : 0,
                        i == Simulation.CurrentHole ? Simulation.SurfaceProgress : 0);
            int remaining = Simulation.Path.Count - Simulation.Waypoint;
            routeLine.positionCount = remaining + 1;
            routeLine.SetPosition(0, new Vector3(Simulation.Position.x, 0.09f, Simulation.Position.z));
            for (int i = 0; i < remaining; i++)
            {
                Vector3 p = Simulation.Path[Simulation.Waypoint + i]; p.y = 0.09f;
                routeLine.SetPosition(i + 1, p);
            }
        }

        void Notify(string text) { Debug.Log(text); }

        void PositionTrapClearOfHoles()
        {
            var renderer = trapMarker.GetComponentInChildren<Renderer>();
            if (!renderer) return;
            float bestClearance = float.NegativeInfinity, bestAngle = 0;
            // Prefer behind the hole, then try nearby directions if another burrow occupies that space.
            for (int step = 0; step < 16; step++)
            {
                float angle = step == 0 ? 0 : ((step + 1) / 2) * 22.5f * (step % 2 == 1 ? 1 : -1);
                trapMarker.rotation = Quaternion.Euler(0, angle, 0);
                Bounds bounds = renderer.bounds;
                float clearance = float.PositiveInfinity;
                foreach (var hole in holes)
                {
                    // The selected burrow belongs beneath the raised box.
                    if (Vector3.Distance(hole.position + Vector3.up * .16f, trapMarker.position) < .01f) continue;
                    float dx = Mathf.Max(bounds.min.x - hole.position.x, 0, hole.position.x - bounds.max.x);
                    float dz = Mathf.Max(bounds.min.z - hole.position.z, 0, hole.position.z - bounds.max.z);
                    clearance = Mathf.Min(clearance, Mathf.Sqrt(dx * dx + dz * dz) - .375f);
                }
                if (clearance > bestClearance) { bestClearance = clearance; bestAngle = angle; }
                if (clearance >= .025f) break;
            }
            trapMarker.rotation = Quaternion.Euler(0, bestAngle, 0);
        }

        void OnGUI()
        {
            if (Simulation == null) return;
            float scale = DemoGui.Begin(960, 600);
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            DemoGui.Panel(new Rect(18, 18, 530, 136));
            DemoGui.Label(new Rect(34, 27, 500, 35), "트랙 A / 두더지 탐색", 25, new Color(0.36f, 0.94f, 0.8f));
            DemoGui.Label(new Rect(34, 68, 500, 28), $"포획  {Simulation.Captures} / 3     시간  {elapsed:0}초", 21);
            string trap = Simulation.TrapHole < 0 ? "덫 설치 가능" : $"덫: {Simulation.TrapHole + 1}번 굴 / 남은 시간 {Simulation.TrapRemaining:0.0}초";
            DemoGui.Label(new Rect(34, 108, 500, 30), trap);
            DemoGui.Panel(new Rect(18, height - 62, width - 36, 44));
            DemoGui.Label(new Rect(34, height - 55, width - 65, 28), "WASD 이동 | 좌클릭 덫 | 스페이스 장애물 설치·제거 | R 섞기 | Q 디버그 | Esc 종료", 17);
            DemoGui.Label(new Rect(width / 2 - 9, height / 2 - 18, 30, 35), "+", 26, selected >= 0 ? Color.cyan : Color.white);
            if (selected >= 0) DemoGui.Label(new Rect(width / 2 - 125, height / 2 + 28, 300, 32), $"{selected + 1}번 굴   [좌클릭] 덫 설치", 19);
            for (int i = 0; i < holes.Length; i++)
            {
                var point = playerCamera.WorldToScreenPoint(holes[i].position + Vector3.up * 0.2f);
                if (point.z > 0) DemoGui.Label(new Rect(point.x / scale - 10, (Screen.height - point.y) / scale - 18, 55, 30), (i + 1).ToString(), 22);
            }
            if (reveal)
            {
                DemoGui.Panel(new Rect(width - 340, 18, 322, 225));
                DemoGui.Label(new Rect(width - 325, 28, 295, 210), $"디버그 / 위치 정보 표시 중\n다음 굴: {Simulation.Destination + 1}\n이동 가능한 굴: {Simulation.ReachableHoles}\n장애물: {Navigation.ObstacleCount} / 정지: {DemoGui.OnOff(Simulation.Blocked)}\n방향: {beacon.Angle:0}도 / 거리: {beacon.Distance:0.0}m\n배치 시드: {SessionSeed}\nHRTF: {DemoGui.OnOff(beacon.HrtfActive)}", 16);
            }
            DemoGui.End();
        }
    }
}
