using System;
using System.Collections.Generic;
using System.IO;
using ArHunt.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Imports generated albedo art, preserving the original texture mean used by biome placement.</summary>
public static class ApplyBiomeArt
{
    const string Definitions = "Assets/_Project/Games/SignalHunter/Settings/Biomes/";
    const string Textures = "Assets/_Project/Engine/Textures/Biomes/";
    const string Output = ArHunt.Editor.VerificationScope.ReviewDirectory + "/Art";
    static readonly string[] Names = { "Snow", "Flower", "Swamp", "Leaves" };
    static readonly float[] WorldSize = { .6f, .65f, .6f, .75f };

    public static object Before() => Render("before");

    public static object After() => Render("after");

    public static object FlowerAfter() => Render("flower-revised");

    static double Mean(Color32[] pixels)
    {
        double sum = 0;
        foreach (var c in pixels)
            sum += (.2126 * c.r + .7152 * c.g + .0722 * c.b) / 255.0;
        return sum / pixels.Length;
    }

    public static object Apply() => ApplyOnly(null);

    public static object ApplyFlower() => ApplyOnly("flower");

    static object ApplyOnly(string only)
    {
        var report = new List<object>();
        for (int i = 0; i < Names.Length; i++)
        {
            string id = Names[i].ToLowerInvariant();
            if (only != null && id != only)
                continue;
            var original = AssetDatabase.LoadAssetAtPath<Texture2D>(Textures + "biome_" + id + ".png");
            double target = Mean(original.GetPixels32());
            var source = new Texture2D(2, 2);
            source.LoadImage(File.ReadAllBytes("ModelSources/BiomeArt20261101/" + id + ".png"));
            const int size = 256;
            var values = new Color[size * size];
            var pixels = new Color32[values.Length];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                values[y * size + x] = source.GetPixelBilinear((x + .5f) / size, (y + .5f) / size);
            // Calibrate the imported albedo's mean, not gameplay thresholds. Quantization is included in the search.
            float low = -1,
                high = 1;
            for (int step = 0; step < 25; step++)
            {
                float offset = (low + high) * .5f;
                for (int p = 0; p < values.Length; p++)
                {
                    var c = values[p];
                    pixels[p] = new Color(
                        Mathf.Clamp01(c.r + offset),
                        Mathf.Clamp01(c.g + offset),
                        Mathf.Clamp01(c.b + offset),
                        1
                    );
                }
                if (Mean(pixels) < target)
                    low = offset;
                else
                    high = offset;
            }
            // Flat colours can jump together at an 8-bit boundary. Distribute a one-code green adjustment
            // deterministically across texels to match the original mean without visible bands or a threshold change.
            double quantum = .7152 / (255.0 * pixels.Length);
            int correction = (int)Math.Round((target - Mean(pixels)) / quantum);
            for (int p = 0; p < pixels.Length * 4 && correction != 0; p++)
            {
                int index = (p * 40503) & (pixels.Length - 1);
                var c = pixels[index];
                if (correction > 0 && c.g < 255)
                {
                    c.g++;
                    correction--;
                }
                else if (correction < 0 && c.g > 0)
                {
                    c.g--;
                    correction++;
                }
                pixels[index] = c;
            }
            var tile = new Texture2D(size, size, TextureFormat.RGB24, false);
            tile.SetPixels32(pixels);
            tile.Apply();
            string path = Textures + "biome_" + id + "_cozy.png";
            File.WriteAllBytes(path, tile.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(source);
            UnityEngine.Object.DestroyImmediate(tile);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.isReadable = true;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = size;
            importer.wrapMode = TextureWrapMode.Mirror;
            importer.filterMode = FilterMode.Trilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            double actual = Mean(texture.GetPixels32());
            if (Math.Abs(actual - target) > .0005)
                throw new Exception("Brightness mismatch: " + id);
            var definition = AssetDatabase.LoadAssetAtPath<BiomeDefinition>(
                Definitions + "Biome " + Names[i] + ".asset"
            );
            definition.tileTexture = texture;
            definition.textureWorldSize = WorldSize[i];
            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssetIfDirty(definition);
            report.Add(
                new
                {
                    id,
                    originalBrightness = target,
                    brightness = actual,
                    error = Math.Abs(target - actual),
                }
            );
        }
        Directory.CreateDirectory(Output);
        return report;
    }

