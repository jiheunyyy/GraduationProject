using System.Collections.Generic;
using System.Linq;
using ArHunt;
using ArHunt.Core;
using SignalHunter;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Signal Hunter's craft content and growth numbers, written from the tables below: materials (one from each hunt
/// monster, one from each boss), the crafted consumables, the body armour of each element, the spells that are
/// crafted instead of learnt by level, their recipes, who drops what, and how much experience everything pays.
/// Existing assets are found by id and updated in place (their GUIDs and the order of the catalog lists stay), new
/// ones are created next to them; what the Retired table names is taken out of the lists and deleted.
/// Icons are set afterwards by ApplyIcons (files named after the ids).
/// Run: unity command run_script --file Tools/Setup/ApplyContent.cs --entry ApplyContent.Apply
/// then: unity command run_script --file Tools/Setup/ApplyIcons.cs --entry ApplyIcons.Apply
/// </summary>
public static class ApplyContent
{
    const string Game = "Assets/_Project/Games/SignalHunter",
        SettingsFolder = Game + "/Settings/",
        MaterialFolder = SettingsFolder + "CraftMaterials/",
        ItemFolder = SettingsFolder + "Items/",
        SlotFolder = SettingsFolder + "EquipmentSlots/",
        RecipeFolder = SettingsFolder + "Recipes/";

    // id, name, description
    static readonly string[][] Materials =
    {
        new[] { "fur", "부드러운 털", "몬스터의 몸을 덮고 있던 털. 가볍고 따뜻해서 옷감으로 쓴다." },
        new[] { "claw", "단단한 발톱", "굴을 파던 발톱. 쇠붙이처럼 단단해서 도구의 날로 쓴다." },
        new[] { "fossil", "화석 조각", "두더지가 땅속에서 파 올린 오래된 돌. 갑옷의 뼈대가 된다." },
        new[] { "mushroom_cap", "버섯 갓", "버럭버섯이 화를 내다 떨어뜨린 갓. 바람을 잘 탄다." },
        new[] { "frost_crystal", "서리 결정", "솔방울돼지의 솔방울에 맺혀 있던 얼음. 좀처럼 녹지 않는다." },
        new[] { "spark_feather", "번개 깃털", "허수까마귀의 깃털. 쥐면 손끝이 찌릿하다." },
        new[] { "ember_bud", "불씨 꽃봉오리", "주먹찔레가 쥐고 있던 봉오리. 속에 불씨가 남아 있다." },
        new[] { "old_skull", "낡은 해골", "해골 병사가 남긴 뼈. 오래되어도 금이 가지 않는다." },
        new[] { "ancient_branch", "고목 가지", "성난 고목이 휘두르던 가지. 불을 붙이면 오래 탄다." },
        new[] { "oni_horn", "도깨비 뿔", "푸른 도깨비의 뿔. 닿는 것을 차갑게 얼린다." },
        new[] { "golem_ore", "골렘 광석", "눈알 골렘의 몸에서 떨어진 광석. 번개를 머금고 있다." },
    };

    // The consumables made at the workbench besides the two a new account starts with (freeze, reveal; their
    // assets are made by the content setup). One item for each effect: the three do different things.
    // id, name, effect, seconds, reach in metres (a lure only), description ({duration} and {range} are replaced)
    static readonly (
        string id,
        string name,
        HuntItemEffect effect,
        float seconds,
        float range,
        string text
    )[] Consumables = { ("lure_bell", "유인 방울", HuntItemEffect.Lure, 4, 3, null) };

    // Items that were in the game and are no longer: taken out of the catalog, their assets and pictures deleted.
    // A save that still holds one keeps the stock under an ID nothing shows.
    static readonly string[] Retired = { "freeze_long", "reveal_long" };

    // What a consumable does, by its effect. Item texts are plain statements ("…한다") or noun phrases, not "…해요".
    static string EffectText(HuntItemEffect effect) =>
        effect switch
        {
            HuntItemEffect.Freeze => "굴 속에 있는 몬스터를 {duration}초 동안 멈춘다.",
            HuntItemEffect.Reveal => "굴 속에 있는 몬스터의 위치를 {duration}초 동안 보여 준다.",
            _ => "{range}m 안에 있는 굴 속 몬스터를 방울을 흔든 자리로 불러 {duration}초 동안 머물게 한다.",
        };

