using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ArHunt;
using ArHunt.Core;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Links the downloaded object models (Assets/_Project/Engine/Models/Objects, originals in ModelSources/오브젝트)
/// to the game: one prefab per model, scaled to its gameplay height with the pivot on the ground and URP Lit
/// materials; the ten InteractiveObjectDefinition assets and the four biome definitions; both lists in
/// GameSettings. Re-runnable: existing prefabs, materials and definitions are overwritten in place.
/// Run: unity command run_script --file Tools/Setup/ApplyInteractiveObjects.cs --entry ApplyInteractiveObjects.Apply
/// </summary>
public static class ApplyInteractiveObjects
{
    const string Models = "Assets/_Project/Engine/Models/Objects";
    const string Objects = "Assets/_Project/Games/MoleHunt/Settings/Objects",
        Biomes = "Assets/_Project/Games/SignalHunter/Settings/Biomes";
    const string SettingsPath = "Assets/_Project/Games/MoleHunt/Settings/GameSettings.asset";

    // Trees stand above the other props; snowman and scarecrow share the same height.
    const float Tall = .35f,
        TreeHeight = .65f,
        Small = .18f;

    // roll: rotation about z before fitting, so a standing model (carrot) can be laid on its side; height is then the lying height.
    struct Model
    {
        public string folder,
            file;
        public float height;
        public float yaw;
        public float roll;
    }

    struct Obj
    {
        public string asset,
            id,
            name;
        public InteractiveEffect effect;
        public InteractiveAnimation animation;
        public Model model;
        public Model? fruit;
        public string[] tags;
        public float radius;
    }

    static Model M(string folder, string file, float height, float yaw = 0, float roll = 0) =>
        new Model
        {
            folder = folder,
            file = file,
            height = height,
            yaw = yaw,
            roll = roll,
        };

