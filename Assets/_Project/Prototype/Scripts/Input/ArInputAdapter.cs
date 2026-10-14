using System.Collections.Generic;
using MoleHunt.Prototype.Core;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace MoleHunt.Prototype
{
    public sealed class ArInputAdapter : MonoBehaviour
    {
        public Camera playerCamera;
        public ARRaycastManager raycasts;
        public ARAnchorManager anchors;
        public Transform boardRoot;
        readonly List<ARRaycastHit> hits = new List<ARRaycastHit>();
        ARAnchor anchor;
        Pose surface;
        int generation;
        public bool HasSurface { get; private set; }
        public bool Placing { get; private set; }
        public bool BoardPlaced => anchor != null;
        public bool Tracking => ARSession.state == ARSessionState.SessionTracking
            && anchor && anchor.trackingState == TrackingState.Tracking;
        public string Status { get; private set; } = "바닥을 비춰 기준점 배치를 준비하세요.";
        public PlayerPose Pose { get; private set; }

        public void Poll()
        {
            HasSurface = ARSession.state == ARSessionState.SessionTracking && raycasts
                && raycasts.Raycast(new Vector2(Screen.width * .5f, Screen.height * .5f), hits, TrackableType.PlaneWithinPolygon);
            if (HasSurface)
            {
                surface = hits[0].pose;
                HasSurface = Vector3.Dot(surface.rotation * Vector3.up, Vector3.up) > .98f;
            }
            if (anchor)
            {
                // Keep the board horizontal and metre-scaled while accepting anchor translation/yaw corrections.
                boardRoot.SetPositionAndRotation(anchor.transform.position, Quaternion.Euler(0, anchor.transform.eulerAngles.y, 0));
                var frame = new BoardFrame(boardRoot.position, boardRoot.eulerAngles.y);
                Pose = new PlayerPose(frame.ToLocal(playerCamera.transform.position), frame.LocalRotation(playerCamera.transform.rotation), Tracking, playerCamera.projectionMatrix);
            }
        }

        public async void PlaceBoard()
        {
            if (BoardPlaced || !HasSurface || Placing || !anchors || anchors.subsystem == null || !anchors.subsystem.running) return;
            Placing = true;
            int version = ++generation;
            try
            {
                var result = await anchors.TryAddAnchorAsync(surface);
                if (!this || version != generation)
                {
                    if (result.status.IsSuccess() && result.value) Destroy(result.value.gameObject);
                    return;
                }
                if (!result.status.IsSuccess() || !result.value) { Status = "배치 실패: 바닥을 다시 비춰 주세요."; return; }
                if (anchor) Destroy(anchor.gameObject);
                anchor = result.value;
                anchor.name = "Prototype board anchor";
                Status = "기준점 배치 완료 · 바닥을 이어서 스캔하세요.";
                Poll();
            }
            catch (System.Exception exception) { if (this) Status = "기준점 배치 오류: " + exception.Message; }
            finally { if (this) Placing = false; }
        }

        public bool Submit(PrototypeInputKind kind, IPrototypeInputSink sink)
        {
            if (!Tracking) return false;
            Vector2 point = Pose.Ground;
            if (kind == PrototypeInputKind.ObstacleRequested)
            {
                if (!HasSurface) return false;
                point = new BoardFrame(boardRoot.position, boardRoot.eulerAngles.y).GroundPoint(surface.position);
            }
            sink.Submit(new PrototypeInput(kind, PrototypeInputSource.PhoneButton, point, Pose, Time.realtimeSinceStartupAsDouble));
            return true;
        }

        void OnDisable()
        {
            generation++;
            if (anchor) Destroy(anchor.gameObject);
            anchor = null; HasSurface = false; Placing = false;
        }
    }
}
