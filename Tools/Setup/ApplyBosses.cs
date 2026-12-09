using System;
using System.Collections.Generic;
using System.Linq;
using ArHunt;
using ArHunt.Core;
using SignalHunter;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Builds Signal Hunter's boss stages 2 to 4 from downloaded models (Tree Monster by xJiyu; Oni Yokai and Golem Yokai
/// by tranb95; all CC BY 4.0): clip names and loops, materials, animator, prefab, monster definition, combat profile
/// and the catalog's stage entry. Stage 1 (the skeleton) is left as it is and lends its combat profile as the
/// starting point. The source FBX and texture are expected in Models/Monsters/&lt;Name&gt;/&lt;Name&gt;.fbx and .png.
/// Run: unity command run_script --file Tools/Setup/ApplyBosses.cs --entry ApplyBosses.Apply
/// </summary>
public static class ApplyBosses
{
    const string Models = "Assets/_Project/Games/SignalHunter/Models/Monsters";
    const string SettingsFolder = "Assets/_Project/Games/SignalHunter/Settings",
        MonsterFolder = SettingsFolder + "/Monsters",
        ProfileFolder = MonsterFolder + "/Profiles";
    static readonly string[] LoopPrefixes = { "Idle", "Walk", "Run" };

    sealed class Boss
    {
        public string name,
            id,
            displayName,
            description,
            element,
            idle,
            attack,
            hurt,
            die,
            quickName,
            slamName;

        // The bone that carries the body through the clips, from the model's root: held in place during a battle.
        public string pin;
        public string limbRendererPath;
        public string[] handBones = { "Hand.L", "Hand.R" };
        public string[] footBones = { "Foot.L", "Foot.R" };
        public int stage,
            health,
            quick,
            slam,
            experience,
            gold,
            dropMinimum,
            dropMaximum;
        public float height,
            distance,
            yaw;
    }

    // Health is set so that a hunter of the level a stage is met at (2-3, 3-4, 4-5, 5-6), with the spell that
    // level teaches and an average aim, needs about eight turns; the right element makes it fewer, the wrong one
    // twelve or so. Each stage also hits harder: about two and a half hits that are not dodged take most of the
    // health a hunter has there, so armour and dodging decide the fight.
    const int FirstStageHealth = 320,
        FirstStageDamage = 40,
        FirstStageGold = 80;

    // A boss whose attack was stopped (a hit on the hand or foot) holds out for this many turns: such a hit can
    // spare the hunter every other attack at most, at the price of its weaker damage.
    const int InterruptRestTurns = 1;

    // A boss attack is named for what the boss does; dodging it (참참참: face another side than the one it strikes)
    // is the player's part and not in the name. Every attack is told for the same three seconds.
    const float TellSeconds = 3;
    const string FirstStageAttack = "뼈 휘두르기";
    const string FirstStagePin = "SkeletonArmature/Hips";

    // How far a held body may still rise (metres): enough for a hop to read as one, not enough to leave the view.
    const float PinRise = .2f;

