using System.Collections.Generic;
using ArHunt;
using ArHunt.Core;
using UnityEngine;
using static SignalHunter.BattleWidgets;

namespace SignalHunter
{
    /// <summary>
    /// Signal Hunter's battle screen, for a captured monster and a boss stage alike: the fight's rules and model stay
    /// with the shared battle controller; this draws them in the game's own skin. Top: the opponent and both health
    /// bars. Under it: the spell the recognised hand signs make, with its icon. Bottom: start over (small) and cast
    /// (wide, under the thumb).
    /// </summary>
    internal sealed class BattleScreen
    {
        readonly SignalHunterApp game;
        readonly HuntSession session;
        readonly SignalHunterFade fade;
        readonly ManualSignSetting manualSigns;

        public BattleScreen(SignalHunterApp game, SignalHunterFade fade, ManualSignSetting manualSigns)
        {
            this.game = game;
            session = game.session;
            this.fade = fade;
            this.manualSigns = manualSigns;
        }

        SignalHunterCatalog Catalog => game.catalog;
        SignalText Words => game.Words;
        ProgressStore Progress => game.Progress;

        static readonly Color BossBar = new Color32(214, 84, 72, 255),
            PlayerBar = new Color32(120, 200, 110, 255);
        Vector2 rewardScroll;
        string rewardShown;
        Dictionary<string, AttackSpellDefinition> spellAssets;

        public void Draw(BossBattleController battle)
        {
            GUI.depth = -110;
            CozyGui.Begin();
            try
            {
                string encounter = battle.Encounter?.Id;
                if (encounter != introFor)
                {
                    introFor = encounter;
                    introAt = Time.unscaledTime;
                }
                // Settings (the gear) pauses the fight and opens over it; the battle under it takes no input.
                if (Event.current.type == EventType.Repaint)
                    PlayBattleSounds(battle);
                bool settings = session.FlowHud.SettingsOpen;
                using (CozyGui.InertScope(CozyGui.Inert || settings))
                    DrawBattleScreen(battle, CozyGui.Width, CozyGui.Height);
                DrawBattleIntro(battle, CozyGui.Width, CozyGui.Height);
                if (settings)
                    session.FlowHud.DrawSettingsPopup(CozyGui.Width, CozyGui.Height);
            }
            finally
            {
                CozyGui.End();
            }
        }

        // What the fight sounds like, beyond each spell's own cast sound: followed from the battle's phases once a
        // frame. Levels are multiples of the menu's effect level, so that they sit with the cast sounds.
        string soundFor;
        BattlePhase soundPhase;
        int soundSecond;

        void PlayBattleSounds(BossBattleController battle)
        {
            var fight = battle.Battle;
            string id = battle.Encounter?.Id;
            if (id != soundFor || fight.Phase == soundPhase && fight.Phase != BattlePhase.BossTell)
            {
                if (id != soundFor)
                {
                    soundFor = id;
                    soundPhase = fight.Phase;
                }
                return;
            }
            if (fight.Phase != soundPhase)
            {
                var before = soundPhase;
                soundPhase = fight.Phase;
                // A spell was cast (the fight may end with it): it landed or it missed.
                if (
                    before == BattlePhase.PlayerTurn
                    && (fight.Phase == BattlePhase.PlayerAttack || fight.Phase == BattlePhase.Won)
                )
                    SignalAudio.Play(
                        fight.LastHitPart == BossPart.Miss ? SignalSound.BattleMiss : SignalSound.BattleHit,
                        fight.LastHitPart == BossPart.Miss ? 1.6f : 2.5f
                    );
                else if (fight.Phase == BattlePhase.BossTell)
                {
                    SignalAudio.Play(SignalSound.BattleTell, 1.6f);
                    soundSecond = Mathf.CeilToInt(fight.Remaining);
                }
                // The boss struck (the fight may end with it): the blow landed or was dodged.
                else if (before == BattlePhase.BossTell)
                    SignalAudio.Play(fight.LastDodged ? SignalSound.BattleDodge : SignalSound.BattleHurt, fight.LastDodged ? 2f : 2.5f);
                return;
            }
            // During the tell: a blip as each whole second of the countdown passes.
            int second = Mathf.CeilToInt(fight.Remaining);
            if (second < soundSecond && second > 0)
                SignalAudio.Play(SignalSound.BattleTick, 1.2f);
            soundSecond = second;
        }

