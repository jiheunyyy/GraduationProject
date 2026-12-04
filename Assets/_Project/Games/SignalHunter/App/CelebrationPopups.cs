using System.Collections.Generic;
using System.Linq;
using ArHunt;
using ArHunt.Core;
using UnityEngine;
using static SignalHunter.BattleWidgets;
using static SignalHunter.DetailWidgets;

namespace SignalHunter
{
    /// <summary>
    /// The menu's two moments worth stopping for, each with a jingle and closed by a touch anywhere, and each with
    /// a look of its own. A level up is rare and takes the whole dimmed page: a trophy among twinkling stars, the
    /// news written large, what it opened as a list on a sheet (more health, the spells learnt at that level;
    /// several levels gained at once are shown together); it waits until the player is back on the menu.
    /// Something made at the workbench happens often and is a small card in the middle of the page: what was made
    /// in a golden frame, its name and what it is worth; it is shown at once.
    /// </summary>
    internal sealed class CelebrationPopups
    {
        readonly SignalHunterApp game;
        readonly HuntSession session;

        public CelebrationPopups(SignalHunterApp game)
        {
            this.game = game;
            session = game.session;
        }

        SignalHunterCatalog Catalog => game.catalog;
        SignalText Words => game.Words;
        ProgressStore Progress => game.Progress;

        int levelUpFrom,
            levelUpTo;
        float levelUpAt = -1,
            craftedAt = -1;
        Vector2 levelUpScroll;
        RecipeDefinition craftedRecipe;
        readonly List<ResultRow> levelUpRows = new List<ResultRow>(),
            craftedRows = new List<ResultRow>();
        public bool LevelUpShowing => levelUpTo > levelUpFrom && game.OnMenu;
        public bool CraftedShowing => craftedRecipe && game.OnMenu;

        /// <summary>One of the two is up: the page under it takes no input.</summary>
        public bool Showing => LevelUpShowing || CraftedShowing;

        /// <summary>Remembers a reward's level up until the menu can show it.</summary>
        public void NoteLevelUp(ExperienceGrant grant)
        {
            if (!grant.LeveledUp)
                return;
            if (levelUpTo <= levelUpFrom)
                levelUpFrom = grant.LevelBefore;
            levelUpTo = Mathf.Max(levelUpTo, grant.LevelAfter);
            levelUpAt = -1;
        }

        /// <summary>Shows the level-up popup for the given levels without changing anything (F10 on a PC, and reviews).</summary>
        public void PreviewLevelUp(int from, int to)
        {
            levelUpFrom = from;
            levelUpTo = Mathf.Max(from + 1, to);
            levelUpAt = -1;
        }

        public void CloseLevelUp()
        {
            levelUpFrom = levelUpTo = 0;
            levelUpAt = -1;
        }

        /// <summary>Shows what a recipe made (called when a craft succeeds; reviews call it to look at the popup).</summary>
        public void ShowCrafted(RecipeDefinition recipe)
        {
            craftedRecipe = recipe;
            craftedAt = -1;
        }

        public void CloseCrafted()
        {
            craftedRecipe = null;
            craftedAt = -1;
        }

        /// <summary>What a celebration sheet says: its picture, the two lines under it, and the rows of what was gained under a caption.</summary>
        struct CelebrationSheet
        {
            public Texture2D picture;
            public string title,
                subtitle,
                caption;
            public List<ResultRow> rows;
        }

        /// <summary>
        /// The level up's screen: the page dims, the picture drops in among stars that twinkle out of step, the
        /// title and the line under it are written like the game's title, and the rows stand in a list on a
        /// sheet. Returns true on the touch that closes it (not taken at once: the touch that opened it must not).
        /// </summary>
        bool DrawCelebration(float w, float h, float age, in CelebrationSheet sheet, ref Vector2 scroll)
        {
            // Dark enough that a busy page under it (the workbench) does not show through the words.
            if (Event.current.type == EventType.Repaint)
                CozyGui.Box(new Rect(-20, -20, w + 40, h + 40), new Color(.13f, .08f, .05f, .84f), 0);
            const float pad = ResultPad;
            float x = 24,
                width = w - 48,
                list = ListHeight(sheet.rows.Count, 6),
                height = pad + list + pad + 6;
            float top = Mathf.Max(CozyGui.SafeTop + 40, (h - (300 + height)) * .5f);
            float drop = age < .35f ? (1 - age / .35f) * -40 : 0,
                centre = w * .5f,
                emblem = top + drop;
            SignalSkin.DrawIcon(new Rect(centre - 48, emblem, 96, 96), sheet.picture);
            (float dx, float dy, float size, float phase)[] stars =
            {
                (-118, 14, 5, 0),
                (-84, 70, 3, 1.3f),
                (-150, 62, 3, 2.1f),
                (112, 8, 4, .7f),
                (88, 66, 3, 2.6f),
                (148, 50, 5, 1.8f),
                (-40, -14, 3, 3.1f),
                (46, -18, 3, .4f),
            };
            foreach (var star in stars)
            {
                float glow = .55f + .45f * Mathf.Sin(age * 5 + star.phase * 2);
                SignalSkin.Star(
                    new Vector2(centre + star.dx, emblem + 40 + star.dy),
                    star.size * (.8f + .2f * glow),
                    new Color(SignalSkin.Gold.r, SignalSkin.Gold.g, SignalSkin.Gold.b, glow)
                );
            }
            SignalSkin.Outlined(new Rect(0, top + 104, w, 70), sheet.title, 56, SignalSkin.Gold, SignalSkin.TitleOutline, 3);
            SignalSkin.Outlined(
                new Rect(0, top + 176, w, 40),
                sheet.subtitle,
                28,
                SignalSkin.Light,
                SignalSkin.TitleOutline,
                2
            );
            if (sheet.rows.Count > 0)
            {
                var panel = new Rect(x, top + 236, width, height);
                SignalSkin.Panel(panel);
                DrawList(x + pad, panel.y + pad, width - pad * 2, sheet.caption, sheet.rows, 6, ref scroll);
            }
            float hint = top + 236 + (sheet.rows.Count > 0 ? height : 0) + 16;
            if (age > .6f && Mathf.Repeat(age, 1.1f) < .75f)
                SignalSkin.Outlined(
                    new Rect(0, hint, w, 34),
                    Words.levelUp.tapToClose,
                    20,
                    SignalSkin.Light,
                    SignalSkin.TitleOutline,
                    2
                );
            return CozyGui.Clickable(new Rect(0, 0, w, h), age > .5f, out _);
        }

