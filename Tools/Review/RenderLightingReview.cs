using System.IO;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Editor;
using UnityEngine;

public static class RenderLightingReview
{
    public static async Task<object> Run()
    {
        using var scope = VerificationScope.Runtime(isolateRecords: false);
        var app = scope.App;
        Directory.CreateDirectory(VerificationScope.ReviewDirectory);
        var light = (Light)
            typeof(FieldLighting)
                .GetField(
                    "fieldLight",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
                )
                .GetValue(app.Lighting);
        int quality =
            light.shadows == LightShadows.None ? 2
            : light.shadowCustomResolution == 512 ? 0
            : 1;
        scope.Defer(() => app.Lighting.SetQuality(quality));
        var root = scope.Own(new GameObject("Lighting review"));
        root.transform.position = new Vector3(100, 0, 100);
        var material = scope.Own(new Material(Shader.Find("Universal Render Pipeline/Lit")));
        material.color = new Color(.75f, .65f, .45f);
        var groundMaterial = scope.Own(new Material(Shader.Find("Universal Render Pipeline/Lit")));
        groundMaterial.color = new Color(.85f, .83f, .78f);
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.transform.SetParent(root.transform, false);
        ground.transform.localPosition = new Vector3(0, -.025f, 0);
        ground.transform.localScale = new Vector3(2, .05f, 2);
        ground.GetComponent<Renderer>().sharedMaterial = groundMaterial;
        var model = GameObject.CreatePrimitive(PrimitiveType.Cube);
        model.transform.SetParent(root.transform, false);
        model.transform.localScale = new Vector3(.3f, .5f, .3f);
        model.transform.localPosition = new Vector3(0, .25f, 0);
        model.GetComponent<Renderer>().sharedMaterial = material;
        ContactShadow.Attach(model, root.transform, .6f, 0);
        var camera = new GameObject("Lighting review camera").AddComponent<Camera>();
        camera.transform.SetParent(root.transform, false);
        camera.transform.localPosition = new Vector3(1, 1.2f, -1.5f);
        camera.transform.LookAt(root.transform.position + Vector3.up * .15f);
        camera.orthographic = true;
        camera.orthographicSize = .8f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.85f, .83f, .78f);
        camera.farClipPlane = 5;
        var rt = scope.Own(new RenderTexture(512, 512, 24));
        camera.targetTexture = rt;
        try
        {
            foreach (int level in new[] { 0, 2 })
            {
                app.Lighting.SetQuality(level);
                await Task.Delay(120);
                camera.Render();
                var before = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(512, 512, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 512, 512), 0, 0);
                tex.Apply();
                RenderTexture.active = before;
                File.WriteAllBytes(VerificationScope.ReviewDirectory + "/shadow-quality-" + level + ".png", tex.EncodeToPNG());
                Object.Destroy(tex);
            }
            return "Rendered normal and low-quality contact shadows";
        }
        finally
        {
            camera.targetTexture = null;
        }
    }
}