        // A battle comes up out of black (SignalHunterFade), and for a moment the words over it (the monster just
        // caught, or the boss's name) are written like the title: outlined, no plate.
        const float IntroBanner = 1.4f;
        string introFor;
        float introAt,
            heldSince = -1;

        /// <summary>
        /// Whether the words a battle opens with are still up for this encounter, or have only just gone: a guide
        /// waits for them.
        /// </summary>
        public bool IntroShowing(string encounter) =>
            introFor != encounter || Time.unscaledTime - introAt < IntroBanner + .4f;

        void DrawBattleIntro(BossBattleController battle, float w, float h)
        {
            float t = Time.unscaledTime - introAt;
            if (t >= IntroBanner || battle.Battle.Finished)
                return;
            SignalSkin.Outlined(
                new Rect(0, h * .29f, w, 66),
                battle.Captured ? Words.battle.caught : battle.MonsterName,
                48,
                SignalSkin.Light,
                SignalSkin.TitleOutline,
                3
            );
            SignalSkin.Outlined(
                new Rect(0, h * .29f + 64, w, 34),
                battle.Captured ? Words.battle.captureIntro : Words.battle.bossIntro,
                24,
                SignalSkin.Gold,
                SignalSkin.TitleOutline,
                2
            );
        }

        AttackSpellDefinition SpellAsset(string id)
        {
            if (spellAssets == null)
            {
                spellAssets = new Dictionary<string, AttackSpellDefinition>();
                foreach (var spell in session.settings.attackSpells.spells)
                    if (spell)
                        spellAssets[spell.id] = spell;
            }
            return id != null && spellAssets.TryGetValue(id, out var found) ? found : null;
        }

        // One colour a finger in the hand trace: thumb, index, middle, ring, little.
        static readonly Color Orange = new Color(1, .55f, .15f);
        static readonly Color[] FingerColors = { Color.yellow, Color.cyan, Color.green, Orange, Color.magenta };

        void DrawHandTrace(float w, float h, float labelY)
        {
            var hand = session.HandForeground;
            var points = hand.TracePoints;
            if (points != null)
            {
                Vector2 Pixel(int i) => new Vector2(points[i].x * w, points[i].y * h);
                for (int i = 1; i < points.Count; i++)
                {
                    var to = Pixel(i);
                    var from = Pixel((i - 1) % 4 == 0 ? 0 : i - 1);
                    var line = to - from;
                    Color color = FingerColors[(i - 1) / 4];
                    var matrix = GUI.matrix;
                    GUIUtility.RotateAroundPivot(Mathf.Atan2(line.y, line.x) * Mathf.Rad2Deg, from);
                    CozyGui.Box(new Rect(from.x, from.y - 1, line.magnitude, 2), color, 0);
                    GUI.matrix = matrix;
                    CozyGui.Circle(new Rect(to.x - 4, to.y - 4, 8, 8), color);
                }
                var wrist = Pixel(0);
                CozyGui.Circle(new Rect(wrist.x - 5, wrist.y - 5, 10, 10), Color.white);
            }
            Say(w, labelY, hand.TraceLabel, 16);
        }

