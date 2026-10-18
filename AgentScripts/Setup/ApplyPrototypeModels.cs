using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using MoleHunt.TrackA;
using MoleHunt.Prototype;
using MoleHunt.Prototype.Editor;

public static class ApplyPrototypeModels
{
    const string TrackA = "Assets/_Project/TrackA_Game/TrackA_Main.unity";
    const string PrefabPath = "Assets/_Project/Prototype/Prefabs/AnimatedMole.prefab";

    public static object Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Stop Play first.");
        if (!EditorSceneManager.SaveOpenScenes()) throw new Exception("Could not save open scenes.");
        var sourceScene = SceneManager.GetSceneByPath(TrackA);
        bool openedSource = !sourceScene.isLoaded;
        if (openedSource) sourceScene = EditorSceneManager.OpenScene(TrackA, OpenSceneMode.Additive);
        var game = UnityEngine.Object.FindAnyObjectByType<TrackAGame>();
        Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
        AssetDatabase.Refresh();
        var copy = UnityEngine.Object.Instantiate(game.moleVisual.gameObject);
        GameObject mole;
        try
        {
            copy.name = "Animated mole";
            copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            copy.transform.localScale = Vector3.one;
            copy.SetActive(true);
            mole = PrefabUtility.SaveAsPrefabAsset(copy, PrefabPath);
        }
        finally { UnityEngine.Object.DestroyImmediate(copy); }
        float hidden = game.moleHiddenHeight, surfaced = game.moleSurfaceHeight;
        if (openedSource) EditorSceneManager.CloseScene(sourceScene, true);
        var scene = EditorSceneManager.OpenScene(PrototypeSceneSetup.ScenePath, OpenSceneMode.Single);
        var app = UnityEngine.Object.FindAnyObjectByType<PrototypeBootstrap>();
        var view = app.boardView;
        Undo.RecordObject(view, "Use animated mole and burrow models in integrated prototype");
        view.molePrefab = mole;
        view.burrowPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/TrackA_Game/Models/DirtHole/DirtBurrow.prefab");
        view.trapPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/TrackA_Game/Models/WoodenTrap/WoodenTrap.prefab");
        view.moleHiddenHeight = hidden; view.moleSurfaceHeight = surfaced;
        if (!view.molePrefab || !view.burrowPrefab || !view.trapPrefab) throw new Exception("Missing presentation prefab.");
        EditorUtility.SetDirty(view);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        return new { scene = scene.path, mole = PrefabPath, holeDiameter = app.settings.holeVisualDiameter,
            surfacedHeight = surfaced, rigs = mole.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length };
    }
}
