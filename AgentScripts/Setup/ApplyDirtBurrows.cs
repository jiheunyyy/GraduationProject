using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using MoleHunt.TrackA;

public static class ApplyDirtBurrows
{
    const string Folder = "Assets/_Project/TrackA_Game/Models/DirtHole/";
    public static object Resize()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Stop Play first.");
        var game = UnityEngine.Object.FindAnyObjectByType<TrackAGame>();
        foreach (var soil in game.holeSoil)
        {
            Undo.RecordObject(soil.transform, "Reduce burrow diameter");
            soil.transform.localScale = Vector3.one * .75f;
            PrefabUtility.RecordPrefabInstancePropertyModifications(soil.transform);
        }
        foreach (var hole in game.holes)
        {
            var collider = hole.GetComponent<BoxCollider>();
            Undo.RecordObject(collider, "Match smaller burrow");
            collider.size = new Vector3(.75f,.105f,.75f);
            collider.center = Vector3.up * .0525f;
        }
        foreach (Transform trap in game.trapMarker)
        {
            Undo.RecordObject(trap, "Adjust rear trap clearance");
            trap.localPosition = new Vector3(.12f,-.16f,.12f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(trap);
        }
        EditorSceneManager.MarkSceneDirty(game.gameObject.scene);
        EditorSceneManager.SaveScene(game.gameObject.scene);
        return new { diameter = .75f, trapOffset = new Vector3(.12f, -.16f, .12f).ToString() };
    }
    public static object Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Stop Play first.");
        var game = UnityEngine.Object.FindAnyObjectByType<TrackAGame>();
        if (!game || game.gameObject.scene.path != "Assets/_Project/TrackA_Game/TrackA_Main.unity") throw new Exception("Open Track A.");
        if (game.gameObject.scene.isDirty) throw new Exception("Save scene changes first.");
        AssetDatabase.ImportAsset(Folder + "DirtHole.fbx", ImportAssetOptions.ForceSynchronousImport);
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "DirtHole.fbx");
        var red = Material("Red rim", new Color(.907f,.255f,.141f), false);
        var earth = Material("Soil", new Color(.38f,.267f,.071f), false);
        var darkness = Material("Burrow darkness", new Color(.035f,.022f,.01f), true);
        var dustMat = Material("Dust", new Color(.45f,.31f,.15f), true);
        var prefabRoot = new GameObject("Red rim dirt burrow");
        var model = (GameObject)PrefabUtility.InstantiatePrefab(source, prefabRoot.transform);
        PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
            renderer.sharedMaterials = renderer.sharedMaterials.Select(m => m.name == "Material.001" ? red : earth).ToArray();
        var motion = prefabRoot.AddComponent<BurrowSoilMotion>();
        // Move parts under the same root so animated offsets are measured in metres.
        foreach (Transform part in model.transform.Cast<Transform>().ToArray()) part.SetParent(prefabRoot.transform, true);
        UnityEngine.Object.DestroyImmediate(model);
        motion.soilPieces = prefabRoot.GetComponentsInChildren<MeshRenderer>().Where(r => r.name.StartsWith("Soil_")).OrderBy(r => r.name).Select(r => r.transform).ToArray();
        if (motion.soilPieces.Length != 8) throw new Exception("Expected eight soil sections.");
        var dustGo = new GameObject("Emergence dust");
        dustGo.transform.SetParent(prefabRoot.transform, false);
        dustGo.transform.localPosition = new Vector3(0,.07f,0);
        dustGo.transform.localRotation = Quaternion.Euler(-90,0,0);
        var dust = dustGo.AddComponent<ParticleSystem>();
        dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = dust.main; main.playOnAwake = false; main.loop = false; main.duration = 1;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.25f,.55f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.2f,.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(.025f,.065f);
        main.startColor = new Color(.65f,.44f,.22f); main.gravityModifier = .2f;
        main.maxParticles = 32; main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = dust.emission; emission.enabled = false;
        var shape = dust.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.radius = .3f; shape.angle = 30;
        var size = dust.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0,1,1,0));
        dustGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = dustMat;
        motion.dust = dust;
        var prefab = PrefabUtility.SaveAsPrefabAsset(prefabRoot, Folder + "DirtBurrow.prefab");
        UnityEngine.Object.DestroyImmediate(prefabRoot);
        Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Install red rim dirt burrows");
        Undo.RecordObject(game, "Connect soil motion");
        game.holeSoil = new BurrowSoilMotion[game.holes.Length];
        for (int i = 0; i < game.holes.Length; i++)
        {
            var hole = game.holes[i];
            foreach (Transform child in hole.Cast<Transform>().ToArray()) Undo.DestroyObjectImmediate(child.gameObject);
            foreach (var renderer in hole.GetComponents<Renderer>()) Undo.DestroyObjectImmediate(renderer);
            foreach (var mesh in hole.GetComponents<MeshFilter>()) Undo.DestroyObjectImmediate(mesh);
            Undo.RecordObject(hole, "Normalize burrow root");
            hole.localScale = Vector3.one;
            foreach (var oldCollider in hole.GetComponents<Collider>()) Undo.DestroyObjectImmediate(oldCollider);
            var collider = Undo.AddComponent<BoxCollider>(hole.gameObject);
            collider.size = new Vector3(.75f,.105f,.75f); collider.center = Vector3.up * .0525f;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, hole);
            Undo.RegisterCreatedObjectUndo(instance, "Create dirt burrow");
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localScale = Vector3.one * .75f;
            game.holeSoil[i] = instance.GetComponent<BurrowSoilMotion>();
        }
        game.moleSurfaceHeight = -.505f;
        foreach (Transform trap in game.trapMarker) {
            Undo.RecordObject(trap, "Move trap behind the rim");
            trap.localPosition = new Vector3(.12f, -.16f, .12f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(trap);
        }
        EditorUtility.SetDirty(game);
        EditorSceneManager.MarkSceneDirty(game.gameObject.scene);
        EditorSceneManager.SaveScene(game.gameObject.scene);
        AssetDatabase.SaveAssets(); Undo.CollapseUndoOperations(group);
        return new { holes = game.holes.Length, piecesPerHole = 8, redRim = true };
    }
    static Material Material(string name, Color color, bool unlit)
    {
        string path = Folder + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m,path); }
        m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", .1f);
        EditorUtility.SetDirty(m); return m;
    }
}
