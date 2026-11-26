using System;
using System.Linq;
using ArHunt;
using ArHunt.Core;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Builds a hunt monster from a "Crazy Critter Crate" model (Moped, CC BY) and gives it to an existing monster
/// definition: material, looping clips, animator, prefab, and the hunt and combat settings that depend on the model.
/// The source FBX and texture are expected in Assets/_Project/Games/SignalHunter/Models/Monsters/&lt;Name&gt;/.
/// </summary>
public static class ApplyCritter
{
    const string Models = "Assets/_Project/Games/SignalHunter/Models/Monsters";
    const string MonsterFolder = "Assets/_Project/Games/SignalHunter/Settings/Monsters";

    /// <summary>Height of the soil that fills the burrow, as a fraction of the opening's diameter (the rim is .128).</summary>
    const float SoilTop = .11f;
    static readonly string[] LoopPrefixes = { "Idle", "Move", "Walk", "Fly" };

    /// <summary>Extent of the creature in the waiting clip, in the prefab root's space: the bind pose can be much wider (spread wings).</summary>
    static Bounds Measure(GameObject model, SkinnedMeshRenderer[] skin, AnimationClip idle)
    {
        var min = Vector3.positiveInfinity;
        var max = Vector3.negativeInfinity;
        var baked = new Mesh();
        try
        {
            for (int step = 0; step < 8; step++)
            {
                idle.SampleAnimation(model, idle.length * step / 8f);
                foreach (var renderer in skin)
                {
                    renderer.BakeMesh(baked, true);
                    // Baked with useScale: the vertices are in the renderer's own space, its scale still to be applied.
                    var toRoot = model.transform.parent.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
                    foreach (var vertex in baked.vertices)
                    {
                        var p = toRoot.MultiplyPoint3x4(vertex);
                        min = Vector3.Min(min, p);
                        max = Vector3.Max(max, p);
                    }
                }
            }
        }
        finally
        {
            Object.DestroyImmediate(baked);
        }
        var bounds = new Bounds();
        bounds.SetMinMax(min, max);
        return bounds;
    }

