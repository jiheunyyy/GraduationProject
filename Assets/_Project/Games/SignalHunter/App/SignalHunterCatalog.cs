using System;
using System.Collections.Generic;
using System.Linq;
using ArHunt;
using ArHunt.Core;
using UnityEngine;

namespace SignalHunter
{
    [Serializable]
    public sealed class MaterialDrop
    {
        public MaterialAsset material;
        public int minimum = 1,
            maximum = 1;
        public float chance = 1;
    }

    [Serializable]
    public sealed class RecipeDrop
    {
        public RecipeDefinition recipe;
        public float chance = 1;
    }

    [Serializable]
    public sealed class MonsterEntry
    {
        public MonsterDefinition monster;
        public ElementDefinition element;
        public FloorMaterial[] preferredFloors = Array.Empty<FloorMaterial>();
        public float weight = 1;
        public MaterialDrop[] drops = Array.Empty<MaterialDrop>();
        public RecipeDrop[] recipeDrops = Array.Empty<RecipeDrop>();
        public string description;
        public int order;
    }

    [Serializable]
    public sealed class BossStage
    {
        public int stage;
        public MonsterDefinition boss;
        public string displayName;

        [TextArea]
        public string description;
        public ElementDefinition element;
        public int experienceReward;

        [Min(0)]
        public int goldReward;
        public MaterialDrop[] drops = Array.Empty<MaterialDrop>();
        public RecipeDrop[] recipeDrops = Array.Empty<RecipeDrop>();
    }

    [Serializable]
    public sealed class ElementRelation
    {
        public ElementDefinition attacker,
            defender;
        public bool strong = true;
    }

    [Serializable]
    public struct StartingItem
    {
        public ItemDefinition item;

        [Min(1)]
        public int quantity;
    }

    [CreateAssetMenu(menuName = "Signal Hunter/Catalog")]
    public sealed class SignalHunterCatalog : ScriptableObject
    {
        public SignalPresentation presentation = new SignalPresentation();
        // A catalog asset states its own thresholds; a new one starts with a single level until it does.
        public int[] levelThresholds = { 0 };
        public int baseHealth = 100,
            healthPerLevel = 10;
        public bool chargesEnabled = true;

        [Min(1), Tooltip("AP와 BP를 각각 몇 개까지 가질 수 있는지.")]
        public int chargeMaximum = 5;

        [Min(1), Tooltip("AP·BP 하나가 다시 차는 데 걸리는 시간(초).")]
        public int chargeRefillSeconds = 600;

        public ChargeRules Charges => new ChargeRules(chargeMaximum, chargeRefillSeconds);
        public float preferredFloorBonus = 3,
            strongMultiplier = 1.5f,
            weakMultiplier = .5f;
        public ArmorElementAggregation armorElementAggregation = ArmorElementAggregation.Average;
        public ElementDefinition[] elements = Array.Empty<ElementDefinition>();
        public ElementRelation[] relations = Array.Empty<ElementRelation>();
        public MaterialAsset[] materials = Array.Empty<MaterialAsset>();
        public ItemDefinition[] items = Array.Empty<ItemDefinition>();
        public RecipeDefinition[] recipes = Array.Empty<RecipeDefinition>();
        public EquipmentSlotDefinition[] equipmentSlots = Array.Empty<EquipmentSlotDefinition>();

        [Tooltip("새 계정이 처음부터 알고 있는 제작법. 아이템을 지급하지는 않습니다.")]
        public RecipeDefinition[] startingRecipes = Array.Empty<RecipeDefinition>();

        [Tooltip("처음 한 번 보여 주는 길잡이와 설명서의 문구.")]
        public GuideBook guides;

        [Tooltip("이 게임의 화면에 나오는 문구. 코드는 여기 적힌 문구만 보여 줍니다.")]
        public SignalText text;

        [Min(0), Tooltip("새 계정이 처음에 한 번 받는 골드.")]
        public int startingGold;

        [Tooltip("새 계정이 처음에 한 번 받는 소모품. 받은 채로 사냥 가방에 들어 있습니다.")]
        public StartingItem[] startingItems = Array.Empty<StartingItem>();

        [Header("소리 (기존 몰이의 UI 효과음 0.3 기준)")]
        [Range(0, 1), Tooltip("메뉴 효과음 음량. 몰이의 uiVolume과 같은 수준으로 둡니다.")]
        public float effectVolume = .12f;