        public void DrawLevelUp(float w, float h)
        {
            if (!LevelUpShowing || CraftedShowing)
                return;
            if (levelUpAt < 0)
            {
                levelUpAt = Time.unscaledTime;
                levelUpScroll = Vector2.zero;
                SignalAudio.Play(SignalSound.LevelUp, 2.5f);
            }
            if (Event.current.type == EventType.Layout)
            {
                levelUpRows.Clear();
                int health = Catalog.healthPerLevel * (levelUpTo - levelUpFrom);
                if (health > 0)
                    levelUpRows.Add(
                        new ResultRow(SignalSkin.Icon(SignalIconId.RewardHealth), Words.equipment.maxHealth, "+" + health)
                    );
                foreach (
                    var spell in session
                        .settings.attackSpells.spells.Where(s =>
                            s
                            && s.acquisitionMode == SpellAcquisition.Level
                            && s.unlockLevel > levelUpFrom
                            && s.unlockLevel <= levelUpTo
                        )
                        .OrderBy(s => s.unlockLevel)
                )
                    levelUpRows.Add(
                        new ResultRow(
                            spell.icon ? spell.icon.texture : SignalSkin.Icon(SignalIconId.Spell(spell.id)),
                            spell.displayName,
                            Words.levelUp.unlocked,
                            true
                        )
                    );
            }
            var picture = SignalSkin.Icon(SignalIconId.LevelTrophy) ?? SignalSkin.Icon(SignalIconId.RewardLevel);
            if (
                DrawCelebration(
                    w,
                    h,
                    Time.unscaledTime - levelUpAt,
                    new CelebrationSheet
                    {
                        picture = picture,
                        title = Words.common.levelUp,
                        subtitle = $"Lv.{levelUpFrom}  →  Lv.{levelUpTo}",
                        caption = Words.levelUp.gained,
                        rows = levelUpRows,
                    },
                    ref levelUpScroll
                )
            )
            {
                CloseLevelUp();
                SignalAudio.Play(SignalSound.Confirm);
            }
        }