    static object Render(string version)
    {
        Directory.CreateDirectory(Output);
        var scene = EditorSceneManager.NewPreviewScene();
        var oldActive = RenderTexture.active;
        var oldMode = RenderSettings.ambientMode;
        var oldAmbient = RenderSettings.ambientLight;
        RenderTexture target = null;
        Texture2D sheet = null,
            tile = null;
        Material floorMaterial = null;
        const int size = 400;
        try
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.55f, .55f, .55f);
            var light = new GameObject("Art review light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.3f;
            light.color = Color.white;
            light.shadows = LightShadows.Hard;
            light.transform.rotation = Quaternion.Euler(45, -35, 0);
            EditorSceneManager.MoveGameObjectToScene(light.gameObject, scene);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            EditorSceneManager.MoveGameObjectToScene(floor, scene);
            floorMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            floorMaterial.SetColor("_BaseColor", new Color(.63f, .61f, .55f));
            floorMaterial.SetFloat("_Smoothness", 0);
            floor.GetComponent<Renderer>().sharedMaterial = floorMaterial;
            var camera = new GameObject("Art review camera").AddComponent<Camera>();
            EditorSceneManager.MoveGameObjectToScene(camera.gameObject, scene);
            camera.scene = scene;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.85f, .83f, .77f);
            camera.fieldOfView = 30;
            camera.nearClipPlane = .01f;
            camera.farClipPlane = 20;
            target = new RenderTexture(size, size, 24);
            camera.targetTexture = target;
            sheet = new Texture2D(size * Names.Length, size, TextureFormat.RGB24, false);
            tile = new Texture2D(size, size, TextureFormat.RGB24, false);
            for (int i = 0; i < Names.Length; i++)
            {
                var definition = AssetDatabase.LoadAssetAtPath<BiomeDefinition>(
                    Definitions + "Biome " + Names[i] + ".asset"
                );
                var model = new GameObject("Biome comparison");
                EditorSceneManager.MoveGameObjectToScene(model, scene);
                var mesh = new Mesh();
                mesh.vertices = new[]
                {
                    new Vector3(-.45f, .003f, -.45f),
                    new Vector3(-.45f, .003f, .45f),
                    new Vector3(.45f, .003f, .45f),
                    new Vector3(.45f, .003f, -.45f),
                };
                mesh.uv = new[] { Vector2.zero, new Vector2(0, .9f), new Vector2(.9f, .9f), new Vector2(.9f, 0) };
                mesh.SetUVs(
                    1,
                    new System.Collections.Generic.List<Vector4> { Vector4.one, Vector4.one, Vector4.one, Vector4.one }
                );
                mesh.SetUVs(
                    2,
                    new System.Collections.Generic.List<Vector2>
                    {
                        Vector2.zero,
                        Vector2.up,
                        Vector2.one,
                        Vector2.right,
                    }
                );
                mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                var material = new Material(Shader.Find("ArHunt/BiomeGround"));
                material.SetTexture("_BaseMap", definition.tileTexture);
                material.SetColor("_BaseColor", Color.white);
                material.SetTextureScale("_BaseMap", Vector2.one / definition.textureWorldSize);
                material.SetFloat("_Smoothness", definition.smoothness);
                material.SetFloat("_Feather", .022f);
                model.AddComponent<MeshFilter>().sharedMesh = mesh;
                model.AddComponent<MeshRenderer>().sharedMaterial = material;
                var bounds = mesh.bounds;
                float distance = bounds.extents.magnitude / Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad) * 1.12f;
                camera.transform.position = bounds.center + new Vector3(-.7f, .6f, -.9f).normalized * distance;
                camera.transform.LookAt(bounds.center);
                camera.Render();
                RenderTexture.active = target;
                tile.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                tile.Apply();
                sheet.SetPixels(i * size, 0, size, size, tile.GetPixels());
                if (i == 1)
                    File.WriteAllBytes(Output + "/flower-" + version + ".png", tile.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(model);
                UnityEngine.Object.DestroyImmediate(mesh);
                UnityEngine.Object.DestroyImmediate(material);
            }
            sheet.Apply();
            string path = Output + "/biomes-" + version + ".png";
            File.WriteAllBytes(path, sheet.EncodeToPNG());
            return Path.GetFullPath(path);
        }
        finally
        {
            RenderTexture.active = oldActive;
            RenderSettings.ambientMode = oldMode;
            RenderSettings.ambientLight = oldAmbient;
            if (target)
                UnityEngine.Object.DestroyImmediate(target);
            if (sheet)
                UnityEngine.Object.DestroyImmediate(sheet);
            if (tile)
                UnityEngine.Object.DestroyImmediate(tile);
            if (floorMaterial)
                UnityEngine.Object.DestroyImmediate(floorMaterial);
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}
