using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Core;
using ArHunt.Editor;
using SignalHunter;
using UnityEngine;
using Object = UnityEngine.Object;

public static class VerifySignalCrafting
{
    const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    static readonly int[] Levels = { 0, 100, 250 };

    static CraftRecipe Recipe(
        string id = "vest",
        string item = "vest",
        string spell = null,
        int amount = 2,
        int gold = 25
    ) =>
        new CraftRecipe(
            id,
            item,
            spell,
            amount,
            gold,
            new[] { new CraftRecipe.Material("fur", 3), new CraftRecipe.Material("claw", 1) }
        );

    static PlayerProgressData Seed() =>
        new PlayerProgressData
        {
            gold = 150,
            knownRecipeIds = { "vest", "spell" },
            inventory = new PlayerInventoryData
            {
                materials =
                {
                    new OwnedQuantity { id = "fur", quantity = 12 },
                    new OwnedQuantity { id = "claw", quantity = 4 },
                },
            },
        };

    static void Write(string dir, PlayerProgressData data)
    {
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "progress.json"), JsonUtility.ToJson(data));
    }

    static int Count(PlayerProgressData data, string id) => data.inventory.items.Find(i => i.id == id)?.quantity ?? 0;

    public static object Core() =>
        VerificationScope.Run(
            () => new VerificationScope(),
            scope =>
            {
                int checks = 0;
                void Check(bool condition, string label)
                {
                    if (!condition)
                        throw new Exception(label);
                    checks++;
                }
                void Rejected(Action action, string label)
                {
                    bool failed = false;
                    try
                    {
                        action();
                    }
                    catch (ArgumentException)
                    {
                        failed = true;
                    }
                    Check(failed, label);
                }
                string dir = Path.GetFullPath(Path.Combine("Temp", "CraftCore", Guid.NewGuid().ToString("N")));
                scope.Defer(() =>
                {
                    if (Directory.Exists(dir))
                        Directory.Delete(dir, true);
                });
                Write(dir, Seed());
                var store = new ProgressStore(dir, Levels);
                var recipe = Recipe();
                Check(store.CraftAvailability(recipe) == CraftStatus.Ready, "Seed can craft");
                Check(
                    store.TryCraft(Recipe("unknown"), "unknown") == CraftStatus.RecipeNotOwned,
                    "Recipe ownership required"
                );
                Check(
                    store.TryCraft(Recipe(gold: 151), "poor") == CraftStatus.InsufficientGold,
                    "Insufficient gold blocked"
                );
                var missing = new CraftRecipe(
                    "vest",
                    "vest",
                    null,
                    1,
                    0,
                    new[] { new CraftRecipe.Material("missing", 1) }
                );
                Check(
                    store.TryCraft(missing, "missing") == CraftStatus.InsufficientMaterials,
                    "Missing material blocked"
                );
                Check(
                    store.Player.Data.gold == 150
                        && store.Player.Data.inventory.materials[0].quantity == 12
                        && Count(store.Player.Data, "vest") == 0,
                    "Rejections preserve complete inventory"
                );
                string before = File.ReadAllText(store.Path);
                using (var locked = new FileStream(store.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    Check(store.TryCraft(recipe, "one") == CraftStatus.SaveFailed, "Write failure reported");
                    Check(
                        store.Player.Data.gold == 150 && Count(store.Player.Data, "vest") == 0 && !store.HasUnsaved,
                        "Failed craft is neither charged nor queued"
                    );
                }
                Check(store.Retry() && File.ReadAllText(store.Path) == before, "Automatic retry never silently crafts");
                Check(store.TryCraft(recipe, "one") == CraftStatus.Completed, "Explicit retry commits one craft");
                Check(
                    store.Player.Data.gold == 125
                        && Count(store.Player.Data, "vest") == 2
                        && store.Player.Data.inventory.materials[0].quantity == 9,
                    "Cost and data-driven output applied together"
                );
                var loaded = new ProgressStore(dir, Levels);
                Check(
                    loaded.Player.Data.gold == 125 && Count(loaded.Player.Data, "vest") == 2,
                    "Craft persisted before success"
                );
                Check(
                    loaded.TryCraft(recipe, "one") == CraftStatus.Duplicate && loaded.Player.Data.gold == 125,
                    "Repeated operation remains idempotent after reload"
                );
                Check(
                    loaded.TryCraft(recipe, "two") == CraftStatus.Completed && Count(loaded.Player.Data, "vest") == 4,
                    "New operation stacks another batch"
                );
                var spell = Recipe("spell", null, "meteor", 1, 0);
                Check(
                    loaded.TryCraft(spell, "spell-one") == CraftStatus.Completed
                        && loaded.Player.Data.craftedSpellIds.Contains("meteor"),
                    "Craft permanently learns spell"
                );
                string spellState = JsonUtility.ToJson(loaded.Player.Data);
                Check(
                    loaded.TryCraft(spell, "spell-two") == CraftStatus.AlreadyLearned
                        && JsonUtility.ToJson(loaded.Player.Data) == spellState,
                    "Different request cannot recraft permanent spell"
                );
                Check(
                    loaded.TryCraft(recipe, "last") == CraftStatus.Completed
                        && loaded.Player.Data.inventory.materials.Count == 0,
                    "Exhausted material stacks removed"
                );
                Check(
                    loaded.Player.Data.knownRecipeIds.Contains("vest") && loaded.Player.Data.gold == 75,
                    "Recipe retained and zero-gold spell respected"
                );
                Check(
                    loaded.TryCraft(recipe, "empty") == CraftStatus.InsufficientMaterials,
                    "Further craft cannot overdraw"
                );
                var full = Seed();
                full.inventory.items.Add(new OwnedQuantity { id = "vest", quantity = int.MaxValue });
                Write(dir, full);
                loaded = new ProgressStore(dir, Levels);
                Check(
                    loaded.TryCraft(recipe, "overflow") == CraftStatus.InventoryFull && loaded.Player.Data.gold == 150,
                    "Output overflow cannot consume cost"
                );
                Write(dir, Seed());
                loaded = new ProgressStore(dir, Levels);
                using (var locked = new FileStream(loaded.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    loaded.Apply(new ProgressEvent("battle:pending", ProgressEventKind.Experience, 5, 10000, gold: 10));
                    Check(
                        loaded.HasUnsaved && loaded.TryCraft(recipe, "pending") == CraftStatus.StorageUnavailable,
                        "Unsaved rewards block spending"
                    );
                }
                Check(
                    loaded.Retry()
                        && loaded.TryCraft(recipe, "pending") == CraftStatus.Completed
                        && loaded.Player.Data.gold == 135,
                    "Reward recovery precedes cost transaction"
                );
                ProgressStore recovering;
                using (var locked = new FileStream(loaded.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    recovering = new ProgressStore(dir, Levels);
                    Check(
                        recovering.TryCraft(recipe, "locked") == CraftStatus.StorageUnavailable,
                        "Unknown disk balance cannot be spent"
                    );
                }
                Check(
                    recovering.Retry()
                        && recovering.TryCraft(recipe, "locked") == CraftStatus.Completed
                        && recovering.Player.Data.gold == 110,
                    "Read recovery restores craft ability"
                );
                Rejected(() => Recipe(gold: -1), "Negative cost rejected");
                Rejected(() => Recipe(amount: 0), "Zero output rejected");
                Rejected(() => Recipe("spell", null, "meteor", 2), "Multiple permanent spell outputs rejected");
                Rejected(
                    () =>
                        new CraftRecipe(
                            "r",
                            "item",
                            null,
                            1,
                            0,
                            new[] { new CraftRecipe.Material("fur", 1), new CraftRecipe.Material("fur", 1) }
                        ),
                    "Duplicate ingredients rejected"
                );
                Rejected(() => recovering.TryCraft(recipe, " "), "Request identity required");
                return new { passed = checks };
            }
        );

    public static Task<object> Runtime() =>
        VerificationScope.RunAsync(async scope =>
        {
            int checks = 0;
            void Check(bool condition, string label)
            {
                if (!condition)
                    throw new Exception(label);
                checks++;
            }
            var app = scope.App;
            var front = app.GetComponent<SignalHunterApp>();
            if (!front)
                throw new Exception("Signal Hunter scene required");
            var previous = front.Progress;
            var originalCatalog = front.catalog;
            var originalSpells = app.settings.attackSpells;
            var progressProperty = typeof(SignalHunterApp).GetProperty("Progress");
            string dir = Path.GetFullPath(Path.Combine("Temp", "CraftRuntime", Guid.NewGuid().ToString("N")));
            scope.Defer(() =>
            {
                if (Directory.Exists(dir))
                    Directory.Delete(dir, true);
            });
            var catalog = scope.Own(Object.Instantiate(originalCatalog));
            var equipment = scope.Own(
                Object.Instantiate(catalog.recipes.First(r => r.resultItem && r.resultItem.kind == ItemKind.Equipment))
            );
            equipment.goldCost = 25;
            equipment.resultAmount = 2;
            var consumable = scope.Own(Object.Instantiate(equipment));
            consumable.id = "test_consumable_recipe";
            consumable.resultItem = catalog.items.First(i => i.kind == ItemKind.Consumable);
            consumable.resultAmount = 3;
            var spell = scope.Own(Object.Instantiate(originalSpells.spells[0]));
            spell.id = "test_crafted_spell";
            spell.displayName = "제작 검증 마법";
            spell.acquisitionMode = SpellAcquisition.RecipeCraft;
            spell.sequence = new[] { HandSign.Rock, HandSign.Scissors, HandSign.Rock, HandSign.Scissors };
            var spellRecipe = scope.Own(Object.Instantiate(equipment));
            spellRecipe.id = "test_spell_recipe";
            spellRecipe.resultItem = null;
            spellRecipe.resultSpell = spell;
            spellRecipe.resultAmount = 1;
            var spells = scope.Own(Object.Instantiate(originalSpells));
            spells.spells = originalSpells.spells.Concat(new[] { spell }).ToArray();
            // The shipped crafted spells keep their recipes: a craft-only spell without one does not validate.
            catalog.recipes = new[] { equipment, consumable, spellRecipe }
                .Concat(originalCatalog.recipes.Where(r => r.resultSpell))
                .ToArray();
            catalog.startingRecipes = Array.Empty<RecipeDefinition>();
            // Shipped drop tables reference the original equipment recipe; point them at this test's copy.
            var originalEquipmentRecipe = originalCatalog.recipes.First(r =>
                r.resultItem && r.resultItem.kind == ItemKind.Equipment
            );
            foreach (
                var drop in catalog
                    .monsters.SelectMany(m => m.recipeDrops)
                    .Concat(catalog.bosses.SelectMany(b => b.recipeDrops))
            )
                if (drop.recipe == originalEquipmentRecipe)
                    drop.recipe = equipment;
            // The other shipped recipes are not in this test's catalog: their drops go with them.
            foreach (var entry in catalog.monsters)
                entry.recipeDrops = entry.recipeDrops.Where(d => catalog.recipes.Contains(d.recipe)).ToArray();
            foreach (var stage in catalog.bosses)
                stage.recipeDrops = stage.recipeDrops.Where(d => catalog.recipes.Contains(d.recipe)).ToArray();
            scope.Defer(() =>
            {
                front.VerificationMode = true;
                if (app.Boss.Active)
                    app.Boss.Exit();
                front.catalog = originalCatalog;
                progressProperty.SetValue(front, previous);
                app.settings.attackSpells = originalSpells;
            });
            var seed = new PlayerProgressData { gold = 200 };
            seed.knownRecipeIds.AddRange(catalog.recipes.Select(r => r.id));
            foreach (var ingredient in equipment.ingredients)
                seed.inventory.materials.Add(
                    new OwnedQuantity { id = ingredient.material.id, quantity = ingredient.amount * 6 }
                );
            Write(dir, seed);
            var store = new ProgressStore(dir, catalog.levelThresholds);
            progressProperty.SetValue(front, store);
            front.catalog = catalog;
            app.settings.attackSpells = spells;
            front.VerificationMode = false;
            var validationSettings = scope.Own(Object.Instantiate(app.settings));
            validationSettings.huntTarget = catalog
                .monsters.First(m => m.monster.id == app.settings.huntTarget.id)
                .monster;
            catalog.Validate(validationSettings);
            app.hud.PhonePreview = true;
            await Task.Delay(150);
            front.Navigate(SignalHunterApp.Page.Crafting);
            typeof(SignalHunterApp).GetField("tab", Private).SetValue(front, 1);
            typeof(SignalHunterApp).GetField("selectedRecipe", Private).SetValue(front, equipment);
            Check(
                front.CraftAvailability(equipment.id) == CraftStatus.Ready && !app.SpellAvailable(spell),
                "Workbench ready, uncrafted spell locked"
            );
            await VerificationScope.Capture("Temp/SignalCrafting/before.png");
            Check(
                front.Craft(equipment.id, "gear") == CraftStatus.Completed
                    && store.Player.Data.gold == 175
                    && Count(store.Player.Data, equipment.resultItem.id) == 2,
                "App craft grants equipment batch and charges data cost"
            );
            Check(
                front.Craft(equipment.id, "gear") == CraftStatus.Duplicate && store.Player.Data.gold == 175,
                "App duplicate request cannot spend again"
            );
            Check(
                front.Craft(consumable.id, "item") == CraftStatus.Completed
                    && Count(store.Player.Data, consumable.resultItem.id) == 3,
                "Consumable output uses same transaction"
            );
            Check(
                front.Craft(spellRecipe.id, "spell") == CraftStatus.Completed && app.SpellAvailable(spell),
                "Craft unlocks live spell filter immediately"
            );
            Check(
                front.Craft(spellRecipe.id, "spell_again") == CraftStatus.AlreadyLearned
                    && store.Player.Data.gold == 125,
                "Learned spell cannot charge twice"
            );
            var saved = new ProgressStore(dir, catalog.levelThresholds);
            Check(
                saved.Player.Data.gold == 125
                    && saved.Player.Data.craftedSpellIds.Contains(spell.id)
                    && Count(saved.Player.Data, equipment.resultItem.id) == 2,
                "Results survive store reload"
            );
            progressProperty.SetValue(front, saved);
            store = saved;
            Check(app.SpellAvailable(spell), "Reloaded ownership still unlocks spell");
            front.Navigate(SignalHunterApp.Page.Inventory);
            typeof(SignalHunterApp).GetField("tab", Private).SetValue(front, 2);
            await VerificationScope.Capture("Temp/SignalCrafting/inventory.png");
            Check(
                front.Craft(equipment.id, "off_page") == CraftStatus.WorkbenchUnavailable,
                "Craft cannot run outside workbench"
            );
            front.Navigate(SignalHunterApp.Page.Crafting);
            typeof(SignalHunterApp).GetField("tab", Private).SetValue(front, 1);
            typeof(SignalHunterApp).GetField("selectedRecipe", Private).SetValue(front, equipment);
            using (var locked = new FileStream(store.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Check(
                    front.Craft(equipment.id, "retry") == CraftStatus.SaveFailed && store.Player.Data.gold == 125,
                    "App save failure keeps balance"
                );
                await VerificationScope.Capture("Temp/SignalCrafting/save-failed.png");
            }
            Check(
                front.Craft(equipment.id, "retry") == CraftStatus.Completed && store.Player.Data.gold == 100,
                "Explicit UI retry applies once"
            );
            await VerificationScope.Capture("Temp/SignalCrafting/completed.png");
            Check(front.BeginStage(1), "Boss entry after craft succeeds");
            foreach (var sign in spell.sequence)
                app.Boss.Battle.Add(sign);
            Check(
                app.Boss.Battle.CanAttack && app.Boss.Battle.Spell.Id == spell.id,
                "Actual battle resolves newly crafted combo"
            );
            Check(
                front.Craft(equipment.id, "during_battle") == CraftStatus.WorkbenchUnavailable,
                "Active battle cannot craft"
            );
            front.VerificationMode = true;
            app.Boss.Exit();
            return new { passed = checks };
        });
}
