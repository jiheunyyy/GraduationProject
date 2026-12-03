using System;
using System.IO;
using System.Linq;
using ArHunt;
using ArHunt.Core;
using ArHunt.Editor;
using SignalHunter;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class VerifySignalContentSchema
{
    public static object Core() =>
        VerificationScope.Run(
            () => new VerificationScope(),
            scope =>
            {
                int checks = 0;
                void Check(bool value, string message)
                {
                    if (!value)
                        throw new Exception(message);
                    checks++;
                }
                void Rejected(Action action, string message)
                {
                    bool rejected = false;
                    try
                    {
                        action();
                    }
                    catch (ArgumentException)
                    {
                        rejected = true;
                    }
                    catch (InvalidOperationException)
                    {
                        rejected = true;
                    }
                    Check(rejected, message);
                }
                var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(
                    SignalHunter.Editor.SignalHunterSetup.SettingsPath
                );
                var source = AssetDatabase.LoadAssetAtPath<SignalHunterCatalog>(
                    SignalHunter.Editor.SignalHunterContentSetup.Path + "/Catalog.asset"
                );
                int originalSlotCount = source.equipmentSlots.Length;
                var originalBossElements = source.bosses.Select(b => b.element).ToArray();
                var catalog = scope.Own(Object.Instantiate(source));
                var slot = scope.Own(ScriptableObject.CreateInstance<EquipmentSlotDefinition>());
                slot.id = "schema_body";
                slot.displayName = "테스트 슬롯";
                var oldGear = source.items.First(i => i.kind == ItemKind.Equipment);
                var originalGearSlot = oldGear.equipmentSlot;
                // The catalog under test has only the test slot, so every piece of equipment moves to it; the first is the one examined.
                var gearCopies = source
                    .items.Where(i => i.kind == ItemKind.Equipment)
                    .ToDictionary(
                        i => i,
                        i =>
                        {
                            var moved = scope.Own(Object.Instantiate(i));
                            moved.equipmentSlot = slot;
                            return moved;
                        }
                    );
                var gear = gearCopies[oldGear];
                gear.element = source.elements[0];
                catalog.equipmentSlots = new[] { slot };
                catalog.items = source
                    .items.Select(i => gearCopies.TryGetValue(i, out var moved) ? moved : i)
                    .ToArray();
                catalog.recipes = source
                    .recipes.Select(r =>
                    {
                        var copy = scope.Own(Object.Instantiate(r));
                        if (copy.resultItem && gearCopies.TryGetValue(copy.resultItem, out var moved))
                            copy.resultItem = moved;
                        return copy;
                    })
                    .ToArray();
                // Drop tables in the shipped data reference the original recipe assets; point them at the copies.
                var recipeCopies = source
                    .recipes.Zip(catalog.recipes, (original, copy) => (original, copy))
                    .ToDictionary(p => p.original, p => p.copy);
                foreach (
                    var drop in catalog
                        .monsters.SelectMany(m => m.recipeDrops)
                        .Concat(catalog.bosses.SelectMany(b => b.recipeDrops))
                )
                    drop.recipe = recipeCopies[drop.recipe];
                catalog.startingRecipes = catalog.startingRecipes.Select(r => recipeCopies[r]).ToArray();
                var recipe = catalog.recipes.First(r => r.resultItem == gear);
                recipe.resultAmount = 2;
                catalog.bosses[0].element = source.elements[1];
                catalog.Validate(settings);
                Check(true, "Equipment, slot, element, boss and batch recipe references validate");
                recipe.resultAmount = 0;
                Rejected(() => catalog.Validate(settings), "Zero crafting output rejected");
                recipe.resultAmount = 2;
                catalog.equipmentSlots = new[] { slot, slot };
                Rejected(() => catalog.Validate(settings), "Duplicate slot rejected");
                catalog.equipmentSlots = new[] { slot };
                catalog.equipmentSlots = Array.Empty<EquipmentSlotDefinition>();
                Rejected(() => catalog.Validate(settings), "Unregistered equipment slot rejected");
                catalog.equipmentSlots = new[] { slot };
                var unknown = scope.Own(ScriptableObject.CreateInstance<ElementDefinition>());
                unknown.id = "unregistered";
                gear.element = unknown;
                Rejected(() => catalog.Validate(settings), "Unregistered armor element rejected");
                gear.element = source.elements[0];
                catalog.bosses[0].element = unknown;
                Rejected(() => catalog.Validate(settings), "Unregistered boss element rejected");
                catalog.bosses[0].element = source.elements[1];
                var spell = scope.Own(
                    Object.Instantiate(
                        AssetDatabase.LoadAssetAtPath<AttackSpellDefinition>(
                            SignalHunter.Editor.SignalHunterSetup.Root + "/Editor/TestData/CraftSpell.asset"
                        )
                    )
                );
                var testSettings = scope.Own(Object.Instantiate(settings));
                testSettings.attackSpells = scope.Own(Object.Instantiate(settings.attackSpells));
                testSettings.attackSpells.spells = settings.attackSpells.spells.Concat(new[] { spell }).ToArray();
                var craft = scope.Own(ScriptableObject.CreateInstance<RecipeDefinition>());
                craft.id = "schema_spell_recipe";
                craft.resultSpell = spell;
                craft.ingredients = new[]
                {
                    new Ingredient { material = source.materials[0], amount = 2 },
                };
                catalog.recipes = catalog.recipes.Concat(new[] { craft }).ToArray();
                catalog.Validate(testSettings);
                Check(true, "Craft-only spell links to exactly one recipe");
                craft.resultAmount = 2;
                Rejected(() => catalog.Validate(testSettings), "Permanent spell cannot have batch output");
                craft.resultAmount = 1;
                Check(
                    !spell.Available(100, new string[0]) && spell.Available(1, new[] { spell.id }),
                    "New crafting schema preserves acquisition policy"
                );

                var inventory = new PlayerInventoryData();
                inventory.materials.Add(new OwnedQuantity { id = source.materials[0].id, quantity = 12 });
                inventory.items.Add(new OwnedQuantity { id = gear.id, quantity = 2 });
                inventory.equipped.Add(new EquipmentSelection { slotId = slot.id, itemId = gear.id });
                inventory.NormalizeAndValidate();
                Check(
                    catalog.InventoryReferenceErrors(inventory).Count == 0,
                    "Owned equipment resolves to compatible registered slot"
                );
                inventory.equipped[0].slotId = "missing";
                Check(catalog.InventoryReferenceErrors(inventory).Count == 1, "Unknown equipped slot diagnosed");
                inventory.equipped[0].slotId = slot.id;
                gear.equipmentSlot = null;
                Check(
                    catalog.InventoryReferenceErrors(inventory).Count == 1,
                    "Equipment without assigned slot cannot be resolved for use"
                );
                gear.equipmentSlot = slot;
                var invalid = JsonUtility.FromJson<PlayerInventoryData>(JsonUtility.ToJson(inventory));
                invalid.materials[0].quantity = -1;
                Rejected(invalid.NormalizeAndValidate, "Negative stock rejected");
                invalid.materials[0].quantity = 0;
                Rejected(invalid.NormalizeAndValidate, "Zero stock entry rejected");
                invalid.materials[0].quantity = 1;
                invalid.materials.Add(new OwnedQuantity { id = invalid.materials[0].id, quantity = 2 });
                Rejected(invalid.NormalizeAndValidate, "Duplicate material stack rejected");
                invalid.materials.RemoveAt(1);
                invalid.equipped.Add(new EquipmentSelection { slotId = slot.id, itemId = gear.id });
                Rejected(invalid.NormalizeAndValidate, "Duplicate equipped slot rejected");
                invalid.equipped.RemoveAt(1);
                invalid.items.Clear();
                Rejected(invalid.NormalizeAndValidate, "Unowned equipped item rejected");
                var empty = new PlayerInventoryData
                {
                    materials = null,
                    items = null,
                    equipped = null,
                };
                empty.NormalizeAndValidate();
                Check(
                    empty.items.Count == 0 && empty.equipped.Count == 0,
                    "Missing inventory lists normalize to empty"
                );

                string dir = Path.Combine("Temp", "ContentSchema", Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(dir);
                scope.Defer(() =>
                {
                    if (Directory.Exists(dir))
                        Directory.Delete(dir, true);
                });
                var store = new ProgressStore(dir, source.levelThresholds);
                store.Player.Data.inventory = inventory;
                store.Player.Data.knownRecipeIds.Add(craft.id);
                store.Player.Data.craftedSpellIds.Add(spell.id);
                store.Apply(new ProgressEvent("schema_save", ProgressEventKind.Experience, 123, 10000));
                Check(store.Retry(), "Inventory snapshot saved");
                var loaded = new ProgressStore(dir, source.levelThresholds);
                Check(
                    loaded.Player.Data.inventory.materials.Single().quantity == 12
                        && loaded.Player.Data.inventory.items.Single().quantity == 2
                        && loaded.Player.Data.inventory.equipped.Single().itemId == gear.id,
                    "Stock and equipped IDs survive disk roundtrip"
                );
                Check(
                    loaded.Player.Data.totalExperience == 123
                        && loaded.Player.Data.knownRecipeIds.Contains(craft.id)
                        && loaded.Player.Data.craftedSpellIds.Contains(spell.id),
                    "Recipe and spell ownership share progress snapshot"
                );
                using (var locked = new FileStream(store.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    loaded = new ProgressStore(dir, source.levelThresholds);
                    loaded.Apply(new ProgressEvent("pending_xp", ProgressEventKind.Experience, 5, 10001));
                    Check(!loaded.CanWrite && loaded.HasUnsaved, "Pending reward held while inventory save is locked");
                }
                Check(
                    loaded.Retry()
                        && loaded.Player.Data.totalExperience == 128
                        && loaded.Player.Data.inventory.items.Single().quantity == 2
                        && loaded.Player.Data.inventory.equipped.Single().itemId == gear.id,
                    "Recovery merges pending reward without losing saved inventory or equipment"
                );
                var saved = File.ReadAllText(store.Path);
                saved = saved.Replace(
                    "\"formatVersion\": " + PlayerProgressData.CurrentVersion,
                    "\"formatVersion\": 2"
                );
                File.WriteAllText(store.Path, saved);
                loaded = new ProgressStore(dir, source.levelThresholds);
                Check(
                    loaded.HasUnsaved
                        && loaded.Player.Data.formatVersion == PlayerProgressData.CurrentVersion
                        && loaded.Retry(),
                    "Older version schedules migration write"
                );
                foreach (int version in new[] { 1, 2 })
                {
                    File.WriteAllText(
                        store.Path,
                        "{\"formatVersion\":"
                            + version
                            + ",\"totalExperience\":87,\"grantedSources\":[\"old_reward\"],\"knownRecipeIds\":[\"old_recipe\"],\"craftedSpellIds\":[\"old_spell\"],\"bossStagesCleared\":1,\"bossCharges\":{\"current\":2,\"lastRefillUtc\":10000}}"
                    );
                    loaded = new ProgressStore(dir, source.levelThresholds);
                    Check(
                        loaded.Player.Data.inventory.items.Count == 0
                            && loaded.Player.Data.inventory.equipped.Count == 0
                            && loaded.Player.Data.totalExperience == 87
                            && loaded.Player.Data.grantedSources.Contains("old_reward")
                            && loaded.Player.Data.bossStagesCleared == 1
                            && loaded.Player.Data.bossCharges.current == 2,
                        "Legacy v" + version + " initializes empty inventory without losing progress"
                    );
                    Check(
                        loaded.Player.Data.knownRecipeIds.Contains("old_recipe")
                            && loaded.Player.Data.craftedSpellIds.Contains("old_spell")
                            && loaded.Retry(),
                        "Legacy ownership preserved and migration persisted"
                    );
                }
                loaded.Player.Data.inventory.items.Add(
                    new OwnedQuantity { id = "temporarily_removed_content", quantity = 3 }
                );
                loaded.Apply(new ProgressEvent("unknown_content_save", ProgressEventKind.Experience, 0, 10001));
                Check(loaded.Retry(), "Unknown content snapshot saved");
                Check(
                    new ProgressStore(dir, source.levelThresholds).Player.Data.inventory.items.Single().quantity == 3,
                    "Removed content IDs retained instead of silently deleting stock"
                );

                var profile = scope.Own(Object.Instantiate(settings.testBoss.combatProfile));
                profile.attacks = JsonUtility
                    .FromJson<AttackContainer>(JsonUtility.ToJson(new AttackContainer { attacks = profile.attacks }))
                    .attacks;
                for (int i = 0; i < profile.attacks.Length; i++)
                    profile.attacks[i].id = "schema_attack_" + i;
                profile.attackPresentations = new[]
                {
                    new MonsterAttackPresentation { attackId = profile.attacks[0].id, animationTrigger = "Attack" },
                };
                Check(!profile.ValidationErrors().Any(), "Per-pattern presentation accepts a registered stable ID");
                Check(
                    profile.BuildRules(settings.playerBattle).attacks[0].id == profile.attacks[0].id,
                    "Attack ID survives combat snapshot"
                );
                profile.attackPresentations[0].attackId = "missing";
                Check(profile.ValidationErrors().Any(), "Unknown presentation attack ID rejected");
                profile.attackPresentations[0].attackId = profile.attacks[0].id;
                profile.attackPresentations = new[] { profile.attackPresentations[0], profile.attackPresentations[0] };
                Check(profile.ValidationErrors().Any(), "Duplicate attack presentation rejected");
                Check(
                    source.equipmentSlots.Length == originalSlotCount
                        && source.bosses.Select(b => b.element).SequenceEqual(originalBossElements)
                        && oldGear.equipmentSlot == originalGearSlot,
                    "Tests leave product content untouched"
                );
                // A sentence left empty in the game's text is a blank on its screen.
                foreach (string guid in AssetDatabase.FindAssets("t:SignalText"))
                {
                    var words = AssetDatabase.LoadAssetAtPath<SignalText>(AssetDatabase.GUIDToAssetPath(guid));
                    var walk = new SerializedObject(words).GetIterator();
                    while (walk.NextVisible(true))
                        if (walk.propertyType == SerializedPropertyType.String && walk.propertyPath != "m_Script")
                            Check(
                                !string.IsNullOrEmpty(walk.stringValue),
                                $"{words.name} has the text {walk.propertyPath}"
                            );
                    foreach (FloorMaterial floor in Enum.GetValues(typeof(FloorMaterial)))
                        Check(!string.IsNullOrEmpty(words.floors.Name(floor)), $"{words.name} names the floor {floor}");
                }
                return new { passed = checks };
            }
        );

    [Serializable]
    sealed class AttackContainer
    {
        public MonsterAttackRule[] attacks;
    }
}
