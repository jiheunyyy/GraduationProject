using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// Performance diagnostics only. Automatic quality reduction was removed; the field keeps the initial quality
    /// (shadows, decorations, render scale) and this component merely logs thermal state and frame time. The frame
    /// rate target comes from GameSettings.mobileFrameRate (applied by the bootstrap), not from here.
    /// </summary>
    public sealed class FieldPerformance : MonoBehaviour
    {
        HuntSession app;
        float elapsed,
            frameTotal,
            headroom = float.NaN;
        int frames,
            status = -1;
        double nextHeadroom;
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject power;
        int api;
        bool statusWarning,
            headroomWarning;
#endif

        public void Initialize(HuntSession owner)
        {
            app = owner;
            if (app.Desktop)
            {
                enabled = false;
                return;
            }
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                    api = version.GetStatic<int>("SDK_INT");
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    power = activity.Call<AndroidJavaObject>("getSystemService", "power");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[FieldPerformance] thermal service unavailable: " + e.Message);
            }
#endif
            // Fixed initial quality for the whole session.
            app.Lighting.SetQuality(0);
            app.BiomeView.SetQuality(0);
        }

        void Update()
        {
            if (!app || app.Desktop)
                return;
            if (app.Opening)
            {
                elapsed = frameTotal = 0;
                frames = 0;
                return;
            }
            float dt = Time.unscaledDeltaTime;
            if (dt > 1)
            {
                elapsed = frameTotal = 0;
                frames = 0;
                return;
            }
            elapsed += dt;
            frameTotal += dt;
            frames++;
            if (elapsed < 5)
                return;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (power != null)
            {
                try
                {
                    if (api >= 29)
                        status = power.Call<int>("getCurrentThermalStatus");
                }
                catch (System.Exception e)
                {
                    status = -1;
                    if (!statusWarning)
                    {
                        statusWarning = true;
                        Debug.LogWarning("[FieldPerformance] thermal status unavailable: " + e.Message);
                    }
                }
                try
                {
                    // Android recommends polling no faster than 10 seconds; NaN is a supported unavailable result.
                    if (api >= 30 && Time.realtimeSinceStartupAsDouble >= nextHeadroom)
                    {
                        nextHeadroom = Time.realtimeSinceStartupAsDouble + 10;
                        headroom = power.Call<float>("getThermalHeadroom", 10);
                    }
                }
                catch (System.Exception e)
                {
                    headroom = float.NaN;
                    if (!headroomWarning)
                    {
                        headroomWarning = true;
                        Debug.LogWarning("[FieldPerformance] thermal headroom unavailable: " + e.Message);
                    }
                }
            }
#endif
            float ms = frameTotal * 1000 / Mathf.Max(1, frames);
            DeviceLog.Detail(
                $"[FieldPerformance] quality=fixed thermal={status} headroom={headroom:F2} frame={ms:F1}ms scan={app.FloorScanner?.ProcessingMs:F1}ms cells={app.FloorScanner?.ObservedCount} light={app.Lighting.Policy}/{app.Lighting.Mode}/{app.Lighting.AppliedIntensity:F3} color={app.Lighting.AppliedColor} estimate={app.Lighting.EstimateSource} supported={app.Lighting.AmbientSupported} stats={app.Lighting.MeasurementSummary} ambient=scene"
            );
            elapsed = frameTotal = 0;
            frames = 0;
        }

        void OnApplicationPause(bool paused)
        {
            elapsed = frameTotal = 0;
            frames = 0;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        void OnDestroy()
        {
            power?.Dispose();
        }
#endif
    }
}