        void DrawBattleScreen(BossBattleController battle, float w, float h)
        {
            var fight = battle.Battle;
            float x = 16,
                width = w - 32,
                top = CozyGui.SafeTop + 8,
                bottom = h - CozyGui.SafeBottom - 16;
            var head = new Rect(x, top, width, 120);
            DrawBattleHead(battle, fight, w, h, head, width);
            if (fight.Finished)
            {
                if (!battle.Captured)
                    DrawBattleResult(battle, w, h);
                return;
            }
            CozyGui.Crosshair(new Vector2(w * .5f, h * .5f));
            if (!battle.Available)
            {
                // The fight is held: settings are open, the app lost focus, or (AR) the camera lost the place the
                // monster stands on. Say so only when it lasts, and never over the opening words or the settings.
                if (heldSince < 0)
                    heldSince = Time.unscaledTime;
                if (
                    !session.FlowHud.SettingsOpen
                    && Time.unscaledTime - heldSince > 1.5f
                    && Time.unscaledTime - introAt > IntroBanner
                )
                    Say(w, h * .5f - 70, Words.battle.finding, 20);
                return;
            }
            heldSince = -1;
            if (fight.Phase == BattlePhase.PlayerTurn)
            {
                DrawPlayerTurn(battle, fight, w, x, width, bottom, head);
            }
            else if (fight.Phase == BattlePhase.BossTell)
            {
                DrawBossTell(battle, fight, w, h);
            }
            else
                DrawOutcome(Words, battle, fight, w, h);
        }

        // The panel at the top: the opponent's name, the turn, the gear, and both health bars.
        void DrawBattleHead(BossBattleController battle, BossBattle fight, float w, float h, Rect head, float width)
        {
            SignalSkin.Panel(head, dark: true);
            if (!fight.Finished && session.HandForeground.DiagnosticsEnabled && Event.current.type == EventType.Repaint)
                DrawHandTrace(w, h, head.yMax + 90);
            // The name stands alone; the turn is its own small plate; the gear opens settings, where giving up is.
            const float gear = 28,
                plate = 58;
            float gearX = head.xMax - 18 - gear,
                plateX = gearX - 14 - plate;
            CozyGui.Title(
                new Rect(head.x + 18, head.y + 10, plateX - 10 - (head.x + 18), 30),
                battle.MonsterName,
                23,
                SignalSkin.Light,
                TextAnchor.MiddleLeft,
                true
            );
            CozyGui.Box(new Rect(plateX, head.y + 13, plate, 24), SignalSkin.Track, 0);
            CozyGui.Text(
                new Rect(plateX, head.y + 13, plate, 24),
                string.Format(Words.battle.turn, fight.Turn),
                15,
                SignalSkin.Light,
                TextAnchor.MiddleCenter,
                true
            );
            if (SignalSkin.BareIcon(new Rect(gearX, head.y + 11, gear, gear), CozyIcon.Gear, SignalSkin.Light))
                session.FlowHud.OpenSettings();
            SignalSkin.Bar(
                new Rect(head.x + 18, head.y + 46, width - 36, 26),
                fight.BossHealth / (float)Mathf.Max(1, fight.MaximumBossHealth),
                BossBar,
                string.Format(
                    Words.battle.health,
                    battle.Captured ? Words.battle.monster : Words.battle.boss,
                    fight.BossHealth,
                    fight.MaximumBossHealth
                )
            );
            SignalSkin.Bar(
                new Rect(head.x + 18, head.y + 78, width - 36, 26),
                fight.PlayerHealth / (float)Mathf.Max(1, fight.MaximumPlayerHealth),
                PlayerBar,
                string.Format(Words.battle.health, Words.battle.me, fight.PlayerHealth, fight.MaximumPlayerHealth)
            );
        }

