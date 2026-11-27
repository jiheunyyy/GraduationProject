using ArHunt;

namespace SignalHunter
{
    /// <summary>
    /// The names the guide is wired by. A guide's id says which moment brings it up (the code decides when, see
    /// SignalHunterGuide); a mark names a control a guide may point at (the screen that draws the control sets it).
    /// What the guides say is not here: it is data, in the catalog's GuideBook.
    /// </summary>
    public static class SignalGuides
    {
        public const string Home = "home",
            Scan = "scan",
            Voice = "voice",
            Trap = "trap",
            Hunt = "hunt",
            Drive = "drive",
            Light = "light",
            Battle = "battle",
            Boss = "boss",
            Dodge = "dodge",
            Craft = "craft",
            Bag = "bag",
            Gear = "gear";

        public static readonly string[] Ids =
        {
            Home,
            Scan,
            Voice,
            Trap,
            Hunt,
            Drive,
            Light,
            Battle,
            Boss,
            Dodge,
            Craft,
            Bag,
            Gear,
        };

        // The menu's and the battle's controls (the hunt screen's are UiMarks').
        public const string MarkHunt = "home.hunt",
            MarkCharges = "home.charges",
            MarkBar = "home.bar",
            MarkManual = "home.manual",
            MarkSpell = "battle.spell",
            MarkCast = "battle.cast";

        public static readonly string[] Marks =
        {
            MarkHunt,
            MarkCharges,
            MarkBar,
            MarkManual,
            MarkSpell,
            MarkCast,
            UiMarks.HuntBreath,
            UiMarks.HuntLights,
            UiMarks.HuntBag,
            UiMarks.HuntInstall,
        };
    }
}
