using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using MoleHunt.TrackA;

public static class UpgradeMoleDemos
{
    public static object Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Stop Play mode first.");
        var original = SceneManager.GetActiveScene();
        var scene = SceneManager.GetSceneByPath(MoleHunt.Editor.DemoBuildMenu.TrackA);
        bool opened = !scene.IsValid() || !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(MoleHunt.Editor.DemoBuildMenu.TrackA, OpenSceneMode.Additive);
        if (scene.isDirty) throw new Exception("Track A has unsaved changes; keep them before upgrading.");
        SceneManager.SetActiveScene(scene);
        try
        {
            var game = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<TrackAGame>(true)).Single();
            Undo.RecordObject(game, "Upgrade mole demo");
            game.randomizeEachSession = true;
            game.obstacleMaterial = Material("Obstacle", new Color(0.73f, 0.38f, 0.13f));
            if (!game.moleVisual)
            {
                var root = new GameObject("Mole - emerge at burrow arrivals");
                Undo.RegisterCreatedObjectUndo(root, "Create mole visual");
                var fur = Material("Mole_fur", new Color(0.38f, 0.23f, 0.15f));
                var nose = Material("Mole_nose", new Color(0.95f, 0.58f, 0.51f));
                var eyes = Material("Mole_eyes", new Color(0.025f, 0.02f, 0.02f));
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
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        finally
        {
            if (opened) EditorSceneManager.CloseScene(scene, true);
            SceneManager.SetActiveScene(original);
        }
        var audioAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset")[0];
        var audio = new SerializedObject(audioAsset);
        audio.FindProperty("m_SpatializerPlugin").stringValue = "Steam Audio Spatializer";
        audio.ApplyModifiedProperties();
        // Create and serialize defaults before Play. Steam Audio's newly created settings use a null SOFA array.
        var settings = SteamAudio.SteamAudioSettings.Singleton;
        if (settings.SOFAFiles == null) settings.SOFAFiles = new SteamAudio.SOFAFile[0];
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();
        return new { spatializer = AudioSettings.GetSpatializerPluginName(), scene = MoleHunt.Editor.DemoBuildMenu.TrackA };
    }

    static Material Material(string name, Color color)
    {
        string path = "Assets/_Project/Shared/Materials/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material) return material;
        material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
        material.SetColor("_BaseColor", color);
        AssetDatabase.CreateAsset(material, path);
        return material;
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
