using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Core;
using SignalHunter;
using UnityEditor;
using UnityEngine;

public static class VerifySignalProgress
{
    public static object TestInstall()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<SignalHunterCatalog>(
            "Assets/_Project/Games/SignalHunter/Settings/Catalog.asset"
        );
        string dir = Path.Combine("Temp", "TestInstall", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        int checks = 0;
        void Check(bool ok, string message)
        {
            if (!ok)
                throw new Exception(message);
            checks++;
        }
        ProgressStore Open() =>
            new ProgressStore(dir, catalog.levelThresholds, catalog.baseHealth, catalog.healthPerLevel);
        try
        {
            var store = Open();
            var recipe = catalog.recipes.First(r => r.resultItem && r.resultItem.kind == ItemKind.Consumable);
            Check(store.PrepareTestInstall("first", catalog, 1000), "First installation is ready");
            var data = store.Player.Data;
            Check(
                data.gold == 99999
                    && catalog.materials.All(m => data.inventory.materials.Find(x => x.id == m.id)?.quantity == 99),
                "Test supplies"
            );
            Check(
                store.Player.AtMaxLevel && catalog.recipes.All(r => data.knownRecipeIds.Contains(r.id)),
                "Every recipe and level unlocked"
            );
            Check(
                store.TryCraft(recipe.CraftRules(), "crafted") == CraftStatus.Completed,
                "Can craft from the test balance"
            );
            store.Apply(new ProgressEvent("explore:first", ProgressEventKind.ExplorationSpend, 0, 1001));
            store.Apply(new ProgressEvent("boss:first", ProgressEventKind.BossSpend, 0, 1001));
            string played = File.ReadAllText(store.Path);
            store = Open();
            Check(
                store.PrepareTestInstall("first", catalog, 1002) && File.ReadAllText(store.Path) == played,
                "Relaunch keeps play without another save"
            );
            // Create the optional backup, so the lock specifically exercises the atomic file replacement.
            File.Copy(store.Path, store.Path + ".before-unlock", true);
            using (var locked = new FileStream(store.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Check(!store.PrepareTestInstall("second", catalog, 1003), "Failed reset retries later");
            Check(
                !store.Player.Granted("test-install:second") && File.ReadAllText(store.Path) == played,
                "Failed reset preserved play and marker"
            );
            Check(store.PrepareTestInstall("second", catalog, 1004), "Reinstall with a new timestamp resets once");
            data = Open().Player.Data;
            Check(
                data.inventory.items.Count == 0
                    && data.inventory.equipped.Count == 0
                    && data.inventory.carried.Count == 0
                    && data.craftedSpellIds.Count == 0,
                "Crafting starts empty"
            );
            Check(
                data.explorationCharges.current == ChargeRules.Default.Maximum
                    && data.bossCharges.current == ChargeRules.Default.Maximum,
                "AP and BP refilled"
            );
            Check(
                data.gold == 99999
                    && catalog.materials.All(m => data.inventory.materials.Find(x => x.id == m.id)?.quantity == 99),
                "Supplies do not accumulate"
            );
            Check(
                data.codex.All(entry => entry.seen == 1) && File.ReadAllText(store.Path + ".before-unlock") == played,
                "Codex and backup are preserved"
            );
            return new { passed = checks };
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    public static Task<object> Ui() =>
        ArHunt.Editor.VerificationScope.RunAsync(async scope =>
        {
            var app = scope.App;
            var product = app.GetComponent<SignalHunterApp>();
            if (!product)
                throw new Exception("Open Signal Hunter scene");
            var property = typeof(SignalHunterApp).GetProperty("Progress");
            var previous = product.Progress;
            string dir = Path.Combine("Temp", "ProgressUi", Guid.NewGuid().ToString("N"));
            var isolated = new ProgressStore(dir, product.catalog.levelThresholds);
            property.SetValue(product, isolated);
            app.hud.PhonePreview = true;
            try
            {
                foreach (var monster in product.catalog.monsters)
                    isolated.Apply(
                        new ProgressEvent(
                            "seen:" + monster.monster.id,
                            ProgressEventKind.Seen,
                            0,
                            10000,
                            monster.monster.id
                        )
                    );
                product.Navigate(SignalHunterApp.Page.Home);
                VerifySettingsReopen(app.FlowHud, product);
                product.OpenHuntMenu();
                await ArHunt.Editor.VerificationScope.Capture("Temp/SignalHunterUi/Hunting.png");
                foreach (var page in new[] { SignalHunterApp.Page.BossStages, SignalHunterApp.Page.Codex })
                {
                    product.Navigate(page);
                    await ArHunt.Editor.VerificationScope.Capture("Temp/SignalHunterUi/" + page + ".png");
                }
                var tab = typeof(SignalHunterApp).GetField(
                    "tab",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
                );
                tab.SetValue(product, 2);
                await ArHunt.Editor.VerificationScope.Capture("Temp/SignalHunterUi/Spells.png");
                product.Navigate(SignalHunterApp.Page.Home);
                await Task.Delay(150);
                if (
                    Hidden<System.Collections.Generic.Dictionary<string, MonsterPortrait>>(product, "previews").Count
                    != 0
                )
                    throw new Exception("Codex previews retained after close");
                return new { screenshots = 4, passed = 2 };
            }
            finally
            {
                product.Navigate(SignalHunterApp.Page.Home);
                property.SetValue(product, previous);
                if (Directory.Exists(dir))
                    Directory.Delete(dir, true);
            }
        });

    static void VerifySettingsReopen(FlowHud hud, SignalHunterApp product)
    {
        const System.Reflection.BindingFlags flags =
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var tab = typeof(SettingsScreen).GetField("openTab", flags);
        var asked = typeof(SettingsScreen).GetField("leaveAsked", flags);
        var scroll = typeof(SettingsScreen).GetField("creditsScroll", flags);
        var screen = product.Settings;
        hud.OpenSettings();
        try
        {
            tab.SetValue(screen, 1);
            scroll.SetValue(screen, new Vector2(0, 100));
            hud.OpenSettings();
            if ((int)tab.GetValue(screen) != 1)
                throw new Exception("An already open settings popup lost its tab");
            hud.CloseSettings();
            hud.OpenSettings();
            if ((int)tab.GetValue(screen) != 0 || (Vector2)scroll.GetValue(screen) != Vector2.zero)
                throw new Exception("Reopening settings in the same frame retained the credits tab or scroll");
            asked.SetValue(screen, true);
            hud.CloseSettings();
            hud.OpenSettings();
            if ((bool)asked.GetValue(screen))
                throw new Exception("Reopening settings retained the previous quit confirmation");
        }
        finally
        {
            hud.CloseSettings();
        }
    }

    public static Task<object> Runtime() =>
        ArHunt.Editor.VerificationScope.RunAsync(async scope =>
        {
            var app = scope.App;
            var product = app.GetComponent<SignalHunterApp>();
            if (!product)
                throw new Exception("Open Signal Hunter scene");
            int checks = 0;
            void Check(bool value, string label)
            {
                if (!value)
                    throw new Exception(
                        label
                            + $" | canWrite={product.Progress.CanWrite} unsaved={product.Progress.HasUnsaved} error={product.Progress.LastError} path={product.Progress.Path}"
                    );
                checks++;
            }
            var property = typeof(SignalHunterApp).GetProperty("Progress");
            var previous = product.Progress;
            string dir = System.IO.Path.Combine("Temp", "ProgressRuntime", Guid.NewGuid().ToString("N"));
            var isolated = new ProgressStore(dir, product.catalog.levelThresholds);
            var originalCatalog = product.catalog;
            var testCatalog = scope.Own(UnityEngine.Object.Instantiate(originalCatalog));
            scope.Defer(() => product.catalog = originalCatalog);
            product.catalog = testCatalog;
            testCatalog.bosses[0].experienceReward = 173;
            var originalQuests = app.settings.questDatabase;
            var questData = scope.Own(UnityEngine.Object.Instantiate(originalQuests));
            scope.Defer(() => app.settings.questDatabase = originalQuests);
            questData.captureExperience = 41;
            app.settings.questDatabase = questData;
            property.SetValue(product, isolated);
            product.VerificationMode = false;
            try
            {
                Check(!product.BeginStage(2), "Stage 2 initially locked");
                app.Boss.SendMessage("OnApplicationFocus", true);
                app.Boss.SendMessage("OnApplicationPause", false);
                product.Navigate(SignalHunterApp.Page.BossStages);
                product.Back();
                Check(
                    product.CurrentPage == SignalHunterApp.Page.Home && !product.HuntMenuOpen,
                    "Boss stage back goes straight home, without the hunt choice"
                );
                product.CloseHuntMenu();
                Check(
                    product.CurrentPage == SignalHunterApp.Page.Home && !product.HuntMenuOpen,
                    "Closing the hunt choice stays on home"
                );
                var ruleOverride = scope.OverrideRules();
                try
                {
                    ruleOverride.Monster = product.catalog.monsters[1].monster;
                    var oldSurface = Surface(app);
                    var oldShadow = Hidden<GameObject>(oldSurface.GetComponent<ContactShadow>(), "shadow");
                    var oldMesh = oldShadow.GetComponent<MeshFilter>().sharedMesh;
                    var oldMaterial = oldShadow.GetComponent<Renderer>().sharedMaterial;
                    var oldTexture = app.GetComponent<MonsterPortrait>().Texture;
                    app.BeginScanning();
                    app.Restart();
                    var target = app.ActiveHuntMonster;
                    var grassSurface = Surface(app);
                    Check(
                        grassSurface != oldSurface && grassSurface.name.StartsWith(target.prefab.name),
                        "Actual hunt model switches to selected variant"
                    );
                    var rendered = grassSurface.GetComponentsInChildren<Renderer>(true)[0].sharedMaterial;
                    Check(
                        rendered.color == target.prefab.GetComponentsInChildren<Renderer>(true)[0].sharedMaterial.color,
                        "Actual hunt materials match variant"
                    );
                    await Task.Delay(150);
                    Check(
                        !oldSurface && !oldShadow && !oldMesh && !oldMaterial && !oldTexture,
                        "Replaced preview rig, shadow resources and portrait released"
                    );
                    // Selection happens once per scan: a retry keeps the monster, a new scan (BeginScanning) picks again.
                    app.Restart();
                    Check(app.ActiveHuntMonster == target, "Retry keeps the selected monster snapshot");
                    app.BeginScanning();
                    app.Restart();
                    Check(
                        app.ActiveHuntMonster != target && app.ActiveHuntMonster.id == target.id,
                        "New scan with the same ID gets a fresh bound snapshot"
                    );
                    await Task.Delay(150);
                    Check(!grassSurface, "Same ID releases previous instantiated rig");
                    var changed = scope.CopyMonster(product.catalog.monsters[1].monster);
                    changed.hunt.modelEuler = new Vector3(0, 33, 0);
                    changed.hunt.clipToBurrow = false;
                    changed.hunt.contactShadowDiameter = .31f;
                    ruleOverride.Monster = changed;
                    app.BeginScanning();
                    app.Restart();
                    var rebound = Surface(app);
                    Check(
                        Quaternion.Angle(rebound.transform.localRotation, Quaternion.Euler(changed.hunt.modelEuler))
                            < .01f
                            && !rebound.GetComponent<BurrowClip>(),
                        "Same ID rebinds orientation and clipping settings"
                    );
                    var shadowMesh = Hidden<Mesh>(rebound.GetComponent<ContactShadow>(), "mesh");
                    Check(
                        Mathf.Abs(shadowMesh.bounds.size.x - .31f) < .001f,
                        "Same ID rebinds contact shadow dimensions"
                    );
                    var invalid = UnityEngine.Object.Instantiate(product.catalog.monsters[2].monster);
                    invalid.huntProfile = null;
                    try
                    {
                        var before = app.ActiveHuntMonster;
                        var visual = Surface(app);
                        ruleOverride.Monster = invalid;
                        app.BeginScanning();
                        app.Restart();
                        Check(
                            app.ActiveHuntMonster == before && Surface(app) == visual,
                            "Invalid selection retains current model and snapshot"
                        );
                    }
                    finally
                    {
                        UnityEngine.Object.Destroy(invalid);
                    }
                }
                finally
                {
                    ruleOverride.Monster = null;
                }
                app.BeginScanning();
                app.Restart();
                Check(app.StartRound(), "Hunt starts");
                string round = app.Round.RoundId,
                    monster = app.ActiveHuntMonster.id;
                Check(isolated.Player.Data.explorationCharges.current == 4, "Exploration charged once");
                Check(
                    isolated.Player.Data.codex.Find(x => x.monsterId == monster)?.seen == 1,
                    "Seen through real start"
                );
                typeof(HuntRound)
                    .GetMethod(
                        "Finish",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
                    )
                    .Invoke(app.Round, new object[] { true });
                await Until(() => app.Boss.Active && app.Boss.Captured, "Captured combat starts");
                Check(app.Boss.Captured, "Captured combat");
                Check(
                    app.LastScore.Experience >= app.settings.questDatabase.captureExperience
                        && app.settings.questDatabase.captureExperience > 0,
                    "Positive data driven capture XP"
                );
                Check(!isolated.Results.ContainsKey("round:" + round), "Capture XP waits for the battle outcome");
                Check(app.Boss.Encounter.Monster.id == monster, "Captured combat uses selected monster");
                Check(
                    (isolated.Player.Data.codex.Find(x => x.monsterId == monster)?.captured ?? 0) == 0,
                    "Capture is not recorded before the battle is won"
                );
                for (int i = 0; i < 100 && !app.Boss.Battle.Finished; i++)
                {
                    app.Boss.Battle.Add(HandSign.Rock);
                    app.Boss.Battle.Attack(BossPart.Head);
                    app.Boss.Battle.Tick(10, DodgeDirection.Centre);
                }
                await Until(() => app.Boss.LastResult != null, "Completion published");
                Check(app.Boss.LastResult != null, "Completion published");
                Check(isolated.Player.Data.codex.Find(x => x.monsterId == monster).defeated == 1, "Defeated event");
                Check(
                    isolated.Results["round:" + round].Experience == app.LastScore.Experience
                        && isolated.Player.Data.codex.Find(x => x.monsterId == monster).captured == 1,
                    "Hunt reward and capture recorded with the won battle"
                );
                Check(isolated.Player.Data.totalExperience >= 30, "Actual monster XP");
                await Until(() => !app.Boss.Active, "Captured battle returns to exploration result without a tap");
                Check(
                    !app.Opening && app.Round.RoundId == round && app.Round.Finished,
                    "Combined result belongs to the finished exploration"
                );
                await Until(() => !product.Fading, "Exploration result fade completed");
                // The result card is the battle screen's: its rows are read where they are kept.
                object resultScreen = Hidden<object>(product, "battleScreen");
                await Until(() => Hidden<string>(resultScreen, "scoreRound") == round, "Combined result drawn");
                var rows = Hidden<System.Collections.IList>(resultScreen, "scoreRows");
                var amounts = rows.Cast<object>()
                    .ToDictionary(
                        row => (string)row.GetType().GetField("Name").GetValue(row),
                        row => (string)row.GetType().GetField("Amount").GetValue(row)
                    );
                var battleReward = isolated.Results["battle:" + app.Boss.LastResult.encounterId];
                Check(
                    amounts["받은 경험치"]
                        == "+" + (isolated.Results["round:" + round].Experience + battleReward.Experience)
                        && (battleReward.Gold == 0 || amounts["골드"] == "+" + battleReward.Gold.ToString("N0")),
                    "Result shows the combined XP and battle gold"
                );
                app.ReturnToOpening();
                Check(product.BeginStage(1), "Stage 1 entry");
                Check(isolated.Player.Data.bossCharges.current == 4, "Boss charged once");
                app.Boss.Exit();
                Check(isolated.Player.Data.bossStagesCleared == 0, "Abandon does not unlock");
                Check(product.BeginStage(1), "Reenter stage 1");
                for (int i = 0; i < 400 && !app.Boss.Battle.Finished; i++)
                {
                    var battle = app.Boss.Battle;
                    if (battle.Phase == BattlePhase.PlayerTurn)
                    {
                        battle.Add(HandSign.Rock);
                        battle.Attack(BossPart.Head);
                    }
                    battle.Tick(
                        10,
                        battle.BossDirection == DodgeDirection.Left ? DodgeDirection.Right : DodgeDirection.Left
                    );
                }
                await Until(() => app.Boss.LastResult != null, "Boss completion published");
                Check(
                    app.Boss.Battle.Phase == BattlePhase.Won && isolated.Player.Data.bossStagesCleared == 1,
                    "Victory unlocks next stage"
                );
                Check(
                    app.Boss.LastResult.bossStage == 1
                        && app.Boss.LastResult.experience == testCatalog.bosses[0].experienceReward,
                    "Stage and changed reward data reach snapshot"
                );
                string bossId = app.Boss.Encounter.Id;
                Check(
                    isolated.Results["battle:" + bossId].Experience == testCatalog.bosses[0].experienceReward,
                    "Stage XP granted from data"
                );
                app.Boss.Exit();
                Check(product.BeginStage(2), "Stage 2 now enters");
                int charge = isolated.Player.Data.bossCharges.current;
                app.Boss.Retry();
                Check(
                    isolated.Player.Data.bossCharges.current == charge - 1 && app.Boss.Encounter.BossStage == 2,
                    "Retry spends once and retains stage"
                );
                isolated.Player.Data.bossCharges.current = 0;
                isolated.Player.Data.bossCharges.lastRefillUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                string blockedId = app.Boss.Encounter.Id;
                Check(
                    !app.Boss.CanRetry && app.Boss.RetryHint.Contains("충전"),
                    "Empty retry disabled with refill hint"
                );
                app.Boss.Retry();
                Check(app.Boss.Encounter.Id == blockedId, "Blocked retry retains encounter");
                product.catalog.chargesEnabled = false;
                Check(app.Boss.CanRetry, "Charge toggle enables retry");
                app.Boss.Retry();
                Check(
                    app.Boss.Encounter.Id != blockedId && isolated.Player.Data.bossCharges.current == 0,
                    "Disabled charges do not spend on retry"
                );
                app.Boss.Exit();
                Check(
                    product.BeginStage(1) && isolated.Player.Data.bossCharges.current == 0,
                    "Disabled charges allow stage without spending"
                );
                app.Boss.Exit();
                int beforeFree = isolated.Player.Data.explorationCharges.current;
                app.BeginScanning();
                app.Restart();
                Check(app.StartRound(), "Free exploration starts");
                Check(
                    isolated.Player.Data.explorationCharges.current == beforeFree,
                    "Disabled charges do not spend on exploration"
                );
                int beforeLoss = isolated.Player.Data.totalExperience;
                typeof(HuntRound)
                    .GetMethod(
                        "Finish",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
                    )
                    .Invoke(app.Round, new object[] { false });
                await Task.Delay(150);
                Check(isolated.Player.Data.totalExperience == beforeLoss, "Failed exploration grants no growth XP");
                Check(
                    !isolated.Results.ContainsKey("round:" + app.Round.RoundId)
                        && !isolated.Player.Data.grantedSources.Contains("round:" + app.Round.RoundId),
                    "Failed exploration leaves no reward event or ID"
                );
                app.ReturnToOpening();
                product.catalog.chargesEnabled = true;
                using (var locked = new FileStream(isolated.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    property.SetValue(product, new ProgressStore(dir, product.catalog.levelThresholds));
                    Check(!product.Progress.CanWrite, "Runtime read is locked");
                }
                typeof(SignalHunterApp)
                    .GetField(
                        "retryAt",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
                    )
                    .SetValue(product, 0f);
                typeof(SignalHunterApp)
                    .GetMethod(
                        "TickProgress",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
                    )
                    .Invoke(product, null);
                Check(
                    product.Progress.CanWrite
                        && product.Progress.Player.Level == isolated.Player.Level
                        && product.Progress.Player.Data.bossStagesCleared == 1,
                    "Actual app tick recovers without reward"
                );
                property.SetValue(product, isolated);
                string recoveredRound,
                    seenAt;
                using (var locked = new FileStream(isolated.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    property.SetValue(product, new ProgressStore(dir, product.catalog.levelThresholds));
                    // The fresh in-memory profile shows AP 5 while the disk says 4: spending is locked until the file is readable.
                    app.BeginScanning();
                    app.Restart();
                    Check(
                        !app.StartRound() && app.Rules.HuntRetryHint.Contains("저장 복구"),
                        "Hunt start is locked while the save cannot be written"
                    );
                    Check(!product.BeginStage(1), "Boss entry is locked while the save cannot be written");
                }
                typeof(SignalHunterApp)
                    .GetField(
                        "retryAt",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
                    )
                    .SetValue(product, 0f);
                typeof(SignalHunterApp)
                    .GetMethod(
                        "TickProgress",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
                    )
                    .Invoke(product, null);
                Check(
                    product.Progress.CanSpend && product.Progress.Player.Data.explorationCharges.current == 4,
                    $"Recovery restores the disk budget, not the fresh one: canWrite={product.Progress.CanWrite} unsaved={product.Progress.HasUnsaved} ap={product.Progress.Player.Data.explorationCharges.current} diskAp={isolated.Player.Data.explorationCharges.current} error={product.Progress.LastError}"
                );
                app.Restart();
                Check(app.StartRound(), "Hunt starts after recovery");
                recoveredRound = app.Round.RoundId;
                seenAt = product
                    .Progress.Player.Data.codex.Find(x => x.monsterId == app.ActiveHuntMonster.id)
                    .firstSeenUtc;
                Check(
                    product.Progress.Player.Data.totalExperience == isolated.Player.Data.totalExperience
                        && product.Progress.Player.Data.explorationCharges.current == 3,
                    "Recovered progress spends one AP for the new hunt"
                );
                Check(
                    product.Progress.Player.Data.grantedSources.Count(x => x == "seen:" + recoveredRound) == 1,
                    "Seen recorded once"
                );
                Check(!string.IsNullOrEmpty(seenAt), "First seen recorded");
                isolated = product.Progress;
                var again = new ProgressStore(dir, product.catalog.levelThresholds);
                Check(again.Player.Data.totalExperience == isolated.Player.Data.totalExperience, "Runtime persisted");
                Check(
                    !app.settings.arOcclusion
                        && app.settings.handForeground
                        && app.settings.arOcclusionDepthMode
                            != UnityEngine.XR.ARSubsystems.EnvironmentDepthMode.Disabled,
                    "Signal Hunter measures depth while displaying the field and masks the hand in combat"
                );
                // The Android player uses a stable operation ID to recover a partial unlock across launches.
                // Exercise the same grant on the isolated save, leaving the real device/editor preferences alone.
                var grantUnlock = typeof(SignalHunterApp).GetMethod(
                    "UnlockEverythingForTesting",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
                );
                long beforeGold = again.Player.Data.gold;
                int beforeItems = again.Player.Data.inventory.items.Sum(item => item.quantity);
                int beforeSpells = again.Player.Data.craftedSpellIds.Count;
                property.SetValue(product, again);
                grantUnlock.Invoke(product, new object[] { false, "verification-menu" });
                var unlocked = new ProgressStore(dir, product.catalog.levelThresholds);
                Check(
                    unlocked.Player.Data.gold == beforeGold + 99999
                        && unlocked.Player.Data.bossStagesCleared == product.catalog.bosses.Length,
                    "Test boost unlocks bosses and saves gold"
                );
                Check(
                    product.catalog.recipes.All(recipe => unlocked.Player.Data.knownRecipeIds.Contains(recipe.id))
                        && product.catalog.materials.All(material =>
                            unlocked.Player.Data.inventory.materials.Any(stack =>
                                stack.id == material.id && stack.quantity >= 99
                            )
                        ),
                    "Recipes and materials available"
                );
                Check(
                    unlocked.Player.Data.inventory.items.Sum(item => item.quantity) == beforeItems
                        && unlocked.Player.Data.craftedSpellIds.Count == beforeSpells,
                    "Workbench left for manual crafting"
                );
                property.SetValue(product, unlocked);
                string saved = File.ReadAllText(unlocked.Path);
                grantUnlock.Invoke(product, new object[] { false, "verification-menu" });
                Check(
                    File.ReadAllText(unlocked.Path) == saved,
                    "Replay after restart does not duplicate any unlock reward"
                );
                return new { passed = checks };
            }
            finally
            {
                product.VerificationMode = true;
                if (app.Boss.Active)
                    app.Boss.Exit();
                app.ReturnToOpening();
                property.SetValue(product, previous);
                product.catalog = originalCatalog;
                if (Directory.Exists(dir))
                    Directory.Delete(dir, true);
            }
        });

    static T Hidden<T>(object instance, string field) =>
        (T)
            instance
                .GetType()
                .GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .GetValue(instance);

    static GameObject Surface(HuntSession app) => Hidden<GameObject>(app.boardView, "surface");

    static async Task Until(Func<bool> ready, string label)
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        while (!ready())
        {
            if (timer.ElapsedMilliseconds > 3000)
                throw new Exception(label + " timed out");
            await Task.Delay(20);
        }
    }

    public static object Core()
    {
        int n = 0;
        void Check(bool v, string label)
        {
            if (!v)
                throw new Exception(label);
            n++;
        }
        int[] thresholds = { 0, 100, 250 };
        var p = new PlayerProgress(null, thresholds);
        var first = new ProgressEvent("one", ProgressEventKind.Experience, 100, 10000);
        Check(p.Apply(first).LeveledUp && p.Level == 2, "Level up");
        Check(!p.Apply(first).Changed && p.Data.totalExperience == 100, "Duplicate");
        Check(p.Apply(new ProgressEvent("zero", ProgressEventKind.Experience, 0, 10000)).Changed, "Zero XP identity");
        bool rejected = false;
        try
        {
            p.Apply(new ProgressEvent("bad", ProgressEventKind.Experience, -1, 10000));
        }
        catch (ArgumentException)
        {
            rejected = true;
        }
        Check(rejected, "Negative XP");
        p.Apply(new ProgressEvent("cap", ProgressEventKind.Experience, int.MaxValue, 10000));
        Check(p.Data.totalExperience == int.MaxValue && p.AtMaxLevel && p.ExperienceToNextLevel == 0, "Saturation");
        var c = new ActionCharges();
        var rules = ChargeRules.Default;
        Check(c.TrySpend(10000, rules) && c.current == 4, "Spend");
        c.Refresh(10000 + rules.RefillSeconds - 1, rules);
        Check(c.current == 4, "No early refill");
        c.Refresh(10000 + rules.RefillSeconds, rules);
        Check(c.current == 5, "Refill after one interval");
        c.TrySpend(15000, rules);
        c.Refresh(14000, rules);
        var wide = new ChargeRules(8, 60);
        var roomy = new ActionCharges { current = 6, lastRefillUtc = 1000 };
        roomy.Refresh(1000 + 60 * 3, wide);
        Check(roomy.current == 8, "The rules given set the maximum and the refill time");
        Check(c.current == 4 && c.lastRefillUtc == 14000, "Backward clock");
        var replayData = new PlayerProgressData();
        replayData.explorationCharges.current = 4;
        replayData.explorationCharges.lastRefillUtc = 20000;
        new PlayerProgress(replayData, thresholds).Apply(
            new ProgressEvent("old-spend", ProgressEventKind.ExplorationSpend, 0, 10000),
            true
        );
        Check(
            replayData.explorationCharges.current == 3 && replayData.explorationCharges.lastRefillUtc == 20000,
            "Replaying an older spend keeps the newer refill clock"
        );
        string dir = System.IO.Path.Combine("Temp", "ProgressChecks", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var store = new ProgressStore(dir, thresholds);
            store.Apply(first);
            store.Apply(first);
            Check(store.Results[first.Id].LeveledUp, "Duplicate preserves original result");
            var loaded = new ProgressStore(dir, thresholds);
            Check(loaded.Player.Level == 2, "Reload");
            using (var locked = new FileStream(store.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                loaded = new ProgressStore(dir, thresholds);
                Check(!loaded.CanWrite, "Locked read");
                loaded.Apply(first);
                loaded.Apply(new ProgressEvent("two", ProgressEventKind.Experience, 50, 10001));
                Check(loaded.HasUnsaved, "Pending");
            }
            Check(!loaded.CanSpend, "Locked store cannot spend charges");
            Check(loaded.Retry() && loaded.Player.Data.totalExperience == 150, "Recovery deduplicates");
            Check(
                loaded.Results[first.Id].Changed && loaded.Results[first.Id].LeveledUp,
                "Recovery keeps the result that was shown on screen"
            );
            Check(loaded.CanSpend, "Recovered store can spend again");
            Check(new ProgressStore(dir, thresholds).Player.Data.totalExperience == 150, "Recovery disk matches");
            using (var locked = new FileStream(store.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                loaded = new ProgressStore(dir, thresholds);
            Check(loaded.Retry() && loaded.Player.Level == 2, "No reward recovery");
            File.WriteAllText(store.Path, "{\"formatVersion\":99,\"totalExperience\":900}");
            loaded = new ProgressStore(dir, thresholds);
            Check(
                !loaded.CanWrite && !loaded.Retry() && File.ReadAllText(store.Path).Contains("99"),
                "Future version preserved"
            );
            foreach (
                var future in new[]
                {
                    "{\"formatVersion\":99,\"renamedExperience\":900}",
                    "{\"formatVersion\":99,\"totalExperience\":{\"value\":900}}",
                }
            )
            {
                File.WriteAllText(store.Path, future);
                loaded = new ProgressStore(dir, thresholds);
                loaded.Apply(new ProgressEvent("pendingFuture", ProgressEventKind.Experience, 25, 10002));
                Check(
                    !loaded.CanWrite && !loaded.Retry() && File.ReadAllText(store.Path) == future,
                    "Future schema preserved before payload validation"
                );
                File.Delete(store.Path);
                File.WriteAllText(store.Path + ".bak", future);
                loaded = new ProgressStore(dir, thresholds);
                Check(
                    !loaded.CanWrite
                        && !loaded.Retry()
                        && !File.Exists(store.Path)
                        && File.ReadAllText(store.Path + ".bak") == future,
                    "Future backup is protected"
                );
            }
            int archived = Directory.GetFiles(dir, "*.corrupt-*").Length;
            File.WriteAllText(
                store.Path,
                "{\"formatVersion\":4,\"totalExperience\":5,\"gold\":0,\"knownRecipeIds\":\"abc\"}"
            );
            loaded = new ProgressStore(dir, thresholds);
            Check(
                !loaded.CanWrite && Directory.GetFiles(dir, "*.corrupt-*").Length == archived + 1,
                "Field type mismatch is archived as corrupt, never loaded as defaults"
            );
            archived = Directory.GetFiles(dir, "*.corrupt-*").Length;
            File.WriteAllText(store.Path, "broken");
            loaded = new ProgressStore(dir, thresholds);
            for (int i = 0; i < 5; i++)
                loaded.Retry();
            Check(
                !loaded.CanWrite && Directory.GetFiles(dir, "*.corrupt-*").Length == archived + 1,
                "Corrupt main with a future backup is archived once, not every retry"
            );
            File.WriteAllText(
                store.Path + ".bak",
                "{\"formatVersion\":1,\"totalExperience\":123,\"grantedSources\":[\"old\"]}"
            );
            File.WriteAllText(store.Path, "broken");
            loaded = new ProgressStore(dir, thresholds);
            Check(loaded.CanWrite && Directory.GetFiles(dir, "*.corrupt-*").Length > 0, "Corrupt archived");
            Check(
                loaded.Player.Data.totalExperience == 123 && loaded.Retry(),
                "Supported backup migrated and restored"
            );
            loaded.Player.Data.knownRecipeIds.Add("recipe");
            loaded.Player.Data.craftedSpellIds.Add("crafted");
            loaded.Apply(new ProgressEvent("stage", ProgressEventKind.BossStage, 2, 10002));
            loaded.Apply(new ProgressEvent("charge", ProgressEventKind.BossSpend, 0, 10002));
            loaded.Apply(new ProgressEvent("seen", ProgressEventKind.Seen, 0, 10002, "mole"));
            loaded.Apply(new ProgressEvent("seen", ProgressEventKind.Seen, 0, 10003, "mole"));
            Check(loaded.Retry(), "Pending writes flushed before roundtrip: " + loaded.LastError);
            var roundtripStore = new ProgressStore(dir, thresholds);
            var roundtrip = roundtripStore.Player.Data;
            Check(
                roundtrip.knownRecipeIds.Contains("recipe")
                    && roundtrip.craftedSpellIds.Contains("crafted")
                    && roundtrip.bossStagesCleared == 2
                    && roundtrip.bossCharges.current == 4
                    && roundtrip.codex.Count == 1
                    && roundtrip.codex[0].seen == 1,
                "V2 ownership, stage, charges and codex roundtrip without duplicate: "
                    + roundtripStore.LastError
                    + " / "
                    + loaded.LastError
                    + " / "
                    + File.ReadAllText(store.Path)
            );
        }
        finally
        {
            Directory.Delete(dir, true);
        }
        VerifyNestedSaveRecovery(Check);
        VerifyRepeatedSave(Check);
        var catalog = AssetDatabase.LoadAssetAtPath<SignalHunterCatalog>(
            SignalHunter.Editor.SignalHunterContentSetup.Path + "/Catalog.asset"
        );
        var settings = AssetDatabase.LoadAssetAtPath<ArHunt.GameSettings>(
            SignalHunter.Editor.SignalHunterSetup.SettingsPath
        );
        catalog.Validate(settings);
        Check(
            catalog.monsters.Length == 5
                && catalog.elements.All(e => catalog.monsters.Any(m => m.element == e))
                && catalog.bosses.Length == 4,
            "Content graph: every element has a monster and there are four boss stages"
        );
        Check(
            catalog.bosses.All(b => b.boss && !b.boss.huntProfile)
                && catalog.bosses.Select(b => b.boss).Distinct().Count() == catalog.bosses.Length
                && catalog.bosses.Select(b => b.boss.prefab).Distinct().Count() == catalog.bosses.Length,
            "Each product stage has its own boss definition and model"
        );
        Check(
            settings.questDatabase.captureExperience > 0 && settings.questDatabase.quests.All(q => q.experience > 0),
            "Positive capture and quest rewards in product assets"
        );
        var questData = UnityEngine.Object.Instantiate(
            settings.questDatabase.quests.First(q => q.condition == QuestKind.PerfectHunt)
        );
        try
        {
            questData.experience = 23;
            var quests = new QuestSet(new[] { new Quest(questData.condition, data: questData) }, 1);
            var score = RoundScore.Compute(quests, new RoundEventLog(), true, settings.questDatabase);
            Check(
                score.Experience == settings.questDatabase.captureExperience + 23,
                "Changed quest XP reaches settlement"
            );
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(questData);
        }
        ValidateBadCatalogs(catalog, settings, Check);
        Check(
            catalog.monsters.All(m => m.monster.prefab == m.monster.combatProfile.prefab),
            "Hunt and captured combat share each variant model"
        );
        var craft = AssetDatabase.LoadAssetAtPath<ArHunt.AttackSpellDefinition>(
            SignalHunter.Editor.SignalHunterSetup.Root + "/Editor/TestData/CraftSpell.asset"
        );
        Check(
            craft && !settings.attackSpells.spells.Contains(craft) && !craft.Available(100, new string[0]),
            "Craft fixture is separate and locked"
        );
        var snapshot = craft.CreateSnapshot();
        Check(
            snapshot.Acquisition == SpellAcquisition.RecipeCraft && snapshot.Damage == craft.damage,
            "Snapshot preserves acquisition and base damage"
        );
        var invalid = UnityEngine.Object.Instantiate(settings.attackSpells.spells[0]);
        var database = ScriptableObject.CreateInstance<ArHunt.AttackSpellDatabase>();
        try
        {
            invalid.damage = 0;
            invalid.unlockLevel = 99;
            database.spells = new[] { invalid };
            rejected = false;
            try
            {
                database.BuildCatalog(5, s => s.Available(1, new string[0]));
            }
            catch (InvalidOperationException)
            {
                rejected = true;
            }
            Check(rejected, "Locked malformed spell rejected before filtering");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(database);
            UnityEngine.Object.DestroyImmediate(invalid);
        }
        var spell = ScriptableObject.CreateInstance<ArHunt.AttackSpellDefinition>();
        try
        {
            spell.id = "craft";
            spell.acquisitionMode = SpellAcquisition.RecipeCraft;
            Check(!spell.Available(100, new string[0]), "Craft not unlocked by level");
            Check(spell.Available(1, new[] { "craft" }), "Craft ownership");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(spell);
        }
        var oldData = JsonUtility.FromJson<PlayerProgressData>(
            "{\"formatVersion\":1,\"totalExperience\":123,\"grantedSources\":[\"old\"]}"
        );
        var migrated = new PlayerProgress(oldData, thresholds);
        Check(
            migrated.Data.formatVersion == PlayerProgressData.CurrentVersion
                && migrated.Data.totalExperience == 123
                && migrated.Data.grantedSources.Contains("old")
                && migrated.Data.bossCharges.current == 5,
            "V1 migration"
        );
        var builder = new FloorGridBuilder(.1f, voteRule: new MaterialVoteRule(1, 1, 1, 0, 0));
        builder.Observe(new Vector3(.05f, 0, .05f), Color.green, 1, 1, FloorMaterial.Grass);
        var grid = builder.Freeze(0);
        var candidates = new[]
        {
            new MonsterSpawnCandidate("grass", new[] { FloorMaterial.Grass }, 1),
            new MonsterSpawnCandidate("other", Array.Empty<FloorMaterial>(), 1),
        };
        var selected = MonsterSelection.Select(grid, candidates, 3, 100);
        Check(
            selected != null && selected.Dominant == FloorMaterial.Grass && selected.Share == 1,
            "Dominant material and share"
        );
        Check(selected.MonsterId == MonsterSelection.Select(grid, candidates, 3, 100).MonsterId, "Seed stable");
        int preferred = 0,
            neutral = 0;
        for (int i = 0; i < 10000; i++)
        {
            if (MonsterSelection.Select(grid, candidates, 3, i).MonsterId == "grass")
                preferred++;
            if (MonsterSelection.Select(grid, candidates, 1, i).MonsterId == "grass")
                neutral++;
        }
        Check(
            Math.Abs(preferred / 10000d - .75) < .02 && Math.Abs(neutral / 10000d - .5) < .02,
            "Weighted distribution 3:1 and 1:1"
        );
        Check(MonsterSelection.Select(null, candidates, 3, 0) == null, "Empty grid fallback");
        Check(
            MonsterSelection.Select(
                grid,
                new[] { new MonsterSpawnCandidate("zero", Array.Empty<FloorMaterial>(), 0) },
                3,
                0
            ) == null,
            "Zero weights fallback"
        );
        var halo = new FloorGridBuilder(.1f, voteRule: new MaterialVoteRule(1, 1, 1, 0, 0));
        halo.Observe(new Vector3(.05f, 0, .05f), Color.green, 1, 1, FloorMaterial.Grass);
        var haloGrid = halo.Freeze(1f);
        var haloResult = MonsterSelection.Select(haloGrid, candidates, 3, 0);
        Check(
            haloGrid.Count > 1 && haloResult.Dominant == FloorMaterial.Grass && haloResult.Share == 1,
            "Unobserved walkable halo cells do not vote"
        );
        // A scanned cell whose colour was never decided carries Earth only as a stand-in: it must not vote for the soil monster.
        var unsure = new FloorGridBuilder(.1f, voteRule: new MaterialVoteRule(1, 1, 1, 0, 0));
        unsure.Observe(new Vector3(.05f, 0, .05f), Color.green, 1, 1, FloorMaterial.Grass);
        for (int i = 1; i <= 4; i++)
            unsure.Observe(new Vector3(.05f + i * .1f, 0, .05f), Color.gray, 1, 1, null);
        var unsureResult = MonsterSelection.Select(unsure.Freeze(0), candidates, 3, 0);
        Check(
            unsureResult.Dominant == FloorMaterial.Grass
                && unsureResult.Share == 1
                && unsureResult.Known == 1
                && unsureResult.Scanned == 5,
            "Scanned cells without a decided colour do not vote as Earth"
        );
        var summary = unsure.VoteSummary();
        Check(
            summary[(int)VoteOutcome.Decided] == 1 && summary[(int)VoteOutcome.NoVote] == 4,
            "The scan tells decided cells from cells no reading could vote on"
        );
        builder.Observe(new Vector3(.15f, 0, .05f), Color.blue, 1, 1, FloorMaterial.Water);
        Check(
            MonsterSelection.Select(builder.Freeze(0), candidates, 3, 0).Dominant == FloorMaterial.Water,
            "Tie uses enum order"
        );
        return new { passed = n };
    }

    static void VerifyRepeatedSave(Action<bool, string> check)
    {
        var dir = Path.GetFullPath(Path.Combine("Temp", "RepeatedProgressSave", Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(dir);
        try
        {
            const int writes = 512;
            var store = new ProgressStore(dir, new[] { 0, 100, 1000 });
            for (int i = 1; i <= writes; i++)
            {
                store.Apply(new ProgressEvent("rapid:" + i, ProgressEventKind.Experience, 1, 10000 + i, gold: 2));
                // Do not Retry here: consecutive ordinary saves must work without a fixture hiding failed writes.
                if (store.HasUnsaved)
                    throw new Exception($"Sequential write {i}/{writes} failed: {store.LastError}");
            }
            var loaded = new ProgressStore(dir, new[] { 0, 100, 1000 });
            check(
                loaded.Player.Data.totalExperience == writes
                    && loaded.Player.Data.gold == writes * 2
                    && loaded.Player.Data.grantedSources.Count == writes,
                "512 consecutive rewards persist exactly once without retries"
            );
            var backup = JsonUtility.FromJson<PlayerProgressData>(File.ReadAllText(store.Path + ".bak"));
            check(
                backup.totalExperience == writes - 1
                    && backup.gold == (writes - 1) * 2
                    && backup.grantedSources.Count == writes - 1,
                "Replacement backup is exactly the previous committed state"
            );
            string previous = File.ReadAllText(store.Path);
            using (var locked = new FileStream(store.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                store.Apply(new ProgressEvent("locked", ProgressEventKind.Experience, 1, 20000));
                check(
                    store.HasUnsaved
                        && !store.CanSpend
                        && store.LastError.Contains("replace main file")
                        && store.LastError.Contains("0x"),
                    "Persistent replacement failure remains pending with operation and error code"
                );
            }
            check(
                File.ReadAllText(store.Path) == previous
                    && store.Retry()
                    && new ProgressStore(dir, new[] { 0, 100, 1000 }).Player.Data.totalExperience == writes + 1,
                "Failed replacement leaves committed data intact and retries once after unlock"
            );
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    static void VerifyNestedSaveRecovery(Action<bool, string> check)
    {
        var dir = Path.GetFullPath(Path.Combine("Temp", "NestedSaveRecovery", Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(dir);
        try
        {
            var data = new PlayerProgressData { totalExperience = 777, gold = 90 };
            data.inventory.materials.Add(new OwnedQuantity { id = "claw", quantity = 12 });
            data.inventory.items.Add(new OwnedQuantity { id = "vest", quantity = 1 });
            data.inventory.equipped.Add(new EquipmentSelection { slotId = "body", itemId = "vest" });
            data.bossCharges.current = 2;
            data.bossCharges.lastRefillUtc = 10000;
            data.codex.Add(
                new MonsterCodexEntry
                {
                    monsterId = "mole",
                    seen = 3,
                    captured = 1,
                    defeated = 1,
                    firstSeenUtc = "2026-01-01T00:00:00Z",
                }
            );
            data.grantedSources.Add("old");
            data.knownRecipeIds.Add("vest_recipe");
            data.craftedSpellIds.Add("spell");
            string valid = JsonUtility.ToJson(data),
                path = Path.Combine(dir, "progress.json");
            var cases = new (string path, string json)[]
            {
                ("inventory.materials", "{}"),
                ("inventory.items", "\"broken\""),
                ("inventory.equipped", "5"),
                ("inventory.materials[0]", "null"),
                ("inventory.materials[0].id", "17"),
                ("inventory.materials[0].quantity", "\"12\""),
                ("inventory.items[0].quantity", "2147483648"),
                ("inventory.equipped[0].slotId", "true"),
                ("inventory.equipped[0].itemId", "{}"),
                ("bossCharges.current", "\"broken\""),
                ("bossCharges.current", "-1"),
                ("bossCharges.current", "null"),
                ("explorationCharges.lastRefillUtc", "false"),
                ("bossCharges.lastRefillUtc", "9223372036854775808"),
                ("codex[0]", "[]"),
                ("codex[0].seen", "\"3\""),
                ("codex[0].captured", "2147483648"),
                ("codex[0].defeated", "-1"),
                ("codex[0].monsterId", "42"),
                ("codex[0].firstSeenUtc", "123"),
                ("knownRecipeIds[0]", "{}"),
                ("craftedSpellIds[0]", "null"),
                ("grantedSources[0]", "true"),
                ("bossStagesCleared", "2147483648"),
                ("gold", "9223372036854775808"),
            };
            {
                // A charge count above the current Maximum is a stale value, not corruption: it loads and is clamped.
                var document = Newtonsoft.Json.Linq.JObject.Parse(valid);
                document.SelectToken("bossCharges.current").Replace(Newtonsoft.Json.Linq.JToken.Parse("6"));
                File.Delete(path + ".bak");
                File.WriteAllText(path, document.ToString());
                int archived = Directory.GetFiles(dir, "*.corrupt-*").Length;
                var store = new ProgressStore(dir, new[] { 0, 100, 1000 });
                check(
                    store.CanWrite
                        && !store.HasUnsaved
                        && Directory.GetFiles(dir, "*.corrupt-*").Length == archived
                        && store.Player.Data.totalExperience == 777,
                    "Charge count above Maximum loads as a valid save"
                );
                store.Player.Data.bossCharges.Refresh(20000, store.Player.Charges);
                check(
                    store.Player.Data.bossCharges.current == store.Player.Charges.Maximum,
                    "Stale charge count is clamped to Maximum on refresh"
                );
            }
            foreach (var sample in cases)
            {
                var document = Newtonsoft.Json.Linq.JObject.Parse(valid);
                document.SelectToken(sample.path).Replace(Newtonsoft.Json.Linq.JToken.Parse(sample.json));
                string corrupt = document.ToString();
                int archived = Directory.GetFiles(dir, "*.corrupt-*").Length;
                File.WriteAllText(path + ".bak", valid);
                File.WriteAllText(path, corrupt);
                var store = new ProgressStore(dir, new[] { 0, 100, 1000 });
                check(
                    store.CanWrite && store.HasUnsaved && !store.CanSpend && store.Player.Data.totalExperience == 777,
                    sample.path + ": corrupt main loads backup with spending blocked until repaired"
                );
                check(
                    Directory.GetFiles(dir, "*.corrupt-*").Length == archived + 1 && File.ReadAllText(path) == corrupt,
                    sample.path + ": corrupt evidence preserved before save"
                );
                check(
                    store.Retry() && store.CanSpend && File.ReadAllText(path + ".bak") == valid,
                    sample.path + ": recovery does not overwrite the good backup"
                );
                store.Apply(new ProgressEvent("after-recovery", ProgressEventKind.Experience, 1, 10001));
                var reloaded = new ProgressStore(dir, new[] { 0, 100, 1000 });
                var restored = reloaded.Player.Data;
                check(
                    !store.HasUnsaved
                        && restored.totalExperience == 778
                        && restored.gold == 90
                        && restored.inventory.materials[0].quantity == 12
                        && restored.inventory.equipped[0].itemId == "vest"
                        && restored.bossCharges.current == 2
                        && restored.codex[0].seen == 3
                        && restored.knownRecipeIds.Contains("vest_recipe")
                        && restored.craftedSpellIds.Contains("spell")
                        && reloaded.Player.Granted("old"),
                    sample.path + ": ownership, charges and rewards survive subsequent save/reload: " + store.LastError
                );
            }
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    static void ValidateBadCatalogs(SignalHunterCatalog original, GameSettings settings, Action<bool, string> check)
    {
        void Reject(Action<SignalHunterCatalog> change, string label)
        {
            var copy = UnityEngine.Object.Instantiate(original);
            try
            {
                change(copy);
                bool rejected = false;
                try
                {
                    copy.Validate(settings);
                }
                catch (InvalidOperationException)
                {
                    rejected = true;
                }
                check(rejected, label);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(copy);
            }
        }
        var item = UnityEngine.Object.Instantiate(original.items.First(i => i.kind == ItemKind.Consumable));
        var recipe = UnityEngine.Object.Instantiate(original.recipes.First());
        try
        {
            item.kind = (ItemKind)999;
            Reject(c => c.items = new[] { item }, "Unknown item category rejected");
            item.kind = ItemKind.Consumable;
            item.bonusHealth = 12;
            var warning = UnityEngine.Object.Instantiate(original);
            try
            {
                warning.items = original.items.Select(i => i.id == item.id ? item : i).ToArray();
                // Recipes that craft the replaced item would reference an unregistered result; keep the rest.
                warning.recipes = warning
                    .recipes.Where(r => !r.resultItem || warning.items.Contains(r.resultItem))
                    .ToArray();
                warning.startingRecipes = warning.startingRecipes.Where(r => warning.recipes.Contains(r)).ToArray();
                // The same for the starting supplies: the replaced item is no longer a registered one.
                warning.startingItems = warning.startingItems.Where(s => warning.items.Contains(s.item)).ToArray();
                warning.Validate(settings);
                check(
                    warning.ValidationWarnings().Count == 1,
                    "Consumable equipment data warns without blocking startup"
                );
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(warning);
            }
            recipe.ingredients = new[]
            {
                new Ingredient { material = original.materials[0], amount = 0 },
            };
            Reject(c => c.recipes = new[] { recipe }, "Zero ingredient rejected");
            recipe.ingredients = new[]
            {
                new Ingredient { material = original.materials[0] },
                new Ingredient { material = original.materials[0] },
            };
            Reject(c => c.recipes = new[] { recipe }, "Duplicate ingredient rejected");
            recipe.resultSpell = settings.attackSpells.spells[0];
            Reject(c => c.recipes = new[] { recipe }, "Conflicting recipe results rejected");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(item);
            UnityEngine.Object.DestroyImmediate(recipe);
        }
        Reject(c => c.items = new[] { original.items[0], original.items[0] }, "Duplicate item ID rejected");
        Reject(c => c.relations = new[] { new ElementRelation() }, "Null relation endpoints rejected");
        Reject(
            c =>
                c.bosses = new[]
                {
                    new BossStage { stage = 2, boss = original.bosses[0].boss },
                },
            "Noncontiguous stage rejected"
        );
        Reject(
            c =>
                c.monsters = new[]
                {
                    new MonsterEntry
                    {
                        monster = settings.huntTarget,
                        drops = new[]
                        {
                            new MaterialDrop { material = original.materials[0], chance = float.NaN },
                        },
                    },
                },
            "Nonfinite drop probability rejected"
        );
        Reject(
            c =>
                c.monsters = new[]
                {
                    new MonsterEntry
                    {
                        monster = settings.huntTarget,
                        preferredFloors = new[] { FloorMaterial.Grass, FloorMaterial.Grass },
                    },
                },
            "Duplicate preferred floor rejected"
        );
        Reject(c => c.recipes = null, "Missing catalog list rejected");
    }
}