        [Range(0, 1), Tooltip("메뉴 배경음악 음량. 효과음보다 충분히 작게 둡니다.")]
        public float musicVolume = .08f;
        public MonsterEntry[] monsters = Array.Empty<MonsterEntry>();
        public BossStage[] bosses = Array.Empty<BossStage>();

        static bool Finite(float n) => !float.IsNaN(n) && !float.IsInfinity(n);

        public List<string> ValidationWarnings()
        {
            var warnings = new List<string>();
            if (items == null)
                return warnings;
            foreach (var item in items)
                if (
                    item
                    && item.kind == ItemKind.Consumable
                    && (
                        item.damageReductionPercent != 0
                        || item.bonusHealth != 0
                        || item.attackBonusPercent != 0
                        || item.equipmentSlot
                        || item.element
                    )
                )
                    warnings.Add(item.id + ": 소모품의 장비 수치는 적용되지 않습니다.");
            return warnings;
        }

        public float Multiplier(ElementDefinition a, ElementDefinition b)
        {
            if (!a || !b)
                return 1;
            var r = relations.FirstOrDefault(x => x.attacker == a && x.defender == b);
            return r == null ? 1
                : r.strong ? strongMultiplier
                : weakMultiplier;
        }

        /// <summary>Resolve saved IDs without dropping unknown content from the player's save.</summary>
        public List<string> InventoryReferenceErrors(PlayerInventoryData inventory)
        {
            var errors = new List<string>();
            if (inventory == null)
            {
                errors.Add("Inventory missing");
                return errors;
            }
            try
            {
                inventory.NormalizeAndValidate();
            }
            catch (ArgumentException error)
            {
                errors.Add(error.Message);
                return errors;
            }
            foreach (var stack in inventory.materials)
                if (!materials.Any(m => m && m.id == stack.id))
                    errors.Add("Unknown owned material: " + stack.id);
            foreach (var stack in inventory.items)
                if (!items.Any(i => i && i.id == stack.id))
                    errors.Add("Unknown owned item: " + stack.id);
            foreach (var equipped in inventory.equipped)
            {
                var slot = equipmentSlots.FirstOrDefault(s => s && s.id == equipped.slotId);
                var item = items.FirstOrDefault(i => i && i.id == equipped.itemId);
                if (!slot || !item || item.kind != ItemKind.Equipment || item.equipmentSlot != slot)
                    errors.Add("Incompatible equipped item: " + equipped.slotId + " / " + equipped.itemId);
            }
            return errors;
        }

        /// <summary>Refuses a catalog the game cannot run on, naming the first fault found.</summary>
        public void Validate(GameSettings settings)
        {
            Need(text, "Signal Hunter catalog requires a screen text asset.");
            new PlayerProgress(null, levelThresholds, baseHealth, healthPerLevel);
            ValidateTables(settings);
            ValidateSlotsAndElements();
            ValidateItems();
            ValidateRecipes(settings);
            ValidateMonsters(settings);
            ValidateBosses();
            ValidateStart();
            ValidateSpells(settings);
        }

        static void Need(bool ok, string text)
        {
            if (!ok)
                throw new InvalidOperationException(text);
        }

        static void NeedUniqueIds(IEnumerable<string> ids)
        {
            var set = new HashSet<string>();
            foreach (var id in ids)
                Need(!string.IsNullOrWhiteSpace(id) && set.Add(id), "Missing or duplicate catalog ID: " + id);
        }

        /// <summary>The lists exist, the spells and multipliers are sound, and no list repeats an ID.</summary>
        void ValidateTables(GameSettings settings)
        {
            Need(settings && settings.attackSpells, "Settings and spells required");
            Need(
                elements != null
                    && relations != null
                    && materials != null
                    && items != null
                    && recipes != null
                    && monsters != null
                    && bosses != null
                    && equipmentSlots != null,
                "Catalog lists cannot be null"
            );
            Need(
                settings.attackSpells.ValidationErrors(settings.playerBattle.maximumCombo).Count == 0,
                "Invalid spell catalog"
            );
            Need(
                Finite(preferredFloorBonus)
                    && preferredFloorBonus > 0
                    && Finite(strongMultiplier)
                    && strongMultiplier > 0
                    && Finite(weakMultiplier)
                    && weakMultiplier > 0,
                "Invalid multipliers"
            );
            NeedUniqueIds(elements.Select(x => x ? x.id : null));
            NeedUniqueIds(materials.Select(x => x ? x.id : null));
            NeedUniqueIds(items.Select(x => x ? x.id : null));
            NeedUniqueIds(recipes.Select(x => x ? x.id : null));
            NeedUniqueIds(monsters.Select(x => x?.monster ? x.monster.id : null));
            NeedUniqueIds(equipmentSlots.Select(x => x ? x.id : null));
            Need(
                Enum.IsDefined(typeof(ArmorElementAggregation), armorElementAggregation),
                "Invalid armor aggregation rule"
            );
        }