    // Kenney's FBX colours come in as a mint/teal and a salmon trunk (the importer reads them as linear); the trees get natural greens and browns.
    static readonly Dictionary<string, Color> ColourOverrides = new Dictionary<string, Color>
    {
        { "leafsGreen", new Color(.36f, .68f, .33f) },
        { "woodBark", new Color(.45f, .3f, .18f) },
        { "leafsDark", new Color(.18f, .45f, .28f) },
        { "woodBarkDark", new Color(.36f, .24f, .14f) },
        { "grass", new Color(.36f, .68f, .33f) },
        { "_defaultMat", new Color(.95f, .92f, .85f) },
        // Kenney's stones come in near-white; plain grey reads as rock on a real floor (device test 2026-10-31).
        { "stone", new Color(.5f, .52f, .55f) },
    };
    static readonly Obj[] Catalogue =
    {
        // Device test (2026-10-31): the bell was too small to read as a bell; it gets the full calf height.
        new Obj
        {
            asset = "Object Bell",
            id = "bell",
            name = "종",
            effect = InteractiveEffect.Scare,
            animation = InteractiveAnimation.Ring,
            model = M("Bell", "Bell.fbx", Tall),
            tags = new string[0],
            radius = 1,
        },
        // Spilled food lies on its side (roll 90°) so it reads as dropped, not planted; it is shown for a few seconds only (InteractiveObjectView.FoodVisibleSeconds).
        new Obj
        {
            asset = "Object Basket",
            id = "basket",
            name = "채소 바구니",
            effect = InteractiveEffect.Lure,
            animation = InteractiveAnimation.SpillFood,
            model = M("VegetableCrate", "FruitCrate_BlenderVoyage.obj", .144f),
            fruit = M("Carrot", "carrot.fbx", .05f, 0, 90),
            tags = new string[0],
            radius = 1,
        },
        // Snowman 0.45 m: above the 0.35 m size rule by the user's explicit approval (device test 2026-10-31, "눈사람도 더 키워라").
        new Obj
        {
            asset = "Object Snowman",
            id = "snowman",
            name = "눈사람",
            effect = InteractiveEffect.Scare,
            animation = InteractiveAnimation.Wobble,
            model = M("Snowman", "Snowman_SeanMorris.obj", Tall),
            tags = new[] { "biome:snow" },
            radius = 1,
        },
        new Obj
        {
            asset = "Object Pine",
            id = "pine",
            name = "소나무",
            effect = InteractiveEffect.Lure,
            animation = InteractiveAnimation.DropFruit,
            model = M("PineTree", "tree_pineDefaultA.fbx", TreeHeight),
            fruit = M("PineCone", "PineCone_PolyByGoogle.obj", .07f),
            tags = new[] { "biome:snow" },
            radius = 1,
        },
        new Obj
        {
            asset = "Object Beehive",
            id = "beehive",
            name = "벌통",
            effect = InteractiveEffect.Scare,
            animation = InteractiveAnimation.Wobble,
            model = M("Beehive", "Beehive_DaisukeTakeoka.obj", Tall),
            tags = new[] { "biome:flower" },
            radius = 1,
        },
        new Obj
        {
            asset = "Object Apple Tree",
            id = "appletree",
            name = "사과나무",
            effect = InteractiveEffect.Lure,
            animation = InteractiveAnimation.DropFruit,
            model = M("AppleTree", "tree_default.fbx", TreeHeight),
            fruit = M("Apple", "apple.fbx", .06f),
            tags = new[] { "biome:flower" },
            radius = 1,
        },
        new Obj
        {
            asset = "Object Frog",
            id = "frog",
            name = "개구리",
            effect = InteractiveEffect.Scare,
            animation = InteractiveAnimation.Jump,
            model = M("Frog", "Frog_madtroll.obj", .119f),
            tags = new[] { "biome:swamp" },
            radius = 1,
        },
        new Obj
        {
            asset = "Object Bait Bucket",
            id = "baitbucket",
            name = "미끼통",
            effect = InteractiveEffect.Lure,
            animation = InteractiveAnimation.SpillFood,
            model = M("BaitBucket", "Bucket_Quaternius.obj", .2f),
            fruit = M("Fish", "fish.fbx", .05f, 0, 90),
            tags = new[] { "biome:swamp" },
            radius = 1,
        }, // dropped fish rests on its side, not balanced upright on its fins
        new Obj
        {
            asset = "Object Scarecrow",
            id = "scarecrow",
            name = "허수아비",
            effect = InteractiveEffect.Scare,
            animation = InteractiveAnimation.Wobble,
            model = M("Scarecrow", "Scarecrow_PolyByGoogle.obj", Tall),
            tags = new[] { "biome:leaves" },
            radius = 1,
        },
        new Obj
        {
            asset = "Object Oak",
            id = "oak",
            name = "참나무",
            effect = InteractiveEffect.Lure,
            animation = InteractiveAnimation.DropFruit,
            model = M("OakTree", "tree_oak.fbx", TreeHeight),
            fruit = M("Acorn", "Acorn_PolyByGoogle.obj", .05f),
            tags = new[] { "biome:leaves" },
            radius = 1,
        },
    };

    // Edge decorations (Kenney Nature Kit, CC0), 10–15 cm tall (device test 2026-10-31: 3–7 cm looked like litter; fewer and bigger),
    // one every DecorationSpacing edge cells: snow stones, meadow flowers, swamp mushrooms and lilies, autumn mushrooms and logs.
    const int DecorationSpacing = 6;

    struct Decor
    {
        public string asset;
        public Model[] models;
    }

    static readonly Decor[] DecorCatalogue =
    {
        // Stones and log enlarged 20%; lily reduced 10% after the same-scale visual review.
        new Decor
        {
            asset = "Biome Snow",
            models = new[]
            {
                M("Decor/stone_smallA", "stone_smallA.fbx", .12f),
                M("Decor/stone_smallB", "stone_smallB.fbx", .108f),
            },
        },
        new Decor
        {
            asset = "Biome Flower",
            models = new[]
            {
                M("Decor/flower_purpleA", "flower_purpleA.fbx", .12f),
                M("Decor/flower_redA", "flower_redA.fbx", .12f),
                M("Decor/flower_yellowA", "flower_yellowA.fbx", .12f),
            },
        },
        // Swamp: lilies and grey stones only; the tan mushroom read as a yellow stone and the grass tuft as a prop stuck in the floor (device test 2026-10-31).
        new Decor
        {
            asset = "Biome Swamp",
            models = new[]
            {
                M("Decor/lily_small", "lily_small.fbx", .0405f),
                M("Decor/stone_smallA", "stone_smallA.fbx", .12f),
                M("Decor/stone_smallB", "stone_smallB.fbx", .108f),
            },
        },
        new Decor
        {
            asset = "Biome Leaves",
            models = new[] { M("Decor/mushroom_red", "mushroom_red.fbx", .12f), M("Decor/log", "log.fbx", .084f) },
        },
    };

