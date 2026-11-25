using System.Collections.Generic;
using System.Linq;
using MoleHunt.Prototype;
using MoleHunt.Prototype.Core;
using UnityEngine;

namespace SignalHunter
{
    /// <summary>
    /// The menu's two moments worth stopping for, each shown the same way over the dimmed page (a picture among
    /// twinkling stars, the news written large, what it brought as a list on a sheet, a jingle; a touch anywhere
    /// closes it):
    /// a level up, shown once the player is back on the menu, with the new level and what it opened (more health,
    /// the spells learnt at that level; several levels gained at once are shown together), and something made at
    /// the workbench, shown at once with what was made.
    /// </summary>
    public sealed partial class SignalHunterApp
    {
        int levelUpFrom, levelUpTo;
        float levelUpAt = -1, craftedAt = -1;
        Vector2 levelUpScroll, craftedScroll;
        RecipeDefinition craftedRecipe;
        readonly List<ResultRow> levelUpRows = new List<ResultRow>(), craftedRows = new List<ResultRow>();
        bool OnMenu => session.Opening && CurrentPage != Page.Title && !session.Boss.Active;
        bool LevelUpShowing => levelUpTo > levelUpFrom && OnMenu;
        bool CraftedShowing => craftedRecipe && OnMenu;
        /// <summary>Remembers a reward's level up until the menu can show it.</summary>
        void NoteLevelUp(ExperienceGrant grant)
        {
            if (!grant.LeveledUp) return;
            if (levelUpTo <= levelUpFrom) levelUpFrom = grant.LevelBefore;
            levelUpTo = Mathf.Max(levelUpTo, grant.LevelAfter); levelUpAt = -1;
        }
        /// <summary>Shows the level-up popup for the given levels without changing anything (F10 on a PC, and reviews).</summary>
        public void PreviewLevelUp(int from, int to) { levelUpFrom = from; levelUpTo = Mathf.Max(from + 1, to); levelUpAt = -1; }
        public void CloseLevelUp() { levelUpFrom = levelUpTo = 0; levelUpAt = -1; }
        /// <summary>Shows what a recipe made (called when a craft succeeds; reviews call it to look at the popup).</summary>
        public void ShowCrafted(RecipeDefinition recipe) { craftedRecipe = recipe; craftedAt = -1; }
        public void CloseCrafted() { craftedRecipe = null; craftedAt = -1; }

        /// <summary>
        /// The shared popup: the screen dims, the picture drops in among stars that twinkle out of step, the title
        /// and the line under it are written like the game's title, and the rows stand in a list on a parchment
        /// card. Returns true on the touch that closes it (not taken at once: the touch that opened it must not).
        /// </summary>
        bool DrawCelebration(float w, float h, float age, Texture2D picture, string title, string subtitle, string caption, List<ResultRow> rows, ref Vector2 scroll)
        {
            // Dark enough that a busy page under it (the workbench) does not show through the words.
            if (Event.current.type == EventType.Repaint) CozyGui.Box(new Rect(-20, -20, w + 40, h + 40), new Color(.13f, .08f, .05f, .84f), 0);
            const float pad = ResultPad;
            float x = 24, width = w - 48, list = ListHeight(rows.Count, 6), height = pad + list + pad + 6;
            float top = Mathf.Max(CozyGui.SafeTop + 40, (h - (300 + height)) * .5f);
            float drop = age < .35f ? (1 - age / .35f) * -40 : 0, centre = w * .5f, emblem = top + drop;
            SignalSkin.DrawIcon(new Rect(centre - 48, emblem, 96, 96), picture);
            (float dx, float dy, float size, float phase)[] stars = { (-118, 14, 5, 0), (-84, 70, 3, 1.3f), (-150, 62, 3, 2.1f), (112, 8, 4, .7f), (88, 66, 3, 2.6f), (148, 50, 5, 1.8f), (-40, -14, 3, 3.1f), (46, -18, 3, .4f) };
            foreach (var star in stars)
            {
                float glow = .55f + .45f * Mathf.Sin(age * 5 + star.phase * 2);
                SignalSkin.Star(new Vector2(centre + star.dx, emblem + 40 + star.dy), star.size * (.8f + .2f * glow), new Color(SignalSkin.Gold.r, SignalSkin.Gold.g, SignalSkin.Gold.b, glow));
            }
            SignalSkin.Outlined(new Rect(0, top + 104, w, 70), title, 56, SignalSkin.Gold, TitleOutline, 3);
            SignalSkin.Outlined(new Rect(0, top + 176, w, 40), subtitle, 28, SignalSkin.Light, TitleOutline, 2);
            if (rows.Count > 0)
            {
                var panel = new Rect(x, top + 236, width, height); SignalSkin.Panel(panel);
                DrawList(x + pad, panel.y + pad, width - pad * 2, caption, rows, 6, ref scroll);
            }
            float hint = top + 236 + (rows.Count > 0 ? height : 0) + 16;
            if (age > .6f && Mathf.Repeat(age, 1.1f) < .75f) SignalSkin.Outlined(new Rect(0, hint, w, 34), "화면을 터치하면 닫혀요", 20, SignalSkin.Light, TitleOutline, 2);
            return CozyGui.Clickable(new Rect(0, 0, w, h), age > .5f, out _);
        }

