using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class CompareObjectSizes
{
    static Bounds Bounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>()
            .Where(r => r is MeshRenderer || r is SkinnedMeshRenderer)
            .ToArray();
        var b = rs[0].bounds;
        foreach (var r in rs)
            b.Encapsulate(r.bounds);
        return b;
    }

    public static Task<object> Run() => Render(false);

    public static Task<object> Decorations() => Render(true);

    static async Task<object> Render(bool decorations)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        var rt = new RenderTexture(256, 256, 24);
        var previous = RenderTexture.active;
        var result = new List<object>();
        Directory.CreateDirectory(ArHunt.Editor.VerificationScope.ReviewDirectory + "/Art/ObjectSizes");
        try
        {
            var light = new GameObject("Size review light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.3f;
            light.transform.rotation = Quaternion.Euler(45, -30, 0);
            EditorSceneManager.MoveGameObjectToScene(light.gameObject, scene);
            var camera = new GameObject("Size review camera").AddComponent<Camera>();
            EditorSceneManager.MoveGameObjectToScene(camera.gameObject, scene);
            camera.scene = scene;
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = .4f;
            camera.nearClipPlane = .01f;
            camera.farClipPlane = 10;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.9f, .91f, .88f);
            camera.transform.position = new Vector3(0, .75f, -2);
            camera.transform.LookAt(new Vector3(0, .27f, 0));
            camera.targetTexture = rt;
            if (decorations)
            {
                camera.orthographicSize = .22f;
                camera.transform.position = new Vector3(0, 1.1f, -2);
                camera.transform.LookAt(new Vector3(0, .07f, 0));
                var prefabs = AssetDatabase
                    .FindAssets("t:BiomeDefinition", new[] { "Assets/_Project/Games/SignalHunter/Settings/Biomes" })
                    .Select(g => AssetDatabase.LoadAssetAtPath<BiomeDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                    .Where(d => d.decorations != null)
                    .SelectMany(d => d.decorations)
                    .Where(p => p)
                    .Distinct()
                    .OrderBy(p => p.name);
                foreach (var prefab in prefabs)
                {
                    var go = Object.Instantiate(prefab);
                    EditorSceneManager.MoveGameObjectToScene(go, scene);
                    await Task.Delay(40);
                    var size = Bounds(go).size;
                    camera.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(256, 256, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, 256, 256), 0, 0);
                    tex.Apply();
                    File.WriteAllBytes(ArHunt.Editor.VerificationScope.ReviewDirectory + "/Art/ObjectSizes/" + prefab.name + ".png", tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                    result.Add(
                        new
                        {
                            id = prefab.name,
                            height = size.y,
                            width = size.x,
                            depth = size.z,
                        }
                    );
                    Object.DestroyImmediate(go);
                }
                return result;
            }
            foreach (
                var guid in AssetDatabase.FindAssets(
                    "t:InteractiveObjectDefinition",
                    new[] { "Assets/_Project/Games/MoleHunt/Settings/Objects" }
                )
            )
            {
                var d = AssetDatabase.LoadAssetAtPath<InteractiveObjectDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                var owner = new GameObject("Size review " + d.Id);
                EditorSceneManager.MoveGameObjectToScene(owner, scene);
                var raw = Object.Instantiate(d.prefab, owner.transform);
                await Task.Delay(40);
                var size = Bounds(raw).size;
                Object.DestroyImmediate(raw);
                var view = owner.AddComponent<InteractiveObjectView>();
                view.Initialize();
                view.Show(
                    new InteractiveObjectLayout(
                        new List<InteractiveObjectPlacement>
                        {
                            new InteractiveObjectPlacement(Vector2.zero, 0, "real:Wood", true),
                        },
                        new[] { d },
                        1,
                        ""
                    ),
                    0,
                    true
                );
                owner.transform.GetChild(0).localRotation = Quaternion.identity;
                view.Present(new[] { new InteractiveObjectState(d) }, 0);
                foreach (var skin in owner.GetComponentsInChildren<SkinnedMeshRenderer>())
                    skin.updateWhenOffscreen = true;
                await Task.Delay(50);
                camera.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(256, 256, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 256, 256), 0, 0);
                tex.Apply();
                File.WriteAllBytes(ArHunt.Editor.VerificationScope.ReviewDirectory + "/Art/ObjectSizes/" + d.Id + ".png", tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                result.Add(
                    new
                    {
                        id = d.Id,
                        height = size.y,
                        width = size.x,
                        depth = size.z,
                        configuredHeight = d.height,
                    }
                );
                Object.DestroyImmediate(owner);
            }
        }
        finally
        {
            RenderTexture.active = previous;
            Object.DestroyImmediate(rt);
            EditorSceneManager.ClosePreviewScene(scene);
        }
        return result;
    }
}
