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
using Random = System.Random;

public static class VerifySignalLootEquipment
{
    const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

    static int Material(PlayerProgressData data, string id) =>
        data.inventory.materials.Find(m => m.id == id)?.quantity ?? 0;

    static void Write(string dir, PlayerProgressData data)
    {
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "progress.json"), JsonUtility.ToJson(data));
    }

    public static object Core() =>
        VerificationScope.Run(
            () => new VerificationScope(),
            scope =>
            {
                int checks = 0;
                void Check(bool ok, string label)
                {
                    if (!ok)
                        throw new Exception(label);
                    checks++;
                }
                void Reject(Action call, string label)
                {
                    bool rejected = false;
                    try
                    {
                        call();
                    }
                    catch (ArgumentException)
                    {
                        rejected = true;
                    }
                    Check(rejected, label);
                }
                var rules = new[] { new LootRoll("fur", 2, 4, 1), new LootRoll("never", 1, 1, 0) };
                var table = new LootTable(rules, new[] { new LootRoll("vest_recipe", 1, 1, 1) });
                rules[0] = new LootRoll("changed", 10, 10, 1);
                Check(table.Roll(new Random(4)).Materials.Single().Id == "fur", "Drop table owns snapshot");
                var a = new Random(70);
                var b = new Random(70);
                bool bounds = true,
                    same = true;
                for (int i = 0; i < 200; i++)
                {
                    var x = table.Roll(a);
                    var y = table.Roll(b);
                    bounds &=
                        x.Materials.Count == 1
                        && x.Materials[0].Quantity >= 2
                        && x.Materials[0].Quantity <= 4
                        && x.Recipes.Single() == "vest_recipe";
                    same &= x.Materials[0].Quantity == y.Materials[0].Quantity;
                }
                Check(bounds, "Zero/one probabilities and inclusive quantities respected");
                Check(same, "Seeded drop rolls reproducible");
                Reject(() => new LootRoll("x", 0, 1, 1), "Zero amount rejected");
                Reject(() => new LootRoll("x", 1, 2, double.NaN), "NaN chance rejected");
                Reject(
                    () =>
                        new LootTable(
                            new[] { new LootRoll("x", 1, 1, 1), new LootRoll("x", 1, 1, 1) },
                            Array.Empty<LootRoll>()
                        ),
                    "Duplicate drop rejected"
                );
                Reject(
                    () => new LootTable(Array.Empty<LootRoll>(), new[] { new LootRoll("r", 1, 2, 1) }),
                    "Recipe stacks rejected"
                );
                string dir = Path.GetFullPath(Path.Combine("Temp", "LootEquipmentCore", Guid.NewGuid().ToString("N")));
                scope.Defer(() =>
                {
                    if (Directory.Exists(dir))
                        Directory.Delete(dir, true);
                });
                var data = new PlayerProgressData { gold = 20 };
                data.inventory.items.Add(new OwnedQuantity { id = "vest", quantity = 1 });
                Write(dir, data);
                var store = new ProgressStore(dir, new[] { 0, 100 });
                var loot = table.Roll(new Random(1));
                var reward = new ProgressEvent(
                    "battle:one",
                    ProgressEventKind.Experience,
                    100,
                    10000,
                    gold: 10,
                    loot: loot
                );
                store.Apply(reward);
                var saved = new ProgressStore(dir, new[] { 0, 100 });
                Check(
                    saved.Player.Data.gold == 30
                        && saved.Player.Level == 2
                        && Material(saved.Player.Data, "fur") == loot.Materials[0].Quantity
                        && saved.Player.Data.knownRecipeIds.Single() == "vest_recipe",
                    "XP gold materials and recipe persisted together"
                );
                store.Apply(reward);
                Check(
                    store.Results[reward.Id].Loot.Materials[0].Quantity == loot.Materials[0].Quantity
                        && Material(store.Player.Data, "fur") == loot.Materials[0].Quantity,
                    "Duplicate delivery preserves original loot and display"
                );
                store.Apply(new ProgressEvent("battle:two", ProgressEventKind.Experience, 0, 10001, loot: loot));
                Check(
                    store.Player.Data.knownRecipeIds.Count == 1 && store.Results["battle:two"].Loot.Recipes.Count == 0,
                    "Owned recipe is not duplicated or re-announced"
                );
                var saturated = new PlayerProgressData();
                saturated.inventory.materials.Add(new OwnedQuantity { id = "fur", quantity = int.MaxValue - 1 });
                var actual = loot.Grant(saturated);
                Check(
                    Material(saturated, "fur") == int.MaxValue && actual.Materials[0].Quantity == 1,
                    "Quantity overflow saturates and reports actual addition"
                );
                ProgressStore recovering;
                using (var locked = new FileStream(store.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    recovering = new ProgressStore(dir, new[] { 0, 100 });
                    recovering.Apply(reward);
                    recovering.Apply(
                        new ProgressEvent("battle:pending", ProgressEventKind.Experience, 0, 10002, loot: loot)
                    );
                    Check(!recovering.CanWrite, "Locked read queues already rolled rewards");
                }
                Check(
                    recovering.Retry()
                        && Material(recovering.Player.Data, "fur") == loot.Materials[0].Quantity * 3
                        && recovering.Results[reward.Id].Changed,
                    "Recovery deduplicates disk reward, adds pending once and keeps the shown result"
                );
                Check(
                    recovering.Retry()
                        && new ProgressStore(dir, new[] { 0, 100 }).Player.Data.knownRecipeIds.Count == 1,
                    "Repeated recovery stable"
                );
                using (var locked = new FileStream(store.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    recovering.Apply(
                        new ProgressEvent("battle:write", ProgressEventKind.Experience, 0, 10003, loot: loot)
                    );
                    Check(
                        recovering.TryEquip("chest", "vest") == EquipStatus.StorageUnavailable,
                        "Unsaved reward blocks loadout edit"
                    );
                }
                Check(
                    recovering.Retry() && Material(recovering.Player.Data, "fur") == loot.Materials[0].Quantity * 4,
                    "Write recovery retains fixed loot"
                );
                Check(recovering.TryEquip("chest", "missing") == EquipStatus.NotOwned, "Cannot equip unowned item");
                Check(
                    recovering.TryEquip("chest", "vest") == EquipStatus.Completed
                        && recovering.Player.Data.inventory.items[0].quantity == 1,
                    "Equip does not consume owned stack"
                );
                Check(recovering.TryEquip("chest", "vest") == EquipStatus.NoChange, "Repeat equip is harmless");
                Check(
                    recovering.TryEquip("other", "vest") == EquipStatus.NotOwned,
                    "One owned copy cannot occupy two slots"
                );
                using (var locked = new FileStream(store.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    Check(
                        recovering.TryEquip("chest", null) == EquipStatus.SaveFailed
                            && recovering.Player.Data.inventory.equipped.Count == 1,
                        "Failed unequip leaves old loadout"
                    );
                }
                Check(
                    recovering.TryEquip("chest", null) == EquipStatus.Completed
                        && new ProgressStore(dir, new[] { 0, 100 }).Player.Data.inventory.equipped.Count == 0,
                    "Unequip persists"
                );
                foreach (float reduction in new[] { 0f, 25f, 100f })
                {
                    var battle = Battle(reduction);
                    battle.Add(HandSign.Rock);
                    battle.Attack(BossPart.Body);
                    battle.Tick(10, DodgeDirection.Left);
                    int hp = battle.PlayerHealth;
                    battle.Tick(10, battle.BossDirection);
                    int expected = (int)Math.Round(40 * (1 - reduction / 100d), MidpointRounding.AwayFromZero);
                    Check(
                        battle.PlayerHealth == hp - expected && battle.LastReceivedDamage == expected,
                        "Actual incoming damage uses reduction " + reduction
                    );
                }
                var dodge = Battle(25);
                dodge.Add(HandSign.Rock);
                dodge.Attack(BossPart.Body);
                dodge.Tick(10, DodgeDirection.Left);
                dodge.Tick(10, dodge.BossDirection == DodgeDirection.Left ? DodgeDirection.Right : DodgeDirection.Left);
                Check(dodge.PlayerHealth == 200 && dodge.LastReceivedDamage == 0, "Dodge still causes zero damage");
                Reject(() => Battle(float.NaN), "Invalid defence rejected");
                foreach (
                    var outcome in new[] { EncounterOutcome.Won, EncounterOutcome.Lost, EncounterOutcome.Abandoned }
                )
                {
                    var encounter = new MonsterEncounter(
                        VerificationScope.Settings.huntTarget,
                        EncounterMode.Captured,
                        "test_round",
                        drops: table
                    );
                    scope.Own(encounter.Monster);
                    scope.Own(encounter.Monster.huntProfile);
                    scope.Own(encounter.Monster.combatProfile);
                    Check(encounter.EarnedLoot.IsEmpty, "No loot before completion");
                    encounter.Complete(outcome);
                    Check(
                        new BattleCompletion(encounter).loot.IsEmpty == (outcome != EncounterOutcome.Won),
                        "Loot outcome gate: " + outcome
                    );
                }
                return new { passed = checks };
            }
        );

    static BossBattle Battle(float reduction) =>
        new BossBattle(
            new BossBattleRules
            {
                counterattacks = true,
                bossHealth = 1000,
                playerHealth = 200,
                damageReductionPercent = reduction,
                maximumCombo = 5,
                attackSeconds = .1f,
                resultSeconds = .1f,
                parts = new[]
                {
                    new MonsterPartRule { part = BossPart.Body, multiplier = 1 },
                },
                attacks = new[] { new MonsterAttackRule { damage = 40 } },
            },
            1,
            new AttackSpellCatalog(new[] { new AttackSpell("p", "p", 1, HandSign.Rock) })
        );

    public static Task<object> Runtime() =>
        VerificationScope.RunAsync(async scope =>
        {
            int checks = 0;
            void Check(bool ok, string label)
            {
                if (!ok)
                    throw new Exception(label);
                checks++;
            }
            var app = scope.App;
            var front = app.GetComponent<SignalHunterApp>();
            if (!front)
                throw new Exception("Signal Hunter required");
            var previous = front.Progress;
            var oldCatalog = front.catalog;
            var oldSelect = app.SelectMonster;
            var property = typeof(SignalHunterApp).GetProperty("Progress");
            string dir = Path.GetFullPath(Path.Combine("Temp", "LootEquipmentRuntime", Guid.NewGuid().ToString("N")));
            scope.Defer(() =>
            {
                if (Directory.Exists(dir))
                    Directory.Delete(dir, true);
            });
            var catalog = scope.Own(Object.Instantiate(oldCatalog));
            var chest = scope.Own(ScriptableObject.CreateInstance<EquipmentSlotDefinition>());
            chest.id = "test_chest";
            chest.displayName = "몸통";
            var head = scope.Own(ScriptableObject.CreateInstance<EquipmentSlotDefinition>());
            head.id = "test_head";
            head.displayName = "머리";
            catalog.equipmentSlots = new[] { chest, head };
            var recipe = scope.Own(
                Object.Instantiate(catalog.recipes.First(r => r.resultItem && r.resultItem.kind == ItemKind.Equipment))
            );
            var vest = scope.Own(Object.Instantiate(recipe.resultItem));
            vest.equipmentSlot = chest;
            vest.bonusHealth = 40;
            vest.damageReductionPercent = 25;
            var hat = scope.Own(Object.Instantiate(vest));
            hat.id = "test_hat";
            hat.displayName = "검증 모자";
            hat.equipmentSlot = head;
            hat.bonusHealth = 10;
            hat.damageReductionPercent = 80;
            var alternate = scope.Own(Object.Instantiate(vest));
            alternate.id = "test_alternate";
            alternate.bonusHealth = 15;
            alternate.damageReductionPercent = 10;
            // Only this test's equipment: the shipped pieces sit on the shipped slot, which this catalog does not have.
            catalog.items = catalog
                .items.Where(i => i.kind != ItemKind.Equipment)
                .Concat(new[] { vest, hat, alternate })
                .ToArray();
            recipe.resultItem = vest;
            recipe.goldCost = 0;
            recipe.resultAmount = 1;
            recipe.ingredients = new[]
            {
                new Ingredient { material = catalog.materials[0], amount = 3 },
            };
            // The shipped crafted spells keep their recipes: a craft-only spell without one does not validate.
            catalog.recipes = new[] { recipe }.Concat(catalog.recipes.Where(r => r.resultSpell)).ToArray();
            catalog.startingRecipes = Array.Empty<RecipeDefinition>();
            string material = catalog.materials[0].id;
            foreach (var entry in catalog.monsters)
            {
                entry.drops = new[]
                {
                    new MaterialDrop
                    {
                        material = catalog.materials[0],
                        minimum = 3,
                        maximum = 3,
                        chance = 1,
                    },
                };
                entry.recipeDrops = new[]
                {
                    new RecipeDrop { recipe = recipe, chance = 1 },
                };
            }
            // The later stages keep their material drops; the recipes they drop are not in this catalog.
            foreach (var other in catalog.bosses)
                other.recipeDrops = Array.Empty<RecipeDrop>();
            var stage = catalog.bosses[0];
            stage.drops = new[]
            {
                new MaterialDrop
                {
                    material = catalog.materials[0],
                    minimum = 5,
                    maximum = 5,
                    chance = 1,
                },
            };
            stage.recipeDrops = new[]
            {
                new RecipeDrop { recipe = recipe, chance = 1 },
            };
            var target = scope.CopyMonster(catalog.monsters[0].monster);
            scope.Defer(() =>
            {
                front.VerificationMode = true;
                if (app.Boss.Active)
                    app.Boss.Exit();
                front.catalog = oldCatalog;
                property.SetValue(front, previous);
                app.SelectMonster = oldSelect;
            });
            var seed = new PlayerProgressData();
            seed.inventory.items.Add(new OwnedQuantity { id = hat.id, quantity = 1 });
            seed.inventory.items.Add(new OwnedQuantity { id = alternate.id, quantity = 1 });
            Write(dir, seed);
            var store = new ProgressStore(dir, catalog.levelThresholds, catalog.baseHealth, catalog.healthPerLevel);
            property.SetValue(front, store);
            front.catalog = catalog;
            front.VerificationMode = false;
            app.SelectMonster = (grid, rng) => target;
            var validation = scope.Own(Object.Instantiate(app.settings));
            validation.huntTarget = catalog.monsters[0].monster;
            catalog.Validate(validation);
            app.hud.PhonePreview = true;
            app.Boss.SendMessage("OnApplicationFocus", true);
            app.Boss.SendMessage("OnApplicationPause", false);
            app.BeginScanning();
            app.Restart();
            Check(app.StartRound(), "Hunt starts");
            typeof(HuntRound).GetMethod("Finish", Private).Invoke(app.Round, new object[] { true });
            await Until(() => app.Boss.Active && app.Boss.Captured);
            Check(
                Material(store.Player.Data, material) == 0 && store.Player.Data.knownRecipeIds.Count == 0,
                "Capture alone grants no loot"
            );
            foreach (var m in catalog.monsters)
                m.drops[0].minimum = m.drops[0].maximum = 99;
            await Win(app.Boss);
            var completion = app.Boss.LastResult;
            Check(
                Material(store.Player.Data, material) == 3 && store.Player.Data.knownRecipeIds.Single() == recipe.id,
                "Captured victory grants snapshotted loot and recipe"
            );
            typeof(SignalHunterApp).GetMethod("OnBattleCompleted", Private).Invoke(front, new object[] { completion });
            Check(
                Material(store.Player.Data, material) == 3
                    && app.Boss.RewardText.Contains("×3")
                    && app.Boss.RewardText.Contains(recipe.displayName),
                "Repeated completion preserves single loot and result display"
            );
            await Until(() => !app.Boss.Active && !front.Fading);
            Check(
                !app.Opening && app.Round.Phase == RoundPhase.Won,
                "Captured victory returns to the exploration result"
            );
            await VerificationScope.Capture("Temp/SignalLootEquipment/rewards.png");
            app.ReturnToOpening();
            await Until(() => app.Opening);
            front.Navigate(SignalHunterApp.Page.Crafting);
            Check(
                front.Craft(recipe.id, "from_drop") == CraftStatus.Completed
                    && Material(store.Player.Data, material) == 0,
                "Dropped recipe and materials can be crafted immediately"
            );
            front.Navigate(SignalHunterApp.Page.Inventory);
            typeof(SignalHunterApp).GetField("tab", Private).SetValue(front, 2);
            Check(front.Equip(chest.id, vest.id) == EquipStatus.Completed, "Crafted equipment can be equipped");
            Check(
                front.Equip(head.id, vest.id) == EquipStatus.InvalidItem
                    && front.Equip("unknown", vest.id) == EquipStatus.InvalidSlot,
                "Wrong slot and unregistered slot rejected"
            );
            Check(
                front.Equip(chest.id, catalog.items.First(i => i.kind == ItemKind.Consumable).id)
                    == EquipStatus.InvalidItem,
                "Consumables cannot be equipped"
            );
            int baseHp = store.Player.Health;
            var rules = app.PlayerRules(app.settings.playerBattle);
            Check(
                rules.health == baseHp + 40 && rules.damageReductionPercent == 25,
                "Equipped health and reduction applied"
            );
            Check(
                front.Equip(head.id, hat.id) == EquipStatus.Completed
                    && app.PlayerRules(app.settings.playerBattle).damageReductionPercent == 100
                    && app.PlayerRules(app.settings.playerBattle).health == baseHp + 50,
                "Multiple slots sum health and clamp reduction"
            );
            Check(front.Equip(head.id, null) == EquipStatus.Completed, "Slot can be cleared");
            using (var locked = new FileStream(store.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Check(
                    front.Equip(chest.id, alternate.id) == EquipStatus.SaveFailed
                        && store.Player.Data.inventory.equipped.Single().itemId == vest.id,
                    "Failed replacement leaves original item and stats"
                );
            }
            Check(
                front.Equip(chest.id, alternate.id) == EquipStatus.Completed
                    && app.PlayerRules(app.settings.playerBattle).health == baseHp + 15,
                "Replace updates one slot without stacking bonuses"
            );
            front.Equip(chest.id, vest.id);
            var reload = new ProgressStore(dir, catalog.levelThresholds, catalog.baseHealth, catalog.healthPerLevel);
            property.SetValue(front, reload);
            store = reload;
            Check(
                store.Player.Data.inventory.equipped.Single().itemId == vest.id
                    && app.PlayerRules(app.settings.playerBattle).health == baseHp + 40,
                "Equipment survives reload"
            );
            await VerificationScope.Capture("Temp/SignalLootEquipment/equipment.png");
            Check(
                front.BeginStage(1) && app.Boss.Battle.MaximumPlayerHealth == baseHp + 40,
                "Real boss entry snapshots equipped HP"
            );
            Check(front.Equip(chest.id, null) == EquipStatus.Unavailable, "Battle blocks loadout changes");
            vest.bonusHealth = 90;
            vest.damageReductionPercent = 90;
            stage.drops[0].minimum = stage.drops[0].maximum = 99;
            Check(
                app.Boss.Battle.MaximumPlayerHealth == baseHp + 40 && app.Boss.Battle.DamageReductionPercent == 25,
                "Active battle ignores later equipment asset edits"
            );
            var battle = app.Boss.Battle;
            battle.Add(HandSign.Rock);
            battle.Attack(BossPart.Body);
            battle.Tick(10, DodgeDirection.Left);
            int expected = (int)Math.Round(battle.CurrentAttack.damage * .75, MidpointRounding.AwayFromZero);
            int hp = battle.PlayerHealth;
            battle.Tick(10, battle.BossDirection);
            Check(
                battle.PlayerHealth == hp - expected && battle.LastReceivedDamage == expected,
                "Real boss damage applies equipped reduction"
            );
            await Win(app.Boss);
            Check(
                Material(store.Player.Data, material) == 5 && store.Player.Data.knownRecipeIds.Count == 1,
                "Boss uses stage drop snapshot and no duplicate recipe"
            );
            Check(!app.Boss.CanRetry, "Won stage is cleared, not retried");
            app.Boss.Exit();
            stage.drops[0].minimum = stage.drops[0].maximum = 5; // a new entry snapshots the current stage table again
            Check(front.BeginStage(1), "Re-enter cleared stage");
            await Win(app.Boss);
            Check(
                Material(store.Player.Data, material) == 10,
                "New boss encounter grants again using retained stage table"
            );
            app.Boss.Exit();
            Check(front.BeginStage(1), "Enter for abandon");
            app.Boss.Retry();
            app.Boss.Exit();
            Check(Material(store.Player.Data, material) == 10, "Abandon grants no loot");
            front.Navigate(SignalHunterApp.Page.Inventory);
            Check(
                front.Equip(chest.id, null) == EquipStatus.Completed
                    && app.PlayerRules(app.settings.playerBattle).health == store.Player.Health,
                "Unequip restores base stats"
            );
            front.VerificationMode = true;
            return new { passed = checks };
        });

    static async Task Until(Func<bool> done)
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        while (!done())
        {
            if (timer.ElapsedMilliseconds > 5000)
                throw new Exception("Runtime event timeout");
            await Task.Delay(20);
        }
    }

    static async Task Win(BossBattleController controller)
    {
        controller.SendMessage("OnApplicationFocus", true);
        for (int i = 0; i < 1000 && !controller.Battle.Finished; i++)
        {
            var b = controller.Battle;
            if (b.Phase == BattlePhase.PlayerTurn)
            {
                b.Add(HandSign.Rock);
                b.Attack(BossPart.Head);
            }
            b.Tick(10, b.BossDirection == DodgeDirection.Left ? DodgeDirection.Right : DodgeDirection.Left);
        }
        await Until(() => controller.LastResult != null);
        if (controller.LastResult.outcome != EncounterOutcome.Won)
            throw new Exception("Victory fixture failed");
    }
}
