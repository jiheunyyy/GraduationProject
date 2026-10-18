using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using MoleHunt.TrackA;

public static class ApplyWoodenTrap
{
    const string Source = "Assets/_TrapImportTemp/Survival.fbx";
    const string Folder = "Assets/_Project/TrackA_Game/Models/WoodenTrap";
    public static object ShowInScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Stop Play first.");
        var game = UnityEngine.Object.FindAnyObjectByType<TrackAGame>();
        if (!game || game.gameObject.scene.path != "Assets/_Project/TrackA_Game/TrackA_Main.unity")
            throw new Exception("Open Track A first.");
        var root = game.trapMarker;
        Undo.RecordObject(root.gameObject, "Show trap in scene");
        Undo.RecordObject(root, "Position trap preview");
        root.gameObject.SetActive(true);
        root.position = game.holes[0].position + Vector3.up * .16f;
        game.SendMessage("PositionTrapClearOfHoles");
        EditorSceneManager.MarkSceneDirty(game.gameObject.scene);
        EditorSceneManager.SaveScene(game.gameObject.scene);
        Selection.activeGameObject = root.gameObject;
        var renderer = root.GetComponentInChildren<Renderer>();
        var bounds = renderer.bounds;
        bounds.Encapsulate(new Bounds(game.holes[0].position, new Vector3(.75f, .15f, .75f)));
        if (SceneView.lastActiveSceneView)
            SceneView.lastActiveSceneView.LookAt(bounds.center, Quaternion.Euler(30, -35, 0), bounds.size.magnitude * 1.3f);
        SceneView.RepaintAll();
        return new { visible = root.gameObject.activeInHierarchy && renderer.enabled, sceneSaved = !game.gameObject.scene.isDirty, mesh = renderer.name };
    }

    public static object Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Stop Play first.");
        var game = UnityEngine.Object.FindAnyObjectByType<TrackAGame>();
        if (!game || game.gameObject.scene.path != "Assets/_Project/TrackA_Game/TrackA_Main.unity")
            throw new Exception("Open Track A first.");
        if (game.gameObject.scene.isDirty) throw new Exception("Save the scene first.");
        Inspect();
        Directory.CreateDirectory(Folder);
        AssetDatabase.Refresh();
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Source).GetComponentsInChildren<MeshFilter>(true).Single(m => m.name == "Traps.003");
        var mesh = UnityEngine.Object.Instantiate(source.sharedMesh);
        mesh.name = "WoodenTrap";
        var matrix = source.transform.localToWorldMatrix;
        var vertices = mesh.vertices.Select(v => matrix.MultiplyPoint3x4(v)).ToArray();
        var bounds = new Bounds(vertices[0], Vector3.zero);
        foreach (var v in vertices) bounds.Encapsulate(v);
        float scale = 1.25f / Mathf.Max(bounds.size.x, bounds.size.z);
        Vector3 pivot = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        mesh.vertices = vertices.Select(v => (v - pivot) * scale).ToArray();
        if (matrix.determinant < 0)
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var triangles = mesh.GetTriangles(s);
                for (int i = 0; i < triangles.Length; i += 3)
                { int swap = triangles[i]; triangles[i] = triangles[i + 2]; triangles[i + 2] = swap; }
                mesh.SetTriangles(triangles, s);
            }
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        var savedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Folder + "/WoodenTrap.asset");
        if (savedMesh) { EditorUtility.CopySerialized(mesh, savedMesh); UnityEngine.Object.DestroyImmediate(mesh); mesh = savedMesh; }
        else AssetDatabase.CreateAsset(mesh, Folder + "/WoodenTrap.asset");
        var materials = source.GetComponent<Renderer>().sharedMaterials.Select((material, index) =>
        {
            string path = Folder + "/Wood_" + index + ".mat";
            var result = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!result)
            {
                result = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Trap wood " + index };
                result.SetColor("_BaseColor", material.color);
                result.SetFloat("_Smoothness", .15f);
                AssetDatabase.CreateAsset(result, path);
            }
            return result;
        }).ToArray();
        var prefabObject = new GameObject("Wooden trap", typeof(MeshFilter), typeof(MeshRenderer));
        prefabObject.GetComponent<MeshFilter>().sharedMesh = mesh;
        prefabObject.GetComponent<MeshRenderer>().sharedMaterials = materials;
        string prefabPath = Folder + "/WoodenTrap.prefab";
        var prefab = PrefabUtility.SaveAsPrefabAsset(prefabObject, prefabPath);
        UnityEngine.Object.DestroyImmediate(prefabObject);
        var root = game.trapMarker;
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Use wooden survival trap");
        foreach (Transform child in root.Cast<Transform>().ToArray()) Undo.DestroyObjectImmediate(child.gameObject);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
        Undo.RegisterCreatedObjectUndo(instance, "Install wooden trap");
        // TrackAGame places its marker 0.16m above the hole; seat the support on the ground.
        instance.transform.localPosition = new Vector3(.12f, -.16f, .12f);
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one;
        EditorSceneManager.MarkSceneDirty(game.gameObject.scene);
        EditorSceneManager.SaveScene(game.gameObject.scene);
        AssetDatabase.SaveAssets();
        Undo.CollapseUndoOperations(group);
        // The prefab owns copies of the chosen mesh/materials; the rest of the pack is not needed.
        AssetDatabase.DeleteAsset("Assets/_TrapImportTemp");
        return new { prefabPath, source = "Traps.003", vertices = mesh.vertexCount, size = mesh.bounds.size.ToString(), materials = materials.Length };
    }

    public static async Task<object> VerifyLive()
    {
        var game = UnityEngine.Object.FindAnyObjectByType<TrackAGame>();
        if (!Application.isPlaying || !game) throw new Exception("Enter Track A Play mode.");
        int frames = Time.frameCount;
        game.Restart(25);
        int hole = (game.Simulation.CurrentHole + 1) % game.holes.Length;
        game.Simulation.PlaceTrap(hole, .8f);
        await Task.Delay(150);
        if (Time.frameCount <= frames || !game.trapMarker.gameObject.activeSelf) throw new Exception("Trap did not appear.");
        if (Vector3.Distance(game.trapMarker.position, game.holes[hole].position + Vector3.up * .16f) > .001f)
            throw new Exception("Trap is not positioned at the selected hole.");
        if (game.trapMarker.GetComponentsInChildren<MeshRenderer>().Length != 1 || game.trapMarker.GetComponentsInChildren<Collider>().Length != 0)
            throw new Exception("Trap must contain only the selected mesh and must not block hole selection.");
        var bounds = game.trapMarker.GetComponentInChildren<MeshRenderer>().bounds;
        var holePosition = game.holes[hole].position;
        float dx = Mathf.Max(bounds.min.x - holePosition.x, 0, holePosition.x - bounds.max.x);
        float dz = Mathf.Max(bounds.min.z - holePosition.z, 0, holePosition.z - bounds.max.z);
        if (dx > .001f || dz > .001f) throw new Exception("Raised trap must cover the selected hole.");
        var filter = game.trapMarker.GetComponentInChildren<MeshFilter>();
        foreach (var vertex in filter.sharedMesh.vertices)
        {
            var world = filter.transform.TransformPoint(vertex);
            if (world.y > holePosition.y + .105f) continue;
            if (new Vector2(world.x - holePosition.x, world.z - holePosition.z).magnitude < .4f)
                throw new Exception("Trap base intersects the burrow rim.");
        }
        await Task.Delay(1000);
        if (game.trapMarker.gameObject.activeSelf) throw new Exception("Expired trap remained visible.");
        return new { passed = true, frames = Time.frameCount - frames, checks = "placement, selected mesh only, no raycast obstruction, expiry" };
    }

    public static async Task<object> PreviewGame()
    {
        var game = UnityEngine.Object.FindAnyObjectByType<TrackAGame>();
        if (!Application.isPlaying || !game) throw new Exception("Enter Track A Play mode.");
        game.Restart(25);
        int hole = (game.Simulation.CurrentHole + 1) % game.holes.Length;
        game.Simulation.PlaceTrap(hole, 60);
        game.playerCamera.GetComponent<DesktopExplorer>().enabled = false;
        var position = game.holes[hole].position;
        game.playerCamera.transform.position = position + new Vector3(-1.6f, 1.2f, 1.6f);
        game.playerCamera.transform.LookAt(position + Vector3.up * .45f);
        await Task.Delay(100);
        game.enabled = false;
        return new { visible = game.trapMarker.gameObject.activeSelf, hole };
    }
    public static object Preview()
    {
        Inspect();
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Source).GetComponentsInChildren<MeshFilter>(true).Single(m => m.name == "Traps.003");
        var go = UnityEngine.Object.Instantiate(source.gameObject);
        go.transform.position = Vector3.zero;
        var renderer = go.GetComponent<Renderer>();
        var bounds = renderer.bounds;
        var preview = new PreviewRenderUtility();
        try
        {
            preview.AddSingleGO(go);
            preview.camera.fieldOfView = 30;
            preview.camera.nearClipPlane = 0.01f;
            preview.camera.farClipPlane = 1000;
            preview.camera.clearFlags = CameraClearFlags.Color;
            preview.camera.backgroundColor = new Color(.75f,.75f,.75f);
            preview.lights[0].intensity = 1.2f;
            preview.lights[0].transform.rotation = Quaternion.Euler(35, -35, 0);
            preview.lights[1].intensity = .7f;
            for (int i = 0; i < 3; i++)
            {
                var direction = Quaternion.Euler(0, i * 120, 0) * new Vector3(1, .6f, -1).normalized;
                preview.camera.transform.position = bounds.center + direction * bounds.size.magnitude * 1.6f;
                preview.camera.transform.LookAt(bounds.center);
                preview.BeginStaticPreview(new Rect(0,0,640,640));
                preview.Render(true);
                var image = preview.EndStaticPreview();
                File.WriteAllBytes(".utmp/trap-" + i + ".png", image.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(image);
            }
            return new { source = source.name, bounds = bounds.ToString() };
        }
        finally { preview.Cleanup(); }
    }
    public static object Inspect()
    {
        Directory.CreateDirectory("Assets/_TrapImportTemp");
        if (!File.Exists(Source)) File.Copy("서바이벌 도구/source/plain.fbx", Source);
        AssetDatabase.ImportAsset(Source, ImportAssetOptions.ForceSynchronousImport);
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
        return model.GetComponentsInChildren<MeshFilter>(true).Select(m => new {
            m.name, mesh = m.sharedMesh.name, vertices = m.sharedMesh.vertexCount,
            position = m.transform.position.ToString(), bounds = m.GetComponent<Renderer>().bounds.ToString(),
            materials = m.GetComponent<Renderer>().sharedMaterials.Select(x => x.name).ToArray()
        }).ToArray();
    }
}