        void ValidateSlotsAndElements()
        {
            foreach (var slot in equipmentSlots)
                Need(
                    !string.IsNullOrWhiteSpace(slot.displayName)
                        && Finite(slot.elementWeight)
                        && slot.elementWeight >= 0,
                    "Equipment slot name or element weight invalid"
                );
            foreach (var e in elements)
                Need(
                    !string.IsNullOrWhiteSpace(e.displayName)
                        && Finite(e.color.r)
                        && Finite(e.color.g)
                        && Finite(e.color.b)
                        && Finite(e.color.a),
                    "Element name or color invalid"
                );
            var pairs = new HashSet<string>();
            foreach (var r in relations)
                Need(
                    r != null
                        && elements.Contains(r.attacker)
                        && elements.Contains(r.defender)
                        && pairs.Add(r.attacker.id + ":" + r.defender.id),
                    "Invalid element relation"
                );
        }

        void ValidateItems()
        {
            foreach (var i in items)
            {
                Need(Enum.IsDefined(typeof(ItemKind), i.kind), "Invalid item kind: " + i.id);
                Need(
                    Finite(i.damageReductionPercent)
                        && i.damageReductionPercent >= 0
                        && i.damageReductionPercent <= 100
                        && i.bonusHealth >= 0
                        && Finite(i.attackBonusPercent)
                        && i.attackBonusPercent >= 0,
                    "Invalid equipment"
                );
                Need(i.kind != ItemKind.Consumable || i.consumable, "Consumable effect required: " + i.id);
                Need(!i.element || elements.Contains(i.element), "Unregistered item element: " + i.id);
                Need(
                    !i.equipmentSlot || equipmentSlots.Contains(i.equipmentSlot),
                    "Unregistered equipment slot: " + i.id
                );
            }
        }

        void ValidateRecipes(GameSettings settings)
        {
            foreach (var r in recipes)
            {
                Need((r.resultSpell != null) != (r.resultItem != null), "Recipe needs exactly one result");
                Need(
                    r.resultAmount > 0 && (!r.resultSpell || r.resultAmount == 1),
                    "Recipe result amount must be positive; permanent spells require one"
                );
                Need(r.goldCost >= 0, "Recipe gold cost cannot be negative");
                if (r.resultSpell)
                    Need(
                        settings.attackSpells.spells.Contains(r.resultSpell)
                            && r.resultSpell.acquisitionMode == SpellAcquisition.RecipeCraft,
                        "Recipe spell must be craft-only"
                    );
                else
                    Need(items.Contains(r.resultItem), "Unregistered result item");
                Need(r.ingredients != null && r.ingredients.Length > 0, "Recipe ingredients missing");
                var unique = new HashSet<MaterialAsset>();
                foreach (var i in r.ingredients)
                    Need(
                        i != null && materials.Contains(i.material) && i.amount > 0 && unique.Add(i.material),
                        "Invalid ingredient"
                    );
            }
        }

        /// <summary>What a monster or a boss leaves: registered materials and recipes, each once, with sound amounts and chances.</summary>
        void ValidateDrops(MaterialDrop[] drops, RecipeDrop[] recipeDrops)
        {
            Need(drops != null && recipeDrops != null, "Drop lists cannot be null");
            var m = new HashSet<MaterialAsset>();
            foreach (var d in drops)
                Need(
                    d != null
                        && materials.Contains(d.material)
                        && m.Add(d.material)
                        && d.minimum >= 1
                        && d.maximum >= d.minimum
                        && Finite(d.chance)
                        && d.chance >= 0
                        && d.chance <= 1,
                    "Invalid material drop"
                );
            var r = new HashSet<RecipeDefinition>();
            foreach (var d in recipeDrops)
                Need(
                    d != null
                        && recipes.Contains(d.recipe)
                        && r.Add(d.recipe)
                        && Finite(d.chance)
                        && d.chance >= 0
                        && d.chance <= 1,
                    "Invalid recipe drop"
                );
        }

