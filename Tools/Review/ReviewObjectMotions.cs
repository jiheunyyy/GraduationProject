using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ArHunt;
using ArHunt.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class ReviewObjectMotions
{
    public static System.Threading.Tasks.Task<object> Before() => Render("before");

    public static System.Threading.Tasks.Task<object> After() => Render("after");

    public static System.Threading.Tasks.Task<object> Animated() => Render("motion", true);

    public static System.Threading.Tasks.Task<object> FoodAnimated() => Render("food-arc", true, true);

    public static System.Threading.Tasks.Task<object> FoodTop() => Render("food-top", false, true, true);

    public static async System.Threading.Tasks.Task<object> Render(
        string label,
        bool animated = false,
        bool foodOnly = false,
        bool top = false
    )
    {
        if (!Application.isPlaying)
            throw new Exception("Play mode required");
        string dir = ArHunt.Editor.VerificationScope.ReviewDirectory + "/Art/ObjectMotions/" + label;
        Directory.CreateDirectory(dir);
        var scene = EditorSceneManager.NewPreviewScene();
        var report = new List<string>();
        var rt = new RenderTexture(256, 256, 24);
        var previousTarget = RenderTexture.active;
        try
        {
            var light = new GameObject("Review light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.3f;
            light.transform.rotation = Quaternion.Euler(45, -30, 0);
            EditorSceneManager.MoveGameObjectToScene(light.gameObject, scene);
            var camera = new GameObject("Review camera").AddComponent<Camera>();
            EditorSceneManager.MoveGameObjectToScene(camera.gameObject, scene);
            camera.scene = scene;
            camera.enabled = false;
            camera.orthographic = true;
            camera.nearClipPlane = .01f;
            camera.farClipPlane = 10;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.84f, .87f, .88f);
            camera.targetTexture = rt;
            var definitions = AssetDatabase
                .FindAssets(
                    "t:InteractiveObjectDefinition",
                    new[] { "Assets/_Project/Games/MoleHunt/Settings/Objects" }
                )
                .Select(g =>
                    AssetDatabase.LoadAssetAtPath<InteractiveObjectDefinition>(AssetDatabase.GUIDToAssetPath(g))
                )
                .Where(d => !foodOnly || d.animation == InteractiveAnimation.SpillFood)
                .OrderBy(d => d.Id)
                .ToArray();
            foreach (var d in definitions)
            {
                var owner = new GameObject("Motion review " + d.Id);
                EditorSceneManager.MoveGameObjectToScene(owner, scene);
                var view = owner.AddComponent<InteractiveObjectView>();
                view.Initialize();
                var layout = new InteractiveObjectLayout(
                    new List<InteractiveObjectPlacement>
                    {
                        new InteractiveObjectPlacement(Vector2.zero, 0, "real:Wood", true),
                    },
                    new[] { d },
                    1,
                    ""
                );
                view.Show(layout, 0, true);
                var objectRoot = owner.transform.GetChild(0);
                objectRoot.localRotation = Quaternion.identity;
                var model = objectRoot.GetChild(0);
                var food = objectRoot.GetChild(1);
                var bounds = Bounds(model.gameObject);
                var foodBounds = Bounds(food.gameObject);
                report.Add(
                    $"{d.Id}: {d.animation}, model={bounds.size}, food={foodBounds.size}, cooldown={d.cooldownSeconds}"
                );
                float size = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z, .25f);
                bool drops =
                    d.animation == InteractiveAnimation.DropFruit || d.animation == InteractiveAnimation.SpillFood;
                camera.orthographicSize = Mathf.Max(size * .85f, drops ? VisualFootprint.ObjectRadius(d) : 0);
                var aim = new Vector3(
                    drops ? VisualFootprint.FoodLandingDistance(d) * .4f : size * .12f,
                    size * .38f,
                    0
                );
                camera.transform.position = aim + new Vector3(.8f, .7f, -1.4f).normalized * 2;
                camera.transform.LookAt(aim);
                if (top)
                {
                    camera.transform.position = aim + Vector3.up * 2;
                    camera.transform.rotation = Quaternion.Euler(90, 0, 0);
                }
                var state = new InteractiveObjectState(d);
                var states = new[] { state };
                var times = new[] { -1f, .12f, .3f, .65f, 1.3f, d.cooldownSeconds + .1f, -2f };
                if (animated)
                    times = Enumerable.Range(0, 49).Select(i => i == 0 ? -1f : (i - 1) / 24f).ToArray();
                var strip = new Texture2D(256 * times.Length, 256, TextureFormat.RGB24, false);
                float previous = 0;
                for (int i = 0; i < times.Length; i++)
                {
                    if (i == 1)
                    {
                        state.Touch(0, 0);
                        view.Present(states, 0);
                    }
                    if (times[i] == -2)
                    {
                        state.Reset();
                        view.ResetClocks();
                    }
                    float dt = times[i] < 0 ? 0 : times[i] - previous;
                    state.Tick(dt);
                    view.Present(states, dt);
                    if (times[i] >= 0)
                        previous = times[i];
                    foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                        skin.updateWhenOffscreen = true;
                    await System.Threading.Tasks.Task.Delay(40);
                    camera.Render();
                    RenderTexture.active = rt;
                    strip.ReadPixels(new Rect(0, 0, 256, 256), i * 256, 0);
                }
                strip.Apply();
                File.WriteAllBytes(dir + "/" + d.Id + ".png", strip.EncodeToPNG());
                Object.DestroyImmediate(strip);
                Object.DestroyImmediate(owner);
            }
            File.WriteAllLines(dir + "/measurements.txt", report);
        }
        finally
        {
            RenderTexture.active = previousTarget;
            Object.DestroyImmediate(rt);
            EditorSceneManager.ClosePreviewScene(scene);
        }
        return report;
    }

    static Bounds Bounds(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>(true);
        var b = renderers[0].bounds;
        foreach (var r in renderers)
            b.Encapsulate(r.bounds);
        return b;
    }
}
