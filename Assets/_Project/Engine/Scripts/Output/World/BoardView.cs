using System;
using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace ArHunt
{
    public sealed class BoardView : MonoBehaviour
    {
        public Material floorMaterial;
        public Material observedMaterial;
        public Material walkableMaterial;
        public Material outsideMaterial;
        public Material signalMaterial;
        public Material requestMaterial;
        public GameObject molePrefab { get; private set; }
        internal HuntCreatureSettings creature;

        public void ConfigureTarget(MonsterDefinition target)
        {
            if (
                !target
                || !target.prefab
                || target.hunt == null
                || !(target.hunt.modelReferenceDiameter > 0)
                || !(target.hunt.modelScaleMultiplier > 0)
            )
                throw new InvalidOperationException("Check the hunt target's model and size settings.");
            // A new round may select a different species or a fresh snapshot of the same species.
            // Rebind the instantiated rig as well as the prefab reference.
            if (surface)
                RebuildSurface(target.prefab, target.hunt, target.hunt.contactShadowDiameter);
            creature = target.hunt;
            molePrefab = target.prefab;
        }

        public GameObject burrowPrefab;
        public GameObject trapPrefab;
        public TrapPresentationSettings trapPresentation = new TrapPresentationSettings();

        /// <summary>Height above the anchored floor for burrow visuals (AR depth occlusion margin).</summary>
        [System.NonSerialized]
        public float HoleLift;
        public float moleHiddenHeight => creature.hiddenHeight;
        public float moleSurfaceHeight => creature.surfaceHeight;
        internal Transform viewer;
        BurrowCharacterMotion characterMotion;
        Transform facingRoot;
        BurrowClip moleClip;
        readonly List<BurrowSoilMotion> soils = new List<BurrowSoilMotion>();
        float characterScale = 1;
        GameObject marker,
            requestMarker;
        LineRenderer route;
        GameObject holesRoot,
            stompRing;
        internal GameObject surface;
        FloorGrid holeGround;
        float stompRingRadius;
        readonly List<GameObject> holeObjects = new List<GameObject>();
        int trap;
        float requestRemaining;
        bool undergroundVisible = true;
        public bool DebugVisible { get; private set; }
        ScanProgressView scanView;
        BoardFloorView floorView;
        BoardPlacementView placementView;
        ScanProgressView Scan => scanView ?? (scanView = new ScanProgressView(transform, signalMaterial));
        BoardPlacementView Placement =>
            placementView ?? (placementView = new BoardPlacementView(transform, signalMaterial, requestMaterial));

        public void ClearScanProgress() => Scan.ClearScanProgress();

        public void ShowScanProgress(ArFloorScanner scanner, bool visible) => Scan.ShowScanProgress(scanner, visible);

        public void Initialize(FloorGrid grid, bool debugVisible, float contactShadowDiameter = .168f)
        {
            floorView = new BoardFloorView(transform, observedMaterial, walkableMaterial, outsideMaterial);
            floorView.Initialize(grid);
            marker = MakeMarker("Debug underground position", signalMaterial, .13f);
            RebuildSurface(molePrefab, creature, contactShadowDiameter);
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

        void RebuildSurface(GameObject prefab, HuntCreatureSettings nextCreature, float shadowDiameter)
        {
            var nextRoot = new GameObject("Hunt target facing").transform;
            nextRoot.SetParent(transform, false);
            GameObject nextSurface;
            BurrowCharacterMotion nextMotion;
            BurrowClip nextClip;
            try
            {
                nextSurface = prefab
                    ? Instantiate(prefab, nextRoot, false)
                    : MakeMarker("Surfaced mole - placeholder", floorMaterial, .14f);
                nextSurface.transform.SetParent(nextRoot, false);
                nextSurface.transform.localRotation = Quaternion.Euler(nextCreature?.modelEuler ?? Vector3.zero);
                nextMotion = nextSurface.GetComponent<BurrowCharacterMotion>();
                if (nextMotion)
                    nextMotion.SetFacingRoot(nextRoot);
                nextClip = prefab && nextCreature.clipToBurrow ? nextSurface.AddComponent<BurrowClip>() : null;
                nextSurface.SetActive(false);
                ContactShadow.Attach(nextSurface, nextRoot, shadowDiameter, HoleLift + .004f);
            }
            catch
            {
                ReleaseSurface(nextRoot.gameObject);
                throw;
            }
            var oldRoot = facingRoot ? facingRoot.gameObject : surface;
            ReleaseSurface(oldRoot);
            facingRoot = nextRoot;
            surface = nextSurface;
            characterMotion = nextMotion;
            moleClip = nextClip;
            surfaceRenderers = null;
            characterScale = 1;
            SetSurfaceShadow(false);
        }

        static void ReleaseSurface(GameObject root)
        {
            if (!root)
                return;
            root.SetActive(false);
            foreach (var shadow in root.GetComponentsInChildren<ContactShadow>(true))
                shadow.Release();
            Destroy(root);
        }

        public void SetGrid(FloorGrid grid) => floorView?.SetGrid(grid);

        public static Mesh BuildCellMesh(
            string name,
            FloorGrid grid,
            int category,
            float y,
            float inset,
            int materialIndex = -1,
            MaterialSource? source = null
        ) => BoardFloorView.BuildCellMesh(name, grid, category, y, inset, materialIndex, source);

        Renderer[] surfaceRenderers;
        bool surfaceCastsShadow = true;

        /// <summary>True while the mole model may cast a shadow (only once it is coming out of a hole).</summary>
        public bool SurfaceCastsShadow => surfaceCastsShadow;

        void SetSurfaceShadow(bool casts)
        {
            if (casts == surfaceCastsShadow && surfaceRenderers != null)
                return;
            surfaceCastsShadow = casts;
            surfaceRenderers = surfaceRenderers ?? surface.GetComponentsInChildren<Renderer>(true);
            foreach (var r in surfaceRenderers)
                if (r)
                    r.shadowCastingMode = casts ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        GameObject MakeMarker(string name, Material material, float size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * size;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            // Markers are debug/UI signals, never scene objects: no shadow may hint at the underground position.
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var collider = go.GetComponent<Collider>();
            if (Application.isPlaying)
                Destroy(collider);
            else
                DestroyImmediate(collider);
            return go;
        }

        public void ToggleDebug() => SetDebug(!DebugVisible);

        public void SetDebug(bool enabled)
        {
            DebugVisible = enabled;
            floorView?.SetDebug(enabled);
            if (marker)
                marker.SetActive(enabled && undergroundVisible);
            if (route)
                route.enabled = enabled && undergroundVisible;
            if (requestMarker)
                requestMarker.SetActive(enabled && requestRemaining > 0);
            // Burrows are public landmarks; only the underground mole and route are debug-only.
            for (int i = 0; i < holeObjects.Count; i++)
                holeObjects[i].SetActive(true);
        }

        public void SetCameraBackground(bool value)
        {
            Placement.CameraBackground = value;
            floorView?.SetCameraBackground(value);
        }

        public void ClearRound()
        {
            foreach (var soil in soils)
                if (soil)
                    soil.ResetSoil();
            soils.Clear();
            if (holesRoot)
                Destroy(holesRoot);
            Placement.Clear();
            holeObjects.Clear();
            requestRemaining = 0;
            undergroundVisible = false;
            route.positionCount = 0;
            marker.SetActive(false);
            surface.SetActive(false);
            requestMarker.SetActive(false);
            route.enabled = false;
            if (stompRing)
                stompRing.SetActive(false);
        }

        public void SetHoles(IReadOnlyList<Vector2> holes, int trapHole, float radius, FloorGrid ground = null)
        {
            holeGround = ground;
            if (holesRoot)
                Destroy(holesRoot);
            holesRoot = new GameObject("Burrow locations");
            holesRoot.transform.SetParent(transform, false);
            Placement.Reset();
            holeObjects.Clear();
            soils.Clear();
            trap = trapHole;
            if (facingRoot)
                facingRoot.localRotation = Quaternion.identity;
            characterScale = radius * 2 / creature.modelReferenceDiameter * creature.modelScaleMultiplier;
            for (int i = 0; i < holes.Count; i++)
            {
                float floorY = ground?.SurfaceHeight(holes[i]) ?? 0;
                if (!burrowPrefab)
                {
                    var ring = Ring(
                        $"Hole {i + 1}" + (i == trap ? " - TRAP" : ""),
                        holes[i],
                        radius,
                        i == trap ? requestMaterial : signalMaterial,
                        holesRoot.transform
                    );
                    ring.transform.localPosition = Vector3.up * floorY;
                    holeObjects.Add(ring);
                    continue;
                }
                var hole = Instantiate(burrowPrefab, holesRoot.transform, false);
                hole.name = $"Hole {i + 1}" + (i == trap ? " - TRAP" : "");
                // Slightly above the real floor so noisy floor depth does not flicker over it; hands still cover it.
                hole.transform.localPosition = new Vector3(holes[i].x, floorY + HoleLift, holes[i].y);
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
                    trapPresentation.Validate();
                    holder.localScale = Vector3.one / trapPresentation.referenceBurrowDiameter;
                    var visual = Instantiate(trapPrefab, holder, false).transform;
                    visual.localPosition = trapPresentation.localOffset;
                    Vector3 towardViewer = viewer ? viewer.position - holder.position : -transform.forward;
                    towardViewer.y = 0;
                    if (towardViewer.sqrMagnitude < .0001f)
                        towardViewer = -transform.forward;
                    holder.rotation =
                        Quaternion.LookRotation(towardViewer) * Quaternion.Euler(trapPresentation.eulerOffset);
                }
            }
            surface.SetActive(false);
            SetDebug(DebugVisible);
        }

        public void SetViewer(Transform cameraTransform)
        {
            viewer = cameraTransform;
        }

        public Func<Vector2, Vector2[]> ObstacleOutline
        {
            get => Placement.ObstacleOutline;
            set => Placement.ObstacleOutline = value;
        }

        public Material LineMaterial(Color colour) => Placement.LineMaterial(colour);

        public void ShowPlacementPreview(
            Vector2 point,
            float radius,
            bool visible,
            bool valid,
            Vector2[] outline = null
        ) => Placement.ShowPlacementPreview(point, radius, visible, valid, outline);

        public static void SetObjectOutline(LineRenderer line, Vector2 point, Vector2[] outline) =>
            BoardPlacementView.SetObjectOutline(line, point, outline);

        public static GameObject Polygon(string name, Vector2[] points, Material material, Transform parent) =>
            BoardPlacementView.Polygon(name, points, material, parent);

        GameObject Ring(string name, Vector2 p, float radius, Material material, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.useWorldSpace = false;
            line.loop = true;
            line.positionCount = 48;
            line.startWidth = line.endWidth = .025f;
            for (int i = 0; i < 48; i++)
            {
                float angle = i * Mathf.PI * 2 / 48;
                line.SetPosition(
                    i,
                    new Vector3(p.x + Mathf.Cos(angle) * radius, .035f, p.y + Mathf.Sin(angle) * radius)
                );
            }
            return go;
        }

        // Debug-only circle on the floor around the player: stomps inside it can startle the mole.
        public void ShowStompRange(Vector2 centre, float radius, bool visible)
        {
            if (!stompRing || !Mathf.Approximately(radius, stompRingRadius))
            {
                if (stompRing)
                    Destroy(stompRing);
                stompRing = Ring("Debug stomp range", Vector2.zero, radius, signalMaterial, transform);
                stompRingRadius = radius;
            }
            stompRing.transform.localPosition = new Vector3(centre.x, 0, centre.y);
            stompRing.SetActive(visible && DebugVisible);
        }

        public void ShowRequest(Vector2 point)
        {
            requestMarker.transform.localPosition = new Vector3(point.x, .11f, point.y);
            requestRemaining = 1.5f;
        }

        public void Present(
            HuntSimulation simulation,
            bool tracking,
            float obstacleRadius,
            float surfaceAmount = -1,
            bool showUnderground = true,
            RoundPhase phase = RoundPhase.Playing
        )
        {
            var motion = simulation.Motion;
            undergroundVisible = showUnderground;
            for (int i = 0; i < holeObjects.Count; i++)
                holeObjects[i].SetActive(tracking);
            marker.SetActive(
                (DebugVisible || simulation.RevealRemaining > 0) && tracking && !simulation.Surfaced && showUnderground
            );
            float amount = surfaceAmount < 0 ? (simulation.Surfaced ? 1 : 0) : surfaceAmount;
            surface.SetActive(tracking && amount > 0);
            SetSurfaceShadow(FieldLightingState.CastsShadow(amount));
            float emergence = Mathf.SmoothStep(0, 1, amount);
            if (molePrefab)
            {
                Vector2 holeCenter = simulation.Navigation.Holes[simulation.CurrentHole];
                float floorY = holeGround?.SurfaceHeight(holeCenter) ?? 0;
                if (moleClip)
                    moleClip.SetOpening(
                        transform,
                        holeCenter,
                        floorY + HoleLift,
                        characterScale * creature.modelReferenceDiameter / creature.modelScaleMultiplier
                    );
                surface.transform.localScale = (Vector3.one + creature.emergenceStretch * emergence) * characterScale;
                facingRoot.localPosition = new Vector3(holeCenter.x, floorY, holeCenter.y);
                surface.transform.localPosition = new Vector3(
                    0,
                    Mathf.Lerp(moleHiddenHeight, moleSurfaceHeight, emergence) * characterScale,
                    0
                );
                var passage =
                    phase == RoundPhase.Emerging ? BurrowPassage.Rising
                    : phase == RoundPhase.Submerging || phase == RoundPhase.Confirming && amount < 1
                        ? BurrowPassage.Descending
                    : BurrowPassage.Out;
                surface.transform.localRotation = Quaternion.Euler(creature.modelEuler);
                if (characterMotion)
                    characterMotion.SetState(viewer, passage);
                for (int i = 0; i < soils.Count; i++)
                    if (soils[i])
                        soils[i].Present(tracking && i == simulation.CurrentHole ? amount : 0, passage);
            }
            else
            {
                float surfaceHeight = surface.transform.localScale.y * .5f + .01f;
                surface.transform.localPosition = new Vector3(
                    motion.Position.x,
                    (holeGround?.SurfaceHeight(motion.Position) ?? 0)
                        + Mathf.Lerp(-surfaceHeight, surfaceHeight, emergence),
                    motion.Position.y
                );
            }
            Placement.Present(simulation, obstacleRadius);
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

        void OnDestroy()
        {
            if (surface)
                foreach (var shadow in surface.GetComponentsInChildren<ContactShadow>(true))
                    shadow.Release();
            scanView?.Dispose();
            floorView?.Dispose();
            placementView?.Dispose();
        }
    }
}