        void ValidateMonsters(GameSettings settings)
        {
            // By ID: a session copy of the settings points at a runtime copy of the fallback, not the asset itself.
            Need(
                settings.huntTarget && monsters.Any(x => x.monster && x.monster.id == settings.huntTarget.id),
                "Fallback not registered"
            );
            foreach (var m in monsters)
            {
                Need(!m.monster.ValidationErrors().Any(), "Invalid monster profile");
                Need(
                    m.monster.huntProfile
                        && m.monster.combatProfile
                        && Finite(m.weight)
                        && m.weight >= 0
                        && m.preferredFloors != null
                        && m.preferredFloors.All(f => Enum.IsDefined(typeof(FloorMaterial), f))
                        && m.preferredFloors.Distinct().Count() == m.preferredFloors.Length,
                    "Invalid monster"
                );
                Need(!m.element || elements.Contains(m.element), "Unknown element");
                ValidateDrops(m.drops, m.recipeDrops);
            }
        }

        void ValidateBosses()
        {
            for (int i = 0; i < bosses.Length; i++)
            {
                var b = bosses[i];
                Need(
                    b != null
                        && b.stage == i + 1
                        && b.boss
                        && b.boss.combatProfile
                        && !b.boss.ValidationErrors().Any()
                        && b.experienceReward >= 0
                        && b.goldReward >= 0,
                    "Invalid boss stage"
                );
                Need(!b.element || elements.Contains(b.element), "Unregistered boss element");
                ValidateDrops(b.drops, b.recipeDrops);
            }
            Need(bosses.Length > 0, "Boss stages missing");
        }

        /// <summary>What a new hunter starts with, the charges and the guide book.</summary>
        void ValidateStart()
        {
            Need(
                startingRecipes != null
                    && startingRecipes.All(r => r && recipes.Contains(r))
                    && startingRecipes.Distinct().Count() == startingRecipes.Length,
                "Starting recipes must be registered once"
            );
            Need(chargeMaximum >= 1 && chargeRefillSeconds >= 1, "Charges need a maximum and a refill time");
            Need(guides, "Guide book missing");
            foreach (string error in guides.Errors(SignalGuides.Ids, SignalGuides.Marks))
                Need(false, error);
            Need(
                startingGold >= 0
                    && startingItems != null
                    && startingItems.Length <= PlayerInventoryData.CarriedLimit
                    && startingItems.All(s =>
                        s.item && items.Contains(s.item) && s.item.kind == ItemKind.Consumable && s.quantity >= 1
                    )
                    && startingItems.Select(s => s.item).Distinct().Count() == startingItems.Length,
                "Starting supplies must be registered consumables, each once, no more than the hunt bag holds"
            );
        }

        /// <summary>The elements spells and monster attacks name, a recipe for every crafted spell, and a spell to start with.</summary>
        void ValidateSpells(GameSettings settings)
        {
            foreach (var s in settings.attackSpells.spells)
                Need(
                    string.IsNullOrEmpty(s.elementId) || elements.Any(e => e.id == s.elementId),
                    "Unknown spell element"
                );
            foreach (
                var profile in monsters
                    .Select(m => m.monster.combatProfile)
                    .Concat(bosses.Select(b => b.boss.combatProfile))
                    .Distinct()
            )
            foreach (var attack in profile.attacks ?? Array.Empty<MonsterAttackRule>())
                Need(
                    string.IsNullOrEmpty(attack.elementId) || elements.Any(e => e.id == attack.elementId),
                    "Unknown monster attack element"
                );
            foreach (var s in settings.attackSpells.spells)
                if (s.acquisitionMode == SpellAcquisition.RecipeCraft)
                    Need(recipes.Count(x => x.resultSpell == s) == 1, "Craft spell needs one recipe");
            Need(
                settings.attackSpells.spells.Any(x =>
                    x.acquisitionMode == SpellAcquisition.Level && x.unlockLevel == 1
                ),
                "Starter spell missing"
            );
        }

        public MonsterDefinition Select(FloorGrid grid, int seed, MonsterDefinition fallback) =>
            Select(grid, seed, fallback, out _);