    struct Biome
    {
        public string asset,
            id,
            name;
        public Color tile;
        public float speed;
    }

    // Plan table (2026-10-25): snow bright / meadow mid / swamp dark / leaves dark; speeds 0.8 / 1.0 / 0.6 / 1.2. Textures and loops come later.
    static readonly Biome[] BiomeCatalogue =
    {
        new Biome
        {
            asset = "Biome Snow",
            id = "snow",
            name = "눈밭",
            tile = new Color(.93f, .95f, .98f),
            speed = .8f,
        },
        new Biome
        {
            asset = "Biome Flower",
            id = "flower",
            name = "꽃밭",
            tile = new Color(.72f, .5f, .62f),
            speed = 1f,
        },
        new Biome
        {
            asset = "Biome Swamp",
            id = "swamp",
            name = "늪",
            tile = new Color(.14f, .2f, .13f),
            speed = .6f,
        },
        new Biome
        {
            asset = "Biome Leaves",
            id = "leaves",
            name = "낙엽",
            tile = new Color(.42f, .22f, .08f),
            speed = 1.2f,
        },
    };

    // The Sketchfab bell's base colour is a muted, grainy photo texture; the other models are flat pastel colours.
    // Only the colour map is used (no normal/roughness/metallic), and it is re-saved with more saturation and light.
    const string BellSource =
        "ModelSources/오브젝트/Sketchfab/Bell_SunnyBuns/textures/Bell_DefaultMaterial_BaseColor.png";
    const string BellColor = Models + "/Bell/Bell_BaseColor.png";
    const float BellSaturation = 1.7f,
        BellValue = 1.25f;

    public static object AdjustBellTexture()
    {
        var tex = new Texture2D(2, 2);
        tex.LoadImage(File.ReadAllBytes(BellSource));
        var px = tex.GetPixels();
        for (int i = 0; i < px.Length; i++)
        {
            Color.RGBToHSV(px[i], out float h, out float sat, out float v);
            px[i] = Color.HSVToRGB(h, Mathf.Clamp01(sat * BellSaturation), Mathf.Clamp01(v * BellValue));
        }
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(BellColor, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(BellColor, ImportAssetOptions.ForceSynchronousImport);
        return new
        {
            written = BellColor,
            saturation = BellSaturation,
            value = BellValue,
        };
    }

