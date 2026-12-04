using System;
using System.Collections.Generic;
using System.Linq;
using ArHunt;
using ArHunt.Core;
using UnityEngine;

namespace SignalHunter
{
    public sealed partial class SignalHunterApp
    {
        public SignalHunterCatalog catalog;
        public ProgressStore Progress { get; internal set; }
        internal float retryAt;

        public EncounterRewards Rewards { get; private set; }

        /// <summary>This game's screen text (the catalog names the asset).</summary>
        internal SignalText Words => catalog.text;
        internal string StorageHint => Words.progress.storageBusy;

        internal static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        void InitializeProgress()
        {
            if (!catalog)
                throw new InvalidOperationException("Signal Hunter catalog required");
            catalog.Validate(session.settings);
            foreach (var warning in catalog.ValidationWarnings())
                Debug.LogWarning(warning, catalog);
            Progress = new ProgressStore(
                GameIdentity.StorageOf(session.gameIdentity),
                catalog.levelThresholds,
                catalog.baseHealth,
                catalog.healthPerLevel,
                catalog.Charges
            );
            Rewards = new EncounterRewards(RecordProgress);
            var fallback = session.settings.huntTarget;
            FallbackMonster = fallback;
            // What the session asks of the game, it asks of these rules (see SignalHunterRules).
            session.Rules = rules = new SignalHunterRules(this);
            session.BossRestarted += OnBossRestarted;
            session.HuntStarted += OnHuntStarted;
            session.Settlement.ExperienceRewardReady += OnRoundReward;
            session.Capture.Unavailable += OnCapturedBattleUnavailable;
            session.Capture.Hold = fade.HoldCapture;
            session.HuntItemUsed += OnHuntItemUsed;
            session.HuntAbandoned += OnHuntAbandoned;
            EnsureStartingKit();
        }

        /// <summary>The hunt's bag for the saved inventory as it is now (see PlayerLoadout.HuntSupplies).</summary>
        public HuntInventory HuntSupplies() => PlayerLoadout.HuntSupplies(Progress.Player.Data.inventory, catalog);

        // Used means spent, whatever the hunt's outcome. Saved through the reward path (queued and retried on failure).
        void OnHuntItemUsed(HuntRound round, string itemId) =>
            RecordProgress(
                new ProgressEvent(
                    RewardIds.ItemUse(round.RoundId, Guid.NewGuid().ToString("N")),
                    ProgressEventKind.ItemUse,
                    0,
                    Now,
                    itemId
                )
            );

        /// <summary>
        /// What a hunter has from the start: the starting recipes (known without a save write, so they are given
        /// again after a recovery replaced the player model) and, once per save, the starting gold and consumables.
        /// </summary>
        void EnsureStartingKit()
        {
            Progress.KnowRecipes(catalog.startingRecipes.Where(recipe => recipe).Select(recipe => recipe.id));
            if (!startingSuppliesGiven)
                startingSuppliesGiven = Progress.GrantStartingSupplies(
                    catalog.startingGold,
                    catalog.startingItems.Select(s => new LootStack(s.item.id, s.quantity))
                );
        }

        // Asked of the save once it answers yes; until then (a save that cannot be written yet) every tick asks again.
        bool startingSuppliesGiven;

        void Start()
        {
            session.Boss.Completed += OnBattleCompleted;
            // On a PC the exploration shows the phone's screens too (the bare developer overlay is not this game's UI).
            if (session.Hud)
                session.Hud.PhonePreview = true;
        }

        /// <summary>
        /// Development aid: opens everything on this save, through the same paths the game uses - top level (all
        /// level spells), gold, every material and recipe, every boss stage and the whole codex. With
        /// <paramref name="craft"/> it also crafts every recipe once (consumables five times); without, the
        /// workbench is left to try by hand, crafted spells included. The save file is copied aside first (once).
        /// F9 on a PC opens without crafting, Shift+F9 with.
        /// </summary>
        public string UnlockEverythingForTesting(bool craft = true) =>
            UnlockEverythingForTesting(craft, Guid.NewGuid().ToString("N"));