        /// <summary>The same, with how the floor decided it (null when the floor had no colour to go by and the fallback was taken).</summary>
        public MonsterDefinition Select(
            FloorGrid grid,
            int seed,
            MonsterDefinition fallback,
            out MonsterSelectionResult result
        )
        {
            result = MonsterSelection.Select(
                grid,
                monsters.Select(m => new MonsterSpawnCandidate(m.monster.id, m.preferredFloors, m.weight)).ToArray(),
                preferredFloorBonus,
                seed
            );
            string id = result?.MonsterId;
            return monsters.FirstOrDefault(m => m.monster.id == id)?.monster ?? fallback;
        }

        /// <summary>
        /// What the floor means for the hunt, in words for the player: the most common floor, and the monsters that
        /// are found there more often than elsewhere. Empty when the floor had no colour to go by.
        /// </summary>
        public string FloorTendency(MonsterSelectionResult result)
        {
            if (result == null)
                return "";
            var favoured = monsters
                .Where(m => m.monster && m.preferredFloors.Contains(result.Dominant))
                .Select(m => m.monster.displayName)
                .ToArray();
            string floor = string.Format(text.floors.dominant, text.floors.Name(result.Dominant), result.Share * 100);
            return favoured.Length == 0
                ? floor
                : floor + "\n" + string.Format(text.floors.favoured, string.Join(", ", favoured));
        }

        public LootTable DropsFor(string monsterId, int bossStage)
        {
            var boss = bossStage > 0 ? bosses.FirstOrDefault(b => b.stage == bossStage) : null;
            var normal = bossStage == 0 ? monsters.FirstOrDefault(m => m.monster.id == monsterId) : null;
            var materials = boss?.drops ?? normal?.drops ?? Array.Empty<MaterialDrop>();
            var recipes = boss?.recipeDrops ?? normal?.recipeDrops ?? Array.Empty<RecipeDrop>();
            return new LootTable(
                materials.Select(d => new LootRoll(d.material.id, d.minimum, d.maximum, d.chance)),
                recipes.Select(d => new LootRoll(d.recipe.id, 1, 1, d.chance))
            );
        }

        // Lookups by ID, one place each (null when the ID is unknown). The lists are short and a verification may
        // swap them while the game runs, so they are searched as they are rather than indexed.
        public ItemDefinition Item(string id) => items.FirstOrDefault(i => i && i.id == id);

        public MaterialAsset Material(string id) => materials.FirstOrDefault(m => m && m.id == id);

        public RecipeDefinition Recipe(string id) => recipes.FirstOrDefault(r => r && r.id == id);

        /// <summary>The recipe that makes a spell, or null when the spell is not crafted.</summary>
        public RecipeDefinition RecipeFor(AttackSpellDefinition spell) =>
            recipes.FirstOrDefault(r => r && r.resultSpell == spell);

        public ItemDefinition EquippedItem(PlayerInventoryData inventory, string slotId)
        {
            var equipped = inventory.equipped.Find(e => e.slotId == slotId);
            var item = equipped == null ? null : Item(equipped.itemId);
            return
                item
                && item.kind == ItemKind.Equipment
                && item.equipmentSlot
                && item.equipmentSlot.id == slotId
                && equipmentSlots.Contains(item.equipmentSlot)
                && inventory.Count(item.id) > 0
                ? item
                : null;
        }

        public BattleElements BattleElementsFor(string monsterId, int bossStage, PlayerInventoryData inventory)
        {
            var element =
                bossStage > 0
                    ? bosses.FirstOrDefault(b => b.stage == bossStage)?.element
                    : monsters.FirstOrDefault(m => m.monster.id == monsterId)?.element;
            var pairs = relations.Select(r => new ElementMatchup(
                r.attacker.id,
                r.defender.id,
                r.strong ? strongMultiplier : weakMultiplier
            ));
            // A slot of weight 0 (the weapon's) takes no part in the armour's element under either rule: a wand's
            // element is what it casts, and an empty weapon hand must not thin out what the armour wards off.
            var slots = equipmentSlots
                .Where(slot => slot && slot.elementWeight > 0)
                .Select(slot =>
                {
                    var item = EquippedItem(inventory, slot.id);
                    var defense = item && item.element && elements.Contains(item.element) ? item.element : null;
                    return new ArmorElementSlot(defense ? defense.id : null, slot.elementWeight);
                });
            return new BattleElements(element ? element.id : null, pairs, slots, armorElementAggregation);
        }
    }
}
