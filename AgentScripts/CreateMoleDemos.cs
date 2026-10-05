using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using Unity.XR.CoreUtils;
using MoleHunt.Shared;
using MoleHunt.TrackA;
using MoleHunt.TrackB;

// Run with: unity command run_script --file AgentScripts/CreateMoleDemos.cs --entry CreateMoleDemos.Create
// Additive authoring preserves any scene already open. Existing demo scenes are never overwritten.
public static class CreateMoleDemos
{
    const string Root = "Assets/_Project/";
    public static object Create()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Stop Play mode first.");
        Scene original = SceneManager.GetActiveScene();
        if (original.isDirty) throw new Exception("Current scene has unsaved changes; preserve them before generating demos.");
        AssetDatabase.Refresh();
        EnsureFolder(Root.TrimEnd('/'));
        EnsureFolder(Root + "Shared/Materials");
        Material floor = Material("Floor", new Color(0.16f, 0.23f, 0.25f));
        Material rim = Material("Hole rim", new Color(0.36f, 0.46f, 0.38f));
        Material dark = Material("Hole", new Color(0.018f, 0.027f, 0.031f));
        Material teal = Material("Signal", new Color(0.15f, 0.95f, 0.75f));
        Material gold = Material("Trap", new Color(1, 0.62f, 0.15f));
        Material grid = Material("Grid", new Color(0.23f, 0.32f, 0.33f));
        string aPath = Root + "TrackA_Game/TrackA_Main.unity";
        string bPath = Root + "TrackB_ARSound/TrackB_Main.unity";
        if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(aPath))
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            var plane = Primitive("Floor - 10m x 10m", PrimitiveType.Plane, Vector3.zero, Vector3.one, floor);
            var cameraObject = new GameObject("PC Player Camera", typeof(Camera), typeof(AudioListener), typeof(DesktopExplorer));
            var camera = cameraObject.GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(0, 1.6f, -4);
            camera.transform.rotation = Quaternion.Euler(18, 0, 0);
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 40;
            camera.fieldOfView = 68;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.035f, 0.065f, 0.085f);
            var controller = new GameObject("Track A - Game").AddComponent<TrackAGame>();
            controller.playerCamera = camera;
            controller.holes = new Transform[6];
            for (int i = 0; i < 6; i++)
            {
                float angle = i * Mathf.PI / 3;
                Vector3 p = new Vector3(Mathf.Sin(angle) * 2.4f, 0.025f, Mathf.Cos(angle) * 2.4f);
                var hole = Primitive("Hole " + (i + 1), PrimitiveType.Cylinder, p, new Vector3(0.8f, 0.025f, 0.8f), rim);
                hole.AddComponent<HoleTarget>().index = i;
                controller.holes[i] = hole.transform;
                var opening = Primitive("Opening", PrimitiveType.Cylinder, p + Vector3.up * 0.05f, new Vector3(0.62f, 0.01f, 0.62f), dark);
                opening.transform.SetParent(hole.transform, true);
                opening.AddComponent<HoleTarget>().index = i;
            }
            var lines = new GameObject("One metre reference grid");
            for (int i = -5; i <= 5; i++)
            {
                var x = Primitive("Grid X " + i, PrimitiveType.Cube, new Vector3(i, 0.002f, 0), new Vector3(0.012f, 0.002f, 10), grid);
                var z = Primitive("Grid Z " + i, PrimitiveType.Cube, new Vector3(0, 0.002f, i), new Vector3(10, 0.002f, 0.012f), grid);
                UnityEngine.Object.DestroyImmediate(x.GetComponent<Collider>());
                UnityEngine.Object.DestroyImmediate(z.GetComponent<Collider>());
                x.transform.SetParent(lines.transform); z.transform.SetParent(lines.transform);
            }
            var trap = new GameObject("Active trap marker");
            for (int i = 0; i < 4; i++)
            {
                bool horizontal = i < 2;
                Vector3 offset = horizontal ? new Vector3(0, 0, i == 0 ? -0.46f : 0.46f) : new Vector3(i == 2 ? -0.46f : 0.46f, 0, 0);
                var bar = Primitive("Trap bar", PrimitiveType.Cube, offset, horizontal ? new Vector3(1, 0.08f, 0.08f) : new Vector3(0.08f, 0.08f, 1), gold);
                bar.transform.SetParent(trap.transform, false);
                UnityEngine.Object.DestroyImmediate(bar.GetComponent<Collider>());
            }
            controller.trapMarker = trap.transform;
            trap.SetActive(false);
            var debug = Primitive("Debug mole - H to reveal", PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.22f, teal);
            UnityEngine.Object.DestroyImmediate(debug.GetComponent<Collider>());
            controller.debugMarker = debug.transform;
            debug.SetActive(false);
            controller.beacon = new GameObject("Mole detector sound").AddComponent<DirectionalBeacon>();
            controller.beacon.listener = camera.transform;
            EditorSceneManager.SaveScene(scene, aPath);
            EditorSceneManager.CloseScene(scene, true);
        }
        if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(bPath))
        {
            if (!AssetDatabase.CopyAsset("Assets/Scenes/SampleScene.unity", bPath)) throw new Exception("Template copy failed.");
            Scene scene = EditorSceneManager.OpenScene(bPath, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            var roots = scene.GetRootGameObjects();
            var origin = roots.SelectMany(x => x.GetComponentsInChildren<XROrigin>(true)).Single();
            var session = roots.SelectMany(x => x.GetComponentsInChildren<ARSession>(true)).Single();
            foreach (var root in roots)
            {
                bool keep = origin.transform.IsChildOf(root.transform) || session.transform.IsChildOf(root.transform);
                root.SetActive(keep);
                PrefabUtility.RecordPrefabInstancePropertyModifications(root);
            }
            origin.gameObject.SetActive(true);
            session.gameObject.SetActive(true);
            // Preserve the copied template but disable its gameplay/input interactions.
            foreach (var behaviour in origin.GetComponentsInChildren<MonoBehaviour>(true))
            {
                var type = behaviour.GetType();
                if ((type.Namespace ?? "").Contains("Interaction.Toolkit") && type.Name != "InputActionManager")
                {
                    behaviour.enabled = false;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(behaviour);
                }
            }
            var planeManager = origin.GetComponent<ARPlaneManager>() ?? origin.gameObject.AddComponent<ARPlaneManager>();
            planeManager.enabled = true;
            planeManager.requestedDetectionMode = PlaneDetectionMode.Horizontal;
            PrefabUtility.RecordPrefabInstancePropertyModifications(planeManager);
            var raycastManager = origin.GetComponent<ARRaycastManager>() ?? origin.gameObject.AddComponent<ARRaycastManager>();
            raycastManager.enabled = true;
            var anchorManager = origin.GetComponent<ARAnchorManager>() ?? origin.gameObject.AddComponent<ARAnchorManager>();
            anchorManager.enabled = true;
            var demo = new GameObject("Track B - AR Sound Lab").AddComponent<ARSoundDemo>();
            demo.arCamera = origin.Camera;
            demo.raycasts = raycastManager;
            demo.planes = planeManager;
            demo.anchors = anchorManager;
            demo.markerMaterial = teal;
            if (!demo.arCamera.GetComponent<AudioListener>()) demo.arCamera.gameObject.AddComponent<AudioListener>();
            EditorSceneManager.SaveScene(scene);
            EditorSceneManager.CloseScene(scene, true);
        }
        SceneManager.SetActiveScene(original);
        return new { trackA = aPath, trackB = bPath, original = original.path, originalDirty = original.isDirty };
    }

    static Material Material(string name, Color color)
    {
        string path = Root + "Shared/Materials/" + name.Replace(' ', '_') + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing) return existing;
        var shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (!shader) throw new Exception("URP Unlit shader missing.");
        var material = new Material(shader) { name = name };
        material.SetColor("_BaseColor", color);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    static GameObject Primitive(string name, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
    {
        var obj = GameObject.CreatePrimitive(type);
        obj.name = name; obj.transform.position = position; obj.transform.localScale = scale;
        obj.GetComponent<Renderer>().sharedMaterial = material;
        return obj;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int split = path.LastIndexOf('/');
        EnsureFolder(path.Substring(0, split));
        AssetDatabase.CreateFolder(path.Substring(0, split), path.Substring(split + 1));
    }
}