        // The player's turn: the spell the signs make so far, the sign buttons when the hand cannot be read,
        // starting over and casting.
        void DrawPlayerTurn(
            BossBattleController battle,
            BossBattle fight,
            float w,
            float x,
            float width,
            float bottom,
            Rect head
        )
        {
            var spell = fight.CanAttack ? SpellAsset(fight.Spell.Id) : null;
            session.Marks.Set(SignalGuides.MarkSpell, new Rect(x, head.yMax + 10, width, 76));
            DrawSpellSlot(new Rect(x, head.yMax + 10, width, 76), fight, battle.ComboText, spell);
            const float tall = 84,
                small = 84,
                gap = 10;
            // The signs as buttons, above the two actions: when the player asked for them in settings, and
            // whenever the hand cannot be read just now (recognition waiting to retry or silent, or a PC),
            // so that a battle is never stuck on a camera that does not answer.
            bool readable = session.HandForeground && session.HandForeground.InputAvailable;
            if (manualSigns.On || !readable)
            {
                const float signTall = 62;
                float signY = bottom - tall - gap - signTall,
                    signWide = (width - gap * 2) / 3;
                if (!manualSigns.On && session.Platform.HasArCamera)
                    Say(w, signY - 34, Words.battle.handPaused, 16);
                for (int i = 0; i < ManualOrder.Length; i++)
                    if (
                        SignalSkin.IconButton(
                            new Rect(x + i * (signWide + gap), signY, signWide, signTall),
                            session.Text.battle.Sign(ManualOrder[i]),
                            SignIcon(ManualOrder[i]),
                            SignalSkin.Tone.Wood,
                            true,
                            20
                        )
                    )
                        battle.Recognize(ManualOrder[i]);
            }
            // Starting over is the quieter of the two: an icon and a word on the scene, no box.
            if (
                BareAction(
                    new Rect(x, bottom - tall, small, tall),
                    Words.battle.again,
                    CozyIcon.Refresh,
                    fight.Combo.Count > 0
                )
            )
                battle.ResetCombo();
            session.Marks.Set(
                SignalGuides.MarkCast,
                new Rect(x + small + gap, bottom - tall, width - small - gap, tall)
            );
            // The spell that the signs make is shown in the slot above; the cast button keeps its own sword.
            var icon = SignalSkin.Icon(SignalIconId.ActionBoss);
            if (
                ActionButton(
                    new Rect(x + small + gap, bottom - tall, width - small - gap, tall),
                    fight.CanAttack ? Words.battle.cast : Words.battle.showSign,
                    icon,
                    SignalSkin.Tone.Gold,
                    fight.CanAttack,
                    fight.CanAttack ? 30 : 19
                )
            )
                battle.Attack();
        }

        void DrawBossTell(BossBattleController battle, BossBattle fight, float w, float h)
        {
            // The boss strikes one of three sides, kept secret until the count ends; the player turns to face
            // another one (참참참). The three plates show which side the player is facing now.
            Say(w, h * .5f - 132, fight.AttackName, 28);
            Say(w, h * .5f - 92, $"{fight.Remaining:F1}", 34);
            float py = h * .5f + 74;
            DrawSides(session.Text, w, py, (int)battle.PlayerDirection, SignalSkin.Gold);
            SignalSkin.Outlined(
                new Rect(0, py - 40, w, 32),
                Words.battle.dodge,
                22,
                SignalSkin.Gold,
                SignalSkin.TitleOutline,
                2
            );
            Say(w, py + 48, Words.battle.dodgeHint, 15);
        }

        static readonly HandSign[] ManualOrder = { HandSign.Scissors, HandSign.Rock, HandSign.Paper };

