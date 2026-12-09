namespace SignalHunter
{
    /// <summary>
    /// The menu and battle sounds, by the name of their clip in the presentation asset. A screen asks for one of
    /// these; a name the asset does not hold plays nothing.
    /// </summary>
    public static class SignalSound
    {
        public const string Click = "click",
            Confirm = "confirm",
            Back = "back",
            Error = "error",
            Equip = "equip",
            LevelUp = "levelup",
            Craft = "craft",
            Win = "win",
            Lose = "lose",
            BattleHit = "battle_hit",
            BattleMiss = "battle_miss",
            BattleTell = "battle_tell",
            BattleDodge = "battle_dodge",
            BattleHurt = "battle_hurt",
            BattleTick = "battle_tick";
    }

    /// <summary>
    /// The pictures of Presentation/SignalIcons that the screens ask for by name. Content (items, materials,
    /// monsters) is drawn by its own ID; these are the pictures that belong to the screens themselves.
    /// </summary>
    public static class SignalIconId
    {
        public const string Gold = "gold",
            Lock = "lock",
            LevelTrophy = "level_trophy",
            ActionBoss = "action_boss",
            ActionExplore = "action_explore",
            ActionCraft = "action_craft",
            RewardExperience = "reward_exp",
            RewardLevel = "reward_level",
            RewardHealth = "reward_health",
            BodySlot = "slot_body",
            ChargeAp = "charge_ap",
            ChargeBp = "charge_bp",
            ChargeEmpty = "charge_empty",
            MenuHome = "menu_home",
            MenuInventory = "menu_inventory",
            MenuCodex = "menu_codex",
            MenuCrafting = "menu_crafting",
            MenuHunting = "menu_hunting",
            MenuQuest = "menu_quest",
            SignRock = "sign_rock",
            SignScissors = "sign_scissors",
            SignPaper = "sign_paper";

        /// <summary>The picture a spell without an icon of its own falls back to.</summary>
        public static string Spell(string spellId) => "spell_" + spellId;

        /// <summary>The picture of an element; no element has one too.</summary>
        public static string Element(string elementId) =>
            "element_" + (string.IsNullOrEmpty(elementId) ? "none" : elementId);

        /// <summary>The picture an empty equipment slot shows.</summary>
        public static string Slot(string slotId) => "slot_" + slotId;
    }
}
