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

public static class VerifySignalEconomy
{
    const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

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
                void Reject(Action action, string label)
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
                    Check(rejected, label);
                }
                string dir = Path.Combine("Temp", "EconomyCore", Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(dir);
                scope.Defer(() => Directory.Delete(dir, true));
                int[] levels = { 0, 100, 250 };
                var store = new ProgressStore(dir, levels);
                var reward = new ProgressEvent("battle:one", ProgressEventKind.Experience, 100, 10000, gold: 17);
                var result = store.Apply(reward);
                Check(
                    result.LeveledUp && result.Gold == 17 && store.Player.Data.gold == 17,
                    "XP and gold awarded together"
                );
                store.Apply(reward);
                Check(
                    store.Player.Data.gold == 17
                        && store.Results[reward.Id].Gold == 17
                        && store.Results[reward.Id].LeveledUp,
                    "Duplicate result preserves original XP/gold display"
                );
                store.Apply(new ProgressEvent("battle:two", ProgressEventKind.Experience, 100, 10001, gold: 17));
                Check(
                    store.Retry() && new ProgressStore(dir, levels).Player.Data.gold == 34,
                    "New encounter grants again and persists"
                );
                ProgressStore recovering;
                using (var locked = new FileStream(store.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    recovering = new ProgressStore(dir, levels);
                    recovering.Apply(reward);
                    recovering.Apply(
                        new ProgressEvent("battle:pending", ProgressEventKind.Experience, 50, 10002, gold: 23)
                    );
                    Check(!recovering.CanWrite && recovering.HasUnsaved, "Read failure queues combined rewards");
                }
                Check(
                    recovering.Retry()
                        && recovering.Player.Data.gold == 57
                        && recovering.Player.Data.totalExperience == 250,
                    "Recovery merges unique pending reward once"
                );
                // The result screen already showed this reward on the fresh profile; recovery must not rewrite what the player saw.
                Check(
                    recovering.Results[reward.Id].Changed
                        && recovering.Results[reward.Id].Gold == 17
                        && recovering.Results["battle:pending"].Gold == 23,
                    "Recovery keeps displayed results and merges only the ledger"
                );
                Check(
                    recovering.Retry() && new ProgressStore(dir, levels).Player.Data.gold == 57,
                    "Repeated save recovery does not repay"
                );
                using (var locked = new FileStream(store.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    recovering.Apply(
                        new ProgressEvent("battle:write_locked", ProgressEventKind.Experience, 0, 10003, gold: 11)
                    );
                    Check(recovering.HasUnsaved, "Write failure retains combined reward");
                }
                Check(
                    recovering.Retry() && new ProgressStore(dir, levels).Player.Data.gold == 68,
                    "Write retry flushes gold once"
                );
                Reject(
                    () => new PlayerProgress(new PlayerProgressData { gold = -1 }, levels),
                    "Negative saved balance rejected"
                );
                Reject(
                    () => recovering.Apply(new ProgressEvent("bad", ProgressEventKind.Experience, 0, 0, gold: -1)),
                    "Negative reward rejected"
                );
                Reject(
                    () => recovering.Apply(new ProgressEvent("wrong_kind", ProgressEventKind.BossSpend, 0, 0, gold: 1)),
                    "Currency cannot hide in AP/BP events"
                );
                var capped = new PlayerProgress(new PlayerProgressData { gold = long.MaxValue - 2 }, levels);
                Check(
                    capped.Apply(reward).Gold == 2 && capped.Data.gold == long.MaxValue,
                    "Balance overflow saturates and reports actual grant"
                );
                foreach (int version in new[] { 1, 2, 3 })
                {
                    File.WriteAllText(
                        store.Path,
                        "{\"formatVersion\":"
                            + version
                            + ",\"totalExperience\":100,\"grantedSources\":[\"battle:old\"],\"bossCharges\":{\"current\":2,\"lastRefillUtc\":10000},\"explorationCharges\":{\"current\":3,\"lastRefillUtc\":10000}}"
                    );
                    var migrated = new ProgressStore(dir, levels);
                    Check(
                        migrated.Player.Data.gold == 0
                            && migrated.Player.Data.totalExperience == 100
                            && migrated.Player.Data.explorationCharges.current == 3
                            && migrated.Player.Data.bossCharges.current == 2
                            && migrated.Retry(),
                        "Legacy v" + version + " keeps XP/AP/BP and starts at zero gold"
                    );
                    Check(
                        !migrated
                            .Apply(new ProgressEvent("battle:old", ProgressEventKind.Experience, 100, 10000, gold: 17))
                            .Changed
                            && migrated.Player.Data.gold == 0,
                        "Historical encounter is not retroactively repaid"
                    );
                }
                var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(
                    SignalHunter.Editor.SignalHunterSetup.SettingsPath
                );
                var catalog = AssetDatabase.LoadAssetAtPath<SignalHunterCatalog>(
                    SignalHunter.Editor.SignalHunterContentSetup.Path + "/Catalog.asset"
                );
                catalog.Validate(settings);
                Check(
                    catalog.monsters.All(m => m.monster.goldReward > 0) && catalog.bosses.All(b => b.goldReward > 0),
                    "Playable rewards populated in assets"
                );
                var recipe = scope.Own(Object.Instantiate(catalog.recipes[0]));
                recipe.goldCost = 37;
                Check(
                    !recipe.CanAffordGold(36) && recipe.CanAffordGold(37) && recipe.CanAffordGold(long.MaxValue),
                    "Craft affordability reads recipe cost"
                );
                recipe.goldCost = 0;
                Check(recipe.CanAffordGold(0), "Zero cost recipe is allowed");
                var copied = scope.Own(Object.Instantiate(catalog));
                copied.recipes = catalog.recipes.Select(r => r == catalog.recipes[0] ? recipe : r).ToArray();
                foreach (
                    var drop in copied
                        .monsters.SelectMany(m => m.recipeDrops)
                        .Concat(copied.bosses.SelectMany(b => b.recipeDrops))
                )
                    if (drop.recipe == catalog.recipes[0])
                        drop.recipe = recipe;
                recipe.goldCost = -1;
                Reject(() => copied.Validate(settings), "Negative recipe cost rejected");
                recipe.goldCost = 37;
                copied.bosses[0].goldReward = -1;
                Reject(() => copied.Validate(settings), "Negative stage gold rejected");
                var monster = scope.CopyMonster(settings.huntTarget);
                monster.goldReward = -1;
                Check(monster.ValidationErrors().Any(), "Negative monster gold rejected");
                monster.goldReward = 19;
                foreach (var outcome in new[] { EncounterOutcome.Lost, EncounterOutcome.Abandoned })
                {
                    var encounter = new MonsterEncounter(monster, EncounterMode.Captured, "round");
                    scope.Own(encounter.Monster);
                    scope.Own(encounter.Monster.huntProfile);
                    scope.Own(encounter.Monster.combatProfile);
                    encounter.Complete(outcome);
                    Check(new BattleCompletion(encounter).gold == 0, "No gold for " + outcome);
                }
                return new { passed = checks };
            }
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
                throw new Exception("Signal Hunter scene required");
            var previous = front.Progress;
            var previousCatalog = front.catalog;
            var choose = app.SelectMonster;
            var property = typeof(SignalHunterApp).GetProperty("Progress");
            string dir = Path.Combine("Temp", "EconomyRuntime", Guid.NewGuid().ToString("N"));
            scope.Defer(() =>
            {
                if (Directory.Exists(dir))
                    Directory.Delete(dir, true);
            });
            var store = new ProgressStore(dir, front.catalog.levelThresholds);
            var catalog = scope.Own(Object.Instantiate(front.catalog));
            catalog.bosses[0].goldReward = 73;
            var monster = scope.CopyMonster(catalog.monsters[0].monster);
            monster.goldReward = 19;
            scope.Defer(() =>
            {
                front.catalog = previousCatalog;
                property.SetValue(front, previous);
                app.SelectMonster = choose;
            });
            front.catalog = catalog;
            property.SetValue(front, store);
            front.VerificationMode = false;
            try
            {
                app.Boss.SendMessage("OnApplicationFocus", true);
                app.Boss.SendMessage("OnApplicationPause", false);
                app.hud.PhonePreview = true;
                app.SelectMonster = (grid, seed) => monster;
                app.BeginScanning();
                app.Restart();
                Check(store.Player.Data.explorationCharges.current == 5, "Preparation spends no AP");
                Check(
                    app.StartRound() && store.Player.Data.explorationCharges.current == 4,
                    "Actual hunt spends one AP"
                );
                string firstRound = app.Round.RoundId;
                Check(
                    !app.StartRound() && store.Player.Data.explorationCharges.current == 4,
                    "Duplicate start cannot spend AP twice"
                );
                monster.goldReward = 999;
                Finish(app, true);
                await Until(() => app.Boss.Active && app.Boss.Captured);
                Check(store.Player.Data.gold == 0, "Capture alone grants no gold");
                await Win(app.Boss);
                var completed = app.Boss.LastResult;
                Check(completed.gold == 19 && store.Player.Data.gold == 19, "Captured reward uses hunt-start snapshot");
                long xp = store.Player.Data.totalExperience;
                Repeat(front, completed);
                Check(
                    store.Player.Data.gold == 19
                        && store.Player.Data.totalExperience == xp
                        && app.Boss.RewardText.Contains("19"),
                    "Duplicate completion preserves gold and result display"
                );
                await VerificationScope.Capture("Temp/SignalEconomy/captured.png");
                app.Boss.Exit(false);
                monster.goldReward = 19;
                app.Restart();
                Check(
                    app.StartRound()
                        && app.Round.RoundId != firstRound
                        && store.Player.Data.explorationCharges.current == 3,
                    "Exploration retry is a new AP-funded round"
                );
                Finish(app, true);
                await Until(() => app.Boss.Active && app.Boss.Captured);
                await Win(app.Boss);
                Check(
                    store.Player.Data.gold == 38 && app.Boss.LastResult.encounterId != completed.encounterId,
                    "New exploration may earn the same monster reward again"
                );
                app.Boss.Exit();
                Check(front.BeginStage(1) && store.Player.Data.bossCharges.current == 4, "Stage entry spends one BP");
                string firstBattle = app.Boss.Encounter.Id;
                catalog.bosses[0].goldReward = 999;
                await Win(app.Boss);
                Check(
                    app.Boss.LastResult.gold == 73 && store.Player.Data.gold == 111,
                    "Boss reward is snapshotted from stage data"
                );
                Repeat(front, app.Boss.LastResult);
                Check(store.Player.Data.gold == 111, "Repeated boss result grants nothing");
                Check(!app.Boss.CanRetry, "Won stage offers no retry");
                app.Boss.Retry();
                Check(
                    app.Boss.Encounter.Id == firstBattle && store.Player.Data.gold == 111,
                    "Retry after a win is ignored"
                );
                await VerificationScope.Capture("Temp/SignalEconomy/boss.png");
                catalog.bosses[0].goldReward = 73; // a new entry snapshots the current stage data again
                app.Boss.Exit();
                Check(
                    front.BeginStage(1)
                        && app.Boss.Encounter.Id != firstBattle
                        && store.Player.Data.bossCharges.current == 3,
                    "Re-entering a cleared stage is a new battle and spends one BP"
                );
                await Win(app.Boss);
                Check(store.Player.Data.gold == 184, "Re-entered boss earns another full reward");
                app.Boss.Exit();
                Check(front.BeginStage(1) && store.Player.Data.bossCharges.current == 2, "Enter for the abandon case");
                app.Boss.Retry();
                Check(store.Player.Data.bossCharges.current == 1, "Mid-fight retry abandons and spends one BP");
                long beforeAbandon = store.Player.Data.gold;
                app.Boss.Exit();
                Check(store.Player.Data.gold == beforeAbandon, "Abandoned boss does not pay gold");
                store.Player.Data.bossCharges.current = 0;
                store.Player.Data.bossCharges.lastRefillUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                Check(
                    !front.BeginStage(1) && app.BossRetryHint().StartsWith("BP"),
                    "BP-empty entry blocked with BP hint"
                );
                store.Player.Data.explorationCharges.current = 0;
                store.Player.Data.explorationCharges.lastRefillUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                app.BeginScanning();
                app.Restart();
                Check(
                    !app.StartRound() && app.HuntRetryHint().StartsWith("AP"),
                    "AP-empty retry cannot start a free game"
                );
                app.ReturnToOpening();
                await Task.Delay(150);
                var recipe = scope.Own(Object.Instantiate(catalog.recipes[0]));
                recipe.goldCost = 200;
                Check(
                    front.CraftGoldText(recipe).Contains("200")
                        && front.CraftGoldText(recipe).Contains("부족")
                        && store.Player.Data.gold == 184,
                    "Craft preview shows data cost and insufficient balance without spending"
                );
                recipe.goldCost = 25;
                Check(!front.CraftGoldText(recipe).Contains("부족"), "Affordable craft preview reads same balance");
                store.Player.Data.knownRecipeIds.Add(catalog.recipes[0].id);
                front.Navigate(SignalHunterApp.Page.Crafting);
                typeof(SignalHunterApp).GetField("tab", Private).SetValue(front, 1);
                typeof(SignalHunterApp).GetField("selectedRecipe", Private).SetValue(front, catalog.recipes[0]);
                await VerificationScope.Capture("Temp/SignalEconomy/crafting.png");
                front.Navigate(SignalHunterApp.Page.Home);
                await VerificationScope.Capture("Temp/SignalEconomy/home.png");
                Check(
                    store.Retry() && new ProgressStore(dir, catalog.levelThresholds).Player.Data.gold == 184,
                    "Actual session earnings persist"
                );
                return new { passed = checks };
            }
            finally
            {
                front.VerificationMode = true;
                if (app.Boss.Active)
                    app.Boss.Exit();
                app.ReturnToOpening();
            }
        });

    static void Finish(HuntSession app, bool won) =>
        typeof(HuntRound).GetMethod("Finish", Private).Invoke(app.Round, new object[] { won });

    static void Repeat(SignalHunterApp front, BattleCompletion completion) =>
        typeof(SignalHunterApp).GetMethod("OnBattleCompleted", Private).Invoke(front, new object[] { completion });

    static async Task Until(Func<bool> condition)
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        while (!condition())
        {
            if (timer.ElapsedMilliseconds > 4000)
                throw new Exception("Game event timed out");
            await Task.Delay(20);
        }
    }

    static async Task Win(BossBattleController controller)
    {
        controller.SendMessage("OnApplicationFocus", true);
        for (int i = 0; i < 500 && !controller.Battle.Finished; i++)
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
