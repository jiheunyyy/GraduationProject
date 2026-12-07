using System;
using System.Linq;
using ArHunt;
using ArHunt.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SignalHunter.Editor
{
    public static class SignalHunterContentSetup
    {
        public static SignalPresentation ReadPresentation() =>
            new SignalPresentation
            {
                typeface = LoadPresentationAssets<Font>("SignalFonts").Single(),
                fontLicense = LoadPresentationAssets<TextAsset>("SignalFonts").Single(),
                panels = LoadPresentationAssets<Texture2D>("SignalUI"),
                icons = LoadPresentationAssets<Texture2D>("SignalIcons"),
                clips = LoadPresentationAssets<AudioClip>("SignalAudio"),
            };

        static T[] LoadPresentationAssets<T>(string folder) where T : UnityEngine.Object =>
            AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { SignalHunterSetup.Root + "/Presentation/" + folder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .OrderBy(path => path, StringComparer.Ordinal)
                .Select(AssetDatabase.LoadAssetAtPath<T>)
                .ToArray();

        public static void CompleteData()
        {
            var c = AssetDatabase.LoadAssetAtPath<SignalHunterCatalog>(Path + "/Catalog.asset");
            var s = AssetDatabase.LoadAssetAtPath<GameSettings>(SignalHunterSetup.SettingsPath);
            foreach (var entry in c.monsters)
            {
                var monster = entry.monster;
                if (monster.combatProfile.prefab != monster.prefab)
                {
                    monster.combatProfile = Save(
                        UnityEngine.Object.Instantiate(monster.combatProfile),
                        monster.id + "_combat"
                    );
                    monster.combatProfile.prefab = monster.prefab;
                    EditorUtility.SetDirty(monster.combatProfile);
                    EditorUtility.SetDirty(monster);
                }
                if (string.IsNullOrEmpty(entry.description))
                    entry.description = monster.displayName + "의 임시 색상 변형입니다.";
            }
            var craftPath = SignalHunterSetup.Root + "/Editor/TestData";
            if (!AssetDatabase.IsValidFolder(craftPath))
            {
                System.IO.Directory.CreateDirectory(craftPath);
                AssetDatabase.Refresh();
                var test = ScriptableObject.CreateInstance<AttackSpellDefinition>();
                test.id = "test_craft";
                test.displayName = "제작형 검증 마법";
                test.acquisitionMode = SpellAcquisition.RecipeCraft;
                test.damage = 40;
                test.sequence = new[] { HandSign.Rock, HandSign.Paper, HandSign.Rock, HandSign.Paper };
                AssetDatabase.CreateAsset(test, craftPath + "/CraftSpell.asset");
            }
            var consumables = AssetDatabase
                .FindAssets("t:HuntItemAsset", new[] { SignalHunterSetup.Root })
                .Select(g => AssetDatabase.LoadAssetAtPath<HuntItemAsset>(AssetDatabase.GUIDToAssetPath(g)))
                .ToArray();
            var items = c.items.ToList();
            foreach (var source in consumables)
            {
                if (items.Any(i => i.consumable == source))
                    continue;
                var item = ScriptableObject.CreateInstance<ItemDefinition>();
                item.id = source.id;
                item.displayName = source.displayName;
                item.consumable = source;
                items.Add(Save(item, "Item_" + source.id));
            }
            c.items = items.ToArray();
            int[] elementIndices = { 0, 0, 0, 1, 2, 2, 3, 2, 4, 4, 0, 1 };
            int index = 0;
            foreach (var spell in s.attackSpells.spells.Where(x => x.sequence.Length == 3).OrderBy(x => x.id))
            {
                spell.elementId = c.elements[elementIndices[index++]].id;
                spell.damage = 32 + (spell.unlockLevel - 3) * 8;
                EditorUtility.SetDirty(spell);
            }
            c.Validate(s);
            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssets();
        }

        /// <summary>The game's settings folder. The catalog sits in it; every other kind of asset has a folder of its own under it.</summary>
        public const string Path = SignalHunterSetup.Root + "/Settings";

        static string FolderFor(UnityEngine.Object asset)
        {
            switch (asset)
            {
                case SignalHunterCatalog _:
                    return Path;
                case ElementDefinition _:
                    return Path + "/Elements";
                case EquipmentSlotDefinition _:
                    return Path + "/EquipmentSlots";
                case ItemDefinition _:
                    return Path + "/Items";
                case MaterialAsset _:
                    return Path + "/CraftMaterials";
                case RecipeDefinition _:
                    return Path + "/Recipes";
                case MonsterCombatProfile _:
                case MonsterHuntProfile _:
                    return Path + "/Monsters/Profiles";
                // Monster definitions, and the tinted materials of a monster's colour variant.
                default:
                    return Path + "/Monsters";
            }
        }

        static T Save<T>(T asset, string name)
            where T : UnityEngine.Object
        {
            string folder = FolderFor(asset);
            if (!AssetDatabase.IsValidFolder(folder))
            {
                System.IO.Directory.CreateDirectory(folder);
                AssetDatabase.Refresh();
            }
            AssetDatabase.CreateAsset(asset, folder + "/" + name + ".asset");
            return asset;
        }

        public static void Create()
        {
            if (AssetDatabase.LoadAssetAtPath<SignalHunterCatalog>(Path + "/Catalog.asset"))
                throw new InvalidOperationException("Content already exists");
            var text = AssetDatabase.LoadAssetAtPath<SignalText>(Path + "/SignalText.asset");
            if (!text)
                throw new InvalidOperationException("Missing screen text asset: " + Path + "/SignalText.asset");
            var s = AssetDatabase.LoadAssetAtPath<GameSettings>(SignalHunterSetup.SettingsPath);
            var c = Save(ScriptableObject.CreateInstance<SignalHunterCatalog>(), "Catalog");
            c.text = text;
            c.presentation = ReadPresentation();
            string[] ids =  { "wind", "lightning", "earth", "fire", "ice" },
                names =  { "바람", "번개", "대지", "불", "얼음" };
            c.elements = ids.Select(
                    (id, i) =>
                    {
                        var e = ScriptableObject.CreateInstance<ElementDefinition>();
                        e.id = id;
                        e.displayName = names[i];
                        e.color = Color.HSVToRGB(i / 5f, .6f, 1);
                        return Save(e, id);
                    }
                )
                .ToArray();
            int[] cycle = { 3, 4, 2, 1, 0 };
            c.relations = Enumerable
                .Range(0, 5)
                .SelectMany(i =>
                    new[]
                    {
                        new ElementRelation
                        {
                            attacker = c.elements[cycle[i]],
                            defender = c.elements[cycle[(i + 1) % 5]],
                            strong = true,
                        },
                        new ElementRelation
                        {
                            defender = c.elements[cycle[i]],
                            attacker = c.elements[cycle[(i + 1) % 5]],
                            strong = false,
                        },
                    }
                )
                .ToArray();
            c.materials = new[] { "부드러운 털", "단단한 발톱" }
                .Select(
                    (n, i) =>
                    {
                        var a = ScriptableObject.CreateInstance<MaterialAsset>();
                        a.id = i == 0 ? "fur" : "claw";
                        a.displayName = n;
                        return Save(a, a.id);
                    }
                )
                .ToArray();
            var vest = ScriptableObject.CreateInstance<ItemDefinition>();
            vest.id = "leather_vest";
            vest.displayName = "가죽 조끼";
            vest.kind = ItemKind.Equipment;
            vest.damageReductionPercent = 10;
            c.items = new[] { Save(vest, "LeatherVest") };
            var recipe = ScriptableObject.CreateInstance<RecipeDefinition>();
            recipe.id = "leather_vest_recipe";
            recipe.displayName = "가죽 조끼 제작법";
            recipe.resultItem = vest;
            recipe.ingredients = new[]
            {
                new Ingredient { material = c.materials[0], amount = 3 },
            };
            c.recipes = new[] { Save(recipe, "LeatherVestRecipe") };
            MonsterDefinition Variant(string id, string title, Color color)
            {
                var m = UnityEngine.Object.Instantiate(s.huntTarget);
                m.id = id;
                m.displayName = title;
                m.experienceReward = 30;
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(s.huntTarget.prefab);
                try
                {
                    int count = 0;
                    foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
                    {
                        renderer.sharedMaterials = renderer
                            .sharedMaterials.Select(original =>
                            {
                                if (!original)
                                    return original;
                                var mat = new Material(original);
                                if (mat.HasProperty("_BaseColor"))
                                    mat.SetColor("_BaseColor", color);
                                else if (mat.HasProperty("_Color"))
                                    mat.color = color;
                                return Save(mat, id + "_material_" + count++);
                            })
                            .ToArray();
                    }
                    m.prefab = PrefabUtility.SaveAsPrefabAsset(instance, Path + "/Monsters/" + id + ".prefab");
                    m.portraitPrefab = m.prefab;
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(instance);
                }
                return Save(m, id);
            }
            s.huntTarget.experienceReward = 30;
            EditorUtility.SetDirty(s.huntTarget);
            c.monsters = new[]
            {
                new MonsterEntry
                {
                    monster = s.huntTarget,
                    element = c.elements[2],
                    preferredFloors = new[] { FloorMaterial.Earth, FloorMaterial.Wood },
                    drops = new[]
                    {
                        new MaterialDrop { material = c.materials[0], maximum = 2 },
                    },
                },
                new MonsterEntry
                {
                    monster = Variant("grass_mole", "풀두더지", new Color(.35f, .65f, .3f)),
                    element = c.elements[0],
                    preferredFloors = new[] { FloorMaterial.Grass },
                    drops = new[] { new MaterialDrop { material = c.materials[0] } },
                    order = 1,
                },
                new MonsterEntry
                {
                    monster = Variant("frost_mole", "서리두더지", new Color(.65f, .85f, 1)),
                    element = c.elements[4],
                    preferredFloors = new[] { FloorMaterial.Water, FloorMaterial.Stone, FloorMaterial.Sand },
                    drops = new[] { new MaterialDrop { material = c.materials[1] } },
                    order = 2,
                },
            };
            var boss2 = UnityEngine.Object.Instantiate(s.testBoss);
            boss2.id = "mole_boss_2";
            boss2.displayName = "강화 두더지";
            boss2.combatProfile = Save(UnityEngine.Object.Instantiate(s.testBoss.combatProfile), "Boss2Profile");
            boss2.combatProfile.health = 650;
            EditorUtility.SetDirty(boss2.combatProfile);
            Save(boss2, "Boss2");
            c.bosses = new[]
            {
                new BossStage
                {
                    stage = 1,
                    boss = s.testBoss,
                    displayName = s.testBoss.displayName,
                    experienceReward = 150,
                },
                new BossStage
                {
                    stage = 2,
                    boss = boss2,
                    displayName = boss2.displayName,
                    experienceReward = 250,
                },
            };
            int triple = 0;
            foreach (var spell in s.attackSpells.spells)
            {
                spell.unlockLevel =
                    spell.sequence.Length == 1 ? 1
                    : spell.sequence.Length == 2 ? 2
                    : 3 + triple++ / 4;
                EditorUtility.SetDirty(spell);
            }
            c.Validate(s);
            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssets();
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(SignalHunterSetup.ScenePath))
                return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(SignalHunterSetup.ScenePath);
                UnityEngine.Object.FindAnyObjectByType<SignalHunterApp>().catalog = c;
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            finally
            {
                EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }
    }
}
