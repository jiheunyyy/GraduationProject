using System.Linq;
using ArHunt;
using ArHunt.Core;
using UnityEngine;
using static SignalHunter.GridWidgets;

namespace SignalHunter
{
    /// <summary>The codex's tabs, in the order they are drawn.</summary>
    internal enum CodexTab
    {
        Monsters,
        Bosses,
        Spells,
    }

    /// <summary>
    /// The menu's codex: the monsters met, the bosses beaten and the spells learnt, each a grid of tiles that stay
    /// dark until they are earned. A tap opens the entry's detail.
    /// </summary>
    internal sealed class CodexPage : ISheetPage
    {
        // The number on a spell's tile when the spell has no element.
        static readonly Color PlainSpellGlyph = new Color(.9f, .88f, .82f);

        // Each tab opens with one line that counts what has been found; with the gap under it, that head takes
        // this much of the tab.
        const float CountHeight = 26,
            Head = 32;

        readonly SignalHunterApp game;
        readonly HuntSession session;
        readonly MenuState menu;
        readonly DetailPopup details;
        readonly MonsterPortraits portraits;

        public CodexPage(SignalHunterApp game, MenuState menu, DetailPopup details, MonsterPortraits portraits)
        {
            this.game = game;
            session = game.session;
            this.menu = menu;
            this.details = details;
            this.portraits = portraits;
        }

        SignalHunterCatalog Catalog => game.catalog;
        SignalText Words => game.Words;
        ProgressStore Progress => game.Progress;

        public string Title => Words.home.codex;
        public string[] Tabs => Words.codex.tabs;

        public void Draw(float x, float y, float width, float height)
        {
            var data = Progress.Player.Data;
            switch ((CodexTab)menu.Tab)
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

        // The monsters tab: a silhouette until the monster has been met.
        void DrawMonsterCodex(float x, float y, float width, float height, PlayerProgressData data)
        {
            var monsters = Catalog.monsters.OrderBy(m => m.order).ToArray();
            int found = monsters.Count(m => data.codex.Any(c => c.monsterId == m.monster.id));
            SignalSkin.Text(
                new Rect(x, y, width, CountHeight),
                string.Format(Words.codex.found, found, monsters.Length),
                16,
                true,
                TextAnchor.MiddleLeft
            );
            Grid(ref menu.Scroll, x, y + Head, width, height - Head, monsters.Length, PortraitCell, (i, r) =>
            {
                var m = monsters[i];
                var entry = data.codex.Find(c => c.monsterId == m.monster.id);
                if (
                    Tile(
                        r,
                        new TileContent
                        {
                            caption = entry == null ? Words.common.unknown : m.monster.displayName,
                            picture = portraits.Of(m.monster),
                            silhouette = entry == null,
                            stripe = entry == null ? (Color?)null
                                : m.element ? m.element.color
                                : (Color?)null,
                            dim = entry == null,
                            locked = entry == null,
                        }
                    )
                )
                    details.ShowMonster(m, entry);
            });
        }

        // The bosses tab.
        void DrawBossCodex(float x, float y, float width, float height, PlayerProgressData data)
        {
            // A boss counts as found once its stage is cleared: until then it is a silhouette with no name, and a
            // tap opens nothing. That its stage has opened does not show it here (the list of stages does that).
            SignalSkin.Text(
                new Rect(x, y, width, CountHeight),
                string.Format(
                    Words.codex.found,
                    Catalog.bosses.Count(b => b.stage <= data.bossStagesCleared),
                    Catalog.bosses.Length
                ),
                16,
                true,
                TextAnchor.MiddleLeft
            );
            Grid(ref menu.Scroll, x, y + Head, width, height - Head, Catalog.bosses.Length, PortraitCell, (i, r) =>
            {
                var b = Catalog.bosses[i];
                bool cleared = b.stage <= data.bossStagesCleared;
                if (
                    Tile(
                        r,
                        new TileContent
                        {
                            caption = cleared ? b.displayName : Words.common.unknown,
                            picture = portraits.Of(b.boss),
                            silhouette = !cleared,
                            badge = string.Format(Words.common.stage, b.stage),
                            stripe = cleared && b.element ? b.element.color : (Color?)null,
                            dim = !cleared,
                            locked = !cleared,
                        }
                    )
                )
                    details.ShowBoss(b, cleared);
            });
        }

        // The spells tab: a lock until the spell is learnt by level or by crafting.
        void DrawSpellCodex(float x, float y, float width, float height, PlayerProgressData data)
        {
            var spells = session
                .settings.attackSpells.spells.OrderBy(s => s.unlockLevel)
                .ThenBy(s => s.sequence.Length)
                .ToArray();
            int usable = spells.Count(s => s.Available(Progress.Player.Level, data.craftedSpellIds));
            SignalSkin.Text(
                new Rect(x, y, width, CountHeight),
                string.Format(Words.codex.learned, usable, spells.Length),
                16,
                true,
                TextAnchor.MiddleLeft
            );
            Grid(ref menu.Scroll, x, y + Head, width, height - Head, spells.Length, ItemCell, (i, r) =>
            {
                var s = spells[i];
                bool available = s.Available(Progress.Player.Level, data.craftedSpellIds);
                var element = Catalog.elements.FirstOrDefault(e => e.id == s.elementId);
                string locked =
                    s.acquisitionMode == SpellAcquisition.Level
                        ? string.Format(Words.codex.atLevel, s.unlockLevel)
                        : Words.codex.byCrafting;
                // A spell shows its own picture; the stripe keeps its element readable at a glance.
                if (
                    Tile(
                        r,
                        new TileContent
                        {
                            caption = available ? s.displayName : Words.common.unknown,
                            sprite = available ? s.icon : null,
                            iconId = available ? SignalIconId.Element(element ? element.id : null) : SignalIconId.Lock,
                            glyph = available ? s.sequence.Length.ToString() : "?",
                            glyphColor = element ? element.color : PlainSpellGlyph,
                            badge = available ? null : locked,
                            stripe = available && element ? element.color : (Color?)null,
                            dim = !available,
                        }
                    )
                )
                    details.ShowSpell(s);
            });
        }
    }
}
