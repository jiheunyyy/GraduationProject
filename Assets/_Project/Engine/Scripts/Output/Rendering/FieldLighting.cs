using ArHunt.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ArHunt
{
    /// <summary>
    /// Fixed-direction field lighting with bounded brightness/color from the confirmed scan.
    /// Scene ambient light and portrait illumination are never replaced by camera estimates.
    /// Output only: it never reads input or changes game rules. The UI mole portrait keeps its own light.
    /// </summary>
    public sealed class FieldLighting : MonoBehaviour
    {
        public readonly FieldLightingState State = new FieldLightingState();
        GameSettings settings;
        ARCameraManager cameraManager;
        Transform boardRoot;
        internal Light fieldLight;
        Light previousSun;
        static readonly Quaternion DefaultRotation = Quaternion.Euler(50, -30, 0);
        const LightEstimation MeasurementRequest = LightEstimation.AmbientIntensity | LightEstimation.AmbientColor;
        LightEstimation previousRequest;

        public void SetQuality(int level)
        {
            if (fieldLight)
            {
                fieldLight.shadows = level >= 2 ? LightShadows.None : LightShadows.Hard;
                fieldLight.shadowCustomResolution = level == 0 ? 512 : 256;
            }
            UpdateReceiverVisibility();
        }

        void UpdateReceiverVisibility()
        {
            if (!receiver)
                return;
            receiver.SetActive(
                fieldLight && fieldLight.enabled && receiverMesh && fieldLight.shadows != LightShadows.None
            );
        }

        public string MeasurementSummary => State.Locked ? State.Snapshot : State.Summary();
        public string EstimateSource =>
            cameraManager ? cameraManager.currentLightEstimation.ToString() : "PC-no-estimate";
        public bool AmbientSupported =>
            cameraManager
            && cameraManager.subsystem != null
            && cameraManager.subsystem.subsystemDescriptor.supportsWorldTrackingAmbientIntensityLightEstimation;
        public Color AppliedColor => fieldLight ? fieldLight.color : Color.white;
        public string Policy => cameraManager ? "BoundedScanSnapshot" : "Fixed";
        public FieldLightingMode Mode => !cameraManager && State.Enabled ? FieldLightingMode.Default : State.Mode;
        public string MeasurementStatus =>
            !State.Enabled ? "조명 꺼짐"
            : !cameraManager ? "기본 조명 · 측정 미지원"
            : $"{Policy}/{Mode}";
        public float AppliedIntensity => fieldLight ? fieldLight.intensity : 0;
        public Vector3 AppliedDirection => fieldLight ? fieldLight.transform.forward : Vector3.zero;
        public bool ShadowReceiverVisible => receiver && receiver.activeSelf;
        GameObject receiver;
        Mesh receiverMesh;
        Material receiverMaterial;
        public float ShadowStrength
        {
            get => receiverMaterial ? receiverMaterial.GetFloat(ShadowStrengthId) : 0;
            set
            {
                if (receiverMaterial)
                    receiverMaterial.SetFloat(ShadowStrengthId, Mathf.Clamp01(value));
            }
        }
        static readonly int ShadowStrengthId = Shader.PropertyToID("_ShadowStrength");
        public bool Enabled
        {
            get => State.Enabled;
            set
            {
                State.Enabled = value;
                Apply(0);
            }
        }

        public void Initialize(GameSettings configuration, ARCameraManager manager, Transform board)
        {
            settings = configuration;
            cameraManager = manager;
            boardRoot = board;
            State.Enabled = settings.fieldLightingEnabled;
            previousSun = RenderSettings.sun;
            fieldLight = new GameObject("Field Light").AddComponent<Light>();
            fieldLight.transform.SetParent(transform, false);
            fieldLight.type = LightType.Directional;
            fieldLight.shadows = LightShadows.Hard; // hard: one shadow pass less work on the phone (heat review 2026-10-31)
            fieldLight.cullingMask = FieldLightingState.CullingMask(MonsterPortrait.Layer);
            fieldLight.transform.rotation = DefaultRotation;
            fieldLight.color = Color.white;
            fieldLight.intensity = settings.defaultLightIntensity;
            // Without an explicit sun, Unity can switch to the brighter portrait light when
            // thermal quality disables field shadows. Additional lights are disabled in our
            // URP asset, so that switch leaves every field object without direct lighting.
            RenderSettings.sun = fieldLight;
            var shader = Shader.Find(EngineResources.ShadowReceiverShader);
            if (shader)
            {
                receiverMaterial = new Material(shader) { name = "Shadow receiver" };
                receiverMaterial.SetFloat(ShadowStrengthId, settings.shadowStrength);
                receiver = new GameObject("Shadow receiver (observed cells)", typeof(MeshFilter), typeof(MeshRenderer));
                receiver.transform.SetParent(boardRoot, false);
                var renderer = receiver.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = receiverMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = true;
                receiver.SetActive(false);
            }
            else
                Debug.LogWarning("[FieldLighting] ArHunt/ShadowReceiver shader missing; no floor shadows.");
            if (cameraManager)
            {
                previousRequest = cameraManager.requestedLightEstimation;
                cameraManager.requestedLightEstimation = MeasurementRequest;
                cameraManager.frameReceived += OnFrame;
            }
            Apply(0);
        }

        /// <summary>The receiver covers exactly the observed cells, so no shadow lands on unscanned floor or walls.</summary>
        public void SetGrid(FloorGrid grid)
        {
            if (!receiver)
                return;
            if (receiverMesh)
            {
                Destroy(receiverMesh);
                receiverMesh = null;
            }
            if (grid == null)
            {
                receiver.SetActive(false);
                return;
            }
            // Match the AR objects/contact shadows: the depth camera can otherwise occlude
            // a receiver only 3 mm above the estimated floor while the lifted objects remain visible.
            float lift = cameraManager && settings.arOcclusion ? settings.holeOcclusionLift : 0;
            receiverMesh = BoardView.BuildCellMesh("Shadow receiver", grid, 0, lift + .003f, 0);
            receiver.GetComponent<MeshFilter>().sharedMesh = receiverMesh;
            Apply(0);
        }

        public void BeginScanMeasurement()
        {
            State.Begin();
            Apply(0);
        }

        public void ClearMeasurement()
        {
            State.Clear();
            Apply(0);
        }

        public void ResumeScanMeasurement()
        {
            State.Unlock();
            Apply(0);
        }

        public void LockMeasurement()
        {
            if (State.Locked)
                return;
            State.Lock();
            Apply(0);
            Debug.Log(
                $"[FieldLighting] locked request={MeasurementRequest} current={EstimateSource} supported={AmbientSupported} {MeasurementSummary}"
            );
        }

        internal void OnFrame(ARCameraFrameEventArgs args)
        {
            if (!isActiveAndEnabled)
                return;
            CollectFrame(args, Time.realtimeSinceStartupAsDouble, ARSession.state == ARSessionState.SessionTracking);
        }

        internal void CollectFrame(ARCameraFrameEventArgs args, double now, bool tracked)
        {
            var e = args.lightEstimation;
            State.Observe(e.averageBrightness, e.colorCorrection, args.timestampNs, now, tracked);
        }

        void Update() => Apply(0);

        void Apply(float dt)
        {
            if (!fieldLight)
                return;
            fieldLight.enabled = isActiveAndEnabled && State.Enabled;
            UpdateReceiverVisibility();
            fieldLight.intensity = settings.defaultLightIntensity * (State.Locked ? State.BrightnessScale : 1);
            fieldLight.color = State.Locked ? State.Tint : Color.white;
            // Keep the scene ambient probe, direction and explicit main-light selection independent of estimates.
        }

        void OnApplicationPause(bool paused) => State.Pause(paused, Time.realtimeSinceStartupAsDouble);

        void OnDisable()
        {
            State.Pause(true, Time.realtimeSinceStartupAsDouble);
            if (fieldLight)
                fieldLight.enabled = false;
            if (receiver)
                receiver.SetActive(false);
        }

        void OnEnable() => State.Pause(false, Time.realtimeSinceStartupAsDouble);

        void OnDestroy()
        {
            if (RenderSettings.sun == fieldLight)
                RenderSettings.sun = previousSun;
            if (cameraManager)
            {
                cameraManager.frameReceived -= OnFrame;
                if (cameraManager.requestedLightEstimation == MeasurementRequest)
                    cameraManager.requestedLightEstimation = previousRequest;
            }
            if (receiverMesh)
                Destroy(receiverMesh);
            if (receiverMaterial)
                Destroy(receiverMaterial);
        }
    }
}