        /// <summary>What the hand signs shown so far make: the spell's icon and name once they match one, the signs themselves until then.</summary>
        void DrawSpellSlot(Rect rect, BossBattle fight, string signs, AttackSpellDefinition spell)
        {
            SignalSkin.Panel(rect);
            var cell = new Rect(rect.x + 12, rect.y + 9, 56, 56);
            SignalSkin.Slot(cell);
            float tx = cell.xMax + 14,
                tw = rect.xMax - 14 - tx;
            if (spell)
            {
                var element = System.Array.Find(Catalog.elements, e => e && e.id == spell.elementId);
                if (element)
                    CozyGui.Box(new Rect(rect.x + 6, rect.y + 8, 4, rect.height - 22), element.color, 0);
                if (spell.icon)
                    SignalSkin.DrawIcon(new Rect(cell.x + 4, cell.y + 4, 48, 48), spell.icon.texture);
                SignalSkin.Text(
                    new Rect(tx, rect.y + 8, tw, 32),
                    spell.displayName,
                    24,
                    false,
                    TextAnchor.MiddleLeft,
                    true
                );
                DrawSigns(session.Text, new Rect(tx, rect.y + 38, tw, 28), fight.Combo, 16, true);
            }
            else
            {
                CozyGui.Title(cell, "?", 26, SignalSkin.InkSoft, TextAnchor.MiddleCenter, true);
                bool started = fight.Combo.Count > 0;
                if (started)
                    DrawSigns(session.Text, new Rect(tx, rect.y + 6, tw, 34), fight.Combo, 22, false);
                else
                    SignalSkin.Text(
                        new Rect(tx, rect.y + 8, tw, 32),
                        Words.battle.makeSpell,
                        18,
                        true,
                        TextAnchor.MiddleLeft
                    );
                SignalSkin.Text(
                    new Rect(tx, rect.y + 40, tw, 24),
                    started ? Words.battle.noSpell : Words.battle.combineSigns,
                    15,
                    true,
                    TextAnchor.MiddleLeft
                );
            }
        }

        readonly List<ResultRow> rewardRows = new List<ResultRow>();
        internal readonly List<ResultRow> scoreRows = new List<ResultRow>();

        /// <summary>
        /// What a grant paid, written out: the rows of the result screen, one to a line. For where a reward is only
        /// text (the developer overlay on a PC), so it reads what the player's screen lists.
        /// </summary>
        internal string RewardText(string grantId)
        {
            var rows = new List<ResultRow>();
            CollectRewards(rows, grantId);
            var text = new System.Text.StringBuilder();
            foreach (var row in rows)
            {
                if (text.Length > 0)
                    text.Append('\n');
                text.Append(row.Name);
                if (!string.IsNullOrEmpty(row.Amount))
                    text.Append(' ').Append(row.Amount);
            }
            return text.ToString();
        }

        /// <summary>What a grant paid, as rows: experience (and a level up), gold, each material, each recipe.</summary>
        void CollectRewards(List<ResultRow> rows, string grantId)
        {
            rows.Clear();
            if (grantId == null || !Progress.Results.TryGetValue(grantId, out var grant))
                return;
            if (!grant.Changed)
            {
                rows.Add(new ResultRow(null, Words.result.alreadyGranted, ""));
                return;
            }
            if (grant.Experience > 0)
                rows.Add(new ResultRow(SignalSkin.Icon(SignalIconId.RewardExperience), Words.common.experience, "+" + grant.Experience));
            if (grant.LeveledUp)
                rows.Add(
                    new ResultRow(
                        SignalSkin.Icon(SignalIconId.RewardLevel),
                        Words.common.levelUp,
                        $"{Words.common.LevelOf(grant.LevelBefore)} → {Words.common.LevelOf(grant.LevelAfter)}",
                        true
                    )
                );
            AppendLoot(rows, grant);
        }

        void AppendLoot(List<ResultRow> rows, ExperienceGrant grant)
        {
            if (grant.Gold > 0)
                rows.Add(new ResultRow(SignalSkin.Icon(SignalIconId.Gold), Words.common.gold, "+" + grant.Gold.ToString("N0")));
            foreach (var stack in grant.Loot.Materials)
            {
                var material = System.Array.Find(Catalog.materials, m => m && m.id == stack.Id);
                rows.Add(
                    new ResultRow(
                        material && material.icon ? material.icon.texture : SignalSkin.Icon(stack.Id),
                        material ? material.displayName : stack.Id,
                        "×" + stack.Quantity
                    )
                );
            }
            foreach (string recipeId in grant.Loot.Recipes)
            {
                var recipe = System.Array.Find(Catalog.recipes, r => r && r.id == recipeId);
                string made =
                    !recipe ? recipeId
                    : recipe.resultSpell ? recipe.resultSpell.displayName
                    : recipe.resultItem ? recipe.resultItem.displayName
                    : recipe.displayName;
                rows.Add(
                    new ResultRow(
                        recipe && recipe.icon ? recipe.icon.texture : null,
                        string.Format(Words.result.recipe, made),
                        Words.result.newlyLearned,
                        true
                    )
                );
            }
        }

