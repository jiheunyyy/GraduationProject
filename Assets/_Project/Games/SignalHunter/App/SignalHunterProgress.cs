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
        public ProgressStore Progress { get; private set; }
        float retryAt;
        Vector2 listScroll;
        string notice = "";

        public EncounterRewards Rewards { get; private set; }

        /// <summary>This game's screen text (the catalog names the asset).</summary>
        SignalText Words => catalog.text;
        string StorageHint => Words.progress.storageBusy;

        readonly Dictionary<string, MonsterPortrait> previews = new Dictionary<string, MonsterPortrait>();

        void ClearPreviews()
        {
            foreach (var p in previews.Values)
                if (p)
                {
                    p.gameObject.SetActive(false);
                    Destroy(p.gameObject);
                }
            previews.Clear();
        }

        Texture Preview(MonsterDefinition monster)
        {
            if (!previews.TryGetValue(monster.id, out var portrait))
            {
                var go = new GameObject("Codex portrait");
                go.transform.SetParent(transform, false);
                go.transform.position = new Vector3(0, -1000 - 100 * previews.Count, 0);
                portrait = go.AddComponent<MonsterPortrait>();
                portrait.Initialize(monster.Portrait, monster.portrait, false);
                portrait.Calm = true;
                previews.Add(monster.id, portrait);
            }
            return portrait.Use();
        }

        static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        void InitializeProgress()
        {
            if (!catalog)
                throw new InvalidOperationException("Signal Hunter catalog required");
            catalog.Validate(session.settings);
            foreach (var warning in catalog.ValidationWarnings())
                Debug.LogWarning(warning, catalog);
            Progress = new ProgressStore(
                session.StorageDirectory,
                catalog.levelThresholds,
                catalog.baseHealth,
                catalog.healthPerLevel,
                catalog.Charges
            );
            Rewards = new EncounterRewards(RecordProgress);
            var fallback = session.settings.huntTarget;
            FallbackMonster = fallback;
            // What the session asks of the game, it asks of the hunter the game runs on (see SignalHunterHunter).
            session.SelectMonster = (grid, seed) => Hunter.SelectMonster(grid, seed);
            // Shown once the field is confirmed: what the floor is, and whom it favours (the choice itself stays a draw).
            session.FieldNote = () => Hunter.FieldNote;
            session.PlayerRules = EquippedPlayerRules;
            session.BattleDrops = (monster, stage) => Hunter.Drops(monster, stage);
            session.BattleElementRules = (monster, stage) => Hunter.Elements(monster, stage);
            session.SpellAvailable = spell => Hunter.Knows(spell);
            session.BattleResultText = id => RewardText(RewardIds.Battle(id));
            session.HuntResultText = id => RewardText(RewardIds.Round(id));
            session.CanRetryBoss = () => Hunter.CanRetryBoss;
            session.BossRetryHint = () =>
                !Progress.CanSpend ? StorageHint : ChargeHint(Progress.BossCharges(Now), "BP");
            session.HuntRetryHint = () =>
                !Progress.CanSpend ? StorageHint : ChargeHint(Progress.ExplorationCharges(Now), "AP");
            session.HuntRetryText = () => Words.common.retry;
            session.BossRetryText = () => Words.common.retry;
            session.BossRestarted = id =>
            {
                if (catalog.chargesEnabled)
                    RecordProgress(new ProgressEvent(RewardIds.BossSpend(id), ProgressEventKind.BossSpend, 0, Now));
            };
            session.CanStartHunt = round => Hunter.CanStartHunt;
            session.HuntStarted += OnHuntStarted;
            session.ExperienceRewardReady += OnRoundReward;
            session.Capture.Unavailable += OnCapturedBattleUnavailable;
            session.Capture.Hold = HoldCapturedBattle;
            session.HuntInventorySource = () => Hunter.Supplies();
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
            if (session.hud)
                session.hud.PhonePreview = true;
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

        string UnlockEverythingForTesting(bool craft, string run)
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

        string RewardText(string id)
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

        string ChargeHint(ActionCharges charges, string label)
        {
            long seconds = Progress.SecondsToNextCharge(charges, Now);
            return string.Format(Words.progress.chargeShort, label, seconds / 60, seconds % 60);
        }

        void TickProgress()
        {
            if (Progress != null)
                Hunter.Tick();
        }

        // The saved hunter's part of a frame: the starting kit, and writes that are still owed to the disk.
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
                PlayerPrefs.SetString(session.PreferenceKey("TestUnlocked"), testInstallId);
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

        void StopProgress()
        {
            ClearPreviews();
            Hunter.Flush();
            if (session)
            {
                session.HuntStarted -= OnHuntStarted;
                session.ExperienceRewardReady -= OnRoundReward;
                session.Capture.Unavailable -= OnCapturedBattleUnavailable;
                session.Capture.Hold = null;
                session.HuntItemUsed -= OnHuntItemUsed;
                session.HuntAbandoned -= OnHuntAbandoned;
                // Every hook InitializeProgress gave the session goes back with the game: a session that outlives
                // this component must not keep calling into it.
                session.SelectMonster = null;
                session.FieldNote = null;
                session.PlayerRules = null;
                session.BattleDrops = null;
                session.BattleElementRules = null;
                session.SpellAvailable = null;
                session.BattleResultText = session.HuntResultText = null;
                session.CanRetryBoss = null;
                session.BossRetryHint = session.HuntRetryHint = session.HuntRetryText = session.BossRetryText = null;
                session.BossRestarted = null;
                session.CanStartHunt = null;
                session.HuntInventorySource = null;
                if (session.Boss)
                    session.Boss.Completed -= OnBattleCompleted;
            }
        }

        void RecordProgress(ProgressEvent progressEvent) => Hunter.Record(progressEvent);

        // A hunt given up ends as a battle given up does: with the jingle of a loss, back on the menu.
        void OnHuntAbandoned() => SignalAudio.Play("lose");

        string floorTendency = "";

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
            SignalAudio.Play(completion.outcome == EncounterOutcome.Won ? "win" : "lose");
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
                    notice = why;
                return false;
            }
            return true;
        }

        public bool BeginStage(int stage)
        {
            if (!StageAllowed(stage) || !CameraAllowed(() => BeginStage(stage)))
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

        // A tapped tile opens its detail in place of the grid; the X returns to the grid.
        Action<Rect> detail;
        const int Columns = 4;

        // Item cells are about as tall as they are wide on a phone (a bag of square slots); portraits get a little more room.
        const float CellGap = 8,
            ScrollGutter = 25,
            ItemCell = 108,
            PortraitCell = 128;

        static float GridHeight(int count, float cellHeight) =>
            (count + Columns - 1) / Columns * (cellHeight + CellGap) - CellGap;

        /// <summary>Cells of a bag that fills its room: what is owned, then empty slots down to the bottom of the sheet.</summary>
        static int FillCells(int count, float height, float cellHeight) =>
            Mathf.Max((count + Columns - 1) / Columns, Mathf.FloorToInt((height + CellGap) / (cellHeight + CellGap)))
            * Columns;

        /// <summary>Cell width of a grid in the given room: full width while everything fits, a gutter for the scrollbar once it does not.</summary>
        static float CellWidth(float width, float height, int count, float cellHeight) =>
            (width - (GridHeight(count, cellHeight) > height + .5f ? ScrollGutter : 0) - CellGap * (Columns - 1))
            / Columns;

        /// <summary>Four-column grid; scrolls only when it is taller than the room. Returns the y just below it.</summary>
        float Grid(float x, float y, float width, float height, int count, float cellHeight, Action<int, Rect> cell)
        {
            float content = GridHeight(count, cellHeight),
                w = CellWidth(width, height, count, cellHeight);
            bool scrolls = content > height + .5f;
            float shown = scrolls ? Mathf.Max(100, height) : content;
            listScroll = GUI.BeginScrollView(
                new Rect(x, y, width, shown),
                listScroll,
                new Rect(0, 0, scrolls ? width - ScrollGutter : width, content)
            );
            for (int i = 0; i < count; i++)
                cell(i, new Rect(i % Columns * (w + CellGap), i / Columns * (cellHeight + CellGap), w, cellHeight));
            GUI.EndScrollView();
            return y + shown;
        }

        /// <summary>One grid tile: picture area on top, caption below, optional corner badge. Returns true when tapped.</summary>
        // The icon is the sprite set on the content's own asset; iconId (a file of Presentation/SignalIcons) is the fallback and names the fixed pictures (lock, empty slot).
        bool Tile(
            Rect r,
            string caption,
            Texture picture = null,
            bool silhouette = false,
            Sprite sprite = null,
            string iconId = null,
            string glyph = null,
            Color? glyphColor = null,
            string badge = null,
            string mark = null,
            Color? stripe = null,
            bool selected = false,
            bool dim = false,
            bool clickable = true
        )
        {
            bool clicked = SignalSkin.Card(r, selected, clickable);
            // Picture on top, caption under it, both clear of the card's bottom lip.
            // With an element stripe on top, the picture starts below it with a little air between the two.
            var art = stripe.HasValue
                ? new Rect(r.x + 8, r.y + 20, r.width - 16, r.height - 58)
                : new Rect(r.x + 6, r.y + 6, r.width - 12, r.height - 44);
            if (stripe.HasValue)
                CozyGui.Box(new Rect(r.x + 8, r.y + 8, r.width - 16, 6), stripe.Value, 3);
            if (picture)
            {
                var color = GUI.color;
                GUI.color = silhouette ? Color.black : Color.white;
                GUI.DrawTexture(art, picture, ScaleMode.ScaleToFit, true);
                GUI.color = color;
            }
            else if (glyph != null)
            {
                float s = Mathf.Min(art.width, art.height);
                var circle = new Rect(art.center.x - s / 2, art.center.y - s / 2, s, s);
                // Colour pixel icons stand on the card by themselves; the tinted disc only backs the letter fallback.
                var icon = sprite ? sprite.texture : SignalSkin.Icon(iconId);
                if (icon)
                    SignalSkin.DrawIcon(circle, icon, dim);
                else
                {
                    CozyGui.Circle(circle, dim ? new Color(.82f, .78f, .7f) : glyphColor ?? SignalSkin.Gold);
                    CozyGui.Title(
                        circle,
                        glyph,
                        22,
                        dim ? SignalSkin.InkSoft : SignalSkin.Ink,
                        TextAnchor.MiddleCenter,
                        true
                    );
                }
            }
            SignalSkin.Text(
                new Rect(r.x + 4, r.yMax - 38, r.width - 8, 26),
                caption,
                14,
                dim,
                TextAnchor.MiddleCenter,
                !dim
            );
            if (!string.IsNullOrEmpty(badge))
            {
                var b = new Rect(r.xMax - 44, r.y + 6, 38, 22);
                CozyGui.Box(b, SignalSkin.Track, 8);
                CozyGui.Text(b, badge, 14, SignalSkin.Light, TextAnchor.MiddleCenter, true);
            }
            if (!string.IsNullOrEmpty(mark))
            {
                // What the tile is in use for (taken along), at the corner opposite the count so that both are read.
                var m = new Rect(r.x + 6, r.y + 6, 38, 22);
                CozyGui.Box(m, SignalSkin.Gold, 8);
                CozyGui.Text(m, mark, 14, SignalSkin.Ink, TextAnchor.MiddleCenter, true);
            }
            return clicked;
        }

        static string Glyph(string name) => string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1);

        /// <summary>An element as a chip of the detail card: its name on its colour (grey for none).</summary>
        (string text, Color? color) ElementChip(ElementDefinition element) =>
            (
                element ? element.displayName : Words.common.noElement,
                element ? element.color : new Color(.86f, .84f, .8f)
            );

        void DrawCatalogPage(float x, float y, float width, float height)
        {
            var data = Progress.Player.Data;
            var area = new Rect(x, y, width, height);
            if (CurrentPage == Page.Crafting)
            {
                DrawCrafting(x, y, width, height);
                return;
            }
            if (CurrentPage == Page.Inventory)
            {
                switch ((InventoryTab)tab)
                {
                    case InventoryTab.Equipment:
                        DrawEquipment(x, y, width, height);
                        break;
                    case InventoryTab.Items:
                        DrawItems(x, y, width, height);
                        break;
                    default:
                        DrawMaterialBag(x, y, width, height, data);
                        break;
                }
                return;
            }
            switch ((CodexTab)tab)
            {
                case CodexTab.Monsters:
                    DrawMonsterCodex(x, y, width, height, data);
                    break;
                case CodexTab.Bosses:
                    DrawBossCodex(x, y, width, height, data);
                    break;
                default:
                    DrawSpellCodex(x, y, width, height, data);
                    break;
            }
        }

        // The inventory's materials tab.
        void DrawMaterialBag(float x, float y, float width, float height, PlayerProgressData data)
        {
            // A bag of slots: owned stacks first, empty slots after, so it reads as a bag even when nearly empty.
            var owned = data
                .inventory.materials.Select(m =>
                    (
                        id: m.id,
                        icon: catalog.Material(m.id)?.icon,
                        name: catalog.Material(m.id)?.displayName ?? m.id,
                        count: m.quantity,
                        text: catalog.Material(m.id)?.description,
                        color: new Color(.8f, .9f, .7f)
                    )
                )
                .ToArray();
            float hint = owned.Length == 0 ? 48 : 0;
            int slots = FillCells(owned.Length, height - hint, ItemCell);
            float below = Grid(x, y, width, height - hint, slots, ItemCell, (i, r) =>
            {
                if (i >= owned.Length)
                {
                    SignalSkin.Slot(r);
                    return;
                }
                var o = owned[i];
                if (
                    Tile(
                        r,
                        o.name,
                        sprite: o.icon,
                        iconId: o.id,
                        glyph: Glyph(o.name),
                        glyphColor: o.color,
                        badge: "×" + o.count
                    )
                )
                    detail = StackDetail(o.id, o.icon, o.name, o.count, o.text);
            });
            if (owned.Length == 0)
            {
                SignalSkin.Text(
                    new Rect(x, below + 8, width, 40),
                    Words.inventory.noMaterials,
                    16,
                    true,
                    TextAnchor.MiddleCenter
                );
            }
        }

        // The codex's monsters tab: a silhouette until the monster has been met.
        void DrawMonsterCodex(float x, float y, float width, float height, PlayerProgressData data)
        {
            var monsters = catalog.monsters.OrderBy(m => m.order).ToArray();
            int found = monsters.Count(m => data.codex.Any(c => c.monsterId == m.monster.id));
            SignalSkin.Text(
                new Rect(x, y, width, 26),
                string.Format(Words.codex.found, found, monsters.Length),
                16,
                true,
                TextAnchor.MiddleLeft
            );
            Grid(x, y + 32, width, height - 32, monsters.Length, PortraitCell, (i, r) =>
            {
                var m = monsters[i];
                var entry = data.codex.Find(c => c.monsterId == m.monster.id);
                if (
                    Tile(
                        r,
                        entry == null ? "???" : m.monster.displayName,
                        Preview(m.monster),
                        entry == null,
                        stripe: entry == null ? (Color?)null
                            : m.element ? m.element.color
                            : (Color?)null,
                        dim: entry == null,
                        clickable: entry != null
                    )
                )
                    detail = MonsterDetail(m, entry);
            });
        }

        // The codex's bosses tab.
        void DrawBossCodex(float x, float y, float width, float height, PlayerProgressData data)
        {
            // A boss counts as found once its stage is cleared: until then it is a silhouette with no name, and a
            // tap opens nothing. That its stage has opened does not show it here (the list of stages does that).
            SignalSkin.Text(
                new Rect(x, y, width, 26),
                string.Format(
                    Words.codex.found,
                    catalog.bosses.Count(b => b.stage <= data.bossStagesCleared),
                    catalog.bosses.Length
                ),
                16,
                true,
                TextAnchor.MiddleLeft
            );
            Grid(x, y + 32, width, height - 32, catalog.bosses.Length, PortraitCell, (i, r) =>
            {
                var b = catalog.bosses[i];
                bool cleared = b.stage <= data.bossStagesCleared;
                if (
                    Tile(
                        r,
                        cleared ? b.displayName : "???",
                        Preview(b.boss),
                        !cleared,
                        badge: string.Format(Words.common.stage, b.stage),
                        stripe: cleared && b.element ? b.element.color : (Color?)null,
                        dim: !cleared,
                        clickable: cleared
                    )
                )
                    detail = BossDetail(b, cleared);
            });
        }

        // The codex's spells tab: a lock until the spell is learnt by level or by crafting.
        void DrawSpellCodex(float x, float y, float width, float height, PlayerProgressData data)
        {
            var spells = session
                .settings.attackSpells.spells.OrderBy(s => s.unlockLevel)
                .ThenBy(s => s.sequence.Length)
                .ToArray();
            int usable = spells.Count(s => s.Available(Progress.Player.Level, data.craftedSpellIds));
            SignalSkin.Text(
                new Rect(x, y, width, 26),
                string.Format(Words.codex.learned, usable, spells.Length),
                16,
                true,
                TextAnchor.MiddleLeft
            );
            Grid(x, y + 32, width, height - 32, spells.Length, ItemCell, (i, r) =>
            {
                var s = spells[i];
                bool available = s.Available(Progress.Player.Level, data.craftedSpellIds);
                var element = catalog.elements.FirstOrDefault(e => e.id == s.elementId);
                var recipe = catalog.RecipeFor(s);
                string locked =
                    s.acquisitionMode == SpellAcquisition.Level
                        ? string.Format(Words.codex.atLevel, s.unlockLevel)
                        : Words.codex.byCrafting;
                // A spell shows its own picture; the stripe keeps its element readable at a glance.
                if (
                    Tile(
                        r,
                        available ? s.displayName : "???",
                        sprite: available ? s.icon : null,
                        iconId: available ? (element ? "element_" + element.id : "element_none") : "lock",
                        glyph: available ? s.sequence.Length.ToString() : "?",
                        glyphColor: element ? element.color : new Color(.9f, .88f, .82f),
                        badge: available ? null : locked,
                        stripe: available && element ? element.color : (Color?)null,
                        dim: !available
                    )
                )
                    detail = SpellDetail(s);
            });
        }

        /// <summary>Where a recipe is learnt, as a sentence for the codex: the first boss stage that drops it, else the first monster.</summary>
        string RecipeSource(RecipeDefinition recipe)
        {
            var stage = recipe ? catalog.bosses.FirstOrDefault(b => b.recipeDrops.Any(d => d.recipe == recipe)) : null;
            if (stage != null)
                return string.Format(Words.codex.recipeFromStage, stage.stage);
            var entry = recipe
                ? catalog.monsters.FirstOrDefault(m => m.recipeDrops.Any(d => d.recipe == recipe))
                : null;
            return entry != null
                ? string.Format(Words.codex.recipeFromMonster, entry.monster.displayName)
                : Words.codex.recipeFromMonsters;
        }

        public string CraftGoldText(RecipeDefinition recipe) =>
            string.Format(Words.crafting.goldCost, Progress.Player.Data.gold, recipe.goldCost)
            + (recipe.CanAffordGold(Progress.Player.Data.gold) ? "" : " " + Words.crafting.lacking);
    }
}