    /// <param name="name">Folder and file name of the model, e.g. "Swinecone".</param>
    /// <param name="monsterId">Monster definition asset in Settings/Monsters that takes the model, e.g. "grass_mole".</param>
    /// <param name="idleClip">Looping clip shown while the monster waits.</param>
    /// <param name="attackClip">Clip played by the "Attack" trigger.</param>
    /// <param name="battleHeight">Height in metres the model is scaled to in a battle.</param>
    /// <param name="yaw">Degrees to turn the model so that its face looks along +Z.</param>
    /// <param name="huntScale">Size in the burrow relative to "widest part fits the opening": above 1 for a creature whose width is mostly thin limbs (wings).</param>
    public static object Apply(
        string name,
        string monsterId,
        string idleClip,
        string attackClip,
        float battleHeight,
        float yaw,
        float huntScale
    )
    {
        if (Application.isPlaying)
            throw new InvalidOperationException("Exit Play before editing assets.");
        string folder = Models + "/" + name,
            fbx = folder + "/" + name + ".fbx",
            texturePath = folder + "/" + name + ".jpg";
        var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(MonsterFolder + "/" + monsterId + ".asset");
        if (!monster)
            throw new InvalidOperationException("Monster not found: " + monsterId);
        if (!monster.huntProfile || !monster.combatProfile)
            throw new InvalidOperationException("Monster needs its own hunt and combat profile: " + monsterId);

        // Clips: the waiting and moving ones loop.
        var importer = (ModelImporter)AssetImporter.GetAtPath(fbx);
        if (!importer)
            throw new InvalidOperationException("Model not found: " + fbx);
        var clips = importer.defaultClipAnimations;
        foreach (var clip in clips)
            clip.loopTime = LoopPrefixes.Any(clip.name.StartsWith);
        importer.clipAnimations = clips;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.SaveAndReimport();
        var animations = AssetDatabase
            .LoadAllAssetsAtPath(fbx)
            .OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview"))
            .ToArray();
        AnimationClip Clip(string clipName) =>
            animations.FirstOrDefault(c => c.name == clipName)
            ?? throw new InvalidOperationException(
                "Clip not found: " + clipName + " (has " + string.Join(", ", animations.Select(c => c.name)) + ")"
            );

        // Material: the pack's hand-painted texture, matte.
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        if (!texture)
            throw new InvalidOperationException("Texture not found: " + texturePath);
        string materialPath = folder + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (!material)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, materialPath);
        }
        material.SetTexture("_BaseMap", texture);
        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Smoothness", 0);
        EditorUtility.SetDirty(material);

        // Animator: waits in the idle clip; "Attack" and "Hurt" play once and return.
        string controllerPath = folder + "/" + name + ".controller";
        AssetDatabase.DeleteAsset(controllerPath);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Hurt", AnimatorControllerParameterType.Trigger);
        var machine = controller.layers[0].stateMachine;
        var idle = machine.AddState("Idle");
        idle.motion = Clip(idleClip);
        machine.defaultState = idle;
        void Once(string state, string trigger, AnimationClip clip)
        {
            var s = machine.AddState(state);
            s.motion = clip;
            var enter = machine.AddAnyStateTransition(s);
            enter.AddCondition(AnimatorConditionMode.If, 0, trigger);
            enter.duration = .08f;
            enter.canTransitionToSelf = false;
            var exit = s.AddTransition(idle);
            exit.hasExitTime = true;
            exit.exitTime = .95f;
            exit.duration = .1f;
        }
        Once("Attack", "Attack", Clip(attackClip));
        Once("Hurt", "Hurt", Clip("Hurt"));

        // Prefab: the model without its display floor, facing +Z, feet on the ground.
        string prefabPath = folder + "/" + name.ToLowerInvariant() + ".prefab";
        var root = new GameObject(name.ToLowerInvariant());
        float width,
            height;
        try
        {
            var model = (GameObject)
                PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx), root.transform);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.name = "Model";
            model.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            foreach (var floor in model.GetComponentsInChildren<MeshRenderer>(true))
                Object.DestroyImmediate(floor.gameObject);
            var skin = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (skin.Length == 0)
                throw new InvalidOperationException("No skinned mesh in " + fbx);
            foreach (var renderer in skin)
            {
                renderer.sharedMaterials = renderer.sharedMaterials.Select(_ => material).ToArray();
                renderer.updateWhenOffscreen = true;
            }
            // Sampling the clip moves the bones; the prefab keeps the pose the model was imported in.
            var bones = model.GetComponentsInChildren<Transform>(true);
            var rest = bones.Select(b => (b.localPosition, b.localRotation, b.localScale)).ToArray();
            var pose = Measure(model, skin, Clip(idleClip));
            // Burrow fit is about the origin the creature rises on; height is from the ground.
            width =
                2
                * Mathf.Max(Mathf.Abs(pose.min.x), Mathf.Abs(pose.max.x), Mathf.Abs(pose.min.z), Mathf.Abs(pose.max.z));
            height = pose.max.y;
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i].localPosition = rest[i].Item1;
                bones[i].localRotation = rest[i].Item2;
                bones[i].localScale = rest[i].Item3;
            }
            var animator = model.GetComponent<Animator>();
            if (!animator)
                animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            // No head or arm bones are assigned: the script only turns the creature to the viewer during a hunt.
            root.AddComponent<BurrowCharacterMotion>();
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            string surfacePath = MonsterCombatProfile.RelativePath(
                prefab.GetComponentInChildren<SkinnedMeshRenderer>(true).transform,
                prefab.transform
            );

            monster.prefab = prefab;
            monster.portraitPrefab = prefab;
            // Portrait: framed on the waiting pose, seen from the front, with a little room for the animation.
            monster.portrait.customFraming = true;
            monster.portrait.anchorPath = "";
            monster.portrait.localOffset = new Vector3(pose.center.x, pose.center.y, 0);
            monster.portrait.cameraEuler = new Vector3(0, 180, 0);
            monster.portrait.halfHeight = Mathf.Max(pose.extents.x, pose.extents.y) * 1.3f;
            monster.portrait.distance = 2;
            // Hunt: sized so the body fits the burrow opening; it rises from fully below the floor to standing on the soil.
            var hunt = monster.huntProfile.settings;
            hunt.modelReferenceDiameter = width / .62f;
            hunt.modelScaleMultiplier = huntScale;
            hunt.modelEuler = Vector3.zero;
            hunt.hiddenHeight = -height * 1.15f;
            hunt.surfaceHeight = hunt.modelReferenceDiameter * SoilTop;
            hunt.emergenceStretch = new Vector3(.06f, -.04f, .06f);
            // Combat: one skinned surface, split into head and body by height; the prefab's animator drives the pose.
            var combat = monster.combatProfile;
            combat.prefab = prefab;
            combat.height = battleHeight;
            combat.surfaces = new[]
            {
                new MonsterSurface
                {
                    rendererPath = surfacePath,
                    part = BossPart.Body,
                    splitHead = true,
                },
            };
            combat.movement.animation = MonsterModelAnimation.PrefabAnimator;
            combat.movement.leftArmPath = combat.movement.rightArmPath = "";
            combat.movement.useMoleRestPose = false;
            EditorUtility.SetDirty(monster);
            EditorUtility.SetDirty(monster.huntProfile);
            EditorUtility.SetDirty(combat);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
        AssetDatabase.SaveAssets();
        var errors = monster.ValidationErrors().ToArray();
        if (errors.Length > 0)
            throw new InvalidOperationException(string.Join("\n", errors));
        return new
        {
            monster = monster.id,
            prefab = prefabPath,
            clips = animations.Select(c => c.name).ToArray(),
            width,
            height,
            huntReferenceDiameter = monster.huntProfile.settings.modelReferenceDiameter,
            battleHeight,
        };
    }
}