        public void DrawCrafted(float w, float h)
        {
            if (!CraftedShowing)
                return;
            var recipe = craftedRecipe;
            var spell = recipe.resultSpell;
            var item = recipe.resultItem;
            if (craftedAt < 0)
            {
                craftedAt = Time.unscaledTime;
                SignalAudio.Play(SignalSound.Craft, 2f);
            }
            var icon =
                recipe.icon ? recipe.icon.texture
                : spell && spell.icon ? spell.icon.texture
                : item && item.icon ? item.icon.texture
                : SignalSkin.Icon(SignalIconId.ActionCraft);
            if (Event.current.type == EventType.Layout)
            {
                CollectCraftedRows(spell, item, icon);
            }
            string made =
                spell ? spell.displayName
                : item ? item.displayName + (recipe.resultAmount > 1 ? " ×" + recipe.resultAmount : "")
                : recipe.displayName;
            float age = Time.unscaledTime - craftedAt;
            if (Event.current.type == EventType.Repaint)
                CozyGui.Box(new Rect(-20, -20, w + 40, h + 40), SignalSkin.Scrim, 0);
            // A small card, as tall as what it holds, that settles into place: the news, the thing in a golden
            // frame with stars twinkling at its corners, its name, then what it is worth.
            const float pad = 24,
                frame = 124,
                row = 38;
            float stats = craftedRows.Count > 0 ? craftedRows.Count * row + 8 + 14 : 0;
            float height = pad + 40 + 32 + frame + 14 + 34 + 14 + stats + 30 + pad;
            var card = new Rect(48, (h - height) * .5f + (age < .22f ? (1 - age / .22f) * -18 : 0), w - 96, height);
            SignalSkin.Popup(card);
            var area = new Rect(card.x + pad, card.y + pad, card.width - pad * 2, height - pad * 2);
            string news = spell ? Words.levelUp.spellLearned : Words.levelUp.crafted;
            CozyGui.Title(
                new Rect(area.x, area.y, area.width, 40),
                news,
                26,
                SignalSkin.Ink,
                TextAnchor.MiddleCenter,
                true
            );
            CozyGui.Box(new Rect(area.x, area.y + 46, area.width, 2), DetailRule, 0);
            var slot = new Rect(area.center.x - frame * .5f, area.y + 72, frame, frame);
            SignalSkin.Card(slot, true, false);
            SignalSkin.DrawIcon(new Rect(slot.x + 22, slot.y + 18, frame - 44, frame - 44), icon);
            DrawTwinklingStars(slot, frame, age);
            float y = slot.yMax + 14;
            CozyGui.Title(new Rect(area.x, y, area.width, 34), made, 22, SignalSkin.Ink, TextAnchor.MiddleCenter, true);
            y += 34 + 14;
            if (craftedRows.Count > 0)
                y = Stats(area, y, craftedRows.Select(r => (r.Icon, r.Name, r.Amount)).ToArray()) + 2;
            if (age > .6f)
                SignalSkin.Text(
                    new Rect(area.x, y, area.width, 30),
                    Words.levelUp.tapToClose,
                    15,
                    true,
                    TextAnchor.MiddleCenter
                );
            if (CozyGui.Clickable(new Rect(0, 0, w, h), age > .5f, out _))
            {
                CloseCrafted();
                SignalAudio.Play(SignalSound.Confirm);
            }
        }

        void CollectCraftedRows(AttackSpellDefinition spell, ItemDefinition item, Texture2D icon)
        {
            // What it is worth: a spell's element and damage, an armour's protection, how many of an item are owned now.
            craftedRows.Clear();
            if (spell)
            {
                var element = Catalog.elements.FirstOrDefault(e => e && e.id == spell.elementId);
                craftedRows.Add(
                    new ResultRow(
                        SignalSkin.Icon(SignalIconId.Element(element ? element.id : null)),
                        Words.levelUp.element,
                        element ? element.displayName : Words.common.noElement
                    )
                );
                craftedRows.Add(
                    new ResultRow(SignalSkin.Icon(SignalIconId.ActionBoss), Words.detail.baseDamage, spell.damage.ToString())
                );
            }
            else if (item)
            {
                int owned = Progress.Player.Data.inventory.Count(item.id);
                craftedRows.Add(
                    new ResultRow(icon, Words.levelUp.ownedCount, string.Format(Words.levelUp.count, owned))
                );
                if (item.kind == ItemKind.Equipment && item.attackBonusPercent > 0)
                    craftedRows.Add(
                        new ResultRow(
                            SignalSkin.Icon(SignalIconId.ActionBoss),
                            item.element
                                ? string.Format(Words.equipment.elementDamage, item.element.displayName)
                                : Words.equipment.allSpellDamage,
                            $"+{item.attackBonusPercent:0.#}%"
                        )
                    );
                else if (item.kind == ItemKind.Equipment)
                {
                    craftedRows.Add(
                        new ResultRow(
                            SignalSkin.Icon(SignalIconId.BodySlot),
                            Words.equipment.damageTaken,
                            $"-{item.damageReductionPercent:0.#}%"
                        )
                    );
                    if (item.bonusHealth > 0)
                        craftedRows.Add(
                            new ResultRow(
                                SignalSkin.Icon(SignalIconId.RewardHealth),
                                Words.equipment.maxHealth,
                                "+" + item.bonusHealth
                            )
                        );
                }
            }
        }

        // Six stars at the corners and sides of the golden frame, each twinkling out of step.
        void DrawTwinklingStars(Rect slot, float frame, float age)
        {
            (float dx, float dy, float size, float phase)[] stars =
            {
                (-.5f, -.5f, 3, 0),
                (.5f, -.5f, 2, 1.7f),
                (-.5f, .5f, 2, 2.6f),
                (.5f, .5f, 3, .9f),
                (-.86f, 0, 2, 3.4f),
                (.86f, 0, 2, 1.2f),
            };
            foreach (var star in stars)
            {
                float glow = .5f + .5f * Mathf.Sin(age * 5 + star.phase * 2);
                SignalSkin.Star(
                    new Vector2(slot.center.x + star.dx * (frame + 22), slot.center.y + star.dy * (frame + 14) - 3),
                    star.size * (.8f + .2f * glow),
                    new Color(DetailStar.r, DetailStar.g, DetailStar.b, .35f + .65f * glow)
                );
            }
        }
    }
}
