using System.Collections.Generic;
using System.Linq;
using MoleHunt.Prototype;
using MoleHunt.Prototype.Core;
using UnityEngine;

namespace SignalHunter
{
    /// <summary>
    /// A level up is its own moment: once the player is back on the menu, a popup names the new level and lists what
    /// it opened (more health, the spells learnt at that level) under a trophy and twinkling stars, with a jingle.
    /// Several levels gained at once (an exploration's two rewards) are shown together. A touch anywhere closes it.
    /// </summary>
    public sealed partial class SignalHunterApp
    {
        int levelUpFrom, levelUpTo;
        float levelUpAt = -1;
        Vector2 levelUpScroll;
        readonly List<ResultRow> levelUpRows = new List<ResultRow>();
        bool LevelUpShowing => levelUpTo > levelUpFrom && session.Opening && CurrentPage != Page.Title && !session.Boss.Active;
        /// <summary>Remembers a reward's level up until the menu can show it.</summary>
        void NoteLevelUp(ExperienceGrant grant)
        {
            if (!grant.LeveledUp) return;
            if (levelUpTo <= levelUpFrom) levelUpFrom = grant.LevelBefore;
            levelUpTo = Mathf.Max(levelUpTo, grant.LevelAfter); levelUpAt = -1;
        }
        /// <summary>Shows the popup for the given levels without changing anything (F10 on a PC, and reviews).</summary>
        public void PreviewLevelUp(int from, int to) { levelUpFrom = from; levelUpTo = Mathf.Max(from + 1, to); levelUpAt = -1; }
        public void CloseLevelUp() { levelUpFrom = levelUpTo = 0; levelUpAt = -1; }

        void DrawLevelUp(float w, float h)
        {
            if (!LevelUpShowing) return;
            if (levelUpAt < 0) { levelUpAt = Time.unscaledTime; levelUpScroll = Vector2.zero; SignalAudio.Play("levelup", 2.5f); }
            float age = Time.unscaledTime - levelUpAt;
            if (Event.current.type == EventType.Layout)
            {
                levelUpRows.Clear();
                int health = catalog.healthPerLevel * (levelUpTo - levelUpFrom);
                if (health > 0) levelUpRows.Add(new ResultRow(SignalSkin.Icon("reward_health"), "최대 체력", "+" + health));
                foreach (var spell in session.settings.attackSpells.spells.Where(s => s && s.acquisitionMode == SpellAcquisition.Level && s.unlockLevel > levelUpFrom && s.unlockLevel <= levelUpTo).OrderBy(s => s.unlockLevel))
                    levelUpRows.Add(new ResultRow(spell.icon ? spell.icon.texture : SignalSkin.Icon("spell_" + spell.id), spell.displayName, "해금!", true));
            }
            if (Event.current.type == EventType.Repaint) CozyGui.Box(new Rect(-20, -20, w + 40, h + 40), new Color(.16f, .1f, .06f, .66f), 0);
            const float pad = ResultPad;
            float x = 24, width = w - 48, list = ListHeight(levelUpRows.Count, 6), height = pad + list + pad + 6;
            float top = Mathf.Max(CozyGui.SafeTop + 40, (h - (300 + height)) * .5f);
            // The emblem drops in, as the title does; the stars around it twinkle out of step with one another.
            float drop = age < .35f ? (1 - age / .35f) * -40 : 0, centre = w * .5f, emblem = top + drop;
            var picture = SignalSkin.Icon("level_trophy") ?? SignalSkin.Icon("reward_level");
            SignalSkin.DrawIcon(new Rect(centre - 48, emblem, 96, 96), picture);
            (float dx, float dy, float size, float phase)[] stars = { (-118, 14, 5, 0), (-84, 70, 3, 1.3f), (-150, 62, 3, 2.1f), (112, 8, 4, .7f), (88, 66, 3, 2.6f), (148, 50, 5, 1.8f), (-40, -14, 3, 3.1f), (46, -18, 3, .4f) };
            foreach (var star in stars)
            {
                float glow = .55f + .45f * Mathf.Sin(age * 5 + star.phase * 2);
                SignalSkin.Star(new Vector2(centre + star.dx, emblem + 40 + star.dy), star.size * (.8f + .2f * glow), new Color(SignalSkin.Gold.r, SignalSkin.Gold.g, SignalSkin.Gold.b, glow));
            }
            SignalSkin.Outlined(new Rect(0, top + 104, w, 70), "레벨 업!", 56, SignalSkin.Gold, TitleOutline, 3);
            SignalSkin.Outlined(new Rect(0, top + 176, w, 40), $"Lv.{levelUpFrom}  →  Lv.{levelUpTo}", 28, SignalSkin.Light, TitleOutline, 2);
            if (levelUpRows.Count > 0)
            {
                var panel = new Rect(x, top + 236, width, height); SignalSkin.Panel(panel);
                DrawList(x + pad, panel.y + pad, width - pad * 2, "새로 얻은 것", levelUpRows, 6, ref levelUpScroll);
            }
            float hint = top + 236 + (levelUpRows.Count > 0 ? height : 0) + 16;
            if (age > .6f && Mathf.Repeat(age, 1.1f) < .75f) SignalSkin.Outlined(new Rect(0, hint, w, 34), "화면을 터치하면 닫혀요", 20, SignalSkin.Light, TitleOutline, 2);
            // Asked last, and not at once: the touch that brought the player here must not close it.
            if (CozyGui.Clickable(new Rect(0, 0, w, h), age > .5f, out _)) { CloseLevelUp(); SignalAudio.Play("confirm"); }
        }
    }
}
