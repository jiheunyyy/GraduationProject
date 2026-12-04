using System;
using System.Collections.Generic;
using System.IO;
using ArHunt.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace SignalHunter
{
    /// <summary>Owns pending events as well as disk state; recovery always replaces the live model.</summary>
    public sealed class ProgressStore
    {
        public string Path { get; }
        readonly int[] levels;
        readonly int health,
            perLevel;
        readonly ChargeRules chargeRules;
        readonly List<ProgressEvent> pending = new List<ProgressEvent>();
        public readonly Dictionary<string, ExperienceGrant> Results = new Dictionary<string, ExperienceGrant>();
        public PlayerProgress Player { get; private set; }
        public bool CanWrite { get; private set; }
        public bool HasUnsaved { get; private set; }

        /// <summary>Charges may only be spent while the disk state is known and fully written; otherwise a fresh
        /// in-memory profile would hand out the full budget again and recovery could only honour the overspend.</summary>
        public bool CanSpend => CanWrite && !HasUnsaved;
        public string LastError { get; private set; }
        bool mainValid;

        // A corrupt file is archived once per store instance; Read() runs every retry while the store cannot write.
        bool mainArchived,
            backupArchived;

        public ProgressStore(
            string directory,
            int[] thresholds,
            int baseHealth = 100,
            int healthPerLevel = 10,
            ChargeRules? charges = null
        )
        {
            Path = System.IO.Path.Combine(directory, "progress.json");
            levels = (int[])thresholds.Clone();
            health = baseHealth;
            perLevel = healthPerLevel;
            chargeRules = charges ?? ChargeRules.Default;
            Player = Model(Read());
        }

        // Every model of this save is made with the same rules.
        PlayerProgress Model(PlayerProgressData data) =>
            new PlayerProgress(data, levels, health, perLevel, chargeRules);

        PlayerProgressData Parse(string json, out bool migrated)
        {
            migrated = false;
            JObject document;
            try
            {
                // Keep JSON strings as strings (notably codex timestamps) while checking the declared schema.
                using (
                    var reader = new JsonTextReader(new StringReader(json))
                    {
                        DateParseHandling = DateParseHandling.None,
                    }
                )
                {
                    document = JObject.Load(
                        reader,
                        new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error }
                    );
                    while (reader.Read())
                        if (reader.TokenType != JsonToken.Comment)
                            throw new FormatException("The progress JSON is followed by another value.");
                }
            }
            catch (JsonException e)
            {
                throw new FormatException("The progress JSON is malformed.", e);
            }
            var version = document["formatVersion"];
            if (version == null || version.Type != JTokenType.Integer)
                throw new FormatException("The progress has no version.");
            // Future schemas may rename or change every field other than their version header.
            if (version.Value<long>() > PlayerProgressData.CurrentVersion)
                throw new NotSupportedException("The progress is of a newer version.");
            if (version.Value<long>() < 1)
                throw new FormatException("The progress version is not supported.");
            ValidateInteger(document, "totalExperience", int.MaxValue, required: true);
            ValidateInteger(document, "gold", long.MaxValue, required: version.Value<long>() >= 4);
            // JsonUtility silently falls back to defaults on a type mismatch, which would then be saved over the
            // original and its backup. Known fields present in a supported version must carry their declared shape.
            ValidateSavedFields(document);
            var data = JsonUtility.FromJson<PlayerProgressData>(json);
            Model(data);
            migrated = version.Value<long>() < PlayerProgressData.CurrentVersion;
            return data;
        }

        static FormatException InvalidField(JToken token, string name = null) =>
            new FormatException("Malformed progress field: " + (name ?? token?.Path));

        static JToken Field(JObject owner, string name, JTokenType type, bool nullable = false)
        {
            var token = owner[name];
            if (token == null || (nullable && token.Type == JTokenType.Null))
                return null;
            if (token.Type != type)
                throw InvalidField(token);
            return token;
        }

        static void ValidateInteger(JObject owner, string name, long maximum, bool required = false)
        {
            var token = Field(owner, name, JTokenType.Integer);
            if (token == null)
            {
                if (required)
                    throw InvalidField(owner, name);
                return;
            }
            // Range-check before JsonUtility: overflowing integers can otherwise wrap or fall back to zero.
            if (
                !long.TryParse(
                    token.ToString(),
                    System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out long value
                )
                || value < 0
                || value > maximum
            )
                throw InvalidField(token);
        }

        static IEnumerable<JObject> ObjectEntries(JObject owner, string name)
        {
            var list = Field(owner, name, JTokenType.Array, nullable: true);
            if (list == null)
                yield break;
            foreach (var entry in list)
            {
                if (!(entry is JObject obj))
                    throw InvalidField(entry);
                yield return obj;
            }
        }

        static void ValidateSavedFields(JObject document)
        {
            // Missing/null collections remain compatible with older saves; present values and their entries
            // must match the schema at every level. Unknown fields are ignored for compatibility.
            foreach (var name in new[] { "grantedSources", "knownRecipeIds", "craftedSpellIds" })
            {
                var list = Field(document, name, JTokenType.Array, nullable: true);
                if (list != null)
                    foreach (var entry in list)
                        if (entry.Type != JTokenType.String)
                            throw InvalidField(entry);
            }
            ValidateInteger(document, "bossStagesCleared", int.MaxValue);
            foreach (var entry in ObjectEntries(document, "codex"))
            {
                Field(entry, "monsterId", JTokenType.String);
                Field(entry, "firstSeenUtc", JTokenType.String, nullable: true);
                foreach (var name in new[] { "seen", "captured", "defeated" })
                    ValidateInteger(entry, name, int.MaxValue);
            }
            foreach (var name in new[] { "explorationCharges", "bossCharges" })
            {
                var charges = Field(document, name, JTokenType.Object, nullable: true) as JObject;
                if (charges == null)
                    continue;
                // Shape only: a charge count above the current Maximum is not corruption (the constant may be
                // lowered later); ActionCharges.Refresh clamps it on first use.
                ValidateInteger(charges, "current", int.MaxValue);
                ValidateInteger(charges, "lastRefillUtc", long.MaxValue);
            }
            var inventory = Field(document, "inventory", JTokenType.Object, nullable: true) as JObject;
            if (inventory == null)
                return;
            foreach (var name in new[] { "materials", "items" })
            foreach (var entry in ObjectEntries(inventory, name))
            {
                Field(entry, "id", JTokenType.String);
                ValidateInteger(entry, "quantity", int.MaxValue);
            }
            foreach (var entry in ObjectEntries(inventory, "equipped"))
            {
                Field(entry, "slotId", JTokenType.String);
                Field(entry, "itemId", JTokenType.String);
            }
            var carried = Field(inventory, "carried", JTokenType.Array, nullable: true);
            if (carried != null)
                foreach (var entry in carried)
                    if (entry.Type != JTokenType.String)
                        throw InvalidField(entry);
        }

        PlayerProgressData Read()
        {
            CanWrite = false;
            mainValid = false;
            try
            {
                if (File.Exists(Path))
                {
                    string json = File.ReadAllText(Path);
                    try
                    {
                        var value = Parse(json, out bool migrated);
                        CanWrite = mainValid = true;
                        HasUnsaved = migrated;
                        LastError = null;
                        mainArchived = backupArchived = false;
                        return value;
                    }
                    catch (NotSupportedException)
                    {
                        throw;
                    }
                    catch (ArgumentException)
                    {
                        ArchiveMain();
                    }
                    catch (FormatException)
                    {
                        ArchiveMain();
                    }
                }
                if (File.Exists(Path + ".bak"))
                {
                    string json = File.ReadAllText(Path + ".bak");
                    try
                    {
                        var value = Parse(json, out _);
                        CanWrite = true;
                        HasUnsaved = true;
                        mainArchived = backupArchived = false;
                        return value;
                    }
                    catch (NotSupportedException)
                    {
                        throw;
                    }
                    catch (ArgumentException)
                    {
                        ArchiveBackup();
                    }
                    catch (FormatException)
                    {
                        ArchiveBackup();
                    }
                }
                CanWrite = true;
                HasUnsaved = File.Exists(Path);
                return null;
            }
            catch (Exception e)
            {
                LastError = e.Message;
                return null;
            }
        }

        void ArchiveMain()
        {
            if (mainArchived)
                return;
            File.Copy(Path, Path + ".corrupt-" + Guid.NewGuid().ToString("N"));
            mainArchived = true;
        }

        void ArchiveBackup()
        {
            if (backupArchived)
                return;
            File.Copy(Path + ".bak", Path + ".bak.corrupt-" + Guid.NewGuid().ToString("N"));
            backupArchived = true;
        }

        /// <summary>Drops result-screen entries whose IDs start with any of the prefixes (the screens that showed them are gone).</summary>
        public void ForgetResults(params string[] prefixes)
        {
            var stale = new List<string>();
            foreach (var id in Results.Keys)
            foreach (var prefix in prefixes)
                if (id.StartsWith(prefix, StringComparison.Ordinal))
                {
                    stale.Add(id);
                    break;
                }
            foreach (var id in stale)
                Results.Remove(id);
        }

        public ExperienceGrant Apply(ProgressEvent e)
        {
            var result = Player.Apply(e);
            if (!result.Changed)
                return result;
            Results[e.Id] = result;
            pending.Add(e);
            HasUnsaved = true;
            if (CanWrite)
                Save();
            return result;
        }

        public bool Retry()
        {
            if (!CanWrite)
            {
                var disk = Read();
                if (!CanWrite)
                    return false;
                var merged = Model(disk);
                // A result screen that is still open keeps the text it showed; only IDs never shown get the merged outcome.
                foreach (var e in pending)
                {
                    var result = merged.Apply(e, true);
                    if (!Results.ContainsKey(e.Id))
                        Results[e.Id] = result;
                }
                Player = merged;
                HasUnsaved = true;
            }
            return !HasUnsaved || Save();
        }

        public CraftStatus CraftAvailability(CraftRecipe recipe) =>
            !CanWrite || HasUnsaved ? CraftStatus.StorageUnavailable : recipe.Check(Player.Data);

        PlayerProgress Candidate() =>
            Model(JsonUtility.FromJson<PlayerProgressData>(JsonUtility.ToJson(Player.Data)));

        // A candidate's data may have been changed directly (a craft, the starting supplies), so what is published is
        // a model read from that data again: its lookup of granted IDs then matches the saved list.
        bool Commit(PlayerProgress candidate)
        {
            if (!Write(candidate.Data))
                return false;
            Player = Model(candidate.Data);
            return true;
        }

        /// <summary>
        /// The charges as they stand at the given time. Refilling follows from the clock alone, so it is worked out
        /// here, where the save is owned, and takes no write of its own: the refilled count goes to disk with the
        /// next change.
        /// </summary>
        public ActionCharges ExplorationCharges(long now) => Refilled(Player.Data.explorationCharges, now);

        public ActionCharges BossCharges(long now) => Refilled(Player.Data.bossCharges, now);

        ActionCharges Refilled(ActionCharges charges, long now)
        {
            charges.Refresh(now, chargeRules);
            return charges;
        }

        /// <summary>How many charges a full row holds (the orbs the menu draws).</summary>
        public int ChargeMaximum => chargeRules.Maximum;

        /// <summary>Seconds until the next charge comes back; 0 when the row is full.</summary>
        public long SecondsToNextCharge(ActionCharges charges, long now) =>
            charges.SecondsToNextCharge(now, chargeRules);

        /// <summary>
        /// Recipes a hunter knows without having found them. They take no save write: they are added to the live
        /// model - again after a recovery replaced it - and reach the disk with the next ordinary save.
        /// </summary>
        public void KnowRecipes(IEnumerable<string> recipeIds)
        {
            var known = Player.Data.knownRecipeIds;
            foreach (string id in recipeIds)
                if (!known.Contains(id))
                    known.Add(id);
        }

        /// <summary>
        /// What a new hunter starts with: gold and a few consumables, already in the hunt bag. Given once per save -
        /// the grant's ID is its ledger entry - and only while the save can be written, so that a save which cannot
        /// be read yet is not handed a second set. Returns whether the save has its supplies.
        /// </summary>
        public bool GrantStartingSupplies(long gold, IEnumerable<LootStack> items)
        {
            if (Player.Granted(RewardIds.StartingSupplies))
                return true;
            if (!CanSpend)
                return false;
            var candidate = Candidate();
            var data = candidate.Data;
            data.gold += Math.Min(Math.Max(0, gold), long.MaxValue - data.gold);
            foreach (var item in items)
            {
                var stack = data.inventory.items.Find(i => i.id == item.Id);
                if (stack == null)
                    data.inventory.items.Add(new OwnedQuantity { id = item.Id, quantity = item.Quantity });
                else
                    stack.quantity = (int)Math.Min(int.MaxValue, (long)stack.quantity + item.Quantity);
                Equipment.Carry(data.inventory, item.Id, true);
            }
            data.grantedSources.Add(RewardIds.StartingSupplies);
            return Commit(candidate);
        }

#if UNITY_EDITOR || SIGNAL_TEST_UNLOCK
        public bool PrepareTestInstall(string installId, SignalHunterCatalog catalog, long now)
        {
            if (string.IsNullOrWhiteSpace(installId))
                throw new ArgumentException("Missing installation identifier", nameof(installId));
            if (!CanSpend)
                return false;
            string marker = RewardIds.TestInstall(installId);
            if (Player.Granted(marker))
                return true;

            var candidate = Candidate();
            var data = candidate.Data;
            data.inventory = new PlayerInventoryData();
            data.craftedSpellIds.Clear();
            data.gold = 0;
            data.explorationCharges = new ActionCharges { current = chargeRules.Maximum, lastRefillUtc = now };
            data.bossCharges = new ActionCharges { current = chargeRules.Maximum, lastRefillUtc = now };
            var supplies = new LootReward(
                System.Array.ConvertAll(catalog.materials, material => new LootStack(material.id, 99)),
                System.Array.ConvertAll(catalog.recipes, recipe => recipe.id)
            );
            int experience = Math.Max(0, levels[levels.Length - 1] - data.totalExperience);
            candidate.Apply(
                new ProgressEvent(marker, ProgressEventKind.Experience, experience, now, gold: 99999, loot: supplies)
            );
            foreach (var stage in catalog.bosses)
                data.bossStagesCleared = Math.Max(data.bossStagesCleared, stage.stage);
            foreach (var entry in catalog.monsters)
                if (!data.codex.Exists(seen => seen.monsterId == entry.monster.id))
                    candidate.Apply(
                        new ProgressEvent(
                            RewardIds.TestCodex(entry.monster.id),
                            ProgressEventKind.Seen,
                            0,
                            now,
                            entry.monster.id
                        )
                    );

            // Commit the installation marker and reset together so a relaunch cannot erase later play twice.
            if (File.Exists(Path) && !File.Exists(Path + ".before-unlock"))
                File.Copy(Path, Path + ".before-unlock");
            return Commit(candidate);
        }
#endif

        public EquipStatus TryEquip(string slotId, string itemId)
        {
            if (!CanWrite || HasUnsaved)
                return EquipStatus.StorageUnavailable;
            var candidate = Candidate();
            var result = Equipment.Apply(candidate.Data.inventory, slotId, itemId);
            if (result != EquipStatus.Completed)
                return result;
            return Commit(candidate) ? EquipStatus.Completed : EquipStatus.SaveFailed;
        }

        public EquipStatus TryCarry(string itemId, bool carry)
        {
            if (!CanWrite || HasUnsaved)
                return EquipStatus.StorageUnavailable;
            var candidate = Candidate();
            var result = Equipment.Carry(candidate.Data.inventory, itemId, carry);
            if (result != EquipStatus.Completed)
                return result;
            return Commit(candidate) ? EquipStatus.Completed : EquipStatus.SaveFailed;
        }

        public CraftStatus TryCraft(CraftRecipe recipe, string operationId)
        {
            if (string.IsNullOrWhiteSpace(operationId))
                throw new ArgumentException("Craft operation ID required");
            if (Player.Granted(RewardIds.Craft(operationId)))
                return CraftStatus.Duplicate;
            var available = CraftAvailability(recipe);
            if (available != CraftStatus.Ready)
                return available;
            var candidate = Candidate();
            var result = recipe.Apply(candidate.Data, operationId);
            if (result != CraftStatus.Completed)
                return result;
            // Publish only after the full cost and result snapshot has reached disk.
            // Failed crafts are not pending rewards and must never be silently replayed by Retry().
            return Commit(candidate) ? CraftStatus.Completed : CraftStatus.SaveFailed;
        }

        bool Save()
        {
            if (!CanWrite)
                return false;
            if (!Write(Player.Data))
            {
                HasUnsaved = true;
                return false;
            }
            HasUnsaved = false;
            pending.Clear();
            return true;
        }

        bool Write(PlayerProgressData data)
        {
            if (!CanWrite)
                return false;
            string operation = "create directory";
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
                operation = "write temporary file";
                File.WriteAllText(Path + ".tmp", JsonUtility.ToJson(data, true));
                if (File.Exists(Path))
                {
                    // Let the same replacement operation preserve the previous good main file. A separate
                    // Copy followed immediately by Replace intermittently fails on Windows (0x80070497).
                    // A corrupt main must never replace the good backup used to recover this store.
                    operation = "replace main file";
                    ReplaceMain();
                }
                else
                {
                    operation = "move new main file";
                    File.Move(Path + ".tmp", Path);
                }
                mainValid = true;
                LastError = null;
                return true;
            }
            catch (Exception e)
            {
                LastError = $"{operation}: {e.GetType().Name} (0x{e.HResult:X8}) {e.Message}";
                return false;
            }
        }

        // Windows refuses the swap while another process (a virus scanner, the search indexer) briefly holds the main
        // file open. Both failures below leave the main and the temporary file exactly as they were, so the same call
        // is made again a moment later; anything else, or a file still held after the last attempt, is reported.
        const int UnableToRemoveReplaced = unchecked((int)0x80070497),
            SharingViolation = unchecked((int)0x80070020),
            ReplaceAttempts = 4;

        void ReplaceMain()
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    File.Replace(Path + ".tmp", Path, mainValid ? Path + ".bak" : null);
                    return;
                }
                catch (IOException e)
                    when (attempt < ReplaceAttempts
                        && (e.HResult == UnableToRemoveReplaced || e.HResult == SharingViolation)
                    )
                {
                    System.Threading.Thread.Sleep(15 * attempt);
                }
            }
        }
    }
}
