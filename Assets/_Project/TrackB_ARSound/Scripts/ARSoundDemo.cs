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
        string message = "Move the phone slowly to find a floor.";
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
            message = "Anchoring sound to the floor...";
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
                    message = "Anchor failed. Scan the floor and try again.";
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
                message = "Sound placed. Hide the marker, turn and listen.";
            }
            catch (System.Exception exception)
            {
                if (this != null) message = "Placement failed: " + exception.Message;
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
            message = "Source cleared. Aim at the floor to place again.";
        }

        void OnDisable()
        {
            ClearSource();
            Screen.sleepTimeout = previousSleep;
        }

        void OnGUI()
        {
            float scale = DemoGui.Begin(420, 880);
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            DemoGui.Panel(new Rect(12, 20, width - 24, 140));
            DemoGui.Label(new Rect(26, 29, width - 52, 32), "TRACK B / AR SOUND LAB", 23, new Color(0.36f, 0.94f, 0.8f));
            DemoGui.Label(new Rect(26, 68, width - 52, 55), $"AR: {ARSession.state}\nPlanes: {planes.trackables.count}  |  {ARSession.notTrackingReason}", 16);
            DemoGui.Label(new Rect(26, 122, width - 52, 32), HasSurface ? "Floor found at crosshair" : "Scan a textured, well-lit floor", 16, Color.yellow);
            DemoGui.Label(new Rect(width / 2 - 10, height / 2 - 20, 40, 40), "+", 30, HasSurface ? Color.cyan : Color.white);
            float top = height - 406;
            DemoGui.Panel(new Rect(12, top, width - 24, 390));
            DemoGui.Label(new Rect(26, top + 8, width - 52, 49), message, 16);
            float half = (width - 64) / 2;
            GUI.enabled = HasSurface && !placing;
            if (GUI.Button(new Rect(26, top + 64, half, 44), Beacon ? "Move sound here" : "Place sound")) PlaceAtCrosshair();
            GUI.enabled = !placing && Beacon;
            if (GUI.Button(new Rect(38 + half, top + 64, half, 44), "Clear source")) ClearSource();
            GUI.enabled = true;
            if (GUI.Button(new Rect(26, top + 116, half, 42), showMarker ? "Marker: ON" : "Marker: OFF")) showMarker = !showMarker;
            if (GUI.Button(new Rect(38 + half, top + 116, half, 42), showPlanes ? "Planes: ON" : "Planes: OFF")) showPlanes = !showPlanes;
            string modeName = audioMode == DetectionAudioMode.SpatialAndDirectional ? "3D + directional" : audioMode == DetectionAudioMode.SpatialOnly ? "3D only" : "Directional mono";
            if (GUI.Button(new Rect(26, top + 166, width - 52, 42), "Audio: " + modeName)) audioMode = (DetectionAudioMode)(((int)audioMode + 1) % 3);
            DemoGui.Label(new Rect(26, top + 216, 132, 28), $"Volume {volume:0.00}", 16);
            volume = GUI.HorizontalSlider(new Rect(162, top + 226, width - 196, 24), volume, 0, 1);
            if (GUI.Button(new Rect(26, top + 254, width - 52, 36), diagnostics ? "Measurements: ON" : "Measurements: OFF")) diagnostics = !diagnostics;
            if (GUI.Button(new Rect(26, top + 298, width - 52, 36), useHrtf ? "HRTF: ON (headphones)" : "HRTF: OFF (Unity panning)")) useHrtf = !useHrtf;
            if (GUI.Button(new Rect(26, top + 342, width - 52, 36), useVibration ? "Vibration: ON" : "Vibration: OFF"))
            {
                useVibration = !useVibration;
                if (!useVibration && Haptics) Haptics.Stop();
            }
            if (diagnostics && Beacon)
            {
                DemoGui.Panel(new Rect(12, 170, width - 24, 130));
                DemoGui.Label(new Rect(26, 180, width - 52, 118), $"Distance {Beacon.Distance:0.00} m / Bearing {Beacon.Angle:0} deg\nHRTF active: {Beacon.HrtfActive} / Gain {Beacon.EstimatedGain:0.00}\nAnchor: {(anchor ? anchor.trackingState.ToString() : "none")}\nVibration: {(Haptics ? Haptics.CurrentStrength : 0):P0} / Audio {(Haptics ? Haptics.OutputRms : 0):0.000}", 17);
            }
            DemoGui.End();
        }
    }
}