        internal string UnlockEverythingForTesting(bool craft, string run)
        {
            if (!Hunter.Saves || !Progress.CanSpend)
                return "지금은 저장할 수 없어요";
            string backup = Progress.Path + ".before-unlock";
            if (System.IO.File.Exists(Progress.Path) && !System.IO.File.Exists(backup))
                System.IO.File.Copy(Progress.Path, backup);
            var loot = new LootReward(
                catalog.materials.Where(m => m).Select(m => new LootStack(m.id, 99)),
                catalog.recipes.Where(r => r).Select(r => r.id)
            );
            Progress.Apply(
                new ProgressEvent(
                    "test-unlock:" + run,
                    ProgressEventKind.Experience,
                    catalog.levelThresholds[catalog.levelThresholds.Length - 1],
                    Now,
                    null,
                    99999,
                    loot
                )
            );
            int crafted = 0;
            if (craft)
                foreach (var recipe in catalog.recipes.Where(r => r))
                    for (
                        int n = 0,
                            times = recipe.resultSpell
                            || recipe.resultItem && recipe.resultItem.kind != ItemKind.Consumable
                                ? 1
                                : 5;
                        n < times;
                        n++
                    )
                        if (
                            Progress.TryCraft(recipe.CraftRules(), "test-unlock:" + run + ":" + recipe.id + ":" + n)
                            == CraftStatus.Completed
                        )
                            crafted++;
            foreach (var stage in catalog.bosses)
                Progress.Apply(
                    new ProgressEvent(
                        "bossStage:test-unlock:" + run + ":" + stage.stage,
                        ProgressEventKind.BossStage,
                        stage.stage,
                        Now
                    )
                );
            foreach (var entry in catalog.monsters)
                Progress.Apply(
                    new ProgressEvent(
                        "seen:test-unlock:" + run + ":" + entry.monster.id,
                        ProgressEventKind.Seen,
                        0,
                        Now,
                        entry.monster.id
                    )
                );
            var d = Progress.Player.Data;
            return $"Lv.{Progress.Player.Level}, {d.gold:N0} G, 재료 {d.inventory.materials.Count}종, 제작 {crafted}회, 제작법 {d.knownRecipeIds.Count}개, 보스 {d.bossStagesCleared}단계, 도감 {d.codex.Count}종";
        }

        internal string RewardText(string id)
        {
            if (!Progress.Results.TryGetValue(id, out var grant))
                return "";
            if (!grant.Changed)
                return Words.progress.alreadyGranted;
            return string.Format(Words.progress.experience, grant.Experience)
                + (
                    grant.LeveledUp
                        ? "\n" + string.Format(Words.progress.levelUp, grant.LevelBefore, grant.LevelAfter)
                        : ""
                )
                + (RewardIds.IsBattle(id) ? "\n" + string.Format(Words.progress.gold, grant.Gold) : "")
                + LootText(grant.Loot);
        }

        string LootText(LootReward loot)
        {
            if (loot == null || loot.IsEmpty)
                return "";
            var lines = loot
                .Materials.Select(m =>
                    $"{catalog.Material(m.Id)?.displayName ?? m.Id} ×{m.Quantity}"
                )
                .Concat(
                    loot.Recipes.Select(id =>
                        string.Format(Words.progress.recipeGained, catalog.Recipe(id)?.displayName ?? id)
                    )
                );
            return "\n" + string.Join("\n", lines);
        }

        internal string ChargeHint(ActionCharges charges, string label)
        {
            long seconds = Progress.SecondsToNextCharge(charges, Now);
            return string.Format(Words.progress.chargeShort, label, seconds / 60, seconds % 60);
        }

        internal void TickProgress()
        {
            if (Progress != null && Hunter.Saves)
                TickSavedProgress();
        }

        // A frame of keeping the save up: the starting kit, and writes that are still owed to the disk.
        void TickSavedProgress()
        {
            EnsureStartingKit();
            if (Time.unscaledTime >= retryAt)
            {
                retryAt = Time.unscaledTime + 2;
                Progress.Retry();
            }
#if SIGNAL_TEST_UNLOCK && UNITY_ANDROID && !UNITY_EDITOR
            if (
                session.Opening
                && CurrentPage != Page.Title
                && !testUnlockComplete
                && Progress.CanSpend
                && Time.unscaledTime >= testUnlockRetryAt
            )
                TryUnlockTestMenu();
#endif
        }

#if SIGNAL_TEST_UNLOCK && UNITY_ANDROID && !UNITY_EDITOR
        bool testUnlockComplete;
        float testUnlockRetryAt;
        string testInstallId;