        /// <summary>
        /// Trying again costs a charge. The orbs as they stand now go above the button (how many are left, and the
        /// countdown to the next one); the price sits inside the button, as it does on every button that spends one.
        /// </summary>
        float RetryHeight => (Catalog.chargesEnabled ? ChargeWidgets.Line + 8 : 0) + SignalSkin.MainHeight;

        bool DrawRetry(
            float x,
            float y,
            float width,
            string caption,
            string orb,
            ActionCharges charges,
            string label,
            bool enabled
        )
        {
            if (Catalog.chargesEnabled)
            {
                ChargeWidgets.Draw(Progress, new Rect(x, y, width, ChargeWidgets.Line), caption, orb, charges);
                y += ChargeWidgets.Line + 8;
            }
            // The left of two buttons: the way out stands beside it (DrawLeave).
            var rect = new Rect(x, y, (width - ResultGap) * .5f, SignalSkin.MainHeight);
            bool clicked = SignalSkin.Button(
                rect,
                Catalog.chargesEnabled ? "" : label,
                SignalSkin.Tone.Gold,
                enabled,
                24
            );
            if (Catalog.chargesEnabled)
            {
                Color ink = enabled ? SignalSkin.Ink : SignalSkin.DisabledInk;
                CozyGui.Title(
                    new Rect(rect.x, rect.y + 9, rect.width, 30),
                    label,
                    24,
                    ink,
                    TextAnchor.MiddleCenter,
                    true
                );
                ChargeWidgets.Cost(new Rect(rect.x, rect.y + 42, rect.width, 20), orb, ink);
            }
            return clicked;
        }

        const float ResultGap = 10;

        /// <summary>The way out of a result, as a button of the same size at the right of the one that tries again.</summary>
        bool DrawLeave(float x, float y, float width, string label)
        {
            float half = (width - ResultGap) * .5f;
            return SignalSkin.Button(
                new Rect(x + half + ResultGap, y + RetryHeight - SignalSkin.MainHeight, half, SignalSkin.MainHeight),
                label,
                SignalSkin.Tone.Red,
                true,
                24
            );
        }

