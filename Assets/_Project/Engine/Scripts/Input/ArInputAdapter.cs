using System.Collections.Generic;
using System.Threading.Tasks;
using ArHunt.Core;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ArHunt
{
    /// <summary>Where setting the board's anchor stands, for the scan card to word (ArInputAdapter.Status is its trace).</summary>
    public enum BoardSetup
    {
        PreparingCamera,
        WaitingForTracking,
        FindSurface,
        SurfaceFound,
        FindingFloorBelow,
        FloorBelowFound,
        Placed,
        PlacementFailed,
    }

    public sealed class ArInputAdapter : MonoBehaviour, IInputAdapter
    {
        public Camera playerCamera;
        public ARRaycastManager raycasts;
        public ARAnchorManager anchors;
        public Transform boardRoot;
        readonly List<ARRaycastHit> hits = new List<ARRaycastHit>();
        ARAnchor anchor;
        ARPlane attachedPlane;
        double lostSince = -1,
            nextRecovery;
        bool recovering;
        Pose surface;
        int generation;
        public bool HasSurface { get; private set; }
        public bool Placing { get; private set; }
        public int AnchorRevision { get; private set; }
        public bool BoardPlaced => anchor != null;
        public bool Tracking =>
            ARSession.state == ARSessionState.SessionTracking
            && anchor
            && anchor.trackingState == TrackingState.Tracking;
        public string Status { get; private set; } = "카메라를 준비하는 중이에요";
        public BoardSetup Setup { get; private set; }

        void Say(BoardSetup setup, string trace)
        {
            Setup = setup;
            Status = trace;
        }

        public PlayerPose Pose { get; private set; }
        public Camera Camera => playerCamera;
        public HuntInputSource ButtonSource => HuntInputSource.PhoneButton;

        public void Poll()
        {
            HasSurface =
                ARSession.state == ARSessionState.SessionTracking
                && raycasts
                && raycasts.Raycast(
                    new Vector2(Screen.width * .5f, Screen.height * .5f),
                    hits,
                    TrackableType.PlaneWithinPolygon
                );
            if (HasSurface)
            {
                surface = hits[0].pose;
                HasSurface = Vector3.Dot(surface.rotation * Vector3.up, Vector3.up) > .98f;
            }
            TryAutoPlace();
            if (!BoardPlaced && !Placing && !AutoPlacing)
            {
                if (ARSession.state != ARSessionState.SessionTracking)
                    Say(
                        BoardSetup.WaitingForTracking,
                        $"카메라 위치 추적 준비 중 · {ARSession.state} / {ARSession.notTrackingReason}"
                    );
                else if (HasSurface)
                    Say(BoardSetup.SurfaceFound, "바닥을 찾았어요. 아래 버튼을 눌러 기준점을 정해 주세요.");
                else
                    Say(BoardSetup.FindSurface, "화면 중앙으로 바닥을 비추고 휴대폰을 천천히 옆으로 움직여 주세요.");
            }
            if (anchor)
            {
                if (attachedPlane && attachedPlane.subsumedBy)
                {
                    Debug.Log(
                        $"[BoardSetup] plane {attachedPlane.trackableId} subsumed by {attachedPlane.subsumedBy.trackableId}; anchor={anchor.trackingState}"
                    );
                    attachedPlane = attachedPlane.subsumedBy;
                }
                if (Tracking)
                    lostSince = -1;
                else if (lostSince < 0)
                    lostSince = Time.realtimeSinceStartupAsDouble;
                else if (
                    !recovering
                    && !Placing
                    && ARSession.state == ARSessionState.SessionTracking
                    && Time.realtimeSinceStartupAsDouble - lostSince > 2
                    && Time.realtimeSinceStartupAsDouble > nextRecovery
                )
                    Watch(RecoverAnchor(), "anchor recovery");
                // Keep the board horizontal and metre-scaled while accepting anchor translation/yaw corrections.
                // FloorOffset is the scanner's soft correction onto the floor the depth points actually show.
                boardRoot.SetPositionAndRotation(
                    anchor.transform.position + Vector3.up * FloorOffset,
                    Quaternion.Euler(0, anchor.transform.eulerAngles.y, 0)
                );
                var frame = new BoardFrame(boardRoot.position, boardRoot.eulerAngles.y);
                Pose = new PlayerPose(
                    frame.ToLocal(playerCamera.transform.position),
                    frame.LocalRotation(playerCamera.transform.rotation),
                    Tracking,
                    playerCamera.projectionMatrix
                );
            }
        }

        // Board centre = where the player stood when pressing "game start": captured at the first tracked frame,
        // placed on the floor below once a horizontal plane under that spot is known.
        bool autoPlace,
            startCaptured;
        Vector3 startPosition;
        float startYaw;
        ARPlaneManager planes;

        /// <summary>The scene's plane manager, looked for once it is first needed; null while there is none.</summary>
        ARPlaneManager Planes => planes ? planes : planes = FindAnyObjectByType<ARPlaneManager>();

        public bool AutoPlacing => autoPlace && !BoardPlaced;

        public void PlaceAtStart()
        {
            autoPlace = true;
            startCaptured = false;
        }

        void TryAutoPlace()
        {
            if (!AutoPlacing || Placing || ARSession.state != ARSessionState.SessionTracking)
                return;
            if (!startCaptured)
            {
                startPosition = playerCamera.transform.position;
                startYaw = playerCamera.transform.eulerAngles.y;
                startCaptured = true;
                Debug.Log(
                    $"[BoardSetup] start position captured ({startPosition.x:F2}, {startPosition.y:F2}, {startPosition.z:F2}) yaw={startYaw:F0}"
                );
            }
            if (!FloorBelow(startPosition, out float floorY, out var floorPlane))
            {
                Say(BoardSetup.FindingFloorBelow, "발밑 바닥을 찾는 중이에요 · 휴대폰으로 바닥을 천천히 비춰 주세요");
                return;
            }
            Say(BoardSetup.FloorBelowFound, "바닥을 찾았어요.");
            LogPlanes(floorY);
            Watch(
                PlaceAt(
                    new Pose(new Vector3(startPosition.x, floorY, startPosition.z), Quaternion.Euler(0, startYaw, 0)),
                    floorPlane
                ),
                "board placement"
            );
        }

        // A floor-sized plane: smaller planes are usually furniture tops (desk, bed, chair seat).
        const float FloorPlaneArea = .5f;

        /// <summary>
        /// The floor is the lowest large upward plane at least 0.4 m below the phone. The first plane straight below
        /// the phone is only a fallback: starting over a desk or bed would otherwise put the board on the furniture.
        /// </summary>
        bool FloorBelow(Vector3 from, out float y, out ARPlane plane)
        {
            y = 0;
            plane = null;
            if (LowestLargePlane(from.y - .4f, out plane))
            {
                y = plane.transform.position.y;
                return true;
            }
            if (raycasts && raycasts.Raycast(new Ray(from, Vector3.down), hits, TrackableType.PlaneWithinInfinity))
                foreach (var hit in hits)
                    if (
                        Vector3.Dot(hit.pose.rotation * Vector3.up, Vector3.up) > .98f
                        && from.y - hit.pose.position.y > .4f
                    )
                    {
                        y = hit.pose.position.y;
                        plane = hit.trackable as ARPlane;
                        return true;
                    }
            // Fallback: the lowest upward-facing plane at least 0.4 m below the phone.
            if (!Planes)
                return false;
            bool found = false;
            float lowest = float.PositiveInfinity;
            foreach (var candidate in planes.trackables)
            {
                if (
                    candidate.alignment != PlaneAlignment.HorizontalUp
                    || candidate.trackingState != TrackingState.Tracking
                )
                    continue;
                float py = candidate.transform.position.y;
                if (from.y - py > .4f && py < lowest)
                {
                    lowest = py;
                    plane = candidate;
                    found = true;
                }
            }
            if (found)
                y = lowest;
            return found;
        }

        // Planes this close to the lowest one are the same floor at different refinement stages.
        const float SameFloorBand = .12f;

        /// <summary>
        /// The floor among large planes below <paramref name="below"/>: the widest plane within 12 cm of the lowest
        /// one. A small, not yet refined patch can sit a few centimetres under the real floor before ARCore merges it.
        /// </summary>
        bool LowestLargePlane(float below, out ARPlane plane)
        {
            plane = null;
            if (!Planes)
                return false;
            float lowest = float.PositiveInfinity;
            foreach (var candidate in planes.trackables)
                if (LargeFloorCandidate(candidate, below))
                    lowest = Mathf.Min(lowest, candidate.transform.position.y);
            if (float.IsPositiveInfinity(lowest))
                return false;
            float widest = -1;
            foreach (var candidate in planes.trackables)
            {
                if (!LargeFloorCandidate(candidate, below) || candidate.transform.position.y > lowest + SameFloorBand)
                    continue;
                float area = candidate.size.x * candidate.size.y;
                if (area > widest)
                {
                    widest = area;
                    plane = candidate;
                }
            }
            return plane != null;
        }

        /// <summary>The widest tracked upward plane within <paramref name="tolerance"/> of a world height, or null.</summary>
        public ARPlane PlaneNearHeight(float worldY, float tolerance)
        {
            if (!Planes)
                return null;
            ARPlane best = null;
            float widest = -1;
            foreach (var candidate in planes.trackables)
            {
                if (
                    candidate.alignment != PlaneAlignment.HorizontalUp
                    || candidate.trackingState != TrackingState.Tracking
                    || Mathf.Abs(candidate.transform.position.y - worldY) > tolerance
                )
                    continue;
                float area = candidate.size.x * candidate.size.y;
                if (area > widest)
                {
                    widest = area;
                    best = candidate;
                }
            }
            return best;
        }

        /// <summary>World height of the board anchor (without the scanner's soft FloorOffset); NaN when none.</summary>
        public float AnchorY => anchor ? anchor.transform.position.y : float.NaN;

        static bool LargeFloorCandidate(ARPlane candidate, float below) =>
            candidate.alignment == PlaneAlignment.HorizontalUp
            && candidate.trackingState == TrackingState.Tracking
            && candidate.size.x * candidate.size.y >= FloorPlaneArea
            && candidate.transform.position.y <= below;

        /// <summary>
        /// Early in a scan: a large plane well below the board means the board sits on furniture (the floor plane
        /// appeared later). Returns how far to move the board down onto it.
        /// </summary>
        public bool LowerFloorBelowBoard(out float dy, out ARPlane floor)
        {
            dy = 0;
            floor = null;
            if (!anchor || Placing || !LowestLargePlane(anchor.transform.position.y - .15f, out floor))
                return false;
            // ARCore's first estimates of a new plane can sit tens of centimetres off the same floor; trust it only
            // once its height has held still.
            if (!Settled(floor))
                return false;
            dy = floor.transform.position.y - anchor.transform.position.y;
            return true;
        }

        const float SettledHeight = .02f,
            SettledSeconds = 1;
        readonly Dictionary<TrackableId, (float y, double since)> planeHeights =
            new Dictionary<TrackableId, (float, double)>();

        bool Settled(ARPlane plane)
        {
            double now = Time.realtimeSinceStartupAsDouble;
            float y = plane.transform.position.y;
            if (!planeHeights.TryGetValue(plane.trackableId, out var seen) || Mathf.Abs(seen.y - y) > SettledHeight)
            {
                planeHeights[plane.trackableId] = (y, now);
                return false;
            }
            return now - seen.since >= SettledSeconds;
        }

        /// <summary>Soft floor correction (metres) the scanner applies on top of the anchor; reset when the board is re-placed.</summary>
        public float FloorOffset { get; set; }

        /// <summary>Every upward plane, to see a wrong or still unrefined floor plane in the device log.</summary>
        public string PlaneSummary()
        {
            if (!Planes)
                return "none";
            var text = new System.Text.StringBuilder();
            foreach (var p in planes.trackables)
                if (p.alignment == PlaneAlignment.HorizontalUp)
                    text.Append(
                        $" y={p.transform.position.y:F2}({p.size.x:F1}x{p.size.y:F1}m,{p.trackingState}{(p == attachedPlane ? ",board" : "")})"
                    );
            return text.ToString();
        }

        void LogPlanes(float chosen) =>
            Debug.Log($"[BoardSetup] floor y={chosen:F2} phone y={startPosition.y:F2} planes:{PlaneSummary()}");

        /// <summary>
        /// Floor correction from the scanner: re-place the board <paramref name="dy"/> metres higher (or lower) when the
        /// depth points show the real floor is not where the first AR plane put it.
        /// </summary>
        async Task RecoverAnchor()
        {
            recovering = true;
            nextRecovery = Time.realtimeSinceStartupAsDouble + 5;
            try
            {
                await ShiftBoardAsync(0);
            }
            finally
            {
                recovering = false;
            }
        }

        public async Task<bool> ShiftBoardAsync(
            float dy,
            System.Func<bool> stillCurrent = null,
            ARPlane plane = null
        )
        {
            if (!anchor || Placing || !anchors || anchors.subsystem == null || !anchors.subsystem.running)
                return false;
            var old = anchor;
            var pose = new Pose(old.transform.position + Vector3.up * dy, old.transform.rotation);
            // Moving onto a floor plane keeps the board attached to it, so it follows ARCore's later refinements.
            if (plane)
            {
                ARAnchor attached = null;
                try
                {
                    attached = anchors.AttachAnchor(plane, pose);
                }
                catch (System.Exception exception)
                {
                    Debug.LogWarning("[BoardSetup] plane attach failed: " + exception.Message);
                }
                if (attached)
                {
                    generation++;
                    anchor = attached;
                    attachedPlane = plane;
                    FloorOffset = 0;
                    anchor.name = "Board anchor";
                    boardRoot.SetPositionAndRotation(
                        anchor.transform.position,
                        Quaternion.Euler(0, anchor.transform.eulerAngles.y, 0)
                    );
                    Destroy(old.gameObject);
                    Debug.Log($"[BoardSetup] board re-attached to plane; offset={dy:F3}m state={anchor.trackingState}");
                    AnchorRevision++;
                    return true;
                }
            }
            int version = ++generation;
            Placing = true;
            try
            {
                var result = await anchors.TryAddAnchorAsync(pose);
                if (!this || version != generation || stillCurrent != null && !stillCurrent())
                {
                    if (result.status.IsSuccess() && result.value)
                        Destroy(result.value.gameObject);
                    return false;
                }
                if (!result.status.IsSuccess() || !result.value)
                    return false;
                anchor = result.value;
                attachedPlane = null;
                // A real height move replaces the soft correction; a same-place recovery (dy = 0) keeps it.
                if (dy != 0)
                    FloorOffset = 0;
                anchor.name = "Board anchor";
                boardRoot.SetPositionAndRotation(
                    anchor.transform.position + Vector3.up * FloorOffset,
                    Quaternion.Euler(0, anchor.transform.eulerAngles.y, 0)
                );
                if (old)
                    Destroy(old.gameObject);
                Debug.Log($"[BoardSetup] anchor replacement succeeded; offset={dy:F3}m state={anchor.trackingState}");
                AnchorRevision++;
                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[BoardSetup] anchor replacement kept old anchor: " + e.Message);
                return false;
            }
            finally
            {
                if (this && version == generation)
                    Placing = false;
            }
        }

        // AR planes are tracking data only: the scan shows its own accepted-cell dots, so the template's dotted plane
        // visual is never shown. Existing planes are hidden once and every later plane as it is added (no per-frame scan).
        bool planesHidden;

        public void HidePlanes()
        {
            if (planesHidden)
                return;
            if (!Planes)
                return;
            planesHidden = true;
            planes.trackablesChanged.AddListener(OnPlanesChanged);
            foreach (var plane in planes.trackables)
                Hide(plane);
        }

        void OnPlanesChanged(ARTrackablesChangedEventArgs<ARPlane> changes)
        {
            foreach (var plane in changes.added)
                Hide(plane);
        }

        static void Hide(ARPlane plane)
        {
            // The starter prefab's feathering listener also consumes the generated mesh.
            // Disable it before its producer, otherwise boundary events index an empty mesh.
            if (plane.GetComponent("ARFeatheredPlaneMeshVisualizer") is Behaviour feathering)
                feathering.enabled = false;
            // ARPlaneMeshVisualizer turns its renderer back on at every boundary change, so it is disabled too.
            var visualizer = plane.GetComponent<ARPlaneMeshVisualizer>();
            if (visualizer)
                visualizer.enabled = false;
            foreach (var r in plane.GetComponentsInChildren<Renderer>(true))
                r.enabled = false;
        }

        void OnDestroy()
        {
            if (planesHidden && planes)
                planes.trackablesChanged.RemoveListener(OnPlanesChanged);
        }

        /// <summary>Back to the opening: drop the board anchor so the next game start places it where the player then stands.</summary>
        public void ReleaseBoard()
        {
            generation++;
            if (anchor)
                Destroy(anchor.gameObject);
            anchor = null;
            attachedPlane = null;
            Placing = false;
            autoPlace = startCaptured = false;
            FloorOffset = 0;
            Say(BoardSetup.PreparingCamera, "카메라를 준비하는 중이에요");
        }

        public void PlaceBoard()
        {
            if (HasSurface)
                Watch(PlaceAt(surface), "board placement");
        }

        /// <summary>
        /// Lets a board task run without waiting for it. Nothing awaits these tasks, so a failure that escaped one would
        /// go unseen: it is written to the log here.
        /// </summary>
        static void Watch(Task task, string what) =>
            task.ContinueWith(
                failed => Debug.LogError($"[BoardSetup] {what} failed: {failed.Exception.GetBaseException()}"),
                TaskContinuationOptions.OnlyOnFaulted
            );

        async Task PlaceAt(Pose pose, ARPlane plane = null)
        {
            if (BoardPlaced || Placing || !anchors || anchors.subsystem == null || !anchors.subsystem.running)
                return;
            FloorOffset = 0;
            // Attached to the floor plane the board follows ARCore's later refinements of that plane's height.
            if (plane)
            {
                ARAnchor attached = null;
                try
                {
                    attached = anchors.AttachAnchor(plane, pose);
                }
                catch (System.Exception exception)
                {
                    Debug.LogWarning("[BoardSetup] plane attach failed: " + exception.Message);
                }
                if (attached)
                {
                    generation++;
                    anchor = attached;
                    anchor.name = "Board anchor";
                    attachedPlane = plane;
                    Say(BoardSetup.Placed, "기준점 배치 완료 · 바닥을 이어서 스캔해 주세요.");
                    Debug.Log(
                        $"[BoardSetup] board anchor attached to plane at ({pose.position.x:F2}, {pose.position.y:F2}, {pose.position.z:F2}) auto={autoPlace}"
                    );
                    Poll();
                    return;
                }
            }
            Placing = true;
            int version = ++generation;
            try
            {
                var result = await anchors.TryAddAnchorAsync(pose);
                if (!this || version != generation)
                {
                    if (result.status.IsSuccess() && result.value)
                        Destroy(result.value.gameObject);
                    return;
                }
                if (!result.status.IsSuccess() || !result.value)
                {
                    Say(BoardSetup.PlacementFailed, "배치 실패: 바닥을 다시 비춰 주세요.");
                    return;
                }
                if (anchor)
                    Destroy(anchor.gameObject);
                anchor = result.value;
                anchor.name = "Board anchor";
                Say(BoardSetup.Placed, "기준점 배치 완료 · 바닥을 이어서 스캔해 주세요.");
                Debug.Log(
                    $"[BoardSetup] board anchor placed at ({pose.position.x:F2}, {pose.position.y:F2}, {pose.position.z:F2}) auto={autoPlace}"
                );
                Poll();
            }
            catch (System.Exception exception)
            {
                if (this && version == generation)
                    Say(BoardSetup.PlacementFailed, "기준점 배치 오류: " + exception.Message);
            }
            finally
            {
                if (this && version == generation)
                    Placing = false;
            }
        }

        public bool Submit(HuntInputKind kind, BoardFrame frame, IHuntInputSink sink)
        {
            if (!Tracking)
                return false;
            Vector2 point = Pose.Ground;
            if (kind == HuntInputKind.ObstacleRequested)
            {
                if (!HasSurface)
                    return false;
                point = frame.GroundPoint(surface.position);
            }
            sink.Submit(new HuntInput(kind, ButtonSource, point, Pose, Time.realtimeSinceStartupAsDouble));
            return true;
        }

        void OnDisable()
        {
            generation++;
            if (anchor)
                Destroy(anchor.gameObject);
            anchor = null;
            HasSurface = false;
            Placing = false;
            startCaptured = false;
            FloorOffset = 0;
        }
    }
}
