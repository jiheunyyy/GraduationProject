using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.SceneManagement;
using MoleHunt.TrackA;

public static class ApplyMoleCharacter
{
    const string Folder = "Assets/_Project/TrackA_Game/Models/Mole/";
    const string Model = Folder + "Mole.fbx";
    const string ScenePath = "Assets/_Project/TrackA_Game/TrackA_Main.unity";

    public static object Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Stop Play first.");
        var scene = SceneManager.GetSceneByPath(ScenePath);
        if (!scene.IsValid() || !scene.isLoaded) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (scene.isDirty) throw new Exception("Save Track A's unsaved changes first.");
        var importer = (ModelImporter)AssetImporter.GetAtPath(Model);
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        var clips = importer.defaultClipAnimations;
        foreach (var clip in clips) if (clip.name == "Armature|tudo") { clip.loopTime = true; clip.loopPose = true; }
        importer.clipAnimations = clips;
        importer.SaveAndReimport();
        var idle = AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>().Single(c => c.name == "Armature|tudo");
        string controllerPath = Folder + "Mole.controller";
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        if (!controller)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            var state = controller.layers[0].stateMachine.AddState("Idle");
            state.motion = idle;
            controller.layers[0].stateMachine.defaultState = state;
        }
        controller.layers[0].stateMachine.defaultState.motion = idle;
        EditorUtility.SetDirty(controller);
        var game = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<TrackAGame>(true)).Single();
        var root = game.moleVisual;
        if (!root) throw new Exception("Track A character root is missing.");
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Replace character with animated mole");
        Undo.RecordObject(game, "Connect mole");
        Undo.RecordObject(root.gameObject, "Name mole");
        Undo.RecordObject(root, "Normalize mole root");
        foreach (Transform child in root.Cast<Transform>().ToArray()) Undo.DestroyObjectImmediate(child.gameObject);
        var previous = root.GetComponent<BurrowCharacterMotion>();
        if (previous) Undo.DestroyObjectImmediate(previous);
        // Older scenes may use a sphere directly on the visual root.
        foreach (var renderer in root.GetComponents<Renderer>()) Undo.DestroyObjectImmediate(renderer);
        foreach (var filter in root.GetComponents<MeshFilter>()) Undo.DestroyObjectImmediate(filter);
        root.name = "Burrow character - rigged Mole";
        root.position = Vector3.zero;
        root.rotation = Quaternion.identity;
        root.localScale = Vector3.one;
        root.gameObject.SetActive(true);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Model), root);
        Undo.RegisterCreatedObjectUndo(model, "Create animated mole");
        PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        model.name = "Mole model";
        var animator = model.GetComponent<Animator>();
        if (!animator) animator = model.AddComponent<Animator>();
        animator.avatar = AssetDatabase.LoadAllAssetsAtPath(Model).OfType<Avatar>().FirstOrDefault();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        // The full take looks upward; use the supplied idle head pose for camera gaze.
        var gazeClip = AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>().Single(c => c.name == "idle 2");
        gazeClip.SampleAnimation(model, 0);
        var gazeHead = model.GetComponentsInChildren<Transform>(true).Single(t => t.name == "cabeca").rotation;
        var gazeNeck = model.GetComponentsInChildren<Transform>(true).Single(t => t.name == "pescoco").localRotation;
        animator.Rebind();
        animator.Update(0);
        var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        // Imported renderer bounds include all animation extremes; use the actual idle mesh.
        bool first = true;
        Bounds bounds = default;
        foreach (var skin in skins)
        {
            var mesh = skin.sharedMesh;
            var vertices = mesh.vertices;
            var weights = mesh.boneWeights;
            var matrices = skin.bones.Select((bone, i) => bone.localToWorldMatrix * mesh.bindposes[i]).ToArray();
            for (int i = 0; i < vertices.Length; i++)
            {
                var w = weights[i];
                var v = vertices[i];
                var point = matrices[w.boneIndex0].MultiplyPoint3x4(v) * w.weight0
                    + matrices[w.boneIndex1].MultiplyPoint3x4(v) * w.weight1
                    + matrices[w.boneIndex2].MultiplyPoint3x4(v) * w.weight2
                    + matrices[w.boneIndex3].MultiplyPoint3x4(v) * w.weight3;
                if (first) { bounds = new Bounds(point, Vector3.zero); first = false; }
                else bounds.Encapsulate(point);
            }
            skin.updateWhenOffscreen = true;
            skin.sharedMaterials = skin.sharedMaterials.Select(ConvertMaterial).ToArray();
        }
        float scale = .7f / bounds.size.y;
        model.transform.localScale *= scale;
        model.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) * scale;
        var motion = Undo.AddComponent<BurrowCharacterMotion>(root.gameObject);
        Transform Bone(string name) => model.GetComponentsInChildren<Transform>(true).Single(t => t.name == name);
        motion.head = Bone("cabeca"); motion.neck = Bone("pescoco"); motion.spine = Bone("tronco");
        motion.leftUpperArm = Bone("braco.L"); motion.leftForearm = Bone("antebraco.L"); motion.leftHand = Bone("mao.L");
        motion.rightUpperArm = Bone("braco.R"); motion.rightForearm = Bone("antebraco.R"); motion.rightHand = Bone("mao.R");
        motion.authoredAnimator = animator;
        motion.useGazeRestPose = true;
        motion.gazeHeadRest = gazeHead;
        motion.gazeNeckRest = gazeNeck;
        game.moleMotion = motion;
        game.moleHiddenHeight = -.84f;
        game.moleSurfaceHeight = -.505f;
        root.gameObject.SetActive(false);
        EditorUtility.SetDirty(motion);
        EditorUtility.SetDirty(game);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Undo.CollapseUndoOperations(group);
        return new { model = Model, meshes = skins.Length, bones = skins[0].bones.Length, idle = idle.name,
            height = bounds.size.y * scale, width = bounds.size.x * scale };
    }

    public static object Resize()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Stop Play first.");
        var game = UnityEngine.Object.FindAnyObjectByType<TrackAGame>();
        var model = game.moleVisual.Find("Mole model");
        float ratio = -.84f / game.moleHiddenHeight;
        Undo.RecordObject(model, "Resize mole to fit burrow");
        Undo.RecordObject(game, "Adjust mole emergence height");
        model.localScale *= ratio;
        model.localPosition *= ratio;
        game.moleHiddenHeight = -.84f;
        game.moleSurfaceHeight = -.505f;
        EditorUtility.SetDirty(game);
        EditorSceneManager.MarkSceneDirty(game.gameObject.scene);
        EditorSceneManager.SaveScene(game.gameObject.scene);
        return new { scaleRatio = ratio, surfaceHeight = game.moleSurfaceHeight };
    }

    static Material ConvertMaterial(Material source)
    {
        string path = Folder + source.name + "_URP.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material) return material;
        material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = source.name + "_URP" };
        material.SetColor("_BaseColor", source.color);
        material.SetFloat("_Smoothness", source.name.Contains("Olho") || source.name.Contains("Focinho") ? 0.5f : 0.2f);
        if (source.mainTexture) material.SetTexture("_BaseMap", source.mainTexture);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    public static object Inspect()
    {
        Directory.CreateDirectory(Folder);
        if (!File.Exists(Model)) File.Copy("ModelSources/두더지/source/gif.fbx", Model);
        AssetDatabase.ImportAsset(Model, ImportAssetOptions.ForceSynchronousImport);
        var importer = (ModelImporter)AssetImporter.GetAtPath(Model);
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = true;
        importer.SaveAndReimport();
        var instance = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Model));
        try
        {
            return new {
                renderers = instance.GetComponentsInChildren<Renderer>(true).Select(r => new {
                    r.name, bounds = r.bounds.ToString(),
                    bones = r is SkinnedMeshRenderer s ? s.bones.Length : 0,
                    materials = r.sharedMaterials.Select(m => new { m.name, shader = m.shader.name, color = m.color.ToString(), texture = m.mainTexture ? m.mainTexture.name : "none" }).ToArray()
                }).ToArray(),
                bones = instance.GetComponentsInChildren<Transform>(true).Select(t => new {
                    t.name, parent = t.parent ? t.parent.name : "", position = t.position.ToString()
                }).ToArray(),
                clips = AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).Select(c => new {
                    c.name, c.length, c.frameRate, curves = AnimationUtility.GetCurveBindings(c).Length
                }).ToArray()
            };
        }
        finally { UnityEngine.Object.DestroyImmediate(instance); }
    }
}
