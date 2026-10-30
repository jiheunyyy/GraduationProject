using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Renders every object prefab in Assets/_Project/Prototype/Models/Objects to a PNG (three-quarter view, lit, on a
/// grey floor) so the models can be checked without Play. Output folder is the "dir" argument or Temp/ObjectPreviews.
/// Run: unity command run_script --file AgentScripts/Verification/RenderObjectPreviews.cs --entry RenderObjectPreviews.Render
/// </summary>
public static class RenderObjectPreviews
{
    const string Models = "Assets/_Project/Prototype/Models/Objects";
    public static object Render() => RenderTo("Temp/ObjectPreviews");
    /// <summary>App icon: the mole prefab in a pose from one of its clips, on the cream card colour, 512 px, saved under Prototype/Textures/Icon and set as the default icon.</summary>
    const string IconDir = "Assets/_Project/Prototype/Textures/Icon", IconPath = IconDir + "/app_icon.png";
    public static string IconClip = "Armature|tudo"; public static float IconTime = 8f; public static Vector3 IconView = new Vector3(.3f, .35f, 1f);   // waving, seen from the front
    public static object RenderIcon()
    {
        Directory.CreateDirectory(IconDir);
        RenderMole(IconPath, IconClip, IconTime, IconView, 512);
        AssetDatabase.ImportAsset(IconPath, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(IconPath);
        importer.textureCompression = TextureImporterCompression.Uncompressed; importer.npotScale = TextureImporterNPOTScale.None; importer.mipmapEnabled = false;
        importer.SaveAndReimport();
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
        var target = UnityEditor.Build.NamedBuildTarget.Unknown;
        var sizes = PlayerSettings.GetIconSizes(target, IconKind.Any); var icons = new Texture2D[sizes.Length];
        for (int i = 0; i < icons.Length; i++) icons[i] = icon;
        PlayerSettings.SetIcons(target, icons, IconKind.Any);
        var android = ApplyAndroidIcons(icon);
        AssetDatabase.SaveAssets();
        return new { icon = IconPath, clip = IconClip, time = IconTime, slots = sizes.Length, android };
    }
    /// <summary>
    /// Android launchers on 8.0+ show the adaptive icon (background + foreground layers), and Unity fills empty
    /// adaptive slots with its own cube, so the default icon alone never reaches the home screen (device check
    /// 2026-10-31). Foreground: the mole inside the 66/108 safe zone on the cream colour; background: plain cream.
    /// Every Android icon kind (adaptive, round, legacy) gets the same artwork.
    /// </summary>
    const string ForegroundPath = IconDir + "/app_icon_foreground.png", BackgroundPath = IconDir + "/app_icon_background.png";
    static object ApplyAndroidIcons(Texture2D icon)
    {
        const int size = 512; const float safe = 66f / 108f;
        var cream = new Color(1f, .96f, .88f);
        var foreground = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var background = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var fill = new Color[size * size]; for (int i = 0; i < fill.Length; i++) fill[i] = cream;
        foreground.SetPixels(fill); background.SetPixels(fill);
        int inner = Mathf.RoundToInt(size * safe), offset = (size - inner) / 2;
        // The imported icon asset is not CPU-readable; the PNG on disk is.
        var readable = new Texture2D(2, 2); readable.LoadImage(File.ReadAllBytes(IconPath));
        var source = readable.GetPixels(); int sw = readable.width, sh = readable.height;
        for (int y = 0; y < inner; y++) for (int x = 0; x < inner; x++)
        {
            int sx = Mathf.Min(sw - 1, x * sw / inner), sy = Mathf.Min(sh - 1, y * sh / inner);
            foreground.SetPixel(offset + x, offset + y, source[sy * sw + sx]);
        }
        Object.DestroyImmediate(readable);
        foreground.Apply(); background.Apply();
        File.WriteAllBytes(ForegroundPath, foreground.EncodeToPNG()); File.WriteAllBytes(BackgroundPath, background.EncodeToPNG());
        Object.DestroyImmediate(foreground); Object.DestroyImmediate(background);
        foreach (var path in new[] { ForegroundPath, BackgroundPath })
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureCompression = TextureImporterCompression.Uncompressed; importer.npotScale = TextureImporterNPOTScale.None; importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
        var fg = AssetDatabase.LoadAssetAtPath<Texture2D>(ForegroundPath); var bg = AssetDatabase.LoadAssetAtPath<Texture2D>(BackgroundPath);
        var target = UnityEditor.Build.NamedBuildTarget.Android;
        var report = new List<string>();
        foreach (var kind in PlayerSettings.GetSupportedIconKinds(target))
        {
            var platformIcons = PlayerSettings.GetPlatformIcons(target, kind);
            foreach (var slot in platformIcons)
            {
                // Two layers = adaptive (background, foreground); one layer = round / legacy.
                if (slot.maxLayerCount >= 2) slot.SetTextures(bg, fg); else slot.SetTextures(icon);
            }
            PlayerSettings.SetPlatformIcons(target, kind, platformIcons);
            report.Add($"{kind}: {platformIcons.Length} slots");
        }
        return report;
    }
    /// <summary>Pose and angle candidates for the icon, 256 px each, in Temp/IconCandidates.</summary>
    public static object RenderIconCandidates()
    {
        const string dir = "Temp/IconCandidates"; Directory.CreateDirectory(dir);
        var views = new[] { ("front", new Vector3(.3f, .35f, 1f)), ("side", new Vector3(1f, .3f, .6f)), ("high", new Vector3(.2f, .9f, .8f)) };
        var poses = new[] { ("idle 2", .5f), ("idle 2", 1.2f), ("gif3", 1f), ("gif3", 2.5f), ("gif3", 4f), ("abrindo bracos", .3f), ("Armature|tudo", 2f), ("Armature|tudo", 5f), ("Armature|tudo", 8f) };
        var files = new List<string>();
        foreach (var (clip, time) in poses) foreach (var (view, dir3) in views)
        { string f = Path.Combine(dir, $"{clip.Replace('|', '-')}_{time:F1}_{view}.png"); RenderMole(f, clip, time, dir3, 256); files.Add(f); }
        return new { count = files.Count, files };
    }
    static void RenderMole(string path, string clipName, float time, Vector3 viewDirection, int size)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prototype/Prefabs/AnimatedMole.prefab");
        if (!prefab) throw new System.InvalidOperationException("mole prefab missing");
        AnimationClip clip = null;
        foreach (var a in AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Prototype/Models/Mole/Mole.fbx")) if (a is AnimationClip c && c.name == clipName) clip = c;
        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        try
        {
            var light = new GameObject("light").AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.5f; light.transform.rotation = Quaternion.Euler(40, -35, 0);
            UnityEditor.SceneManagement.EditorSceneManager.MoveGameObjectToScene(light.gameObject, scene);
            var camera = new GameObject("camera").AddComponent<Camera>(); camera.scene = scene; camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(1f, .96f, .88f); camera.fieldOfView = 24; camera.nearClipPlane = .01f; camera.farClipPlane = 20;
            UnityEditor.SceneManagement.EditorSceneManager.MoveGameObjectToScene(camera.gameObject, scene);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            // The clips address the armature under the Animator, so sample on that object (the prefab root is a wrapper).
            var animator = go.GetComponentInChildren<Animator>(true);
            if (clip) clip.SampleAnimation(animator ? animator.gameObject : go, time);
            var renderers = go.GetComponentsInChildren<Renderer>(); var b = renderers[0].bounds; foreach (var r in renderers) b.Encapsulate(r.bounds);
            float radius = b.extents.magnitude, distance = radius / Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad) * 1.05f;
            camera.transform.position = b.center + viewDirection.normalized * distance; camera.transform.LookAt(b.center);
            var rt = new RenderTexture(size, size, 24); camera.targetTexture = rt; camera.Render();
            var tex = new Texture2D(size, size, TextureFormat.RGB24, false); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, size, size), 0, 0); tex.Apply(); RenderTexture.active = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
        }
        finally { UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene); }
    }
    /// <summary>Candidates: every model file (first .obj/.fbx/.prefab) in each subfolder of Assets/_Candidates, fitted to 0.3 m.</summary>
    public static object RenderCandidates() => RenderTo("Temp/CandidatePreviews", "Assets/_Candidates", true);
    public static object RenderTo(string dir) => RenderTo(dir, Models, false);
    static object RenderTo(string dir, string modelsRoot, bool rawModels)
    {
        Directory.CreateDirectory(dir);
        var written = new List<string>();
        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        try
        {
            var light = new GameObject("light").AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.6f; light.transform.rotation = Quaternion.Euler(50, -30, 0);
            UnityEditor.SceneManagement.EditorSceneManager.MoveGameObjectToScene(light.gameObject, scene);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.transform.localScale = Vector3.one * .2f;
            var lit = Shader.Find("Universal Render Pipeline/Lit"); var floorMat = new Material(lit); floorMat.SetColor("_BaseColor", new Color(.45f, .45f, .42f));
            floor.GetComponent<Renderer>().sharedMaterial = floorMat;
            UnityEditor.SceneManagement.EditorSceneManager.MoveGameObjectToScene(floor, scene);
            var camera = new GameObject("camera").AddComponent<Camera>(); camera.scene = scene; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.8f, .85f, .9f);
            camera.fieldOfView = 30; camera.nearClipPlane = .01f; camera.farClipPlane = 10;
            UnityEditor.SceneManagement.EditorSceneManager.MoveGameObjectToScene(camera.gameObject, scene);
            var rt = new RenderTexture(320, 320, 24); camera.targetTexture = rt;
            foreach (var folder in AssetDatabase.GetSubFolders(modelsRoot))
            {
                string name = Path.GetFileName(folder); var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/{name}.prefab");
                if (!prefab && rawModels)
                    foreach (var f in Directory.GetFiles(folder))
                        if (f.EndsWith(".obj") || f.EndsWith(".fbx") || f.EndsWith(".prefab")) { prefab = AssetDatabase.LoadAssetAtPath<GameObject>(f.Replace(Path.DirectorySeparatorChar, '/')); if (prefab) break; }
                if (!prefab) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                var renderers = go.GetComponentsInChildren<Renderer>(); var b = renderers[0].bounds; foreach (var r in renderers) b.Encapsulate(r.bounds);
                if (rawModels) { float k = .3f / Mathf.Max(b.size.y, 1e-5f); go.transform.localScale = Vector3.one * k; go.transform.position = -new Vector3(b.center.x, b.min.y, b.center.z) * k; b = renderers[0].bounds; foreach (var r in renderers) b.Encapsulate(r.bounds); }
                float radius = b.extents.magnitude; float distance = radius / Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad) * 1.1f;
                camera.transform.position = b.center + new Vector3(-.7f, .6f, -.9f).normalized * distance; camera.transform.LookAt(b.center);
                camera.Render();
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply(); RenderTexture.active = null;
                string file = Path.Combine(dir, name + ".png"); File.WriteAllBytes(file, tex.EncodeToPNG()); written.Add(file);
                Object.DestroyImmediate(tex); Object.DestroyImmediate(go);
            }
            Object.DestroyImmediate(rt); Object.DestroyImmediate(floorMat);
        }
        finally { UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene); }
        return new { count = written.Count, files = written };
    }
}
