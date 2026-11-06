using MoleHunt.Prototype.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MoleHunt.Prototype
{
    /// <summary>Collects performance diagnostics while keeping the initial graphics quality fixed.</summary>
    public sealed class FieldPerformance : MonoBehaviour
    {
        public readonly FieldQualityState State = new FieldQualityState();
        PrototypeBootstrap app;
        RenderPipelineAsset previousOverride;
        UniversalRenderPipelineAsset pipeline;
        float baseScale, elapsed, frameTotal, headroom = float.NaN;
        int frames, status = -1;
        double nextHeadroom;
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject power;
        int api;
        bool statusWarning, headroomWarning;
#endif
        public void Initialize(PrototypeBootstrap owner)
        {
            app = owner;
            if (app.Desktop) { enabled = false; return; }
            Application.targetFrameRate = 30;
            previousOverride = QualitySettings.renderPipeline;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset source)
            {
                pipeline = Instantiate(source); pipeline.name = "Field runtime quality";
                baseScale = pipeline.renderScale; QualitySettings.renderPipeline = pipeline;
            }
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var version = new AndroidJavaClass("android.os.Build$VERSION")) api = version.GetStatic<int>("SDK_INT");
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    power = activity.Call<AndroidJavaObject>("getSystemService", "power");
            }
            catch (System.Exception e) { Debug.LogWarning("[FieldPerformance] thermal service unavailable: " + e.Message); }
#endif
            Apply();
        }
        void Update()
        {
            if (!app || app.Desktop) return;
            if (app.Opening) { elapsed = frameTotal = 0; frames = 0; State.ResetEvidence(); return; }
            float dt = Time.unscaledDeltaTime;
            if (dt > 1) { elapsed = frameTotal = 0; frames = 0; State.ResetEvidence(); return; }
            elapsed += dt; frameTotal += dt; frames++;
            if (elapsed < 5) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (power != null)
            {
                try
                {
                    if (api >= 29) status = power.Call<int>("getCurrentThermalStatus");
                }
                catch (System.Exception e)
                {
                    status = -1;
                    if (!statusWarning) { statusWarning = true; Debug.LogWarning("[FieldPerformance] thermal status unavailable: " + e.Message); }
                }
                try
                {
                    // Android recommends polling no faster than 10 seconds; NaN is a supported unavailable result.
                    if (api >= 30 && Time.realtimeSinceStartupAsDouble >= nextHeadroom)
                    { nextHeadroom = Time.realtimeSinceStartupAsDouble + 10; headroom = power.Call<float>("getThermalHeadroom", 10); }
                }
                catch (System.Exception e)
                {
                    headroom = float.NaN;
                    if (!headroomWarning) { headroomWarning = true; Debug.LogWarning("[FieldPerformance] thermal headroom unavailable: " + e.Message); }
                }
            }
#endif
            float ms = frameTotal * 1000 / Mathf.Max(1, frames);
            // Automatic quality reduction is deferred until feature development is complete.
            // Thermal/frame measurements are diagnostic only: keep shadows, decorations and render scale at their initial quality.
            Debug.Log($"[FieldPerformance] quality=fixed thermal={status} headroom={headroom:F2} frame={ms:F1}ms scan={app.FloorScanner?.ProcessingMs:F1}ms cells={app.FloorScanner?.ObservedCount} light={app.Lighting.Policy}/{app.Lighting.Mode}/{app.Lighting.AppliedIntensity:F3} color={app.Lighting.AppliedColor} estimate={app.Lighting.EstimateSource} supported={app.Lighting.AmbientSupported} stats={app.Lighting.MeasurementSummary} ambient=scene");
            elapsed = frameTotal = 0; frames = 0;
        }
        static float RenderScaleFor(float baseScale, int level) => Mathf.Clamp(baseScale * (level == 0 ? 1 : level == 1 ? .9f : .8f), Mathf.Min(.5f, baseScale), baseScale);
        void Apply()
        {
            int level = State.Level;
            app.Lighting.SetQuality(level); app.BiomeView.SetQuality(level);
            if (pipeline) pipeline.renderScale = RenderScaleFor(baseScale, level);
        }
        void OnApplicationPause(bool paused)
        { elapsed = frameTotal = 0; frames = 0; State.ResetEvidence(); }
        void OnDestroy()
        {
            if (pipeline)
            { if (QualitySettings.renderPipeline == pipeline) QualitySettings.renderPipeline = previousOverride; Destroy(pipeline); }
#if UNITY_ANDROID && !UNITY_EDITOR
            power?.Dispose();
#endif
        }
    }
}
