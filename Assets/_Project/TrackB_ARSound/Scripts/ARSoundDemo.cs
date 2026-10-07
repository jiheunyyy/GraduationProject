using System.Collections.Generic;
using MoleHunt.Shared;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace MoleHunt.TrackB
{
    public sealed class ARSoundDemo : MonoBehaviour
    {
        public Camera arCamera;
        public ARRaycastManager raycasts;
        public ARPlaneManager planes;
        public ARAnchorManager anchors;
        public Material markerMaterial;
        public bool diagnostics;
        public bool showMarker = true;
        public bool showPlanes = true;
        public DetectionAudioMode audioMode;
        public bool useHrtf = true;
        [Range(0, 1)] public float volume = 0.45f;
        public bool useVibration = true;
        [Range(0, 1)] public float vibrationStrength = 0.85f;
        public DirectionalBeacon Beacon { get; private set; }
        public DistanceHaptics Haptics { get; private set; }
        public bool HasSurface { get; private set; }
        readonly List<ARRaycastHit> hits = new List<ARRaycastHit>();
        ARAnchor anchor;
        GameObject marker;
        Pose surfacePose;
        bool placing;
        int placementVersion;
        string message = "휴대폰을 천천히 움직여 바닥을 인식하세요.";
        int previousSleep;

        void OnEnable()
        {
            previousSleep = Screen.sleepTimeout;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }

        void Update()
        {
            bool tracked = ARSession.state == ARSessionState.SessionTracking;
            HasSurface = tracked && raycasts.Raycast(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f),
                hits, TrackableType.PlaneWithinPolygon);
            if (HasSurface) surfacePose = hits[0].pose;
            if (Beacon)
            {
                Beacon.mode = audioMode;
                Beacon.masterVolume = volume;
                Beacon.useHrtf = useHrtf;
                Beacon.signalEnabled = tracked && anchor && anchor.trackingState == TrackingState.Tracking;
                if (Haptics)
                {
                    Haptics.vibrationEnabled = useVibration;
                    Haptics.maximumStrength = vibrationStrength;
                }
            }
            if (marker) marker.SetActive(showMarker);
            foreach (var plane in planes.trackables)
                foreach (var renderer in plane.GetComponentsInChildren<Renderer>()) renderer.enabled = showPlanes;
        }

        public async void PlaceAtCrosshair()
        {
            if (!HasSurface || placing || anchors.subsystem == null || !anchors.subsystem.running) return;
            placing = true;
            int version = ++placementVersion;
            Pose pose = surfacePose;
            message = "바닥에 음원을 배치하는 중입니다...";
            try
            {
                var result = await anchors.TryAddAnchorAsync(pose);
                if (this == null || version != placementVersion)
                {
                    if (result.status.IsSuccess() && result.value) Destroy(result.value.gameObject);
                    return;
                }
                if (!result.status.IsSuccess() || !result.value)
                {
                    message = "배치하지 못했습니다. 바닥을 인식한 뒤 다시 시도하세요.";
                    return;
                }
                if (Haptics) Haptics.enabled = false;
                if (anchor) Destroy(anchor.gameObject);
                anchor = result.value;
                anchor.name = "Tracked sound anchor";
                var sound = new GameObject("Hidden sound source");
                sound.transform.SetParent(anchor.transform, false);
                sound.transform.localPosition = Vector3.up * 0.08f;
                Beacon = sound.AddComponent<DirectionalBeacon>();
                Beacon.groundProximity = true;
                Beacon.nearDistance = 0.2f;
                Beacon.farDistance = 3f;
                Beacon.nearFieldRadius = 0.35f;
                Beacon.listener = arCamera.transform;
                Beacon.mode = audioMode;
                Beacon.masterVolume = volume;
                Beacon.useHrtf = useHrtf;
                Beacon.signalEnabled = false; // Enable sound and vibration only after a tracking check.
                Haptics = sound.AddComponent<DistanceHaptics>();
                Haptics.vibrationEnabled = useVibration;
                Haptics.maximumStrength = vibrationStrength;
                marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                marker.name = "Optional source marker";
                marker.transform.SetParent(sound.transform, false);
                marker.transform.localScale = Vector3.one * 0.16f;
                marker.GetComponent<Renderer>().sharedMaterial = markerMaterial;
                Destroy(marker.GetComponent<Collider>());
                message = "음원을 배치했습니다. 표시를 끄고 방향을 바꾸며 소리를 들어보세요.";
            }
            catch (System.Exception exception)
            {
                if (this != null) message = "음원 배치 중 오류가 발생했습니다. 다시 시도하세요.";
                Debug.LogException(exception);
            }
            finally { if (this != null) placing = false; }
        }

        public void ClearSource()
        {
            placementVersion++;
            if (Haptics) Haptics.enabled = false;
            if (anchor) Destroy(anchor.gameObject);
            anchor = null;
            Beacon = null;
            Haptics = null;
            marker = null;
            message = "음원을 제거했습니다. 바닥을 조준해 다시 배치하세요.";
        }

        void OnDisable()
        {
            ClearSource();
            Screen.sleepTimeout = previousSleep;
        }

        static string SessionLabel(ARSessionState state) => state switch
        {
            ARSessionState.None => "시작 전",
            ARSessionState.Unsupported => "지원하지 않는 기기",
            ARSessionState.CheckingAvailability => "지원 여부 확인 중",
            ARSessionState.NeedsInstall => "AR 서비스 설치 필요",
            ARSessionState.Installing => "AR 서비스 설치 중",
            ARSessionState.Ready => "준비 완료",
            ARSessionState.SessionInitializing => "공간 인식 중",
            ARSessionState.SessionTracking => "추적 중",
            _ => "상태 확인 중"
        };

        static string TrackingReasonLabel(NotTrackingReason reason) => reason switch
        {
            NotTrackingReason.None => "정상",
            NotTrackingReason.Initializing => "초기화 중",
            NotTrackingReason.Relocalizing => "위치 재인식 중",
            NotTrackingReason.InsufficientLight => "빛이 부족합니다",
            NotTrackingReason.InsufficientFeatures => "바닥 무늬가 부족합니다",
            NotTrackingReason.ExcessiveMotion => "천천히 움직여주세요",
            NotTrackingReason.Unsupported => "추적 미지원",
            _ => "추적 상태를 확인하세요"
        };

        static string AnchorLabel(TrackingState state) => state switch
        {
            TrackingState.Tracking => "추적 중",
            TrackingState.Limited => "추적 제한",
            _ => "추적되지 않음"
        };

        void OnGUI()
        {
            float scale = DemoGui.Begin(420, 880);
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            DemoGui.Panel(new Rect(12, 20, width - 24, 104));
            DemoGui.Label(new Rect(26, 29, width - 52, 32), "트랙 B / AR 음향 탐색", 23, new Color(0.36f, 0.94f, 0.8f));
            DemoGui.Label(new Rect(26, 68, width - 52, 55), $"AR: {SessionLabel(ARSession.state)}\n인식한 평면: {planes.trackables.count} | {TrackingReasonLabel(ARSession.notTrackingReason)}", 16);
            DemoGui.Label(new Rect(width / 2 - 10, height / 2 - 20, 40, 40), "+", 30, HasSurface ? Color.cyan : Color.white);
            float top = height - 406;
            DemoGui.Panel(new Rect(12, top, width - 24, 390));
            DemoGui.Label(new Rect(26, top + 8, width - 52, 49), message, 16);
            float half = (width - 64) / 2;
            GUI.enabled = HasSurface && !placing;
            if (GUI.Button(new Rect(26, top + 64, half, 44), Beacon ? "여기로 이동" : "음원 배치")) PlaceAtCrosshair();
            GUI.enabled = !placing && Beacon;
            if (GUI.Button(new Rect(38 + half, top + 64, half, 44), "음원 제거")) ClearSource();
            GUI.enabled = true;
            if (GUI.Button(new Rect(26, top + 116, half, 42), showMarker ? "음원 표시: 켜짐" : "음원 표시: 꺼짐")) showMarker = !showMarker;
            if (GUI.Button(new Rect(38 + half, top + 116, half, 42), showPlanes ? "바닥 표시: 켜짐" : "바닥 표시: 꺼짐")) showPlanes = !showPlanes;
            string modeName = audioMode == DetectionAudioMode.SpatialAndDirectional ? "공간음향 + 방향 음량" : audioMode == DetectionAudioMode.SpatialOnly ? "공간음향만" : "방향 음량 / 모노";
            if (GUI.Button(new Rect(26, top + 166, width - 52, 42), "소리: " + modeName)) audioMode = (DetectionAudioMode)(((int)audioMode + 1) % 3);
            DemoGui.Label(new Rect(26, top + 216, 132, 28), $"음량 {volume:0.00}", 16);
            volume = GUI.HorizontalSlider(new Rect(162, top + 226, width - 196, 24), volume, 0, 1);
            if (GUI.Button(new Rect(26, top + 254, width - 52, 36), diagnostics ? "측정 정보: 켜짐" : "측정 정보: 꺼짐")) diagnostics = !diagnostics;
            if (GUI.Button(new Rect(26, top + 298, width - 52, 36), useHrtf ? "HRTF: 켜짐 / 이어폰 사용" : "HRTF: 꺼짐 / 기본 좌우 음향")) useHrtf = !useHrtf;
            if (GUI.Button(new Rect(26, top + 342, width - 52, 36), useVibration ? "진동: 켜짐" : "진동: 꺼짐"))
            {
                useVibration = !useVibration;
                if (!useVibration && Haptics) Haptics.Stop();
            }
            if (diagnostics && Beacon)
            {
                DemoGui.Panel(new Rect(12, 170, width - 24, 130));
                DemoGui.Label(new Rect(26, 180, width - 52, 118), $"거리 {Beacon.Distance:0.00}m / 방향 {Beacon.Angle:0}도\nHRTF: {DemoGui.OnOff(Beacon.HrtfActive)} / 음량 계수 {Beacon.EstimatedGain:0.00}\n앵커: {(anchor ? AnchorLabel(anchor.trackingState) : "없음")}\n진동: {(Haptics ? Haptics.CurrentStrength : 0):P0} / 소리 크기 {(Haptics ? Haptics.OutputRms : 0):0.000}", 17);
            }
            DemoGui.End();
        }
    }
}
