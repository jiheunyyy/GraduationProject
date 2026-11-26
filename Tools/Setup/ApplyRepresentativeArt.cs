using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Material-only first art pass. Does not rebuild prefabs or change gameplay definitions.</summary>
public static class ApplyRepresentativeArt
{
    const string Root = "Assets/_Project/Engine/Models/Objects/";
    const string Output = ArHunt.Editor.VerificationScope.ReviewDirectory + "/Art";
    static readonly string[] Models =
    {
        "Bell/Bell",
        "AppleTree/AppleTree",
        "VegetableCrate/VegetableCrate",
        "Decor/stone_smallA/stone_smallA",
    };

    public static object Apply()
    {
        // Broad warm colours: no new textures, shaders, geometry, lights or runtime work.
        // Bell and timber share an atlas: preserve their colour separation, soften photographic detail at import.
        Set("Bell/02 - Default", new Color(.94f, .96f, .91f), .24f, keepMap: true);
        var bellTexture = (TextureImporter)AssetImporter.GetAtPath(Root + "Bell/Bell_BaseColor.png");
        if (!bellTexture)
            throw new InvalidOperationException("Missing bell texture importer");
        bellTexture.maxTextureSize = 128;
        bellTexture.mipmapEnabled = true;
        bellTexture.filterMode = FilterMode.Trilinear;
        bellTexture.SaveAndReimport();
        Set("AppleTree/leafsGreen", new Color(.38f, .57f, .25f), .09f);
        Set("AppleTree/woodBark", new Color(.43f, .29f, .18f), .12f);
        Set("VegetableCrate/fruitcrate", new Color(.48f, .32f, .20f), .12f);
        Set("VegetableCrate/fruitcrate.001", new Color(.68f, .48f, .29f), .12f);
        Set("Decor/stone_smallA/stone", new Color(.48f, .49f, .44f), .08f);
        return "Updated 6 representative materials and bell texture import settings.";
    }

    static void Set(string name, Color color, float smoothness, float metallic = 0, bool keepMap = false)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(Root + name + ".mat");
        if (!material)
            throw new InvalidOperationException("Missing material: " + name);
        if (!keepMap)
            material.SetTexture("_BaseMap", null);
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", smoothness);
        material.SetFloat("_Metallic", metallic);
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
    }

    public static object Before() => Render("before");

    public static object After() => Render("after");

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
            sheet = new Texture2D(size * Models.Length, size, TextureFormat.RGB24, false);
            tile = new Texture2D(size, size, TextureFormat.RGB24, false);
            for (int i = 0; i < Models.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + Models[i] + ".prefab");
                if (!prefab)
                    throw new InvalidOperationException("Missing prefab: " + Models[i]);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                var renderers = model.GetComponentsInChildren<Renderer>();
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers)
                    bounds.Encapsulate(renderer.bounds);
                float distance = bounds.extents.magnitude / Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad) * 1.12f;
                camera.transform.position = bounds.center + new Vector3(-.7f, .6f, -.9f).normalized * distance;
                camera.transform.LookAt(bounds.center);
                camera.Render();
                RenderTexture.active = target;
                tile.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                tile.Apply();
                sheet.SetPixels(i * size, 0, size, size, tile.GetPixels());
                UnityEngine.Object.DestroyImmediate(model);
            }
            sheet.Apply();
            string path = Output + "/representatives-" + version + ".png";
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
