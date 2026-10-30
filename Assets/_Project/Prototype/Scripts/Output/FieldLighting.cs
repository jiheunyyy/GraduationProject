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
        SphericalHarmonicsL2 targetProbe; bool hasProbe;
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
            if (e.mainLightDirection.HasValue && e.mainLightDirection.Value.sqrMagnitude > .0001f)
            { targetDirection = e.mainLightDirection.Value.normalized; EstimatedDirection = targetDirection; any = true; }
            if (e.mainLightColor.HasValue) { targetColor = e.mainLightColor.Value; EstimatedColor = targetColor; any = true; }
            if (e.averageMainLightBrightness.HasValue)
            { EstimatedBrightness = e.averageMainLightBrightness.Value; targetIntensity = Mathf.Min(settings.lightIntensityMax, EstimatedBrightness.Value * settings.lightIntensityScale); any = true; }
            // The ambient probe is scaled down: the phone's auto exposure shows the real room darker than the estimate
            // lights the virtual objects, so with the raw probe the objects look lit from nowhere (device test 2026-10-31).
            if (e.ambientSphericalHarmonics.HasValue) { targetProbe = e.ambientSphericalHarmonics.Value * settings.ambientIntensityScale; hasProbe = true; EstimatedProbe = true; any = true; }
            if (any) State.Estimate(Time.realtimeSinceStartupAsDouble);
        }

        void Update() => Apply(Time.deltaTime);

        void Apply(float dt)
        {
            if (!fieldLight) return;
            Mode = State.Mode(Time.realtimeSinceStartupAsDouble);
            bool on = Mode != FieldLightingMode.Off;
            fieldLight.enabled = on;
            if (receiver) receiver.SetActive(on && receiverMesh);
            if (!on) { RestoreRenderSettings(); return; }
            // Exponential ease: the same visual speed whatever the frame rate; dt 0 snaps (toggle, first apply).
            float k = dt <= 0 ? 1 : 1 - Mathf.Exp(-settings.lightLerpSpeed * dt);
            if (Mode == FieldLightingMode.Estimated)
            {
                fieldLight.transform.rotation = Quaternion.Slerp(fieldLight.transform.rotation, Quaternion.LookRotation(targetDirection), k);
                fieldLight.color = Color.Lerp(fieldLight.color, targetColor, k);
                fieldLight.intensity = Mathf.Lerp(fieldLight.intensity, targetIntensity, k);
                if (hasProbe)
                {
                    RenderSettings.ambientMode = AmbientMode.Custom;
                    RenderSettings.ambientProbe = applyingEstimate ? Lerp(RenderSettings.ambientProbe, targetProbe, k) : targetProbe;
                    applyingEstimate = true;
                }
            }
            else
            {
                // Default: the light eases back to its fixed pose and the ambient goes back to the scene's own settings,
                // so a dropped estimate never leaves a stale ambient behind.
                fieldLight.transform.rotation = Quaternion.Slerp(fieldLight.transform.rotation, DefaultRotation, k);
                fieldLight.color = Color.Lerp(fieldLight.color, Color.white, k);
                fieldLight.intensity = Mathf.Lerp(fieldLight.intensity, settings.defaultLightIntensity, k);
                if (applyingEstimate) { RestoreRenderSettings(); applyingEstimate = false; }
            }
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
