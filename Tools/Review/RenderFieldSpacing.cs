using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ArHunt;
using ArHunt.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RenderFieldSpacing
{
    public static object Before() =>
        File.Exists(ArHunt.Editor.VerificationScope.ReviewDirectory + "/Art/field-spacing-before.png")
            ? (object)"Existing baseline preserved"
            : Render("before");

    public static object After() => Render("after");

    public static object Sweep()
    {
        var reports = new List<object>();
        for (int seed = 0; seed < 30; seed++)
            reports.Add(Render("verify", seed, false));
        return new { seeds = 30, reports };
    }

    static object Render(string version, int seed = 317, bool render = true)
    {
        const string folder = ArHunt.Editor.VerificationScope.ReviewDirectory + "/Art";
        Directory.CreateDirectory(folder);
        var scene = EditorSceneManager.NewPreviewScene();
        var saved = RenderTexture.active;
        var mode = RenderSettings.ambientMode;
        var ambient = RenderSettings.ambientLight;
        RenderTexture rt = null;
        Texture2D image = null;
        Material floorMat = null;
        BiomeView view = null;
        try
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.55f, .55f, .55f);
            var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(
                "Assets/_Project/Games/MoleHunt/Settings/GameSettings.asset"
            );
            var builder = new FloorGridBuilder(.1f);
            for (int frame = 0; frame < 5; frame++)
            for (int x = -30; x < 30; x++)
            for (int z = -25; z < 25; z++)
                builder.Observe(
                    new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f),
                    Color.gray,
                    1,
                    1,
                    FloorMaterial.Stone,
                    1
                );
            var grid = builder.Freeze(0, 0);
            var map = new int[grid.Count];
            var patches = new List<BiomePatch>();
            for (int c = 0; c < map.Length; c++)
                map[c] = -1;
            var centers = new[]
            {
                new Vector2(-1.2f, -1),
                new Vector2(1.2f, -1),
                new Vector2(-1.2f, 1),
                new Vector2(1.2f, 1),
            };
            for (int b = 0; b < 4; b++)
            {
                var cells = new List<int>();
                for (int c = 0; c < grid.Count; c++)
                {
                    var p = grid.Centre(c) - centers[b];
                    if (Mathf.Abs(p.x) < .8f && Mathf.Abs(p.y) < .65f)
                    {
                        map[c] = b;
                        cells.Add(c);
                    }
                }
                patches.Add(new BiomePatch(b, 0, cells, cells.Count * .01f, 1.5f));
            }
            var biomes = new BiomeLayout(map, patches, settings.biomeDefinitions, seed, 1, 1, "Fixed comparison field");
            var holes = new[]
            {
                new Vector2(-2.5f, -1.9f),
                new Vector2(2.5f, -1.9f),
                new Vector2(-2.5f, 1.9f),
                new Vector2(2.5f, 1.9f),
                Vector2.zero,
            };
            var navigation = new HuntNavigation(grid, holes, .4f, .3f);
            var layout = InteractiveObjectSpawner.Create(
                grid,
                navigation,
                biomes,
                settings.objectDefinitions,
                settings.ObjectRules,
                seed + 401
            );
            var root = new GameObject("Fixed field");
            EditorSceneManager.MoveGameObjectToScene(root, scene);
            view = root.AddComponent<BiomeView>();
            view.Initialize();
            bool Blocked(Vector2 p, float radius)
            {
                foreach (var hole in holes)
                    if (VisualFootprint.Overlaps(p, radius, hole, .1f, .12f))
                        return true;
                for (int i = 0; i < layout.Objects.Count; i++)
                    if (
                        VisualFootprint.Overlaps(
                            p,
                            radius,
                            layout.Objects[i].Position,
                            VisualFootprint.ObjectRadius(layout.DefinitionOf(i))
                        )
                    )
                        return true;
                return false;
            }
            view.Show(grid, biomes, .004f, true, .02f, Blocked);
            int checks = 0;
            var decorations = new List<(Vector2 point, float radius)>();
            foreach (Transform child in root.transform)
                if (child.name.StartsWith("Decoration "))
                {
                    var point = new Vector2(child.localPosition.x, child.localPosition.z);
                    float radius = VisualFootprint.PrefabRadius(child.gameObject);
                    // The footprint is measured in the root's own coordinate system, independent of its placement yaw.
                    if (Blocked(point, radius))
                        throw new Exception("Decoration overlaps object/hole");
                    checks++;
                    foreach (var previous in decorations)
                    {
                        if (VisualFootprint.Overlaps(point, radius, previous.point, previous.radius, .119f))
                            throw new Exception("Decorations overlap");
                        checks++;
                    }
                    decorations.Add((point, radius));
                }
            for (int a = 0; a < layout.Objects.Count; a++)
            for (int b = a + 1; b < layout.Objects.Count; b++)
            {
                if (
                    VisualFootprint.Overlaps(
                        layout.Objects[a].Position,
                        VisualFootprint.ObjectRadius(layout.DefinitionOf(a)),
                        layout.Objects[b].Position,
                        VisualFootprint.ObjectRadius(layout.DefinitionOf(b)),
                        .079f
                    )
                )
                    throw new Exception("Interactive objects overlap");
                checks++;
            }
            if (!render)
                return new
                {
                    seed,
                    objects = layout.Objects.Count,
                    decorations = decorations.Count,
                    checks,
                };
            var rotation = new System.Random(layout.Seed ^ 0x4F726965);
            for (int i = 0; i < layout.Objects.Count; i++)
            {
                float yaw = (float)rotation.NextDouble() * 360;
                var d = layout.DefinitionOf(i);
                if (!d.prefab)
                    continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(d.prefab, scene);
                go.transform.position = new Vector3(layout.Objects[i].Position.x, .006f, layout.Objects[i].Position.y);
                go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            }
            var holePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Engine/Models/DirtHole/DirtBurrow.prefab"
            );
            foreach (var p in holes)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(holePrefab, scene);
                var rr = go.GetComponentsInChildren<Renderer>();
                var bounds = rr[0].bounds;
                foreach (var r in rr)
                    bounds.Encapsulate(r.bounds);
                go.transform.localScale *= .2f / Mathf.Max(bounds.size.x, bounds.size.z);
                go.transform.position = new Vector3(p.x, .006f, p.y);
            }
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            EditorSceneManager.MoveGameObjectToScene(floor, scene);
            floor.transform.localScale = new Vector3(.65f, 1, .55f);
            floorMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            floorMat.SetColor("_BaseColor", new Color(.65f, .62f, .55f));
            floorMat.SetFloat("_Smoothness", 0);
            floor.GetComponent<Renderer>().sharedMaterial = floorMat;
            var light = new GameObject("light").AddComponent<Light>();
            EditorSceneManager.MoveGameObjectToScene(light.gameObject, scene);
            light.type = LightType.Directional;
            light.intensity = 1.3f;
            light.shadows = LightShadows.Hard;
            light.transform.rotation = Quaternion.Euler(50, -35, 0);
            var camera = new GameObject("camera").AddComponent<Camera>();
            EditorSceneManager.MoveGameObjectToScene(camera.gameObject, scene);
            camera.scene = scene;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.85f, .83f, .77f);
            camera.transform.position = new Vector3(0, 6, -5);
            camera.transform.LookAt(Vector3.zero);
            camera.orthographic = true;
            camera.orthographicSize = 3.1f;
            camera.nearClipPlane = .01f;
            camera.farClipPlane = 30;
            rt = new RenderTexture(1200, 1000, 24);
            camera.targetTexture = rt;
            camera.Render();
            RenderTexture.active = rt;
            image = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            image.Apply();
            string path = folder + "/field-spacing-" + version + ".png";
            File.WriteAllBytes(path, image.EncodeToPNG());
            return new
            {
                path,
                objects = layout.Objects.Count,
                decorations = decorations.Count,
                checks,
            };
        }
        finally
        {
            // BiomeView owns transient resources; clear them immediately in an isolated editor preview scene.
            if (view)
                foreach (var name in new[] { "objects", "meshes", "materials", "decorations" })
                {
                    var list = (System.Collections.IList)
                        typeof(BiomeView).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(view);
                    foreach (UnityEngine.Object item in list)
                        if (item)
                            UnityEngine.Object.DestroyImmediate(item);
                    list.Clear();
                }
            RenderTexture.active = saved;
            RenderSettings.ambientMode = mode;
            RenderSettings.ambientLight = ambient;
            if (rt)
                UnityEngine.Object.DestroyImmediate(rt);
            if (image)
                UnityEngine.Object.DestroyImmediate(image);
            if (floorMat)
                UnityEngine.Object.DestroyImmediate(floorMat);
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}