    // id, name, element (null: none), damage reduction %, bonus health, description
    static readonly (string id, string name, string element, float reduction, int health, string text)[] Armour =
    {
        ("leather_vest", "가죽 조끼", null, 10, 0, "털을 엮어 만든 조끼. 헌터의 첫 방어구."),
        ("leaf_tunic", "버섯 갓 옷", "wind", 12, 10, "버섯 갓을 덧댄 가벼운 옷. 바람 속성 방어구."),
        ("frost_coat", "서리 외투", "ice", 12, 10, "서리 결정을 박은 외투. 얼음 속성 방어구."),
        ("spark_cape", "번개 망토", "lightning", 12, 10, "번개 깃털로 짠 망토. 번개 속성 방어구."),
        ("ember_tunic", "불씨 옷", "fire", 12, 10, "불씨 꽃봉오리로 물들인 옷. 불 속성 방어구."),
        ("skull_armor", "해골 갑옷", "earth", 18, 20, "낡은 해골과 화석으로 짠 갑옷. 대지 속성 방어구."),
        ("golem_armor", "골렘 갑옷", "lightning", 25, 40, "보스들의 재료를 모아 만든 갑옷. 번개 속성 방어구."),
    };

    // Weapons, worn in their own slot: a staff or wand adds to spell damage. One without an element sharpens every
    // spell a little; one of an element sharpens that element's spells a lot and the others not at all.
    // id, name, element (null: every spell), spell damage bonus %, description
    static readonly (string id, string name, string element, float attack, string text)[] Weapons =
    {
        ("wood_staff", "나무 지팡이", null, 8, "손에 익은 나무 지팡이. 모든 마법이 조금 세진다."),
        ("leaf_wand", "바람 지팡이", "wind", 20, "버섯 갓을 끝에 단 지팡이. 바람 마법이 세진다."),
        ("frost_wand", "얼음 지팡이", "ice", 20, "서리 결정을 박은 지팡이. 얼음 마법이 세진다."),
        ("spark_wand", "번개 지팡이", "lightning", 20, "번개 깃털을 감은 지팡이. 번개 마법이 세진다."),
        ("ember_wand", "불 지팡이", "fire", 20, "불씨 꽃봉오리를 얹은 지팡이. 불 마법이 세진다."),
        ("oni_club", "도깨비 방망이", null, 15, "푸른 도깨비의 뿔로 만든 방망이. 모든 마법이 세진다."),
    };

    // result item, gold, ingredients (material, amount)...
    static readonly (string item, int gold, (string material, int amount)[] needs)[] Recipes =
    {
        // Consumables take the least: two or three materials and a little gold.
        ("freeze", 10, new[] { ("fur", 2) }),
        ("reveal", 10, new[] { ("claw", 2) }),
        ("lure_bell", 20, new[] { ("claw", 2), ("spark_feather", 1) }),
        // Equipment is the middle: five to seven materials.
        ("leather_vest", 30, new[] { ("fur", 3), ("claw", 2) }),
        ("leaf_tunic", 50, new[] { ("mushroom_cap", 3), ("fur", 3) }),
        ("frost_coat", 50, new[] { ("frost_crystal", 3), ("fur", 3) }),
        ("spark_cape", 50, new[] { ("spark_feather", 3), ("claw", 3) }),
        ("ember_tunic", 50, new[] { ("ember_bud", 3), ("fur", 3) }),
        ("skull_armor", 100, new[] { ("old_skull", 3), ("fossil", 2), ("claw", 2) }),
        ("golem_armor", 200, new[] { ("golem_ore", 3), ("oni_horn", 2), ("ancient_branch", 2) }),
        ("wood_staff", 30, new[] { ("fossil", 3), ("fur", 2) }),
        ("leaf_wand", 60, new[] { ("mushroom_cap", 4), ("claw", 2) }),
        ("frost_wand", 60, new[] { ("frost_crystal", 4), ("claw", 2) }),
        ("spark_wand", 60, new[] { ("spark_feather", 4), ("claw", 2) }),
        ("ember_wand", 60, new[] { ("ember_bud", 4), ("claw", 2) }),
        ("oni_club", 180, new[] { ("oni_horn", 3), ("old_skull", 2), ("ancient_branch", 2) }),
    };

