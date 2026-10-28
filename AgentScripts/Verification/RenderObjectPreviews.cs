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
