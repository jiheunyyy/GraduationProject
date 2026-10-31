using MoleHunt.Prototype.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace MoleHunt.Prototype
{
    /// <summary>
    /// Game-field lighting (plan stage 1). Creates the only directional light the field has, follows ARCore's
    /// HDR light estimate when it is fresh, and lays a shadow-only receiver over the observed floor cells.
    /// Output only: it never reads input or changes game rules. The UI mole portrait keeps its own light.
    /// </summary>
    public sealed class FieldLighting : MonoBehaviour
    {
        public readonly FieldLightingState State = new FieldLightingState();
        PrototypeSettings settings;
        ARCameraManager cameraManager;
        Transform boardRoot;
        Light fieldLight;
        static readonly Quaternion DefaultRotation = Quaternion.Euler(50, -30, 0);
        // Render settings as they were before the first apply; restored when the feature is OFF or destroyed.
        AmbientMode savedAmbientMode; Color savedAmbientLight; SphericalHarmonicsL2 savedAmbientProbe; float savedAmbientIntensity;
        bool saved, applyingEstimate;
        // Latest estimate (targets); the light is eased towards them so frames never jump.
        Vector3 targetDirection = Vector3.down; Color targetColor = Color.white; float targetIntensity = 1;
        SphericalHarmonicsL2 targetProbe;
        readonly FieldLightingState directionAge = new FieldLightingState(), colorAge = new FieldLightingState(),
            brightnessAge = new FieldLightingState(), probeAge = new FieldLightingState();
        public void SetQuality(int level)
        {
            if (fieldLight) { fieldLight.shadows = level >= 2 ? LightShadows.None : LightShadows.Hard;
                fieldLight.shadowCustomResolution = level == 0 ? 512 : 256; }
            UpdateReceiverVisibility();
        }
        void UpdateReceiverVisibility()
        {
            if (!receiver) return;
            receiver.SetActive(fieldLight && fieldLight.enabled && receiverMesh && fieldLight.shadows != LightShadows.None);
        }
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static bool Valid(Color c) => Finite(c.r) && Finite(c.g) && Finite(c.b) && c.r >= 0 && c.g >= 0 && c.b >= 0;
        static bool Valid(SphericalHarmonicsL2 p)
        { for (int c = 0; c < 3; c++) for (int i = 0; i < 9; i++) if (!Finite(p[c, i])) return false; return true; }
        public Vector3? EstimatedDirection { get; private set; }
        public Color? EstimatedColor { get; private set; }
        public float? EstimatedBrightness { get; private set; }
        public bool EstimatedProbe { get; private set; }
        public FieldLightingMode Mode { get; private set; }
        public float AppliedIntensity => fieldLight ? fieldLight.intensity : 0;
        public Vector3 AppliedDirection => fieldLight ? fieldLight.transform.forward : Vector3.zero;
        public bool ShadowReceiverVisible => receiver && receiver.activeSelf;
        GameObject receiver; Mesh receiverMesh; Material receiverMaterial;
        public float ShadowStrength
        {
            get => receiverMaterial ? receiverMaterial.GetFloat(ShadowStrengthId) : 0;
            set { if (receiverMaterial) receiverMaterial.SetFloat(ShadowStrengthId, Mathf.Clamp01(value)); }
        }
        static readonly int ShadowStrengthId = Shader.PropertyToID("_ShadowStrength");
        public bool Enabled
        {
            get => State.Enabled;
            set { State.Enabled = value; Apply(0); }
        }

        public void Initialize(PrototypeSettings configuration, ARCameraManager manager, Transform board)
        {
            settings = configuration; cameraManager = manager; boardRoot = board;
            State.Enabled = settings.fieldLightingEnabled; State.TimeoutSeconds = settings.lightEstimationTimeoutSeconds;
            SaveRenderSettings();
            fieldLight = new GameObject("Field Light").AddComponent<Light>();
            fieldLight.transform.SetParent(transform, false);
            fieldLight.type = LightType.Directional; fieldLight.shadows = LightShadows.Hard;   // hard: one shadow pass less work on the phone (heat review 2026-10-31)
            fieldLight.cullingMask = FieldLightingState.CullingMask(MolePortrait.Layer);
            fieldLight.transform.rotation = DefaultRotation; fieldLight.color = Color.white;
            fieldLight.intensity = settings.defaultLightIntensity;
            var shader = Shader.Find("MoleHunt/ShadowReceiver");
            if (shader)
            {
                receiverMaterial = new Material(shader) { name = "Shadow receiver" };
                receiverMaterial.SetFloat(ShadowStrengthId, settings.shadowStrength);
                receiver = new GameObject("Shadow receiver (observed cells)", typeof(MeshFilter), typeof(MeshRenderer));
                receiver.transform.SetParent(boardRoot, false);
                var renderer = receiver.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = receiverMaterial; renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = true;
                receiver.SetActive(false);
            }
            else Debug.LogWarning("[FieldLighting] MoleHunt/ShadowReceiver shader missing; no floor shadows.");
            if (cameraManager)
            {
                cameraManager.requestedLightEstimation = LightEstimation.MainLightDirection | LightEstimation.MainLightIntensity | LightEstimation.AmbientSphericalHarmonics;
                cameraManager.frameReceived += OnFrame;
            }
            Apply(0);
        }

        /// <summary>The receiver covers exactly the observed cells, so no shadow lands on unscanned floor or walls.</summary>
        public void SetGrid(FloorGrid grid)
        {
            if (!receiver) return;
            if (receiverMesh) { Destroy(receiverMesh); receiverMesh = null; }
            if (grid == null) { receiver.SetActive(false); return; }
            receiverMesh = PrototypeBoardView.BuildCellMesh("Shadow receiver", grid, 0, .003f, 0);
            receiver.GetComponent<MeshFilter>().sharedMesh = receiverMesh;
            Apply(0);
        }

        void OnFrame(ARCameraFrameEventArgs args)
        {
            var e = args.lightEstimation; bool any = false;
            double now = Time.realtimeSinceStartupAsDouble;
            if (e.mainLightDirection.HasValue && Finite(e.mainLightDirection.Value.sqrMagnitude) && e.mainLightDirection.Value.sqrMagnitude > .0001f)
            { targetDirection = e.mainLightDirection.Value.normalized; directionAge.Estimate(now); any = true; }
            if (e.mainLightColor.HasValue && Valid(e.mainLightColor.Value))
            { targetColor = e.mainLightColor.Value; colorAge.Estimate(now); any = true; }
            if (e.averageMainLightBrightness.HasValue && Finite(e.averageMainLightBrightness.Value) && e.averageMainLightBrightness.Value >= 0)
            {
                EstimatedBrightness = e.averageMainLightBrightness.Value;
                // Compress highlights without flattening the whole bright-room range at a hard cap.
                float raw = EstimatedBrightness.Value * settings.lightIntensityScale;
                float maximum = Mathf.Max(.15f, settings.lightIntensityMax);
                targetIntensity = Mathf.Lerp(.15f, maximum, 1 - Mathf.Exp(-Mathf.Max(0, raw) / maximum));
                brightnessAge.Estimate(now); any = true;
            }
            if (e.ambientSphericalHarmonics.HasValue && Valid(e.ambientSphericalHarmonics.Value))
            { targetProbe = e.ambientSphericalHarmonics.Value * settings.ambientIntensityScale; probeAge.Estimate(now); any = true; }
            if (any) State.Estimate(now);
        }

        void Update() => Apply(Time.unscaledDeltaTime);

        void Apply(float dt)
        {
            if (!fieldLight) return;
            double now = Time.realtimeSinceStartupAsDouble;
            directionAge.TimeoutSeconds = colorAge.TimeoutSeconds = brightnessAge.TimeoutSeconds = probeAge.TimeoutSeconds = State.TimeoutSeconds;
            bool direction = directionAge.HasEstimate(now), color = colorAge.HasEstimate(now),
                brightness = brightnessAge.HasEstimate(now), probe = probeAge.HasEstimate(now);
            EstimatedDirection = direction ? targetDirection : (Vector3?)null;
            EstimatedColor = color ? targetColor : (Color?)null;
            if (!brightness) EstimatedBrightness = null;
            EstimatedProbe = probe;
            Mode = State.Mode(now);
            bool on = Mode != FieldLightingMode.Off;
            fieldLight.enabled = on;
            UpdateReceiverVisibility();
            if (!on) { RestoreRenderSettings(); return; }
            float k = dt <= 0 ? 1 : 1 - Mathf.Exp(-settings.lightLerpSpeed * dt);
            var rotation = direction ? Quaternion.LookRotation(targetDirection, Mathf.Abs(Vector3.Dot(targetDirection, Vector3.up)) > .99f ? Vector3.forward : Vector3.up) : DefaultRotation;
            fieldLight.transform.rotation = Quaternion.Slerp(fieldLight.transform.rotation, rotation, k);
            fieldLight.color = Color.Lerp(fieldLight.color, color ? targetColor : Color.white, k);
            fieldLight.intensity = Mathf.Lerp(fieldLight.intensity, brightness ? targetIntensity : settings.defaultLightIntensity, k);
            if (probe || applyingEstimate)
            {
                RenderSettings.ambientMode = AmbientMode.Custom;
                RenderSettings.ambientProbe = Lerp(RenderSettings.ambientProbe, probe ? targetProbe : savedAmbientProbe, k);
                applyingEstimate = true;
                if (!probe && probeAge.EstimateAge(now) > State.TimeoutSeconds + 2) RestoreRenderSettings();
            }
        }
        void OnApplicationPause(bool paused)
        {
            if (!paused) return;
            State.Reset(); directionAge.Reset(); colorAge.Reset(); brightnessAge.Reset(); probeAge.Reset();
        }

        static SphericalHarmonicsL2 Lerp(SphericalHarmonicsL2 a, SphericalHarmonicsL2 b, float t) => a * (1 - t) + b * t;

        void SaveRenderSettings()
        {
            if (saved) return;
            savedAmbientMode = RenderSettings.ambientMode; savedAmbientLight = RenderSettings.ambientLight;
            savedAmbientProbe = RenderSettings.ambientProbe; savedAmbientIntensity = RenderSettings.ambientIntensity; saved = true;
        }
        void RestoreRenderSettings()
        {
            if (!saved) return;
            RenderSettings.ambientMode = savedAmbientMode; RenderSettings.ambientLight = savedAmbientLight;
            RenderSettings.ambientProbe = savedAmbientProbe; RenderSettings.ambientIntensity = savedAmbientIntensity;
            applyingEstimate = false;
        }

        void OnDisable() { RestoreRenderSettings(); if (fieldLight) fieldLight.enabled = false; if (receiver) receiver.SetActive(false); }
        void OnDestroy()
        {
            if (cameraManager) cameraManager.frameReceived -= OnFrame;
            RestoreRenderSettings();
            if (receiverMesh) Destroy(receiverMesh);
            if (receiverMaterial) Destroy(receiverMaterial);
        }
    }
}