    // Spells learnt at the workbench instead of by level: one from each boss, of the boss's own element.
    // spell id, gold, ingredients. Every level still teaches at least one spell.
    static readonly (string spell, int gold, (string material, int amount)[] needs)[] SpellRecipes =
    {
        // Magic takes the most: ten materials, four of them from a boss, and more gold than any equipment.
        ("ATK-008", 220, new[] { ("old_skull", 4), ("fossil", 6) }), // 암석 낙하 (earth, 40)
        ("ATK-011", 260, new[] { ("ancient_branch", 4), ("mushroom_cap", 6) }), // 충격파 (wind, 48)
        ("ATK-010", 260, new[] { ("oni_horn", 4), ("frost_crystal", 6) }), // 서리 폭풍 (ice, 48)
        ("ATK-012", 320, new[] { ("golem_ore", 4), ("spark_feather", 6) }), // 연쇄 번개 (lightning, 56)
    };

    // Growth. An exploration that succeeds pays at least Capture + MonsterBattle = the second level's threshold, so
    // the first one always reaches level 2; each quest adds a little. The hunt's score is this experience: points
    // and experience are the same number. Level 3 takes two or three more explorations, and so on.
    static readonly int[] Levels = { 0, 100, 400, 900, 1600, 2500 };
    const int Capture = 60,
        Quest = 20,
        MonsterBattle = 40;

    // A boss stage pays a little more than an exploration.
    static readonly int[] BossExperience = { 200, 260, 320, 400 };

    // Known from the start (no drop needed).
    static readonly string[] Starting = { "freeze", "reveal", "wood_staff" };

    // Given once to a new save: enough gold for the staff and a few consumables, and three of each consumable
    // already in the hunt bag, so the first hunts can try them before anything is crafted.
    const int StartingGold = 100;

    // AP for an exploration and BP for a boss stage: how many of each a hunter holds, and the seconds that bring
    // one back.
    const int ChargeMaximum = 5,
        ChargeRefillSeconds = 600;
    static readonly (string id, int quantity)[] StartingItems = { ("freeze", 3), ("reveal", 3), ("lure_bell", 3) };

    // monster id -> materials (id, min, max, chance), recipes (result item, chance). The first material stays the
    // one the monster always dropped.
    static readonly (
        string monster,
        (string id, int min, int max, float chance)[] materials,
        (string item, float chance)[] recipes
    )[] Monsters =
    {
        ("mole", new[] { ("fur", 2, 3, 1f), ("fossil", 1, 2, 1f) }, new[] { ("leather_vest", .3f) }),
        (
            "grass_mole",
            new[] { ("fur", 1, 2, 1f), ("mushroom_cap", 1, 2, 1f) },
            new[] { ("leather_vest", .2f), ("leaf_tunic", .25f), ("leaf_wand", .2f) }
        ),
        (
            "frost_mole",
            new[] { ("claw", 1, 2, 1f), ("frost_crystal", 1, 2, 1f) },
            new[] { ("frost_coat", .25f), ("lure_bell", .15f), ("frost_wand", .2f) }
        ),
        (
            "spark_mole",
            new[] { ("claw", 1, 2, 1f), ("spark_feather", 1, 2, 1f) },
            new[] { ("spark_cape", .25f), ("lure_bell", .15f), ("spark_wand", .2f) }
        ),
        (
            "ember_mole",
            new[] { ("fur", 1, 2, 1f), ("ember_bud", 1, 2, 1f) },
            new[] { ("ember_tunic", .25f), ("ember_wand", .2f) }
        ),
    };
    static readonly (
        int stage,
        (string id, int min, int max, float chance)[] materials,
        (string item, float chance)[] recipes
    )[] Bosses =
    {
        (
            1,
            new[] { ("claw", 1, 2, 1f), ("old_skull", 2, 3, 1f) },
            new[] { ("leather_vest", 1f), ("skull_armor", 1f), ("ATK-008", 1f) }
        ),
        (2, new[] { ("claw", 2, 3, 1f), ("ancient_branch", 2, 3, 1f) }, new[] { ("lure_bell", 1f), ("ATK-011", 1f) }),
        (3, new[] { ("claw", 3, 4, 1f), ("oni_horn", 2, 3, 1f) }, new[] { ("ATK-010", 1f), ("oni_club", 1f) }),
        (4, new[] { ("claw", 4, 5, 1f), ("golem_ore", 2, 3, 1f) }, new[] { ("golem_armor", 1f), ("ATK-012", 1f) }),
    };