        /// <summary>
        /// The end of a battle: the outcome written large over the scene, then one card - the rewards as a list in
        /// their own box (a picture, a name and an amount per row) and the way out under it. A lost boss fight can
        /// be tried again for one BP. A captured monster uses the exploration result instead.
        /// </summary>
        void DrawBattleResult(BossBattleController battle, float w, float h)
        {
            bool won = battle.Battle.Phase == BattlePhase.Won,
                retry = !won;
            if (rewardShown != battle.LastResult?.encounterId)
            {
                rewardShown = battle.LastResult?.encounterId;
                rewardScroll = Vector2.zero;
            }
            if (Event.current.type == EventType.Layout)
                CollectRewards(
                    rewardRows,
                    battle.LastResult == null ? null : RewardIds.Battle(battle.LastResult.encounterId)
                );
            const float pad = ResultPad;
            float x = 24,
                width = w - 48,
                bx = x + pad,
                bw = width - pad * 2;
            float list = ListHeight(rewardRows.Count, 6),
                message = rewardRows.Count == 0 ? 44 : 0;
            bool hint = retry && !battle.CanRetry && !string.IsNullOrEmpty(battle.RetryHint);
            float buttons = retry ? RetryHeight : SignalSkin.MainHeight;
            float height = pad + list + message + (hint ? 34 : 0) + buttons + pad + 6;
            var panel = new Rect(x, Mathf.Max(CozyGui.SafeTop + 230, (h - height) * .5f + 40), width, height);
            ResultTitle(w, panel.y - 76, won ? Words.result.cleared : Words.result.defeated, won);
            SignalSkin.Panel(panel);
            float y = panel.y + pad;
            if (rewardRows.Count > 0)
                y = DrawList(bx, y, bw, Words.result.rewards, rewardRows, 6, ref rewardScroll);
            else
            {
                SignalSkin.Text(
                    new Rect(bx, y, bw, 36),
                    won ? Words.result.noRewards : Words.result.fellToBoss,
                    18,
                    true,
                    TextAnchor.MiddleCenter
                );
                y += message;
            }
            if (hint)
            {
                SignalSkin.Text(new Rect(bx, y, bw, 28), battle.RetryHint, 16, true, TextAnchor.MiddleCenter);
                y += 34;
            }
            if (won)
            {
                if (SignalSkin.Main(new Rect(bx, y, bw, SignalSkin.MainHeight), Words.result.endBoss))
                    fade.Through(() => battle.Exit());
            }
            else
            {
                if (
                    DrawRetry(
                        bx,
                        y,
                        bw,
                        Words.common.bp,
                        SignalIconId.ChargeBp,
                        Progress.BossCharges(SignalHunterApp.Now),
                        Words.common.retry,
                        battle.CanRetry
                    )
                )
                {
                    fade.Through(battle.Retry);
                    return;
                }
                if (DrawLeave(bx, y, bw, Words.result.endBoss))
                    fade.Through(() => battle.Exit());
            }
        }

        Vector2 scoreScroll;
        internal string scoreRound;

        /// <summary>
        /// The end of an exploration, in the same shape as the end of a battle: the outcome written large, then one
        /// card with the experience the hunt earned, item by item (the catch, each quest, the sum; the name left and
        /// the amount right), and under it two buttons: another go for one AP, and the way out. The hunt's score is experience:
        /// there are no separate points. An exploration succeeds only when the monster was caught and its battle
        /// won; a failed one pays nothing, so its card says only why.
        /// </summary>
        public void DrawHuntResult(HuntRound round, float w, float h)
        {
            var result = round.Result.Value;
            var score = session.Settlement.LastScore;
            var fought = session.Boss.LastResult;
            bool foughtHere = fought != null && fought.sourceRoundId == round.RoundId;
            bool lostBattle = result.Won && foughtHere && fought.outcome != EncounterOutcome.Won;
            bool success = result.Won && !lostBattle;
            if (Event.current.type == EventType.Layout)
            {
                CollectScoreRows(round, result, score, fought, foughtHere, success);
            }
            CozyGui.BlockWorldInput(new Rect(0, 0, w, h));
            const float pad = ResultPad;
            float x = 24,
                width = w - 48,
                bx = x + pad,
                bw = width - pad * 2;
            bool none = scoreRows.Count == 0;
            bool allowed = session.Rules.CanStartHunt(round);
            string blocked = allowed ? null : session.Rules.HuntRetryHint;
            bool hint = !string.IsNullOrEmpty(blocked);
            float height =
                pad
                + ListHeight(scoreRows.Count, 7)
                + (none ? 44 : 0)
                + (hint ? 34 : 0)
                + RetryHeight
                + pad
                + 6;
            var panel = new Rect(x, Mathf.Max(CozyGui.SafeTop + 96, (h - height) * .5f + 30), width, height);
            ResultTitle(w, panel.y - 76, success ? Words.result.exploreWon : Words.result.exploreLost, success);
            SignalSkin.Panel(panel);
            float y = panel.y + pad;
            y = DrawList(bx, y, bw, Words.result.exploreRewards, scoreRows, 7, ref scoreScroll);
            if (none)
            {
                SignalSkin.Text(
                    new Rect(bx, y, bw, 36),
                    !result.Won ? Words.result.monsterFled
                        : lostBattle ? Words.result.lostBattle
                        : Words.result.noRewards,
                    18,
                    true,
                    TextAnchor.MiddleCenter
                );
                y += 44;
            }
            if (hint)
            {
                SignalSkin.Text(new Rect(bx, y, bw, 28), blocked, 16, true, TextAnchor.MiddleCenter);
                y += 34;
            }
            if (
                DrawRetry(
                    bx,
                    y,
                    bw,
                    Words.common.ap,
                    SignalIconId.ChargeAp,
                    Progress.ExplorationCharges(SignalHunterApp.Now),
                    Words.common.retry,
                    allowed
                )
            )
            {
                fade.Through(session.Restart);
                return;
            }
            if (DrawLeave(bx, y, bw, Words.result.endExplore))
                fade.Through(session.ReturnToOpening);
        }

