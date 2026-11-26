using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Extends the approved representative palette. Changes only existing material assets.</summary>
public static class ApplyRemainingObjectArt
{
    const string Root = "Assets/_Project/Engine/Models/Objects/";
    const string Output = ArHunt.Editor.VerificationScope.ReviewDirectory + "/Art";
    static readonly string[] Models =
    {
        "Bell/Bell",
        "VegetableCrate/VegetableCrate",
        "Snowman/Snowman",
        "PineTree/PineTree",
        "Beehive/Beehive",
        "AppleTree/AppleTree",
        "Frog/Frog",
        "BaitBucket/BaitBucket",
        "Scarecrow/Scarecrow",
        "OakTree/OakTree",
        "Carrot/Carrot",
        "Apple/Apple",
        "PineCone/PineCone",
        "Acorn/Acorn",
        "Fish/Fish",
        "Decor/stone_smallB/stone_smallB",
    };

    public static object Before() =>
        File.Exists(Output + "/all-objects-before.png") ? (object)"Existing baseline preserved" : Render("before");

    public static object After() => Render("after");

    public static object Apply()
    {
        Set("PineTree/leafsDark", new Color(.24f, .43f, .28f), .09f);
        Set("PineTree/woodBarkDark", new Color(.36f, .25f, .16f), .12f);
        Set("OakTree/leafsGreen", new Color(.38f, .57f, .25f), .09f);
        Set("OakTree/woodBark", new Color(.43f, .29f, .18f), .12f);
        Set("Beehive/default", new Color(.81f, .69f, .46f), .12f);
        Set("BaitBucket/Wood", new Color(.48f, .32f, .20f), .12f);
        Set("BaitBucket/Metal", new Color(.43f, .45f, .42f), .24f, .15f);
        Set("BaitBucket/DarkMetal", new Color(.24f, .26f, .23f), .2f, .1f);
        Set("Snowman/mat21", new Color(.94f, .96f, .93f), .12f);
        Set("Snowman/mat14", new Color(.86f, .39f, .18f), .1f);
        Set("Snowman/mat19", new Color(.64f, .43f, .24f), .12f);
        Set("Snowman/mat23", new Color(.14f, .17f, .15f), .1f);
        // Keep atlas maps: eyes, clothes, caps, stems and food colours must remain distinct.
        Set("Scarecrow/Scarecrow_mat1", new Color(.94f, .91f, .84f), .1f);
        Set("Frog/Material.127", new Color(.93f, .96f, .85f), .16f);
        Set("Carrot/colormap", new Color(.96f, .93f, .85f), .12f);
        Set("Apple/colormap", new Color(.96f, .93f, .87f), .22f);
        Set("PineCone/lambert2SG", new Color(.93f, .88f, .80f), .12f);
        Set("Acorn/None", new Color(.94f, .90f, .83f), .12f);
        Set("Fish/colormap", new Color(.91f, .96f, .95f), .2f);
        Set("Decor/stone_smallB/stone", new Color(.48f, .49f, .44f), .08f);
        return "Updated 20 materials; existing textures, models, definitions and behaviours preserved.";
    }

    static void Set(string name, Color color, float smoothness, float metallic = 0)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(Root + name + ".mat");
        if (!m)
            throw new InvalidOperationException("Missing material: " + name);
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", smoothness);
        m.SetFloat("_Metallic", metallic);
        EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssetIfDirty(m);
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
        const int size = 320;
        const int columns = 4,
            rows = 4;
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
            sheet = new Texture2D(size * columns, size * rows, TextureFormat.RGB24, false);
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
                sheet.SetPixels((i % columns) * size, (rows - 1 - i / columns) * size, size, size, tile.GetPixels());
                UnityEngine.Object.DestroyImmediate(model);
            }
            sheet.Apply();
            string path = Output + "/all-objects-" + version + ".png";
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