    public static object Apply()
    {
        var report = new List<string>();
        var catalog = AssetDatabase.LoadAssetAtPath<SignalHunterCatalog>(SettingsFolder + "Catalog.asset");
        var prototype = AssetDatabase.LoadAssetAtPath<GameSettings>(Game + "/Settings/GameSettings.asset");
        if (!catalog || !prototype)
            throw new System.InvalidOperationException("Signal Hunter catalog or settings not found");
        T Make<T>(string path)
            where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset)
                return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            report.Add("created " + path.Substring(Game.Length + 1));
            return asset;
        }
        // Keeps what is already listed in its place and appends the rest in table order.
        T[] Listed<T>(T[] current, IEnumerable<T> wanted)
            where T : Object => current.Where(a => a).Concat(wanted.Where(a => !current.Contains(a))).ToArray();

        var materials = new Dictionary<string, MaterialAsset>();
        foreach (var row in Materials)
        {
            var asset = catalog.materials.FirstOrDefault(m => m && m.id == row[0])
                ?? Make<MaterialAsset>(MaterialFolder + row[0] + ".asset");
            asset.id = row[0];
            asset.displayName = row[1];
            asset.description = row[2];
            EditorUtility.SetDirty(asset);
            materials[row[0]] = asset;
        }
        catalog.materials = Listed(catalog.materials, Materials.Select(r => materials[r[0]]));

        // Retired items leave every list first; their files go once nothing points at them any more (below).
        var retiredItems = catalog.items.Where(i => i && Retired.Contains(i.id)).ToArray();
        catalog.items = catalog.items.Where(i => i && !retiredItems.Contains(i)).ToArray();
        catalog.recipes = catalog.recipes.Where(r => r && !retiredItems.Contains(r.resultItem)).ToArray();
        catalog.startingRecipes = catalog
            .startingRecipes.Where(r => r && !retiredItems.Contains(r.resultItem))
            .ToArray();

        var items = catalog.items.Where(i => i).ToDictionary(i => i.id);
        foreach (var row in Consumables)
        {
            var effect = Make<HuntItemAsset>(ItemFolder + row.id + ".asset");
            effect.id = row.id;
            effect.displayName = row.name;
            effect.description = row.text ?? EffectText(row.effect);
            effect.effect = row.effect;
            effect.duration = row.seconds;
            effect.range = row.range;
            EditorUtility.SetDirty(effect);
            if (!items.TryGetValue(row.id, out var item))
                items[row.id] = item = Make<ItemDefinition>(ItemFolder + "Item_" + row.id + ".asset");
            item.id = row.id;
            item.displayName = row.name;
            item.kind = ItemKind.Consumable;
            item.consumable = effect;
            EditorUtility.SetDirty(item);
        }
        // The two starting consumables keep their own effect assets: their texts follow the same wording.
        foreach (var item in catalog.items.Where(i => i && i.kind == ItemKind.Consumable && i.consumable))
        {
            item.consumable.description = EffectText(item.consumable.effect);
            EditorUtility.SetDirty(item.consumable);
        }
        var body = catalog.equipmentSlots.First(s => s && s.id == "body");
        foreach (var row in Armour)
        {
            if (!items.TryGetValue(row.id, out var item))
                items[row.id] = item = Make<ItemDefinition>(ItemFolder + "Item_" + row.id + ".asset");
            item.id = row.id;
            item.displayName = row.name;
            item.description = row.text;
            item.kind = ItemKind.Equipment;
            item.equipmentSlot = body;
            item.element = row.element == null ? null : catalog.elements.First(e => e && e.id == row.element);
            item.damageReductionPercent = row.reduction;
            item.bonusHealth = row.health;
            EditorUtility.SetDirty(item);
        }
        // The weapon slot does not count toward the armour's element (weight 0): a wand's element is what it casts, not what it wards off.
        var hand = catalog.equipmentSlots.FirstOrDefault(s => s && s.id == "weapon")
            ?? Make<EquipmentSlotDefinition>(SlotFolder + "WeaponSlot.asset");
        hand.id = "weapon";
        hand.displayName = "무기";
        hand.elementWeight = 0;
        EditorUtility.SetDirty(hand);
        catalog.equipmentSlots = Listed(catalog.equipmentSlots, new[] { hand });
        foreach (var row in Weapons)
        {
            if (!items.TryGetValue(row.id, out var item))
                items[row.id] = item = Make<ItemDefinition>(ItemFolder + "Item_" + row.id + ".asset");
            item.id = row.id;
            item.displayName = row.name;
            item.description = row.text;
            item.kind = ItemKind.Equipment;
            item.equipmentSlot = hand;
            item.element = row.element == null ? null : catalog.elements.First(e => e && e.id == row.element);
            item.attackBonusPercent = row.attack;
            item.damageReductionPercent = 0;
            item.bonusHealth = 0;
            EditorUtility.SetDirty(item);
        }
        catalog.items = Listed(
            catalog.items,
            Consumables
                .Select(r => items[r.id])
                .Concat(Armour.Select(r => items[r.id]))
                .Concat(Weapons.Select(r => items[r.id]))
        );

        var recipes = new Dictionary<string, RecipeDefinition>();
        foreach (var row in Recipes)
        {
            var item = items[row.item];
            var recipe = catalog.recipes.FirstOrDefault(r => r && r.resultItem == item)
                ?? Make<RecipeDefinition>(RecipeFolder + "Recipe_" + row.item + ".asset");
            if (string.IsNullOrEmpty(recipe.id))
                recipe.id = row.item + "_recipe";
            recipe.displayName = item.displayName + " 제작법";
            recipe.resultItem = item;
            recipe.resultSpell = null;
            recipe.resultAmount = 1;
            recipe.goldCost = row.gold;
            recipe.ingredients = row
                .needs.Select(n => new Ingredient { material = materials[n.material], amount = n.amount })
                .ToArray();
            EditorUtility.SetDirty(recipe);
            recipes[row.item] = recipe;
        }
        // Crafted spells: the spell stops being a level reward and gets its one recipe (keyed by the spell's id).
        var crafted = SpellRecipes.Select(r => r.spell).ToArray();
        foreach (var spell in prototype.attackSpells.spells.Where(x => x))
        {
            var mode = crafted.Contains(spell.id) ? SpellAcquisition.RecipeCraft : SpellAcquisition.Level;
            if (spell.acquisitionMode != mode)
            {
                spell.acquisitionMode = mode;
                EditorUtility.SetDirty(spell);
                report.Add(spell.displayName + " -> " + mode);
            }
        }
        foreach (var row in SpellRecipes)
        {
            var spell = prototype.attackSpells.spells.First(x => x && x.id == row.spell);
            var recipe = catalog.recipes.FirstOrDefault(r => r && r.resultSpell == spell)
                ?? Make<RecipeDefinition>(RecipeFolder + "Recipe_" + row.spell + ".asset");
            if (string.IsNullOrEmpty(recipe.id))
                recipe.id = row.spell + "_recipe";
            recipe.displayName = spell.displayName + " 제작법";
            recipe.resultSpell = spell;
            recipe.resultItem = null;
            recipe.resultAmount = 1;
            recipe.goldCost = row.gold;
            recipe.ingredients = row
                .needs.Select(n => new Ingredient { material = materials[n.material], amount = n.amount })
                .ToArray();
            EditorUtility.SetDirty(recipe);
            recipes[row.spell] = recipe;
        }
        catalog.recipes = Listed(
            catalog.recipes,
            Recipes.Select(r => recipes[r.item]).Concat(SpellRecipes.Select(r => recipes[r.spell]))
        );
        for (int level = 1; level <= Levels.Length; level++)
            if (
                level > 1
                && !prototype.attackSpells.spells.Any(x =>
                    x && x.acquisitionMode == SpellAcquisition.Level && x.unlockLevel == level
                )
            )
                throw new System.InvalidOperationException("level " + level + " teaches no spell");

        // Growth numbers.
        catalog.levelThresholds = Levels;
        var quests = prototype.questDatabase;
        quests.capturePoints = quests.captureExperience = Capture;
        EditorUtility.SetDirty(quests);
        foreach (var quest in quests.quests.Where(q => q))
        {
            quest.points = quest.experience = Quest;
            EditorUtility.SetDirty(quest);
        }
        foreach (var entry in catalog.monsters)
        {
            entry.monster.experienceReward = MonsterBattle;
            EditorUtility.SetDirty(entry.monster);
        }
        foreach (var stage in catalog.bosses)
            stage.experienceReward = BossExperience[stage.stage - 1];
        if (Capture + MonsterBattle < Levels[1])
            throw new System.InvalidOperationException("one exploration must reach level 2");
        catalog.startingRecipes = Starting.Select(id => recipes[id]).ToArray();
        catalog.startingGold = StartingGold;
        catalog.chargeMaximum = ChargeMaximum;
        catalog.chargeRefillSeconds = ChargeRefillSeconds;
        catalog.startingItems = StartingItems
            .Select(row => new StartingItem { item = items[row.id], quantity = row.quantity })
            .ToArray();

        MaterialDrop[] Drops((string id, int min, int max, float chance)[] rows) =>
            rows.Select(r => new MaterialDrop
                {
                    material = materials[r.id],
                    minimum = r.min,
                    maximum = r.max,
                    chance = r.chance,
                })
                .ToArray();
        RecipeDrop[] RecipeDrops((string item, float chance)[] rows) =>
            rows.Select(r => new RecipeDrop { recipe = recipes[r.item], chance = r.chance }).ToArray();
        foreach (var row in Monsters)
        {
            var entry = catalog.monsters.First(m => m.monster && m.monster.id == row.monster);
            entry.drops = Drops(row.materials);
            entry.recipeDrops = RecipeDrops(row.recipes);
        }
        foreach (var row in Bosses)
        {
            var stage = catalog.bosses.First(b => b.stage == row.stage);
            stage.drops = Drops(row.materials);
            stage.recipeDrops = RecipeDrops(row.recipes);
        }
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
        foreach (string id in Retired)
        foreach (
            string path in new[]
            {
                ItemFolder + "Item_" + id + ".asset",
                RecipeFolder + "Recipe_" + id + ".asset",
                ItemFolder + id + ".asset",
                Game + "/Presentation/SignalIcons/" + id + ".png",
            }
        )
            if (AssetDatabase.LoadMainAssetAtPath(path) && AssetDatabase.DeleteAsset(path))
                report.Add("deleted " + path.Substring(Game.Length + 1));
        catalog.Validate(prototype);
        // Every material must have a use and a source, every recipe a way to be learnt.
        foreach (var material in catalog.materials)
        {
            bool used = catalog.recipes.Any(r => r.ingredients.Any(i => i.material == material));
            bool dropped =
                catalog.monsters.Any(m => m.drops.Any(d => d.material == material))
                || catalog.bosses.Any(b => b.drops.Any(d => d.material == material));
            if (!used || !dropped)
                throw new System.InvalidOperationException(
                    material.id + (used ? " is never dropped" : " is never used")
                );
        }
        foreach (var recipe in catalog.recipes)
            if (
                !catalog.startingRecipes.Contains(recipe)
                && !catalog.monsters.Any(m => m.recipeDrops.Any(d => d.recipe == recipe))
                && !catalog.bosses.Any(b => b.recipeDrops.Any(d => d.recipe == recipe))
            )
                throw new System.InvalidOperationException(recipe.id + " cannot be learnt");
        report.Add(
            $"levels {string.Join("/", Levels)}, exploration {Capture + MonsterBattle}~{Capture + MonsterBattle + Quest * quests.questsPerRound} xp, bosses {string.Join("/", BossExperience)} xp, crafted spells {crafted.Length}"
        );
        report.Add(
            $"materials {catalog.materials.Length}, items {catalog.items.Length} (consumable {catalog.items.Count(i => i.kind == ItemKind.Consumable)}, armour {Armour.Length}, weapons {Weapons.Length}), recipes {catalog.recipes.Length}"
        );
        return report.ToArray();
    }
}
