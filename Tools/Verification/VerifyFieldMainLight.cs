using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Editor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class VerifyFieldMainLight
{
    public static Task<object> Live() =>
        VerificationScope.RunAsync(async scope =>
        {
            var fieldLight = (Light)
                typeof(FieldLighting)
                    .GetField("fieldLight", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(scope.App.Lighting);
            int originalQuality =
                fieldLight.shadows == LightShadows.None ? 2
                : fieldLight.shadowCustomResolution == 512 ? 0
                : 1;
            bool lightingEnabled = scope.App.Lighting.enabled;
            scope.Defer(() =>
            {
                scope.App.Lighting.enabled = lightingEnabled;
                scope.App.Lighting.SetQuality(originalQuality);
            });
            var app = UnityEngine.Object.FindAnyObjectByType<HuntSession>();
            if (!app)
                throw new Exception("Play mode required");
            var reports = new List<string>();
            var failures = new List<string>();
            for (int level = 0; level <= 2; level++)
            {
                app.Lighting.SetQuality(level);
                app.Restart();
                var seen = new HashSet<Camera>();
                Action<ScriptableRenderContext, Camera> inspect = (context, camera) =>
                {
                    if (!seen.Add(camera) || !camera.TryGetCullingParameters(out var parameters))
                        return;
                    var lights = context.Cull(ref parameters).visibleLights;
                    var method = typeof(UniversalRenderPipeline).GetMethod(
                        "GetMainLightIndex",
                        BindingFlags.Static | BindingFlags.NonPublic
                    );
                    int index = (int)
                        method.Invoke(null, new object[] { GraphicsSettings.currentRenderPipeline, lights });
                    string names = "";
                    for (int i = 0; i < lights.Length; i++)
                        names += lights[i].light?.name + ":" + lights[i].light?.intensity + ",";
                    string expected =
                        camera.cullingMask == (1 << MonsterPortrait.Layer) ? "UI mole light" : "Field Light";
                    if (index < 0 || lights[index].light.name != expected)
                        failures.Add($"quality={level} camera={camera.name}: expected {expected}");
                    reports.Add(
                        $"quality={level} camera={camera.name} main={(index < 0 ? "none" : lights[index].light.name)} sun={RenderSettings.sun?.name} visible={names}"
                    );
                };
                RenderPipelineManager.beginCameraRendering += inspect;
                try
                {
                    for (int i = 0; i < 12; i++)
                    {
                        MonsterPortrait.Instance.Use();
                        await Task.Delay(30);
                    }
                }
                finally
                {
                    RenderPipelineManager.beginCameraRendering -= inspect;
                }
                if (seen.Count < 2)
                    failures.Add($"quality={level}: field and portrait cameras must both render");
            }
            app.Lighting.SetQuality(0);
            if (failures.Count > 0)
                throw new Exception(string.Join("; ", failures));
            return reports;
        });
}
