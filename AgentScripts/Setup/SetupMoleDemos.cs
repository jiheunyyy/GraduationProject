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

// Run with: unity command run_script --file AgentScripts/Setup/SetupMoleDemos.cs --entry SetupMoleDemos.Apply
public static class SetupMoleDemos
{
    public static object Apply() => Setup("Assets/_Project");
    //프로젝트를 기준으로 시연 환경을 준비

    // A separate root also permits checking fresh setup without touching the real scenes.
    internal static object Setup(string root)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Stop Play mode first.");
        var original = SceneManager.GetActiveScene();
        string aPath = root + "/TrackA_Game/TrackA_Main.unity";
        string bPath = root + "/TrackB_ARSound/TrackB_Main.unity";
        foreach (string path in new[] { aPath, bPath })
        {
            var loaded = SceneManager.GetSceneByPath(path);
            if (loaded.IsValid() && loaded.isLoaded && loaded.isDirty)
                throw new Exception("Save the scene before setup: " + path);
        }
        if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(bPath)
            && !AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/SampleScene.unity"))
            throw new Exception("The AR template scene is missing.");
        EnsureFolder(root + "/Shared/Materials");
        EnsureFolder(root + "/TrackA_Game");
        EnsureFolder(root + "/TrackB_ARSound");
        try
        {
            //씬을 만들었는지 기록
            bool createdA = SetupTrackA(root, aPath);
            bool createdB = SetupTrackB(root, bPath);
            ConfigureAudio();
            return new { trackA = aPath, trackB = bPath, createdA, createdB,
                spatializer = AudioSettings.GetSpatializerPluginName() };
        }
        finally
        {
            if (original.IsValid() && original.isLoaded) SceneManager.SetActiveScene(original);
        }
    }

    //씬이 열려있는지 확인하고 새로 만들거나 열린 씬을 사용
    static bool SetupTrackA(string assetRoot, string path)
    {
        bool created = !AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
        var scene = SceneManager.GetSceneByPath(path);
        bool opened = !scene.IsValid() || !scene.isLoaded;
        if (created) scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        else if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            if (created) CreateTrackA(assetRoot);
            var game = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<TrackAGame>(true)).Single();
            bool changed = ConfigureTrackA(assetRoot, game, created);
            if (created || changed)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene, path)) throw new Exception("Scene save failed: " + path);
            }
            return created;
        }
        finally
        {
            if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
        }
    }

    //트랙A 씬을 처음 만들 때만 실행
    static void CreateTrackA(string assetRoot)
    {
        var floor = Material(assetRoot, "Floor", new Color(0.16f, 0.23f, 0.25f));
        var rim = Material(assetRoot, "Hole rim", new Color(0.36f, 0.46f, 0.38f));
        var dark = Material(assetRoot, "Hole", new Color(0.018f, 0.027f, 0.031f));
        var teal = Material(assetRoot, "Signal", new Color(0.15f, 0.95f, 0.75f));
        var gold = Material(assetRoot, "Trap", new Color(1, 0.62f, 0.15f));
        var grid = Material(assetRoot, "Grid", new Color(0.23f, 0.32f, 0.33f));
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
    }

    static bool ConfigureTrackA(string assetRoot, TrackAGame game, bool created)
    {
        bool changed = created || !game.obstacleMaterial || !game.moleVisual;
        if (!changed) return false;
        Undo.RecordObject(game, "Configure mole demo");
        if (created) game.randomizeEachSession = true;
        if (!game.obstacleMaterial)
            game.obstacleMaterial = Material(assetRoot, "Obstacle", new Color(0.73f, 0.38f, 0.13f));
        if (!game.moleVisual)
        {
            var root = new GameObject("Mole - emerge at burrow arrivals");
            Undo.RegisterCreatedObjectUndo(root, "Create mole visual");
            var fur = Material(assetRoot, "Mole_fur", new Color(0.38f, 0.23f, 0.15f));
            var nose = Material(assetRoot, "Mole_nose", new Color(0.95f, 0.58f, 0.51f));
            var eyes = Material(assetRoot, "Mole_eyes", new Color(0.025f, 0.02f, 0.02f));
            Part(root.transform, "Body", Vector3.zero, new Vector3(0.46f, 0.6f, 0.46f), fur);
            Part(root.transform, "Nose", new Vector3(0, 0.03f, -0.245f), new Vector3(0.15f, 0.11f, 0.1f), nose);
            foreach (int side in new[] { -1, 1 })
            {
                Part(root.transform, "Eye", new Vector3(side * 0.12f, 0.14f, -0.19f), Vector3.one * 0.065f, eyes);
                Part(root.transform, "Paw", new Vector3(side * 0.24f, -0.14f, -0.09f), new Vector3(0.14f, 0.08f, 0.18f), nose);
            }
            game.moleVisual = root.transform;
            root.SetActive(false);
        }
        EditorUtility.SetDirty(game);
        return true;
    }

    static bool SetupTrackB(string assetRoot, string path)
    {
        // Existing AR scenes keep their authored objects, connections and settings.
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path)) return false;
        if (!AssetDatabase.CopyAsset("Assets/Scenes/SampleScene.unity", path)) throw new Exception("Template copy failed.");
        var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            ConfigureTrackB(scene, Material(assetRoot, "Signal", new Color(0.15f, 0.95f, 0.75f)));
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Scene save failed: " + path);
            return true;
        }
        catch
        {
            // Remove only the newly copied incomplete scene, so setup can be retried.
            EditorSceneManager.CloseScene(scene, true);
            AssetDatabase.DeleteAsset(path);
            throw;
        }
        finally
        {
            if (scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
        }
    }

    static void ConfigureTrackB(Scene scene, Material teal)
    {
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
        //ARSOundDemo에 연결
        demo.arCamera = origin.Camera;
        demo.raycasts = raycastManager;
        demo.planes = planeManager;
        demo.anchors = anchorManager;
        demo.markerMaterial = teal;
        if (!demo.arCamera.GetComponent<AudioListener>()) demo.arCamera.gameObject.AddComponent<AudioListener>();
    }

    static void ConfigureAudio()
    {
        var audioAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset")[0];
        var audio = new SerializedObject(audioAsset);
        var plugin = audio.FindProperty("m_SpatializerPlugin");
        // Fill an unset spatializer; preserve an explicit existing choice.
        if (string.IsNullOrEmpty(plugin.stringValue))
        {
            plugin.stringValue = "Steam Audio Spatializer";
            audio.ApplyModifiedProperties();
        }
        var settings = SteamAudio.SteamAudioSettings.Singleton;
        if (settings.SOFAFiles == null)
        {
            settings.SOFAFiles = new SteamAudio.SOFAFile[0];
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
        }
    }

    static Material Material(string root, string name, Color color)
    {
        string path = root + "/Shared/Materials/" + name.Replace(' ', '_') + ".mat";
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
    static void Part(Transform root, string name, Vector3 position, Vector3 scale, Material material)
    {
        var part = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        part.name = name;
        part.transform.SetParent(root, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        part.GetComponent<Renderer>().sharedMaterial = material;
        UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
    }
}
