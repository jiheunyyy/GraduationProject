using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using MoleHunt.TrackA;

public static class ApplyRabbitCharacter
{
    const string Folder = "Assets/_Project/TrackA_Game/Models/Rabbit/";
    const string Model = Folder + "Rabbit.fbx";
    const string ScenePath = "Assets/_Project/TrackA_Game/TrackA_Main.unity";

//모델 확인
    public static object Inspect()
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
        if (!asset) throw new Exception("Import Rabbit.fbx first.");
        var instance = UnityEngine.Object.Instantiate(asset);
        try
        {
            return new {
                renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(r => new {
                    r.name, vertices = r.sharedMesh.vertexCount, bones = r.bones.Length,
                    bounds = r.bounds.ToString(), materials = r.sharedMaterials.Select(m => new {
                        m.name, shader = m.shader.name, color = m.color.ToString()
                    }).ToArray()
                }).ToArray(),
                bones = instance.GetComponentsInChildren<Transform>(true).Select(t => new {
                    t.name, position = t.position.ToString(), rotation = t.rotation.eulerAngles.ToString()
                }).ToArray(),
                clips = AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>().Select(c => new {
                    c.name, c.length, c.frameRate
                }).ToArray()
            };
        }
        finally { UnityEngine.Object.DestroyImmediate(instance); }
    }

//모델 적용
    public static object Apply()
    {
        //게임이 실행중인지 확인
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Stop Play first.");
        var importer = (ModelImporter)AssetImporter.GetAtPath(Model);
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.importAnimation = true;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        importer.SaveAndReimport();

        var scene = SceneManager.GetSceneByPath(ScenePath);
        if (!scene.IsValid() || !scene.isLoaded) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        if (scene.isDirty) throw new Exception("Track A has unsaved changes; save them before applying the character.");
        SceneManager.SetActiveScene(scene);
        var game = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<TrackAGame>(true)).Single();
        var group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Apply rigged rabbit burrow character");
        Undo.RecordObject(game, "Wire rabbit character");

        // Keep the controller's root (its height/scale are driven by TrackAGame).
        //기존 캐릭터의 위치와 높이를 관리하는 부모 오브젝트를 유지하고 외형을 교체
        var root = game.moleVisual;
        if (!root)
        {
            var go = new GameObject("Burrow character - Rabbit");
            Undo.RegisterCreatedObjectUndo(go, "Create rabbit root");
            root = go.transform;
            game.moleVisual = root;
        }
        foreach (Transform child in root.Cast<Transform>().ToArray()) Undo.DestroyObjectImmediate(child.gameObject);
        var oldMotion = root.GetComponent<BurrowCharacterMotion>();
        if (oldMotion) Undo.DestroyObjectImmediate(oldMotion);
        root.name = "Burrow character - rigged Rabbit";
        root.gameObject.SetActive(false);
        root.localScale = Vector3.one;
        root.rotation = Quaternion.identity;

        var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Model), root);
        Undo.RegisterCreatedObjectUndo(model, "Instantiate rabbit model");
        // Disconnect only this instance so URP material/pose overrides are explicit and stable.
        PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        model.name = "Rabbit model";
        foreach (var animator in model.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
        foreach (var animation in model.GetComponentsInChildren<Animation>(true)) animation.enabled = false;

        var skin = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
        Bounds bounds = skin.bounds;
        float scale = 1.15f / bounds.size.y;
        //크기와 위치 조절
        model.transform.localScale *= scale;
        model.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) * scale;
        // Blender's rabbit faces -Y; the exported Unity mesh faces +Z.
        skin.updateWhenOffscreen = true;
        skin.sharedMaterials = skin.sharedMaterials.Select(ConvertMaterial).ToArray();


        //움직임 컴포넌트를 추가하고 리깅을 연결
        var motion = Undo.AddComponent<BurrowCharacterMotion>(root.gameObject);
        Transform Bone(string name) => model.GetComponentsInChildren<Transform>(true).Single(t => t.name == name);
        motion.head = Bone("Head");
        motion.neck = Bone("Neck");
        motion.spine = Bone("Spine");
        motion.leftUpperArm = Bone("LeftArm");
        motion.leftForearm = Bone("LeftForeArm");
        motion.leftHand = Bone("LeftHand");
        motion.rightUpperArm = Bone("RightArm");
        motion.rightForearm = Bone("RightForeArm");
        motion.rightHand = Bone("RightHand");
        game.moleMotion = motion;
        game.moleHiddenHeight = -1.2f;
        game.moleSurfaceHeight = -0.32f;
        // The old primitive scene used only unlit materials. Give the skinned
        // character soft directional light so the original colours remain readable.
        if (!scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<Light>(true)).Any())
        {
            var lightObject = new GameObject("Rabbit soft daylight", typeof(Light));
            Undo.RegisterCreatedObjectUndo(lightObject, "Light rabbit character");
            lightObject.transform.rotation = Quaternion.Euler(45, -30, 0);
            var light = lightObject.GetComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1, 0.96f, 0.9f);
            light.intensity = 1.1f;
            light.shadows = LightShadows.Soft;
        }
        EditorUtility.SetDirty(motion);
        EditorUtility.SetDirty(game);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Undo.CollapseUndoOperations(group);
        return new { scene = ScenePath, model = Model, bones = skin.bones.Length,
            characterHeight = skin.bounds.size.y, head = motion.head.position.ToString(),
            materials = skin.sharedMaterials.Select(m => m.name).ToArray() };
    }

    static Material ConvertMaterial(Material source)
    {
        string path = Folder + source.name + "_URP.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material) return material;
        material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = source.name + "_URP" };
        material.SetColor("_BaseColor", source.color);
        material.SetFloat("_Smoothness", source.name.Contains("Skin") || source.name.Contains("skin") ? 0.18f : 0.4f);
        if (source.mainTexture) material.SetTexture("_BaseMap", source.mainTexture);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