    public static object Apply()
    {
        if (File.Exists(BellSource) && !File.Exists(BellColor))
            AdjustBellTexture();
        var report = new List<object>();
        var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(SettingsPath);
        if (!settings)
            throw new InvalidOperationException("GameSettings missing: " + SettingsPath);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        var prefabs = new Dictionary<string, GameObject>();
        GameObject Prefab(Model m)
        {
            string key = m.folder + "/" + m.file;
            if (!prefabs.TryGetValue(key, out var p))
            {
                p = BuildPrefab(m, report);
                prefabs[key] = p;
            }
            return p;
        }
        var definitions = new List<InteractiveObjectDefinition>();
        foreach (var o in Catalogue)
        {
            string path = $"{Objects}/{o.asset}.asset";
            var d = AssetDatabase.LoadAssetAtPath<InteractiveObjectDefinition>(path);
            if (!d)
            {
                d = ScriptableObject.CreateInstance<InteractiveObjectDefinition>();
                AssetDatabase.CreateAsset(d, path);
            }
            d.id = o.id;
            d.displayName = o.name;
            d.effect = o.effect;
            d.animation = o.animation;
            d.floorTags = o.tags;
            d.radius = o.radius;
            d.motionTarget = o.id == "bell" ? "Bell_01" : null;
            d.foodScale =
                o.id == "basket" ? 1.8f
                : o.id == "baitbucket" ? .6f
                : 1;
            d.containerFillHeight =
                o.id == "basket" ? .13f
                : o.id == "baitbucket" ? .11f
                : 0;
            d.containerInteriorSize = o.id == "basket" ? new Vector2(.28f, .175f) : new Vector2(.105f, .105f);
            d.roundContainer = o.id == "baitbucket";
            d.containerYaw = o.id == "basket" ? -20 : 0;
            d.stockPositions =
                o.id == "baitbucket"
                    ? new[]
                    {
                        new Vector3(-.020420888f, .10258356f, -.003912693f),
                        new Vector3(.035240747f, .08287179f, -.012471631f),
                        new Vector3(-.02712821f, .09125864f, -.026190735f),
                    }
                : o.id == "basket"
                    ? new[]
                    {
                        new Vector3(-.10720658f, .105912454f, -.063700095f),
                        new Vector3(-.052326303f, .10187292f, .014255691f),
                        new Vector3(.035598297f, .10156834f, -.00093626976f),
                    }
                : null;
            d.stockEulerAngles =
                o.id == "baitbucket"
                    ? new[]
                    {
                        new Vector3(72.131f, 179.74168f, 185.32816f),
                        new Vector3(89.49033f, 246.30113f, 325.72647f),
                        new Vector3(72.67193f, 123.12718f, 93.194244f),
                    }
                : o.id == "basket"
                    ? new[]
                    {
                        new Vector3(23.918602f, 331.1313f, 264.5423f),
                        new Vector3(14.950773f, 350.415f, 274.1246f),
                        new Vector3(22.987053f, 335.25708f, 267.83038f),
                    }
                : null;
            d.stockBaseHeight = o.id == "basket" ? .075f : .092f;
            d.stockSpacing = o.id == "basket" ? new Vector3(0, 0, .04f) : new Vector3(.016f, 0, 0);
            if (o.id == "basket")
            {
                const float crateScale = .9f;
                d.foodScale *= crateScale;
                d.containerFillHeight *= crateScale;
                d.containerInteriorSize *= crateScale;
                d.stockBaseHeight *= crateScale;
                d.stockSpacing *= crateScale;
                for (int i = 0; i < d.stockPositions.Length; i++)
                    d.stockPositions[i] *= crateScale;
            }
            d.height = o.model.height;
            d.prefab = Prefab(o.model);
            d.fruitPrefab = o.fruit.HasValue ? Prefab(o.fruit.Value) : null;
            if (d.usesPerRound <= 0)
                d.usesPerRound = 3;
            if (d.cooldownSeconds <= 0)
                d.cooldownSeconds = 8;
            EditorUtility.SetDirty(d);
            definitions.Add(d);
        }
        var biomes = new List<BiomeDefinition>();
        foreach (var b in BiomeCatalogue)
        {
            string path = $"{Biomes}/{b.asset}.asset";
            var d = AssetDatabase.LoadAssetAtPath<BiomeDefinition>(path);
            if (!d)
            {
                d = ScriptableObject.CreateInstance<BiomeDefinition>();
                AssetDatabase.CreateAsset(d, path);
            }
            d.id = b.id;
            d.displayName = b.name;
            d.tileColor = b.tile;
            d.speedMultiplier = b.speed;
            d.weight = 1;
            d.decorationSpacing = DecorationSpacing;
            foreach (var decor in DecorCatalogue)
                if (decor.asset == b.asset)
                {
                    var list = new List<GameObject>();
                    foreach (var m in decor.models)
                        list.Add(Prefab(m));
                    d.decorations = list.ToArray();
                }
            EditorUtility.SetDirty(d);
            biomes.Add(d);
        }
        // The two placeholder biomes (Biome A / Biome B) are replaced by the four real ones.
        foreach (var old in new[] { "Biome A", "Biome B" })
            if (AssetDatabase.LoadAssetAtPath<BiomeDefinition>($"{Biomes}/{old}.asset"))
                AssetDatabase.DeleteAsset($"{Biomes}/{old}.asset");
        settings.objectDefinitions = definitions.ToArray();
        settings.biomeDefinitions = biomes.ToArray();
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return new
        {
            objects = definitions.Count,
            biomes = biomes.Count,
            prefabs = report,
        };
    }