        void DrawLevelUp(float w, float h)
        {
            if (!LevelUpShowing || CraftedShowing) return;
            if (levelUpAt < 0) { levelUpAt = Time.unscaledTime; levelUpScroll = Vector2.zero; SignalAudio.Play("levelup", 2.5f); }
            if (Event.current.type == EventType.Layout)
            {
                levelUpRows.Clear();
                int health = catalog.healthPerLevel * (levelUpTo - levelUpFrom);
                if (health > 0) levelUpRows.Add(new ResultRow(SignalSkin.Icon("reward_health"), "최대 체력", "+" + health));
                foreach (var spell in session.settings.attackSpells.spells.Where(s => s && s.acquisitionMode == SpellAcquisition.Level && s.unlockLevel > levelUpFrom && s.unlockLevel <= levelUpTo).OrderBy(s => s.unlockLevel))
                    levelUpRows.Add(new ResultRow(spell.icon ? spell.icon.texture : SignalSkin.Icon("spell_" + spell.id), spell.displayName, "해금!", true));
            }
            var picture = SignalSkin.Icon("level_trophy") ?? SignalSkin.Icon("reward_level");
            if (DrawCelebration(w, h, Time.unscaledTime - levelUpAt, picture, "레벨 업!", $"Lv.{levelUpFrom}  →  Lv.{levelUpTo}", "새로 얻은 것", levelUpRows, ref levelUpScroll))
            { CloseLevelUp(); SignalAudio.Play("confirm"); }
        }

        void DrawCrafted(float w, float h)
        {
            if (!CraftedShowing) return;
            var recipe = craftedRecipe; var spell = recipe.resultSpell; var item = recipe.resultItem;
            if (craftedAt < 0) { craftedAt = Time.unscaledTime; craftedScroll = Vector2.zero; SignalAudio.Play("craft", 2f); }
            var icon = recipe.icon ? recipe.icon.texture : spell && spell.icon ? spell.icon.texture : item && item.icon ? item.icon.texture : SignalSkin.Icon("action_craft");
            if (Event.current.type == EventType.Layout)
            {
                // What it is worth: a spell's element and damage, an armour's protection, how many of an item are owned now.
                craftedRows.Clear();
                if (spell)
                {
                    var element = catalog.elements.FirstOrDefault(e => e && e.id == spell.elementId);
                    craftedRows.Add(new ResultRow(SignalSkin.Icon("element_" + (element ? element.id : "none")), "속성", element ? element.displayName : "무속성"));
                    craftedRows.Add(new ResultRow(SignalSkin.Icon("action_boss"), "기본 피해", spell.damage.ToString()));
                }
                else if (item)
                {
                    int owned = Progress.Player.Data.inventory.items.Find(s => s.id == item.id)?.quantity ?? 0;
                    craftedRows.Add(new ResultRow(icon, "가진 수", owned + "개"));
                    if (item.kind == ItemKind.Equipment && item.attackBonusPercent > 0)
                        craftedRows.Add(new ResultRow(SignalSkin.Icon("action_boss"), item.element ? item.element.displayName + " 마법 피해" : "모든 마법 피해", $"+{item.attackBonusPercent:0.#}%"));
                    else if (item.kind == ItemKind.Equipment)
                    {
                        craftedRows.Add(new ResultRow(SignalSkin.Icon("slot_body"), "받는 피해", $"-{item.damageReductionPercent:0.#}%"));
                        if (item.bonusHealth > 0) craftedRows.Add(new ResultRow(SignalSkin.Icon("reward_health"), "최대 체력", "+" + item.bonusHealth));
                    }
                }
            }
            string made = spell ? spell.displayName : item ? item.displayName + (recipe.resultAmount > 1 ? " ×" + recipe.resultAmount : "") : recipe.displayName;
            if (DrawCelebration(w, h, Time.unscaledTime - craftedAt, icon, spell ? "마법 습득!" : "제작 완료!", made, spell ? "배운 마법" : "만든 것", craftedRows, ref craftedScroll))
            { CloseCrafted(); SignalAudio.Play("confirm"); }
        }
    }
}