    /// <summary>
    /// Holds every boss in place during a battle: writes the pinned bone of each stage's combat profile (the bone is
    /// looked up under the model's animator, wherever that sits in the prefab). Light: no model is re-imported.
    /// Run: unity command run_script --file Tools/Setup/ApplyBosses.cs --entry ApplyBosses.ApplyPins
    /// </summary>
    public static object ApplyPins()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<SignalHunter.SignalHunterCatalog>(
            SettingsFolder + "/Catalog.asset"
        );
        var report = new List<string>();
        foreach (var stage in catalog.bosses)
        {
            var combat = stage.boss.combatProfile;
            var prefab = combat.prefab;
            string bone = stage.stage == 1 ? FirstStagePin : Bosses.First(b => b.stage == stage.stage).pin;
            SetPin(combat, prefab, bone);
            var errors = combat.ValidationErrors().ToArray();
            if (errors.Length > 0)
                throw new InvalidOperationException(stage.displayName + ": " + string.Join(" / ", errors));
            report.Add(
                $"{stage.stage} {stage.displayName}: {combat.movement.pinPath}, rise {combat.movement.pinRise} m"
            );
        }
        AssetDatabase.SaveAssets();
        return report.ToArray();
    }

    static void SetPin(MonsterCombatProfile combat, GameObject prefab, string bone)
    {
        var animator = prefab.GetComponentInChildren<Animator>(true);
        var target = animator ? animator.transform.Find(bone) : null;
        if (!target)
            throw new InvalidOperationException(prefab.name + ": bone not found under the animator: " + bone);
        combat.movement.pinPath = MonsterCombatProfile.RelativePath(target, prefab.transform);
        combat.movement.pinRise = PinRise;
        EditorUtility.SetDirty(combat);
    }

    static readonly Boss[] Bosses =
    {
        new Boss
        {
            name = "TreeMonster",
            id = "tree_boss",
            displayName = "성난 고목",
            stage = 2,
            element = "wind",
            description = "숲 가장자리에서 깨어난 늙은 나무. 뿌리를 다리 삼아 걸어 다니며 가지를 휘두른다.",
            idle = "Idle01",
            attack = "Attack01",
            hurt = "Hit01",
            die = "Die",
            quickName = "가지 휘두르기",
            slamName = "뿌리 내려찍기",
            height = 1.35f,
            distance = 3.2f,
            yaw = 0,
            health = 480,
            quick = 35,
            slam = 70,
            experience = 260,
            gold = 140,
            dropMinimum = 2,
            dropMaximum = 3,
            pin = "Armature/FullBodyControl/UpperBodyControl/Pelvic",
            limbRendererPath = "Model/Tree",
            handBones = new[] { "Arm3.L", "Arm3.R" },
            footBones = new[] { "BackLeg2.L", "BackLeg2.R", "FrontLeg2.L", "FrontLeg2.R" },
        },
        new Boss
        {
            name = "OniYokai",
            id = "oni_boss",
            displayName = "푸른 도깨비",
            stage = 3,
            element = "ice",
            description = "서리 낀 동굴에 사는 땅딸막한 도깨비. 높이 뛰어올라 내려찍는다.",
            // "Jump Smash" carries the body far out of the camera's view for most of the tell; "Alerted" rears up in place.
            idle = "Idle",
            attack = "Alerted",
            hurt = "Flinch",
            die = "Death",
            quickName = "할퀴기",
            slamName = "내려찍기",
            height = 1.3f,
            distance = 3.2f,
            yaw = 0,
            health = 640,
            quick = 45,
            slam = 90,
            experience = 320,
            gold = 200,
            dropMinimum = 3,
            dropMaximum = 4,
            pin = "Armature/Root/Hips",
            limbRendererPath = "Model/Goblin",
        },
        new Boss
        {
            name = "GolemYokai",
            id = "golem_boss",
            displayName = "눈알 골렘",
            stage = 4,
            element = "lightning",
            description = "온몸에 눈이 달린 보랏빛 골렘. 번개 치는 밤에만 모습을 드러낸다.",
            idle = "Idle",
            attack = "SmashSwipe (R)",
            hurt = "Flinch",
            die = "Death",
            quickName = "주먹 휘두르기",
            slamName = "내려찍기",
            height = 1.7f,
            distance = 3.6f,
            yaw = 0,
            health = 800,
            quick = 55,
            slam = 110,
            experience = 400,
            gold = 280,
            dropMinimum = 4,
            dropMaximum = 5,
            pin = "Golem Skeleton/Root/Hips",
            limbRendererPath = "Model/Golem",
        },
    };

    static MonsterSurface[] BuildSurfaces(Boss boss, GameObject prefab)
    {
        var surfaces = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true)
            .Select(renderer => new MonsterSurface
            {
                rendererPath = MonsterCombatProfile.RelativePath(renderer.transform, prefab.transform),
                part = BossPart.Body,
                splitHead = true,
            })
            .ToArray();
        var limbs = surfaces.SingleOrDefault(surface => surface.rendererPath == boss.limbRendererPath)
            ?? throw new InvalidOperationException(boss.id + ": limb renderer not found: " + boss.limbRendererPath);
        limbs.boneParts = boss.handBones.Select(bone => new MonsterBonePart { bone = bone, part = BossPart.Hand })
            .Concat(boss.footBones.Select(bone => new MonsterBonePart { bone = bone, part = BossPart.Foot }))
            .ToArray();
        return surfaces;
    }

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

    public static object Apply()
    {
        if (Application.isPlaying)
            throw new InvalidOperationException("Exit Play before editing assets.");
        AssetDatabase.Refresh();
        var catalog = AssetDatabase.LoadAssetAtPath<SignalHunterCatalog>(SettingsFolder + "/Catalog.asset");
        var template = AssetDatabase.LoadAssetAtPath<MonsterCombatProfile>(
            ProfileFolder + "/skeleton_boss_combat.asset"
        );
        if (!catalog || !template)
            throw new InvalidOperationException("Catalog or skeleton_boss_combat not found");
        var first = catalog.bosses[0];
        first.boss.combatProfile.health = FirstStageHealth;
        first.boss.combatProfile.interruptRestTurns = InterruptRestTurns;
        first.goldReward = FirstStageGold;
        foreach (var attack in first.boss.combatProfile.attacks)
        {
            attack.name = FirstStageAttack;
            attack.tellSeconds = TellSeconds;
            attack.damage = FirstStageDamage;
        }
        EditorUtility.SetDirty(first.boss.combatProfile);
        var stages = new List<BossStage> { first };
        var report = new List<string>();
        foreach (var boss in Bosses.OrderBy(b => b.stage))
        {
            if (boss.stage != stages.Count + 1)
                throw new InvalidOperationException("Stages must be consecutive: " + boss.id);
            var definition = Build(boss, template, report);
            var element = catalog.elements.FirstOrDefault(e => e.id == boss.element)
                ?? throw new InvalidOperationException("Unknown element " + boss.element);
            stages.Add(
                new BossStage
                {
                    stage = boss.stage,
                    boss = definition,
                    displayName = boss.displayName,
                    description = boss.description,
                    element = element,
                    experienceReward = boss.experience,
                    goldReward = boss.gold,
                    drops = first
                        .drops.Take(1)
                        .Select(d => new MaterialDrop
                        {
                            material = d.material,
                            minimum = boss.dropMinimum,
                            maximum = boss.dropMaximum,
                            chance = 1,
                        })
                        .ToArray(),
                }
            );
        }
        catalog.bosses = stages.ToArray();
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
        // The controllers are deleted and made again above; a prefab imported before its new controller was on disk
        // keeps an empty animator until it is imported again.
        foreach (var boss in Bosses)
            AssetDatabase.ImportAsset(
                Models + "/" + boss.name + "/" + boss.id + ".prefab",
                ImportAssetOptions.ForceUpdate
            );
        foreach (var boss in Bosses)
            if (
                !AssetDatabase
                    .LoadAssetAtPath<GameObject>(Models + "/" + boss.name + "/" + boss.id + ".prefab")
                    .GetComponentInChildren<Animator>(true)
                    .runtimeAnimatorController
            )
                throw new InvalidOperationException("Animator controller did not attach: " + boss.id);
        report.Add("stages: " + string.Join(", ", catalog.bosses.Select(b => b.stage + " " + b.displayName)));
        return report.ToArray();
    }

    static MonsterDefinition Build(Boss boss, MonsterCombatProfile template, List<string> report)
    {
        string folder = Models + "/" + boss.name,
            fbx = folder + "/" + boss.name + ".fbx";
        var importer = (ModelImporter)AssetImporter.GetAtPath(fbx);
        if (!importer)
            throw new InvalidOperationException("Model not found: " + fbx);
        // Clips: "Armature|Idle" becomes "Idle"; the waiting and moving ones loop.
        var clips = importer.defaultClipAnimations;
        foreach (var clip in clips)
        {
            clip.name = clip.takeName.Substring(clip.takeName.LastIndexOf('|') + 1);
            clip.loopTime = LoopPrefixes.Any(clip.name.StartsWith);
        }
        importer.clipAnimations = clips;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.isReadable = true;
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

        // Materials: the model's painted texture, matte; a slot named "Outline" is the model's dark outline shell.
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/" + boss.name + ".png");
        if (!texture)
            throw new InvalidOperationException("Texture not found for " + boss.name);
        Material Asset(string path, string shader)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(m, path);
            }
            return m;
        }
        var body = Asset(folder + "/" + boss.name + ".mat", "Universal Render Pipeline/Lit");
        body.SetTexture("_BaseMap", texture);
        body.SetColor("_BaseColor", Color.white);
        body.SetFloat("_Smoothness", 0);
        EditorUtility.SetDirty(body);
        Material outline = null;

        // Animator: waits in the idle clip; "Attack" and "Hurt" play once and return; "Die" plays once and stays down.
        string controllerPath = folder + "/" + boss.name + ".controller";
        AssetDatabase.DeleteAsset(controllerPath);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Hurt", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);
        var machine = controller.layers[0].stateMachine;
        var idle = machine.AddState("Idle");
        idle.motion = Clip(boss.idle);
        machine.defaultState = idle;
        void Once(string state, AnimationClip clip)
        {
            var s = machine.AddState(state);
            s.motion = clip;
            var enter = machine.AddAnyStateTransition(s);
            enter.AddCondition(AnimatorConditionMode.If, 0, state);
            enter.duration = .08f;
            enter.canTransitionToSelf = false;
            var exit = s.AddTransition(idle);
            exit.hasExitTime = true;
            exit.exitTime = .95f;
            exit.duration = .1f;
        }
        Once("Attack", Clip(boss.attack));
        Once("Hurt", Clip(boss.hurt));
        var down = machine.AddState("Die");
        down.motion = Clip(boss.die);
        var fall = machine.AddAnyStateTransition(down);
        fall.AddCondition(AnimatorConditionMode.If, 0, "Die");
        fall.duration = .08f;
        fall.canTransitionToSelf = false;

        string prefabPath = folder + "/" + boss.id + ".prefab";
        var root = new GameObject(boss.id);
        try
        {
            var model = (GameObject)
                PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx), root.transform);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.name = "Model";
            model.transform.localRotation = Quaternion.Euler(0, boss.yaw, 0);
            var skin = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (skin.Length == 0)
                throw new InvalidOperationException("No skinned mesh in " + fbx);
            foreach (var renderer in skin)
            {
                renderer.sharedMaterials = renderer
                    .sharedMaterials.Select(slot =>
                    {
                        if (!slot || !slot.name.StartsWith("Outline"))
                            return body;
                        if (!outline)
                        {
                            outline = Asset(
                                folder + "/" + boss.name + "Outline.mat",
                                "Universal Render Pipeline/Unlit"
                            );
                            outline.SetColor("_BaseColor", new Color(.12f, .08f, .1f));
                            EditorUtility.SetDirty(outline);
                        }
                        return outline;
                    })
                    .ToArray();
                renderer.updateWhenOffscreen = true;
            }
            var bones = model.GetComponentsInChildren<Transform>(true);
            var rest = bones.Select(b => (b.localPosition, b.localRotation, b.localScale)).ToArray();
            var pose = Measure(model, skin, Clip(boss.idle));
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
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);

            string definitionPath = MonsterFolder + "/" + boss.id + ".asset",
                combatPath = ProfileFolder + "/" + boss.id + "_combat.asset";
            var combat = AssetDatabase.LoadAssetAtPath<MonsterCombatProfile>(combatPath);
            if (combat)
                EditorUtility.CopySerialized(template, combat);
            else
            {
                combat = Object.Instantiate(template);
                AssetDatabase.CreateAsset(combat, combatPath);
            }
            combat.name = boss.id + "_combat";
            combat.prefab = prefab;
            combat.health = boss.health;
            combat.interruptRestTurns = InterruptRestTurns;
            combat.height = boss.height;
            combat.spawnDistance = boss.distance;
            combat.surfaces = BuildSurfaces(boss, prefab);
            // Two patterns: a lighter blow that may come from any side, and a heavy one that favours the two sides.
            MonsterAttackRule Rule(
                string id,
                string name,
                int damage,
                float weight,
                float tell,
                float result,
                float angle,
                float side,
                float centre
            )
            {
                var rule = JsonUtility.FromJson<MonsterAttackRule>(JsonUtility.ToJson(template.attacks[0]));
                rule.id = id;
                rule.name = name;
                rule.damage = damage;
                rule.weight = weight;
                rule.tellSeconds = tell;
                rule.resultSeconds = result;
                rule.dodgeAngle = angle;
                rule.leftWeight = rule.rightWeight = side;
                rule.centreWeight = centre;
                return rule;
            }
            combat.attacks = new[]
            {
                Rule("quick", boss.quickName, boss.quick, 2, TellSeconds, .9f, 15, 1, 1),
                Rule("slam", boss.slamName, boss.slam, 1, TellSeconds, 1.3f, 20, 2, .5f),
            };
            combat.attackPresentations = combat
                .attacks.Select(a => new MonsterAttackPresentation { attackId = a.id, animationTrigger = "Attack" })
                .ToArray();
            combat.movement.animation = MonsterModelAnimation.PrefabAnimator;
            combat.movement.leftArmPath = combat.movement.rightArmPath = "";
            combat.movement.useMoleRestPose = false;
            SetPin(combat, prefab, boss.pin);
            EditorUtility.SetDirty(combat);

            var definition = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(definitionPath);
            if (!definition)
            {
                definition = ScriptableObject.CreateInstance<MonsterDefinition>();
                AssetDatabase.CreateAsset(definition, definitionPath);
            }
            definition.id = boss.id;
            definition.displayName = boss.displayName;
            definition.prefab = prefab;
            definition.portraitPrefab = prefab;
            definition.combatProfile = combat;
            definition.portrait.customFraming = true;
            definition.portrait.anchorPath = "";
            definition.portrait.localOffset = new Vector3(pose.center.x, pose.center.y, 0);
            definition.portrait.cameraEuler = new Vector3(0, 180, 0);
            definition.portrait.halfHeight = Mathf.Max(pose.extents.x, pose.extents.y) * 1.2f;
            definition.portrait.distance = Mathf.Max(2, pose.extents.magnitude * 3);
            EditorUtility.SetDirty(definition);
            var errors = definition.ValidationErrors().Concat(combat.ValidationErrors()).ToArray();
            if (errors.Length > 0)
                throw new InvalidOperationException(boss.id + ": " + string.Join(" / ", errors));
            report.Add(
                $"{boss.stage} {boss.displayName} ({boss.id}): idle pose {pose.size.x:F2} x {pose.size.y:F2} x {pose.size.z:F2}, {skin.Length} mesh, clips {string.Join(", ", animations.Select(c => c.name))}"
            );
            return definition;
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }
}