    /// <summary>
    /// Wrapper prefab "<folder>.prefab" next to the model: root at the ground pivot, the imported model as a child scaled so
    /// its bounds height equals the gameplay height, centred in x/z, bottom on y = 0. Materials are re-made as URP Lit
    /// (colour and base map from the importer's materials) so the model is lit like the mole and the trap.
    /// </summary>
    static GameObject BuildPrefab(Model m, List<object> report)
    {
        string name = Path.GetFileName(m.folder);
        string folder = $"{Models}/{m.folder}",
            modelPath = $"{folder}/{m.file}",
            prefabPath = $"{folder}/{name}.prefab";
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (!source)
            throw new InvalidOperationException("model not imported: " + modelPath);
        var root = new GameObject(name);
        try
        {
            var child = (GameObject)PrefabUtility.InstantiatePrefab(source);
            child.transform.SetParent(root.transform, false);
            child.transform.localPosition = Vector3.zero;
            child.transform.localRotation = Quaternion.Euler(0, m.yaw, m.roll);
            child.transform.localScale = Vector3.one;
            foreach (var c in child.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(c);
            foreach (var a in child.GetComponentsInChildren<Animator>(true))
                UnityEngine.Object.DestroyImmediate(a);
            var renderers = child.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
                throw new InvalidOperationException("no renderers in " + modelPath);
            // Materials: one URP Lit per distinct source material, saved beside the model.
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var made = new Dictionary<Material, Material>();
            var shaders = new HashSet<string>();
            // Fallback base map when the importer did not link one: the folder's single PNG (Kenney colormap, Sketchfab base colour).
            Texture colormap = null;
            foreach (var png in Directory.GetFiles(folder, "*.png"))
            {
                colormap = AssetDatabase.LoadAssetAtPath<Texture2D>(png.Replace(Path.DirectorySeparatorChar, '/'));
                if (colormap)
                    break;
            }
            foreach (var r in renderers)
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    if (!src)
                        continue;
                    if (!made.TryGetValue(src, out var mat))
                    {
                        string matPath = $"{folder}/{Sanitize(src.name)}.mat";
                        mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                        if (!mat)
                        {
                            mat = new Material(lit);
                            AssetDatabase.CreateAsset(mat, matPath);
                        }
                        mat.shader = lit;
                        Color colour =
                            src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor")
                            : src.HasProperty("_Color") ? src.color
                            : Color.white;
                        Texture tex =
                            src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap")
                            : src.HasProperty("_MainTex") ? src.mainTexture
                            : null;
                        if (!tex && colormap)
                            tex = colormap;
                        if (ColourOverrides.TryGetValue(src.name, out var fixedColour))
                            colour = fixedColour;
                        mat.SetColor("_BaseColor", tex ? Color.white : colour);
                        mat.SetTexture("_BaseMap", tex);
                        mat.SetFloat("_Smoothness", .2f);
                        mat.SetFloat("_Metallic", 0);
                        EditorUtility.SetDirty(mat);
                        made[src] = mat;
                        shaders.Add(src.shader ? src.shader.name : "none");
                    }
                    mats[i] = mat;
                }
                r.sharedMaterials = mats;
            }
            // Fit: bounds in root space with the child at identity.
            var bounds = renderers[0].bounds;
            foreach (var r in renderers)
                bounds.Encapsulate(r.bounds);
            float scale = m.height / Mathf.Max(bounds.size.y, 1e-5f);
            child.transform.localScale = Vector3.one * scale;
            child.transform.localPosition = -new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) * scale;
            var fitted = renderers[0].bounds;
            foreach (var r in renderers)
                fitted.Encapsulate(r.bounds);
            int tris = 0;
            foreach (var f in child.GetComponentsInChildren<MeshFilter>(true))
                if (f.sharedMesh)
                    tris += f.sharedMesh.triangles.Length / 3;
            foreach (var s in child.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (s.sharedMesh)
                    tris += s.sharedMesh.triangles.Length / 3;
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            report.Add(
                new
                {
                    prefab = prefabPath,
                    triangles = tris,
                    size = $"{fitted.size.x:F3}×{fitted.size.y:F3}×{fitted.size.z:F3} m",
                    bottom = fitted.min.y.ToString("F4"),
                    materials = made.Count,
                    sourceShaders = string.Join(",", shaders),
                }
            );
            return prefab;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    static string Sanitize(string name)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return name.Replace(" (Instance)", "");
    }
}
