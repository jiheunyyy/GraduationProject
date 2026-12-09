using System;
using System.Collections.Generic;
using ArHunt;
using ArHunt.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class VerifyRealtimeShadows
{
    public static object Run()
    {
        var root = new GameObject("Shadow diagnostic");
        root.transform.position = new Vector3(100, 0, 100);
        var settings = ScriptableObject.CreateInstance<GameSettings>();
        var originalSun = RenderSettings.sun;
        var originalActive = RenderTexture.active;
        var rt = new RenderTexture(256, 256, 24);
        var tex = new Texture2D(256, 256, TextureFormat.RGB24, false);
        var materials = new List<Material>();
        var results = new List<string>();
        try
        {
            var lighting = root.AddComponent<FieldLighting>();
            lighting.Initialize(settings, null, root.transform);
            var builder = new FloorGridBuilder(.1f);
            for (int x = -10; x < 10; x++)
            for (int z = -10; z < 10; z++)
                builder.Observe(new Vector3(x * .1f + .05f, 0, z * .1f + .05f), Color.gray, 1, 1);
            lighting.SetGrid(builder.Freeze(0, 0));
            lighting.SetQuality(0);
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.SetParent(root.transform, false);
            cube.transform.localScale = new Vector3(.3f, .5f, .3f);
            cube.transform.localPosition = new Vector3(0, .25f, 0);
            var renderer = cube.GetComponent<Renderer>();
            renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            var camera = new GameObject("Shadow diagnostic camera").AddComponent<Camera>();
            camera.transform.SetParent(root.transform, false);
            camera.transform.localPosition = new Vector3(0, 1.5f, -1);
            camera.transform.LookAt(root.transform.position);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.white;
            camera.farClipPlane = 5;
            camera.targetTexture = rt;
            camera.GetUniversalAdditionalCameraData().renderShadows = true;
            foreach (
                var shader in new[]
                {
                    Shader.Find("Universal Render Pipeline/Lit"),
                    Resources.Load<Shader>("BurrowClippedLit"),
                }
            )
            {
                var mat = new Material(shader);
                materials.Add(mat);
                renderer.sharedMaterial = mat;
                mat.SetVector("_BurrowPlane", new Vector4(0, 1, 0, 0));
                mat.SetVector("_BurrowOpening", new Vector4(100, 0, 100, 1));
                mat.SetFloat("_BurrowRimHeight", 0);
                camera.Render();
                var old = RenderTexture.active;
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 256, 256), 0, 0);
                tex.Apply();
                RenderTexture.active = old;
                int dark = 0;
                foreach (var pixel in tex.GetPixels32())
                    if (pixel.r < 230)
                        dark++;
                results.Add(shader.name + ": casterPass=" + mat.FindPass("ShadowCaster") + ", shadowPixels=" + dark);
                if (mat.FindPass("ShadowCaster") < 0 || dark < 100)
                    throw new Exception("Realtime shadow missing: " + shader.name);
                if (shader.name == "ArHunt/BurrowClippedLit")
                {
                    mat.SetVector("_BurrowPlane", new Vector4(0, 1, 0, -1));
                    camera.Render();
                    old = RenderTexture.active;
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, 256, 256), 0, 0);
                    tex.Apply();
                    RenderTexture.active = old;
                    dark = 0;
                    foreach (var pixel in tex.GetPixels32())
                        if (pixel.r < 230)
                            dark++;
                    if (dark != 0)
                        throw new Exception("Underground body casts a shadow");
                    results.Add("Underground body: shadowPixels=0");
                }
            }
            return results;
        }
        finally
        {
            RenderTexture.active = originalActive;
            Object.DestroyImmediate(root);
            RenderSettings.sun = originalSun;
            foreach (var mat in materials)
                Object.DestroyImmediate(mat);
            Object.DestroyImmediate(settings);
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }
    }
}
