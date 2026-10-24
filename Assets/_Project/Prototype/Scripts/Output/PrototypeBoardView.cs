using System;
using System.Collections.Generic;
using MoleHunt.Prototype.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoleHunt.Prototype
{
    public sealed class PrototypeBoardView : MonoBehaviour
    {
        public Material floorMaterial;
        public Material observedMaterial;
        public Material walkableMaterial;
        public Material outsideMaterial;
        public Material signalMaterial;
        public Material requestMaterial;
        public GameObject molePrefab;
        public GameObject burrowPrefab;
        public GameObject trapPrefab;
        /// <summary>Height above the anchored floor for burrow visuals (AR depth occlusion margin).</summary>
        [System.NonSerialized] public float HoleLift;
        public float moleHiddenHeight = -.84f;
        public float moleSurfaceHeight = -.505f;
        Transform viewer;
        BurrowCharacterMotion characterMotion;
        BurrowMoleClip moleClip;
        readonly List<BurrowSoilMotion> soils = new List<BurrowSoilMotion>();
        float characterScale = 1;
        readonly List<Mesh> meshes = new List<Mesh>();
        readonly List<Material> materialColors = new List<Material>();
        GameObject gridRoot, marker, requestMarker;
        LineRenderer route;
        GameObject holesRoot, obstacleRoot, surface, stompRing;
        float stompRingRadius;
        readonly List<GameObject> holeObjects = new List<GameObject>();
        int shownObstacles, trap;
        readonly List<LineRenderer> objectOutlines = new List<LineRenderer>();
        float requestRemaining;
        bool confirming, undergroundVisible = true;
        bool cameraBackground;
        public bool DebugVisible { get; private set; }
        GameObject scanProgress;
        Mesh scanMesh;
        Material scanMaterial, scanOutsideMaterial;
        bool dotsLocked;
        int scanCells = -1;
        float nextScanVisual;

        public void ClearScanProgress()
        {
            scanCells = -1; nextScanVisual = 0;
            if (scanMesh) scanMesh.Clear();
            if (scanProgress) scanProgress.SetActive(false);
        }

        public void ShowScanProgress(ArFloorScanner scanner, bool visible)
        {
            if (scanProgress) scanProgress.SetActive(visible);
            var collected = scanner.Collected;
            if (!visible || (scanner.ObservationRevision == scanCells && scanner.AreaLocked == dotsLocked)
                || Time.unscaledTime < nextScanVisual) return;
            nextScanVisual = Time.unscaledTime + .5f;
            scanCells = scanner.ObservationRevision; dotsLocked = scanner.AreaLocked;
            if (collected == null || collected.ObservedCount == 0)
            {
                if (scanMesh) scanMesh.Clear();
                if (scanProgress) scanProgress.SetActive(false);
                return;
            }
            if (!scanProgress)
            {
                scanProgress = new GameObject("Accepted scan dots", typeof(MeshFilter), typeof(MeshRenderer));
                scanProgress.transform.SetParent(transform, false);
                scanMesh = new Mesh { name = "Accepted scan dots", indexFormat = IndexFormat.UInt32, subMeshCount = 2 };
                scanMaterial = new Material(signalMaterial) { color = Color.white };
                // Cells collected outside the locked maximum area stay visible but dim: scanned, not in play.
                scanOutsideMaterial = new Material(signalMaterial) { color = new Color(.45f, .45f, .45f) };
                scanProgress.GetComponent<MeshFilter>().sharedMesh = scanMesh;
                scanProgress.GetComponent<MeshRenderer>().sharedMaterials = new[] { scanMaterial, scanOutsideMaterial };
            }
            // Raw collected cells, not the clipped board: dots appear from the first observation,
            // before the automatic centre exists.
            var vertices = new List<Vector3>(); var inside = new List<int>(); var outside = new List<int>();
            var inPlayCells = new HashSet<Vector2Int>();
            const int sides = 10;
            float size = collected.CellSize, radius = Mathf.Min(.012f, size * .15f);
            // Raw cells plus the gap cells the board filled in (FloorGridBuilder.FillGaps), so the dots and the
            // outline show the floor the game actually uses.
            var keys = new List<Vector2Int>(collected.ObservedKeys);
            var raw = new HashSet<Vector2Int>(keys);
            var board = scanner.Snapshot();
            if (board != null)
                for (int i = 0; i < board.Count; i++)
                {
                    if (!board[i].Observed) continue;
                    var c = board.Centre(i);
                    var cell = new Vector2Int(Mathf.FloorToInt(c.x / size), Mathf.FloorToInt(c.y / size));
                    if (raw.Add(cell)) keys.Add(cell);
                }
            foreach (var key in keys)
            {
                var p = ((Vector2)key + Vector2.one * .5f) * size;
                bool inPlay = scanner.InPlay(key);
                if (inPlay) inPlayCells.Add(key);
                var triangles = inPlay ? inside : outside;
                float r = inPlay ? radius : radius * .7f;
                int first = vertices.Count;
                vertices.Add(new Vector3(p.x, .018f, p.y));
                for (int j = 0; j < sides; j++)
                {
                    float angle = j * Mathf.PI * 2 / sides;
                    vertices.Add(new Vector3(p.x + Mathf.Cos(angle) * r, .018f, p.y + Mathf.Sin(angle) * r));
                    triangles.Add(first); triangles.Add(first + 1 + (j + 1) % sides); triangles.Add(first + 1 + j);
                }
            }
            // Thin outline along the edge of the scanned play area: it grows with the scan and can
            // never grow past the locked maximum area.
            const float half = .003f, lift = .019f;
            void Edge(float x0, float z0, float x1, float z1)
            {
                float minX = Mathf.Min(x0, x1) - half, maxX = Mathf.Max(x0, x1) + half;
                float minZ = Mathf.Min(z0, z1) - half, maxZ = Mathf.Max(z0, z1) + half;
                int first = vertices.Count;
                vertices.Add(new Vector3(minX, lift, minZ)); vertices.Add(new Vector3(maxX, lift, minZ));
                vertices.Add(new Vector3(maxX, lift, maxZ)); vertices.Add(new Vector3(minX, lift, maxZ));
                inside.Add(first); inside.Add(first + 3); inside.Add(first + 2);
                inside.Add(first); inside.Add(first + 2); inside.Add(first + 1);
            }
            // Only the outer edge: unscanned gaps inside the area and tiny specks (< 10 cells) get no
            // outline, otherwise every missing cell would draw its own small square.
            var directions = new[] { Vector2Int.left, Vector2Int.right, Vector2Int.down, Vector2Int.up };
            var queue = new Queue<Vector2Int>();
            var outlined = new HashSet<Vector2Int>();
            var unvisited = new HashSet<Vector2Int>(inPlayCells);
            foreach (var start in inPlayCells)
            {
                if (!unvisited.Remove(start)) continue;
                var component = new List<Vector2Int>();
                queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    var current = queue.Dequeue(); component.Add(current);
                    foreach (var d in directions) if (unvisited.Remove(current + d)) queue.Enqueue(current + d);
                }
                if (component.Count >= 10) outlined.UnionWith(component);
            }
            if (outlined.Count > 0)
            {
                var min = new Vector2Int(int.MaxValue, int.MaxValue); var max = new Vector2Int(int.MinValue, int.MinValue);
                foreach (var key in outlined) { min = Vector2Int.Min(min, key); max = Vector2Int.Max(max, key); }
                min -= Vector2Int.one; max += Vector2Int.one;
                // Flood the empty space from the bounding frame; gaps it cannot reach are interior.
                var exterior = new HashSet<Vector2Int> { min };
                queue.Enqueue(min);
                while (queue.Count > 0)
                {
                    var current = queue.Dequeue();
                    foreach (var d in directions)
                    {
                        var next = current + d;
                        if (next.x < min.x || next.y < min.y || next.x > max.x || next.y > max.y
                            || outlined.Contains(next) || !exterior.Add(next)) continue;
                        queue.Enqueue(next);
                    }
                }
                foreach (var key in outlined)
                {
                    float x0 = key.x * size, z0 = key.y * size, x1 = x0 + size, z1 = z0 + size;
                    if (exterior.Contains(key + Vector2Int.left)) Edge(x0, z0, x0, z1);
                    if (exterior.Contains(key + Vector2Int.right)) Edge(x1, z0, x1, z1);
                    if (exterior.Contains(key + Vector2Int.down)) Edge(x0, z0, x1, z0);
                    if (exterior.Contains(key + Vector2Int.up)) Edge(x0, z1, x1, z1);
                }
            }
            scanMesh.Clear(); scanMesh.subMeshCount = 2; scanMesh.SetVertices(vertices);
            scanMesh.SetTriangles(inside, 0); scanMesh.SetTriangles(outside, 1); scanMesh.RecalculateBounds();
            scanProgress.SetActive(true);
        }

        public void Initialize(FloorGrid grid, bool debugVisible, float moleDiameter = .14f)
        {
            gridRoot = new GameObject("Debug floor cells - observed / movement only / excluded");
            gridRoot.transform.SetParent(transform, false);
            SetGrid(grid);
            if (grid != null)
            {
                var floor = new GameObject("PC observed floor");
                floor.transform.SetParent(transform, false);
                for (int i = 0; i < 6; i++)
                    CreateCellMesh("Floor " + (FloorMaterial)i, grid, 0, materialColors[i], floor.transform, 0, .002f, i);
            }
            marker = MakeMarker("Debug underground position", signalMaterial, .13f);
            surface = molePrefab ? Instantiate(molePrefab, transform, false)
                : MakeMarker("Surfaced mole - placeholder", floorMaterial, moleDiameter);
            characterMotion = surface.GetComponent<BurrowCharacterMotion>();
            if (molePrefab) moleClip = surface.AddComponent<BurrowMoleClip>();
            surface.SetActive(false);
            SetSurfaceShadow(false);
            requestMarker = MakeMarker("Input location only - not a registered obstacle", requestMaterial, .18f);
            requestMarker.SetActive(false);
            var routeObject = new GameObject("Debug smoothed A-star route");
            routeObject.transform.SetParent(transform, false);
            route = routeObject.AddComponent<LineRenderer>();
            route.sharedMaterial = signalMaterial;
            route.useWorldSpace = false;
            route.startWidth = route.endWidth = .018f;
            SetDebug(debugVisible);
        }

        public void SetGrid(FloorGrid grid)
        {
            foreach (var filter in gridRoot.GetComponentsInChildren<MeshFilter>(true))
            { meshes.Remove(filter.sharedMesh); Destroy(filter.sharedMesh); }
            foreach (Transform child in gridRoot.transform) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            if (grid == null) return;
            CreateCellMesh("Observed cells", grid, 0, observedMaterial, gridRoot.transform, .012f, .006f);
            CreateCellMesh("Movement-only cells", grid, 1, walkableMaterial, gridRoot.transform, .012f, .006f);
            CreateCellMesh("Excluded cells", grid, 2, outsideMaterial, gridRoot.transform, .012f, .006f);
            if (materialColors.Count == 0)
                for (int i = 0; i < 6; i++)
                {
                    var mat = new Material(observedMaterial) { name = "Debug material " + (FloorMaterial)i };
                    mat.color = FloorMaterials.Tint((FloorMaterial)i); materialColors.Add(mat);
                }
            for (int i = 0; i < 6; i++)
                CreateCellMesh("Material " + (FloorMaterial)i, grid, -1, materialColors[i], gridRoot.transform,
                    .016f, grid.CellSize * .22f, i);
            gridRoot.SetActive(DebugVisible);
        }

        /// <summary>
        /// One flat quad per matching cell, merged into a single mesh. category: 0 observed, 1 movement-only,
        /// 2 excluded, -1 any; materialIndex filters walkable cells by material (-1 any). Shared with the
        /// shadow receiver (FieldLighting) and, later, the biome tiles.
        /// </summary>
        public static Mesh BuildCellMesh(string name, FloorGrid grid, int category, float y, float inset, int materialIndex = -1)
        {
            var vertices = new List<Vector3>(); var indices = new List<int>();
            for (int i = 0; i < grid.Count; i++)
            {
                var cell = grid[i];
                int kind = cell.Observed ? 0 : cell.Walkable ? 1 : 2;
                if (category >= 0 && kind != category) continue;
                if (materialIndex >= 0 && (!cell.Walkable || (int)cell.Material != materialIndex)) continue;
                Vector2 p = grid.Centre(i); float half = grid.CellSize * .5f - inset;
                int n = vertices.Count;
                vertices.Add(new Vector3(p.x - half, y, p.y - half));
                vertices.Add(new Vector3(p.x - half, y, p.y + half));
                vertices.Add(new Vector3(p.x + half, y, p.y + half));
                vertices.Add(new Vector3(p.x + half, y, p.y - half));
                indices.Add(n); indices.Add(n + 1); indices.Add(n + 2);
                indices.Add(n); indices.Add(n + 2); indices.Add(n + 3);
            }
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices); mesh.SetTriangles(indices, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        void CreateCellMesh(string name, FloorGrid grid, int category, Material material, Transform parent, float y, float inset, int materialIndex = -1)
        {
            var mesh = BuildCellMesh(name, grid, category, y, inset, materialIndex);
            meshes.Add(mesh);
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        Renderer[] surfaceRenderers; bool surfaceCastsShadow = true;
        /// <summary>True while the mole model may cast a shadow (only once it is coming out of a hole).</summary>
        public bool SurfaceCastsShadow => surfaceCastsShadow;
        void SetSurfaceShadow(bool casts)
        {
            if (casts == surfaceCastsShadow && surfaceRenderers != null) return;
            surfaceCastsShadow = casts;
            surfaceRenderers = surfaceRenderers ?? surface.GetComponentsInChildren<Renderer>(true);
            foreach (var r in surfaceRenderers) if (r) r.shadowCastingMode = casts ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        GameObject MakeMarker(string name, Material material, float size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name; go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * size;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            // Markers are debug/UI signals, never scene objects: no shadow may hint at the underground position.
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            Destroy(go.GetComponent<Collider>());
            return go;
        }

        public void SetDebug(bool enabled)
        {
            DebugVisible = enabled;
            if (gridRoot) gridRoot.SetActive(enabled);
            if (marker) marker.SetActive(enabled && undergroundVisible);
            if (route) route.enabled = enabled && undergroundVisible;
            if (requestMarker) requestMarker.SetActive(enabled && requestRemaining > 0);
            // Burrows are public landmarks; only the underground mole and route are debug-only.
            for (int i = 0; i < holeObjects.Count; i++) holeObjects[i].SetActive(true);
        }

        public void SetCameraBackground(bool value)
        {
            cameraBackground = value;
            var floor = transform.Find("PC observed floor");
            if (floor) floor.gameObject.SetActive(!value);
            if (gridRoot) gridRoot.SetActive(DebugVisible);
        }

        public void ClearRound()
        {
            if (tunnelRoot) Destroy(tunnelRoot);
            tunnelRoot = null; displayedNavigation = null; tunnelLines.Clear(); tunnelRevision = -1;
            foreach (var soil in soils) if (soil) soil.ResetSoil();
            soils.Clear();
            if (holesRoot) Destroy(holesRoot);
            if (obstacleRoot) Destroy(obstacleRoot);
            holeObjects.Clear(); objectOutlines.Clear(); shownObstacles = 0; requestRemaining = 0;
            undergroundVisible = confirming = false; route.positionCount = 0;
            marker.SetActive(false); surface.SetActive(false); requestMarker.SetActive(false); route.enabled = false;
            if (stompRing) stompRing.SetActive(false);
            if (placementRing) placementRing.SetActive(false);
        }

        public void SetHoles(IReadOnlyList<Vector2> holes, int trapHole, float radius)
        {
            if (holesRoot) Destroy(holesRoot);
            if (obstacleRoot) Destroy(obstacleRoot);
            holesRoot = new GameObject("Burrow locations"); holesRoot.transform.SetParent(transform, false);
            obstacleRoot = new GameObject("Accepted obstacles"); obstacleRoot.transform.SetParent(transform, false);
            holeObjects.Clear(); soils.Clear(); objectOutlines.Clear(); shownObstacles = 0; trap = trapHole;
            characterScale = radius * 2 / .75f;
            for (int i = 0; i < holes.Count; i++)
            {
                if (!burrowPrefab)
                {
                    holeObjects.Add(Ring($"Hole {i + 1}" + (i == trap ? " - TRAP" : ""), holes[i], radius,
                        i == trap ? requestMaterial : signalMaterial, holesRoot.transform));
                    continue;
                }
                var hole = Instantiate(burrowPrefab, holesRoot.transform, false);
                hole.name = $"Hole {i + 1}" + (i == trap ? " - TRAP" : "");
                // Slightly above the real floor so noisy floor depth does not flicker over it; hands still cover it.
                hole.transform.localPosition = new Vector3(holes[i].x, HoleLift, holes[i].y);
                // The dirt prefab is one metre across; retain the configured AR footprint.
                hole.transform.localScale = Vector3.one * radius * 2;
                holeObjects.Add(hole);
                var soil = hole.GetComponent<BurrowSoilMotion>();
                soils.Add(soil);
                if (soil && soil.dust)
                {
                    var particles = soil.dust.main;
                    particles.scalingMode = ParticleSystemScalingMode.Hierarchy;
                }
                if (i == trap && trapPrefab)
                {
                    var holder = new GameObject("Preinstalled wooden trap").transform;
                    holder.SetParent(hole.transform, false);
                    // Trap proportions and offsets were tuned on a 0.75m burrow model.
                    holder.localScale = Vector3.one / .75f;
                    var visual = Instantiate(trapPrefab, holder, false).transform;
                    visual.localPosition = new Vector3(.12f, 0, .12f);
                    Vector3 towardViewer = viewer ? viewer.position - holder.position : -transform.forward;
                    towardViewer.y = 0;
                    if (towardViewer.sqrMagnitude < .0001f) towardViewer = -transform.forward;
                    holder.rotation = Quaternion.LookRotation(towardViewer) * Quaternion.Euler(0, 135, 0);
                }
            }
            surface.SetActive(false); SetDebug(DebugVisible);
        }

        public void SetViewer(Transform cameraTransform) { viewer = cameraTransform; }
        /// <summary>Measured object footprint, or null to show only a small registration marker.</summary>
        public Func<Vector2, Vector2[]> ObstacleOutline;
        GameObject placementRing;
        Material placementMaterial;
        Material PlacementMaterial
        {
            get
            {
                if (!placementMaterial) { placementMaterial = new Material(signalMaterial); placementMaterial.color = Color.white; }
                return placementMaterial;
            }
        }
        public void ShowPlacementPreview(Vector2 point, float radius, bool visible, bool valid, Vector2[] outline = null)
        {
            if (!visible) { if (placementRing) placementRing.SetActive(false); return; }
            if (!placementRing)
            {
                placementRing = Polygon("Object placement preview", Array.Empty<Vector2>(), PlacementMaterial, transform);
            }
            placementRing.SetActive(true);
            var line = placementRing.GetComponent<LineRenderer>();
            SetObjectOutline(line, point, outline);
            line.startColor = line.endColor = valid ? new Color(1, .8f, .15f, .8f) : new Color(1, .2f, .15f, .8f);
        }
        static void SetObjectOutline(LineRenderer line, Vector2 point, Vector2[] outline)
        {
            bool measured = outline != null && outline.Length >= 3;
            line.loop = measured;
            line.positionCount = measured ? outline.Length : 6;
            if (measured)
                for (int i = 0; i < outline.Length; i++) line.SetPosition(i, new Vector3(outline[i].x, .035f, outline[i].y));
            else
            {
                var p = new Vector3(point.x, .035f, point.y);
                line.SetPosition(0, p + Vector3.left * .035f); line.SetPosition(1, p + Vector3.right * .035f);
                line.SetPosition(2, p); line.SetPosition(3, p + Vector3.back * .035f);
                line.SetPosition(4, p + Vector3.forward * .035f); line.SetPosition(5, p);
            }
        }
        GameObject Polygon(string name, Vector2[] points, Material material, Transform parent)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            var line = go.AddComponent<LineRenderer>(); line.sharedMaterial = material;
            line.useWorldSpace = false; line.loop = true; line.positionCount = points.Length;
            line.startWidth = line.endWidth = .006f;
            line.numCornerVertices = 3;
            for (int i = 0; i < points.Length; i++) line.SetPosition(i, new Vector3(points[i].x, .035f, points[i].y));
            return go;
        }
        GameObject Ring(string name, Vector2 p, float radius, Material material, Transform parent)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            var line = go.AddComponent<LineRenderer>(); line.sharedMaterial = material;
            line.useWorldSpace = false; line.loop = true; line.positionCount = 48;
            line.startWidth = line.endWidth = .025f;
            for (int i = 0; i < 48; i++)
            { float angle = i * Mathf.PI * 2 / 48; line.SetPosition(i, new Vector3(p.x + Mathf.Cos(angle) * radius, .035f, p.y + Mathf.Sin(angle) * radius)); }
            return go;
        }

        // Debug-only circle on the floor around the player: stomps inside it can startle the mole.
        public void ShowStompRange(Vector2 centre, float radius, bool visible)
        {
            if (!stompRing || !Mathf.Approximately(radius, stompRingRadius))
            {
                if (stompRing) Destroy(stompRing);
                stompRing = Ring("Debug stomp range", Vector2.zero, radius, signalMaterial, transform); stompRingRadius = radius;
            }
            stompRing.transform.localPosition = new Vector3(centre.x, 0, centre.y);
            stompRing.SetActive(visible && DebugVisible);
        }

        public void ShowRequest(Vector2 point)
        {
            requestMarker.transform.localPosition = new Vector3(point.x, .11f, point.y);
            requestRemaining = 1.5f;
        }

        public void Present(HuntSimulation simulation, bool tracking, float obstacleRadius, float surfaceAmount = -1,
            bool showAllHoles = false, bool showUnderground = true, RoundPhase phase = RoundPhase.Playing)
        {
            ShowTunnels(simulation.Navigation, tracking);
            var motion = simulation.Motion;
            confirming = showAllHoles; undergroundVisible = showUnderground;
            for (int i = 0; i < holeObjects.Count; i++) holeObjects[i].SetActive(tracking);
            marker.SetActive(DebugVisible && tracking && !simulation.Surfaced && showUnderground);
            float amount = surfaceAmount < 0 ? (simulation.Surfaced ? 1 : 0) : surfaceAmount;
            surface.SetActive(tracking && amount > 0);
            SetSurfaceShadow(FieldLightingState.CastsShadow(amount));
            float emergence = Mathf.SmoothStep(0, 1, amount);
            if (characterMotion)
            {
                Vector2 holeCenter = simulation.Navigation.Holes[simulation.CurrentHole];
                if (moleClip) moleClip.SetOpening(transform, holeCenter, HoleLift, characterScale * .75f);
                surface.transform.localScale = new Vector3(1 + .08f * emergence, 1 - .05f * emergence,
                    1 + .08f * emergence) * characterScale;
                surface.transform.localPosition = new Vector3(holeCenter.x,
                    Mathf.Lerp(moleHiddenHeight, moleSurfaceHeight, emergence) * characterScale, holeCenter.y);
                float animationPhase = phase == RoundPhase.Emerging ? .12f : phase == RoundPhase.Submerging
                    || phase == RoundPhase.Confirming && amount < 1 ? .88f : .5f;
                characterMotion.SetState(viewer, animationPhase);
                for (int i = 0; i < soils.Count; i++)
                    if (soils[i]) soils[i].Present(tracking && i == simulation.CurrentHole ? amount : 0, animationPhase);
            }
            else
            {
                float surfaceHeight = surface.transform.localScale.y * .5f + .01f;
                surface.transform.localPosition = new Vector3(motion.Position.x,
                    Mathf.Lerp(-surfaceHeight, surfaceHeight, emergence), motion.Position.y);
            }
            while (shownObstacles < simulation.Navigation.Obstacles.Count)
            {
                var registered = simulation.Navigation.Obstacles[shownObstacles];
                var accepted = Polygon("Accepted obstacle " + (shownObstacles + 1), Array.Empty<Vector2>(), PlacementMaterial, obstacleRoot.transform);
                var acceptedLine = accepted.GetComponent<LineRenderer>();
                objectOutlines.Add(acceptedLine);
                acceptedLine.startColor = acceptedLine.endColor = new Color(.35f, 1, .4f);
                if (!cameraBackground)
                {
                    var point = simulation.Navigation.Obstacles[shownObstacles];
                    var prop = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    prop.name = "Registered PC object " + (shownObstacles + 1);
                    prop.transform.SetParent(obstacleRoot.transform, false);
                    prop.transform.localPosition = new Vector3(point.x, .1f, point.y);
                    prop.transform.localScale = new Vector3(obstacleRadius * 2, .1f, obstacleRadius * 2);
                    prop.GetComponent<Renderer>().sharedMaterial = requestMaterial;
                    Destroy(prop.GetComponent<Collider>());
                }
                shownObstacles++;
            }
            for (int i = 0; i < objectOutlines.Count; i++)
            {
                var point = simulation.Navigation.Obstacles[i];
                SetObjectOutline(objectOutlines[i], point, ObstacleOutline?.Invoke(point));
            }
            marker.transform.localPosition = new Vector3(motion.Position.x, .09f, motion.Position.y);
            route.enabled = DebugVisible && tracking && showUnderground;
            int remaining = motion.Route.Count - motion.Waypoint;
            route.positionCount = remaining + 1;
            route.SetPosition(0, new Vector3(motion.Position.x, .06f, motion.Position.y));
            for (int i = 0; i < remaining; i++)
            {
                Vector2 p = motion.Route[motion.Waypoint + i];
                route.SetPosition(i + 1, new Vector3(p.x, .06f, p.y));
            }
            requestRemaining -= Time.deltaTime;
            requestMarker.SetActive(DebugVisible && tracking && requestRemaining > 0);
        }
        GameObject tunnelRoot;
        Material tunnelMaterial, blockedTunnelMaterial;
        HuntNavigation displayedNavigation;
        int tunnelRevision = -1;
        readonly List<MeshRenderer> tunnelLines = new List<MeshRenderer>();
        void ShowTunnels(HuntNavigation navigation, bool visible)
        {
            if (navigation.Tunnels == null) return;
            if (!tunnelMaterial)
            {
                tunnelMaterial = new Material(signalMaterial) { color = Color.white };
                blockedTunnelMaterial = new Material(signalMaterial) { color = new Color(.75f, .25f, .18f, 1) };
            }
            if (displayedNavigation != navigation || tunnelRevision != navigation.Revision)
            {
                if (tunnelRoot) { tunnelRoot.SetActive(false); Destroy(tunnelRoot); }
                tunnelRoot = new GameObject("Playable tunnels"); tunnelRoot.transform.SetParent(transform, false);
                tunnelLines.Clear(); displayedNavigation = navigation; tunnelRevision = navigation.Revision;
                // Batch all grid segments into two meshes, rather than a renderer for every 10cm cell.
                var vertices = new[] { new List<Vector3>(), new List<Vector3>() };
                var triangles = new[] { new List<int>(), new List<int>() };
                const float width = .012f, dash = .06f, gap = .04f;
                float lip = characterScale * .75f * .5f + width * .5f + .01f;
                foreach (var edge in navigation.Tunnels.Edges)
                {
                    int group = navigation.TunnelBlocked(edge.A, edge.B) ? 1 : 0;
                    var points = navigation.Tunnels.DisplayPoints(edge);
                    float along = 0;
                    for (int segment = 1; segment < points.Count; segment++)
                    {
                        Vector2 origin = points[segment - 1], end = points[segment];
                        float length = Vector2.Distance(origin, end);
                        Vector2 direction = (end - origin).normalized;
                        Vector2 side = new Vector2(-direction.y, direction.x) * (width * .5f);
                        for (float distance = 0; distance < length - .000001f;)
                        {
                            float phase = Mathf.Repeat(along + distance, dash + gap);
                            bool ink = phase < dash;
                            float step = Mathf.Min(length - distance, (ink ? dash : dash + gap) - phase);
                            if (step < .000001f) { distance += .000001f; continue; }
                            Vector2 a = origin + direction * distance, b = a + direction * step;
                            distance += step;
                            if (!ink) continue;
                            bool overlaps = false;
                            foreach (var hole in navigation.Holes)
                                if (HuntNavigation.DistanceToSegment(hole, a, b) <= lip) { overlaps = true; break; }
                            if (overlaps) continue;
                            int first = vertices[group].Count;
                            foreach (var point in new[] { a - side, a + side, b + side, b - side })
                                vertices[group].Add(new Vector3(point.x, .018f, point.y));
                            triangles[group].Add(first); triangles[group].Add(first + 1); triangles[group].Add(first + 2);
                            triangles[group].Add(first); triangles[group].Add(first + 2); triangles[group].Add(first + 3);
                        }
                        along += length;
                    }
                }
                for (int group = 0; group < 2; group++)
                {
                    var go = new GameObject(group == 0 ? "Open tunnel dashes" : "Blocked tunnel dashes");
                    go.transform.SetParent(tunnelRoot.transform, false);
                    var mesh = new Mesh { name = "Thin dashed grid tunnels", indexFormat = IndexFormat.UInt32 };
                    mesh.SetVertices(vertices[group]); mesh.SetTriangles(triangles[group], 0); mesh.RecalculateBounds();
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<TunnelMeshOwner>().Mesh = mesh;
                    var renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = group == 0 ? tunnelMaterial : blockedTunnelMaterial;
                    renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
                    tunnelLines.Add(renderer);
                }
            }
            tunnelRoot.SetActive(visible);
        }
        void OnDestroy()
        {
            if (tunnelMaterial) Destroy(tunnelMaterial);
            if (blockedTunnelMaterial) Destroy(blockedTunnelMaterial);
            if (scanMesh) Destroy(scanMesh);
            if (scanMaterial) Destroy(scanMaterial);
            if (scanOutsideMaterial) Destroy(scanOutsideMaterial);
            if (placementMaterial) Destroy(placementMaterial);
            foreach (var mesh in meshes) if (mesh) Destroy(mesh);
            foreach (var material in materialColors) if (material) Destroy(material);
        }
    }

    // Runtime meshes must be released when a round's tunnel objects are replaced.
    public sealed class TunnelMeshOwner : MonoBehaviour
    {
        public Mesh Mesh;
        void OnDestroy() { if (Mesh) Destroy(Mesh); }
    }
}
