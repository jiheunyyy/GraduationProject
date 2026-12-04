using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Core;
using ArHunt.Editor;
using SignalHunter;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Owned consumables as the hunt inventory, starting recipes, stage attack patterns and attack presentations.</summary>
public static class VerifySignalItems
{
    const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

    public static object Core()
    {
        int checks = 0;
        void Check(bool ok, string label)
        {
            if (!ok)
                throw new Exception(label);
            checks++;
        }
        int[] levels = { 0, 100, 250 };
        var data = new PlayerProgressData();
        data.inventory.items.Add(new OwnedQuantity { id = "freeze", quantity = 2 });
        var player = new PlayerProgress(data, levels);
        Check(
            player.Apply(new ProgressEvent("use:1", ProgressEventKind.ItemUse, 0, 10000, "freeze")).Changed
                && data.inventory.items[0].quantity == 1,
            "Using an item spends one"
        );
        Check(
            !player.Apply(new ProgressEvent("use:1", ProgressEventKind.ItemUse, 0, 10000, "freeze")).Changed
                && data.inventory.items[0].quantity == 1,
            "Same use ID spends once"
        );
        Check(
            player.Apply(new ProgressEvent("use:2", ProgressEventKind.ItemUse, 0, 10001, "freeze")).Changed
                && data.inventory.items.Count == 0,
            "Last unit removes the stack"
        );
        Check(
            !player.Apply(new ProgressEvent("use:3", ProgressEventKind.ItemUse, 0, 10002, "freeze")).Changed
                && !player.Granted("use:3"),
            "Unowned item cannot be spent"
        );
        Check(
            player.Apply(new ProgressEvent("use:4", ProgressEventKind.ItemUse, 0, 10003, "freeze"), true).Changed
                && player.Granted("use:4")
                && data.inventory.items.Count == 0,
            "Replayed use of a missing item is recorded without going negative"
        );
        bool rejected = false;
        try
        {
            player.Apply(new ProgressEvent("use:5", ProgressEventKind.ItemUse, 0, 10004));
        }
        catch (ArgumentException)
        {
            rejected = true;
        }
        Check(rejected, "Item use requires an item ID");
        // Carrying: up to four owned consumables go along on a hunt, in the order they were chosen.
        var bag = new PlayerInventoryData();
        foreach (string id in new[] { "a", "b", "c", "d", "e" })
            bag.items.Add(new OwnedQuantity { id = id, quantity = 1 });
        Check(
            Equipment.Carry(bag, "missing", true) == EquipStatus.NotOwned
                && Equipment.Carry(bag, " ", true) == EquipStatus.InvalidItem,
            "Only an owned item can be carried"
        );
        Check(
            Equipment.Carry(bag, "a", true) == EquipStatus.Completed
                && Equipment.Carry(bag, "a", true) == EquipStatus.NoChange,
            "An item is carried once"
        );
        Check(
            Equipment.Carry(bag, "b", true) == EquipStatus.Completed
                && Equipment.Carry(bag, "c", true) == EquipStatus.Completed
                && Equipment.Carry(bag, "d", true) == EquipStatus.Completed,
            "Four items are carried"
        );
        Check(
            Equipment.Carry(bag, "e", true) == EquipStatus.Full
                && bag.carried.Count == PlayerInventoryData.CarriedLimit,
            "A fifth item is refused"
        );
        Check(string.Join(",", bag.CarriedInStock()) == "a,b,c,d", "Carried items keep the order they were chosen in");
        bag.items.RemoveAll(i => i.id == "b");
        Check(string.Join(",", bag.CarriedInStock()) == "a,c,d", "An item that ran out is not taken along");
        Check(
            Equipment.Carry(bag, "e", true) == EquipStatus.Completed && string.Join(",", bag.carried) == "a,c,d,e",
            "An item that ran out makes room for another"
        );
        Check(
            Equipment.Carry(bag, "a", false) == EquipStatus.Completed
                && Equipment.Carry(bag, "a", false) == EquipStatus.NoChange
                && !bag.carried.Contains("a"),
            "An item is left at home again"
        );
        bag.carried.Add("c");
        bool duplicate = false;
        try
        {
            bag.NormalizeAndValidate();
        }
        catch (ArgumentException)
        {
            duplicate = true;
        }
        Check(duplicate, "A save that carries one item twice is rejected");
        string dir = Path.GetFullPath(Path.Combine("Temp", "ItemCore", Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(dir);
        try
        {
            var seed = new PlayerProgressData();
            seed.inventory.items.Add(new OwnedQuantity { id = "freeze", quantity = 3 });
            File.WriteAllText(Path.Combine(dir, "progress.json"), JsonUtility.ToJson(seed));
            var store = new ProgressStore(dir, levels);
            using (var locked = new FileStream(store.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                store.Apply(new ProgressEvent("use:a", ProgressEventKind.ItemUse, 0, 10000, "freeze"));
                Check(
                    store.HasUnsaved && store.Player.Data.inventory.items[0].quantity == 2,
                    "Failed save keeps the spend pending in memory"
                );
            }
            Check(
                store.Retry() && new ProgressStore(dir, levels).Player.Data.inventory.items[0].quantity == 2,
                "Pending spend is written once after recovery"
            );
        }
        finally
        {
            Directory.Delete(dir, true);
        }
        var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(SignalHunter.Editor.SignalHunterSetup.SettingsPath);
        var catalog = AssetDatabase.LoadAssetAtPath<SignalHunterCatalog>(
            SignalHunter.Editor.SignalHunterContentSetup.Path + "/Catalog.asset"
        );
        catalog.Validate(settings);
        var consumables = catalog.items.Where(i => i.kind == ItemKind.Consumable).ToArray();
        // A new account can craft the two plain effects (freeze, reveal) from the start; the lure, which decides where
        // the monster goes, is learnt from a drop. One item for each effect: no two do the same thing.
        bool Starts(HuntItemEffect effect) =>
            catalog.startingRecipes.Any(r =>
                r.resultItem && r.resultItem.consumable && r.resultItem.consumable.effect == effect
            );
        Check(
            consumables.Length > 0
                && consumables.All(i => i.consumable)
                && Starts(HuntItemEffect.Freeze)
                && Starts(HuntItemEffect.Reveal)
                && !Starts(HuntItemEffect.Lure),
            "Freeze and reveal have a starting recipe, the lure has none"
        );
        Check(
            consumables.Select(i => i.consumable.effect).Distinct().Count() == consumables.Length
                && consumables.Any(i => i.consumable.effect == HuntItemEffect.Lure),
            "Each consumable has an effect of its own, the lure among them"
        );
        Check(
            !catalog.items.Any(i => i.id == "freeze_long" || i.id == "reveal_long")
                && !catalog.recipes.Any(r => !r.resultItem && !r.resultSpell),
            "The retired items and their recipes are gone"
        );
        Check(
            consumables.All(i =>
                catalog.startingRecipes.Any(r => r.resultItem == i)
                || catalog.monsters.Any(m => m.recipeDrops.Any(d => d.recipe.resultItem == i))
            ),
            "Every other consumable's recipe drops from a normal monster"
        );
        Check(
            catalog.startingRecipes.All(r =>
                r.ingredients.All(i => catalog.monsters.Any(m => m.drops.Any(d => d.material == i.material)))
            ),
            "Starting recipe materials drop from normal monsters"
        );
        var copy = Object.Instantiate(catalog);
        try
        {
            copy.startingRecipes = new[] { copy.startingRecipes[0], copy.startingRecipes[0] };
            rejected = false;
            try
            {
                copy.Validate(settings);
            }
            catch (InvalidOperationException)
            {
                rejected = true;
            }
            Check(rejected, "Duplicate starting recipe rejected");
            var stray = ScriptableObject.CreateInstance<RecipeDefinition>();
            try
            {
                copy.startingRecipes = new[] { stray };
                rejected = false;
                try
                {
                    copy.Validate(settings);
                }
                catch (InvalidOperationException)
                {
                    rejected = true;
                }
                Check(rejected, "Unregistered starting recipe rejected");
            }
            finally
            {
                Object.DestroyImmediate(stray);
            }
        }
        finally
        {
            Object.DestroyImmediate(copy);
        }
        var first = catalog.bosses[0].boss.combatProfile.attacks;
        var second = catalog.bosses[1].boss.combatProfile.attacks;
        Check(
            second.Length >= 2
                && second.All(a => !string.IsNullOrWhiteSpace(a.id))
                && second.Select(a => a.id).Distinct().Count() == second.Length,
            "Stage 2 has several identified attack patterns"
        );
        Check(second.Any(a => a.damage > first.Max(f => f.damage)), "Stage 2 hits harder than stage 1");
        Check(!catalog.bosses[1].boss.combatProfile.ValidationErrors().Any(), "Stage 2 combat profile validates");
        return new { passed = checks };
    }

    public static Task<object> Runtime() =>
        VerificationScope.RunAsync(async scope =>
        {
            int checks = 0;
            var app = scope.App;
            var front = app.GetComponent<SignalHunterApp>();
            if (!front)
                throw new Exception("Signal Hunter required");
            void Check(bool ok, string label)
            {
                if (!ok)
                    throw new Exception(
                        label
                            + $" | canWrite={front.Progress.CanWrite} unsaved={front.Progress.HasUnsaved} error={front.Progress.LastError}"
                    );
                checks++;
            }
            var previous = front.Progress;
            var oldCatalog = front.catalog;
            var property = typeof(SignalHunterApp).GetProperty("Progress");
            string dir = Path.GetFullPath(Path.Combine("Temp", "ItemRuntime", Guid.NewGuid().ToString("N")));
            Directory.CreateDirectory(dir);
            scope.Defer(() =>
            {
                if (Directory.Exists(dir))
                    Directory.Delete(dir, true);
            });
            var catalog = scope.Own(Object.Instantiate(oldCatalog));
            var consumable = catalog.items.First(i =>
                i.kind == ItemKind.Consumable && i.consumable && i.consumable.effect == HuntItemEffect.Freeze
            );
            var gear = catalog.items.First(i => i.kind == ItemKind.Equipment);
            var starter = catalog.startingRecipes.First(r => r.resultItem == consumable);
            var boss = scope.CopyMonster(catalog.bosses[0].boss);
            catalog.bosses[0].boss = boss;
            var effect = new GameObject("Test attack effect");
            scope.Defer(() =>
            {
                if (effect)
                    Object.Destroy(effect);
            });
            boss.combatProfile.attacks = new[]
            {
                new MonsterAttackRule
                {
                    id = "tell",
                    name = "검증 공격",
                    damage = 5,
                    tellSeconds = 3,
                    resultSeconds = .5f,
                },
            };
            boss.combatProfile.attackPresentations = new[]
            {
                new MonsterAttackPresentation
                {
                    attackId = "tell",
                    effectPrefab = effect,
                    animationTrigger = "Missing",
                },
            };
            scope.Defer(() =>
            {
                front.VerificationMode = true;
                if (app.Boss.Active)
                    app.Boss.Exit();
                front.catalog = oldCatalog;
                property.SetValue(front, previous);
            });
            var seed = new PlayerProgressData { gold = 10 };
            const string retired = "freeze_long";
            seed.inventory.items.Add(new OwnedQuantity { id = retired, quantity = 1 });
            seed.inventory.carried.Add(retired);
            seed.inventory.items.Add(new OwnedQuantity { id = consumable.id, quantity = 2 });
            seed.inventory.items.Add(new OwnedQuantity { id = gear.id, quantity = 1 });
            foreach (var ingredient in starter.ingredients)
                seed.inventory.materials.Add(
                    new OwnedQuantity { id = ingredient.material.id, quantity = ingredient.amount }
                );
            File.WriteAllText(Path.Combine(dir, "progress.json"), JsonUtility.ToJson(seed));
            string seeded = File.ReadAllText(Path.Combine(dir, "progress.json"));
            var store = new ProgressStore(dir, catalog.levelThresholds, catalog.baseHealth, catalog.healthPerLevel);
            front.catalog = catalog;
            property.SetValue(front, store);
            front.VerificationMode = false;
            app.hud.PhonePreview = true;
            app.Boss.SendMessage("OnApplicationFocus", true);
            app.Boss.SendMessage("OnApplicationPause", false);
            await Task.Delay(150);
            Check(
                catalog.startingRecipes.All(r => store.Player.Data.knownRecipeIds.Contains(r.id))
                    && File.ReadAllText(store.Path) == seeded
                    && !store.HasUnsaved,
                "Starting recipes are known without a save write"
            );
            // The loadout (what is worn and taken along) does the cleaning; it is the app's own object.
            object loadout = typeof(SignalHunterApp).GetField("loadout", Private).GetValue(front);
            var cleanup = loadout.GetType().GetMethod("LeaveRetiredItems");
            double now = Time.realtimeSinceStartupAsDouble;
            using (var locked = new FileStream(store.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                cleanup.Invoke(loadout, new object[] { now });
            Check(store.Player.Data.inventory.carried.Contains(retired), "Failed save preserves the carried item");
            cleanup.Invoke(loadout, new object[] { now + 4 });
            Check(
                !store.Player.Data.inventory.carried.Contains(retired) && Owned(store, retired) == 1,
                "Retry frees the retired slot and preserves its stock"
            );
            front.Navigate(SignalHunterApp.Page.Crafting);
            Check(
                front.Craft(starter.id, "starter") == CraftStatus.Completed && Owned(store, consumable.id) == 3,
                "A starting recipe crafts a consumable from owned materials"
            );
            Check(
                new ProgressStore(dir, catalog.levelThresholds).Player.Data.knownRecipeIds.Contains(starter.id),
                "Starting recipe is persisted with the next ordinary save"
            );
            Check(front.HuntSupplies().Items.Count == 0, "An owned consumable that was not chosen stays at home");
            front.Navigate(SignalHunterApp.Page.Inventory);
            Check(front.Carry(gear.id, true) == EquipStatus.InvalidItem, "Equipment is not carried as a hunt item");
            Check(
                front.Carry(consumable.id, true) == EquipStatus.Completed
                    && new ProgressStore(dir, catalog.levelThresholds).Player.Data.inventory.carried.Contains(
                        consumable.id
                    ),
                "A chosen consumable is carried, and the choice is on disk"
            );
            front.Navigate(SignalHunterApp.Page.Home);
            app.BeginScanning();
            app.Restart();
            Check(app.StartRound(), "Hunt starts");
            Play(app);
            var inventory = app.Round.Inventory;
            Check(
                inventory.Items.Count == 1
                    && inventory.Items[0].Id == consumable.id
                    && inventory.Count(consumable.id) == 3,
                "Hunt inventory lists the carried consumables at their owned quantity"
            );
            app.Tools.SetMode(ToolMode.Inventory, true);
            Check(
                app.Tools.UseItem(consumable.id) && app.Simulation.FreezeRemaining > 0,
                "Item takes effect in the hunt"
            );
            Check(
                Owned(store, consumable.id) == 2 && inventory.Count(consumable.id) == 2 && !store.HasUnsaved,
                "Use spends one owned item immediately and saves it"
            );
            Check(
                new ProgressStore(dir, catalog.levelThresholds)
                    .Player.Data.inventory.items.Find(i => i.id == consumable.id)
                    .quantity == 2,
                "Spent item is on disk"
            );
            app.Tools.SetMode(ToolMode.Inventory, true);
            Check(
                !app.Tools.UseItem(consumable.id) && Owned(store, consumable.id) == 2,
                "A refused use (effect still running) spends nothing"
            );
            typeof(HuntRound).GetMethod("Finish", Private).Invoke(app.Round, new object[] { false });
            await Task.Delay(150);
            Check(Owned(store, consumable.id) == 2, "A failed hunt does not return the item");
            app.Restart();
            Check(
                app.StartRound() && app.Round.Inventory.Count(consumable.id) == 2,
                "Next hunt starts with the remaining stock"
            );
            Play(app);
            app.Tools.SetMode(ToolMode.Inventory, true);
            Check(app.Tools.UseItem(consumable.id), "Second use");
            typeof(HuntRound).GetMethod("Finish", Private).Invoke(app.Round, new object[] { false });
            await Task.Delay(150);
            app.Restart();
            Check(app.StartRound(), "Third hunt");
            Play(app);
            app.Tools.SetMode(ToolMode.Inventory, true);
            Check(app.Tools.UseItem(consumable.id) && Owned(store, consumable.id) == 0, "Last unit used");
            typeof(HuntRound).GetMethod("Finish", Private).Invoke(app.Round, new object[] { false });
            await Task.Delay(150);
            app.Restart();
            Check(
                app.StartRound() && app.Round.Inventory.Items.Count == 0,
                "With no consumable left the hunt inventory is empty (equipment and materials never listed)"
            );
            typeof(HuntRound).GetMethod("Finish", Private).Invoke(app.Round, new object[] { false });
            await Task.Delay(150);
            app.ReturnToOpening();
            await Task.Delay(100);
            front.VerificationMode = true;
            app.BeginScanning();
            app.Restart();
            Check(
                app.Round.Inventory.Items.Count == app.settings.itemLoadout.supplies.Length,
                "Verification mode keeps the fixed loadout for legacy tests"
            );
            app.ReturnToOpening();
            front.VerificationMode = false;
            await Task.Delay(100);
            Check(front.BeginStage(1), "Boss entry");
            var battle = app.Boss.Battle;
            battle.Add(HandSign.Rock);
            battle.Attack(BossPart.Miss);
            battle.Tick(10, DodgeDirection.Centre);
            Check(
                battle.Phase == BattlePhase.BossTell && battle.CurrentAttack.id == "tell",
                "Boss tells the identified attack"
            );
            await Until(() => app.Boss.LastAttackPresentationId == "tell");
            Check(
                app.Boss.AttackEffect
                    && app.Boss.AttackEffect != effect
                    && app.Boss.AttackEffect.transform.IsChildOf(app.Boss.BattleRoot),
                "Attack presentation spawns its effect under the battle root; an undeclared trigger is skipped"
            );
            var spawned = app.Boss.AttackEffect;
            battle.Tick(10, battle.BossDirection == DodgeDirection.Left ? DodgeDirection.Right : DodgeDirection.Left);
            battle.Tick(10, DodgeDirection.Centre);
            Check(battle.Phase == BattlePhase.PlayerTurn, "Attack resolved");
            await Until(() => !app.Boss.AttackEffect);
            await Task.Delay(50);
            Check(!spawned, "Effect is removed when the attack is over");
            boss.combatProfile.attackPresentations = Array.Empty<MonsterAttackPresentation>();
            app.Boss.Exit();
            await Task.Delay(100);
            Check(front.BeginStage(1), "Entry without presentations");
            battle = app.Boss.Battle;
            battle.Add(HandSign.Rock);
            battle.Attack(BossPart.Miss);
            battle.Tick(10, DodgeDirection.Centre);
            await Task.Delay(200);
            Check(
                battle.Phase == BattlePhase.BossTell
                    && app.Boss.LastAttackPresentationId == null
                    && !app.Boss.AttackEffect,
                "A pattern without a presentation plays nothing"
            );
            app.Boss.Exit();
            front.VerificationMode = true;
            return new { passed = checks };
        });

    // Items work once the confirmation countdown is over and the hunt is actually playing.
    static void Play(HuntSession app) => app.Round.Tick(app.settings.confirmationSeconds + .01f);

    static int Owned(ProgressStore store, string id) =>
        store.Player.Data.inventory.items.Find(i => i.id == id)?.quantity ?? 0;

    static async Task Until(Func<bool> done)
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        while (!done())
        {
            if (timer.ElapsedMilliseconds > 4000)
                throw new Exception("Runtime event timeout");
            await Task.Delay(20);
        }
    }
}