        void TryUnlockTestMenu()
        {
            testUnlockRetryAt = Time.unscaledTime + 2;
            try
            {
                if (testInstallId == null)
                {
                    using var activity = AndroidPlatform.Activity();
                    using var manager = activity.Call<AndroidJavaObject>("getPackageManager");
                    using var package = manager.Call<AndroidJavaObject>("getPackageInfo", Application.identifier, 0);
                    long updated = package.Get<long>("lastUpdateTime");
                    if (updated <= 0)
                        return;
                    testInstallId =
                        Application.buildGUID
                        + "-"
                        + updated.ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
                bool prepared = Progress.Player.Granted(RewardIds.TestInstall(testInstallId));
                if (!Progress.PrepareTestInstall(testInstallId, catalog, Now))
                    return;
                PlayerPrefs.SetString(GameIdentity.KeyOf(session.gameIdentity, "TestUnlocked"), testInstallId);
                PlayerPrefs.Save();
                testUnlockComplete = true;
                var data = Progress.Player.Data;
                Debug.Log(
                    $"[TestUnlock] install={testInstallId} reset={!prepared} AP={data.explorationCharges.current} BP={data.bossCharges.current} items={data.inventory.items.Count} recipes={data.knownRecipeIds.Count}"
                );
            }
            catch (AndroidJavaException error)
            {
                Debug.LogWarning("[TestUnlock] " + error.Message);
            }
            catch (System.IO.IOException error)
            {
                Debug.LogWarning("[TestUnlock] " + error.Message);
            }
            catch (UnauthorizedAccessException error)
            {
                Debug.LogWarning("[TestUnlock] " + error.Message);
            }
        }
#endif

        void OnApplicationPause(bool pause)
        {
            if (pause)
                Hunter.Flush();
        }

        SignalHunterRules rules;

        void OnBossRestarted(string encounterId)
        {
            if (catalog.chargesEnabled)
                RecordProgress(
                    new ProgressEvent(RewardIds.BossSpend(encounterId), ProgressEventKind.BossSpend, 0, Now)
                );
        }

        void StopProgress()
        {
            portraits?.Clear();
            Hunter.Flush();
            if (session)
            {
                session.HuntStarted -= OnHuntStarted;
                session.Settlement.ExperienceRewardReady -= OnRoundReward;
                session.Capture.Unavailable -= OnCapturedBattleUnavailable;
                session.Capture.Hold = null;
                session.HuntItemUsed -= OnHuntItemUsed;
                session.HuntAbandoned -= OnHuntAbandoned;
                session.BossRestarted -= OnBossRestarted;
                // The rules go back with the game: a session that outlives this component must not keep calling
                // into it, and answers with the engine's own rules from here on.
                if (ReferenceEquals(session.Rules, rules))
                    session.Rules = null;
                if (session.Boss)
                    session.Boss.Completed -= OnBattleCompleted;
            }
        }

        void RecordProgress(ProgressEvent progressEvent) =>
            celebrations.NoteLevelUp(Hunter.Record(progressEvent));

        // A hunt given up ends as a battle given up does: with the jingle of a loss, back on the menu.
        void OnHuntAbandoned() => SignalAudio.Play(SignalSound.Lose);

        void OnHuntStarted(HuntRound round)
        {
            // The result screens that showed the previous round's rewards are gone.
            Hunter.Forget(RewardIds.RoundPrefix, RewardIds.BattlePrefix);
            Rewards.StartHunt(round.RoundId, session.ActiveHuntMonster.id, catalog.chargesEnabled, Now);
        }

        void OnRoundReward(string id, int xp)
        {
            if (session.Round.Phase == RoundPhase.Won)
                Rewards.HoldCapture(id, session.ActiveHuntMonster.id, xp);
            else
                Rewards.ClearCapture();
        }

        void OnCapturedBattleUnavailable(string roundId) => Rewards.GrantCapture(roundId, Now);

        void OnBattleCompleted(BattleCompletion completion)
        {
            SignalAudio.Play(completion.outcome == EncounterOutcome.Won ? SignalSound.Win : SignalSound.Lose);
            Rewards.CompleteBattle(completion, Now);
        }

        /// <summary>Whether the stage can be entered now; when it cannot for a reason worth telling, the notice says why.</summary>
        bool StageAllowed(int stage)
        {
            if (
                !session.Opening
                || PopupOpen
                || session.Boss.Active
                || stage < 1
                || stage > catalog.bosses.Length
            )
                return false;
            if (Hunter.StageRefused(stage, out string why))
            {
                if (why != null)
                    menu.Notice = why;
                return false;
            }
            return true;
        }

        public bool BeginStage(int stage)
        {
            if (!StageAllowed(stage) || !cameraGate.Allowed(() => BeginStage(stage)))
                return false;
            var selected = catalog.bosses[stage - 1];
            Hunter.Forget(RewardIds.BattlePrefix);
            session.Boss.BeginStage(selected.boss, selected.stage, selected.experienceReward, selected.goldReward);
            if (session.Boss.Active)
                afterOpening = Page.BossStages;
            if (session.Boss.Active && catalog.chargesEnabled)
                RecordProgress(
                    new ProgressEvent(RewardIds.BossSpend(session.Boss.Encounter.Id), ProgressEventKind.BossSpend, 0, Now)
                );
            return session.Boss.Active;
        }
    }
}