        // The rows of the result card, rebuilt once per layout pass: the catch, each quest, the battle, the sum,
        // a level up, the loot and the time.
        void CollectScoreRows(
            HuntRound round,
            RoundResult result,
            RoundScore score,
            BattleCompletion fought,
            bool foughtHere,
            bool success
        )
        {
            if (scoreRound != round.RoundId)
            {
                scoreRound = round.RoundId;
                scoreScroll = Vector2.zero;
            }
            scoreRows.Clear();
            if (success && score != null)
            {
                int quests = 0;
                foreach (var quest in score.Quests)
                    quests += quest.Experience;
                scoreRows.Add(
                    new ResultRow(null, Words.result.capture, "+" + (score.Experience - quests), mark: CozyIcon.Check)
                );
                foreach (var quest in score.Quests)
                    scoreRows.Add(
                        new ResultRow(
                            null,
                            quest.Quest.Name,
                            quest.Achieved ? "+" + quest.Experience : Words.result.notAchieved,
                            mark: CozyIcon.Check,
                            soft: !quest.Achieved
                        )
                    );
                Progress.Results.TryGetValue(RewardIds.Round(round.RoundId), out var huntGrant);
                ExperienceGrant combatGrant = default;
                if (foughtHere)
                    Progress.Results.TryGetValue(RewardIds.Battle(fought.encounterId), out combatGrant);
                if (combatGrant.Experience > 0)
                    scoreRows.Add(
                        new ResultRow(
                            null,
                            Words.result.monsterDefeated,
                            "+" + combatGrant.Experience,
                            mark: CozyIcon.Check
                        )
                    );
                int huntXp = huntGrant.Changed ? huntGrant.Experience : score.Experience;
                scoreRows.Add(
                    new ResultRow(
                        SignalSkin.Icon(SignalIconId.RewardExperience),
                        Words.result.experienceGained,
                        "+" + (huntXp + combatGrant.Experience),
                        true
                    )
                );
                if (huntGrant.LeveledUp || combatGrant.LeveledUp)
                    scoreRows.Add(
                        new ResultRow(
                            SignalSkin.Icon(SignalIconId.RewardLevel),
                            Words.common.levelUp,
                            $"{Words.common.LevelOf(huntGrant.Changed ? huntGrant.LevelBefore : combatGrant.LevelBefore)} → {Words.common.LevelOf(combatGrant.Changed ? combatGrant.LevelAfter : huntGrant.LevelAfter)}",
                            true
                        )
                    );
                if (combatGrant.Changed)
                    AppendLoot(scoreRows, combatGrant);
                scoreRows.Add(
                    new ResultRow(
                        null,
                        Words.result.captureTime,
                        RoundRecord.Clock(result.Seconds),
                        mark: CozyIcon.Clock,
                        soft: true
                    )
                );
            }
        }
    }
}
