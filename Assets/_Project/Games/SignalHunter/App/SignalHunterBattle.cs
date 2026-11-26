using System.Collections.Generic;
using ArHunt;
using ArHunt.Core;
using UnityEngine;

namespace SignalHunter
{
    /// <summary>
    /// Signal Hunter's battle screen, for a captured monster and a boss stage alike: the fight's rules and model stay
    /// with the shared battle controller; this draws them in the game's own skin. Top: the opponent and both health
    /// bars. Under it: the spell the recognised hand signs make, with its icon. Bottom: start over (small) and cast
    /// (wide, under the thumb).
    /// </summary>
    public sealed partial class SignalHunterApp : IBattleFrontEnd, IHuntResultFrontEnd
    {
        static readonly Color BossBar = new Color32(214, 84, 72, 255),
            PlayerBar = new Color32(120, 200, 110, 255);
        Vector2 rewardScroll;
        string rewardShown;
        Dictionary<string, AttackSpellDefinition> spellAssets;

        public void DrawBattle(BossBattleController battle)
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
                bool settings = session.FlowHud.SettingsOpen,
                    inert = CozyGui.Inert;
                CozyGui.Inert = inert || settings;
                try
                {
                    DrawBattleScreen(battle, CozyGui.Width, CozyGui.Height);
                }
                finally
                {
                    CozyGui.Inert = inert;
                }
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
                        fight.LastHitPart == BossPart.Miss ? "battle_miss" : "battle_hit",
                        fight.LastHitPart == BossPart.Miss ? 1.6f : 2.5f
                    );
                else if (fight.Phase == BattlePhase.BossTell)
                {
                    SignalAudio.Play("battle_tell", 1.6f);
                    soundSecond = Mathf.CeilToInt(fight.Remaining);
                }
                // The boss struck (the fight may end with it): the blow landed or was dodged.
                else if (before == BattlePhase.BossTell)
                    SignalAudio.Play(fight.LastDodged ? "battle_dodge" : "battle_hurt", fight.LastDodged ? 2f : 2.5f);
                return;
            }
            // During the tell: a blip as each whole second of the countdown passes.
            int second = Mathf.CeilToInt(fight.Remaining);
            if (second < soundSecond && second > 0)
                SignalAudio.Play("battle_tick", 1.2f);
            soundSecond = second;
        }

        // A battle comes up out of black (SignalHunterFade), and for a moment the words over it (the monster just
        // caught, or the boss's name) are written like the title: outlined, no plate.
        const float IntroBanner = 1.4f;
        string introFor;
        float introAt,
            heldSince = -1;

        void DrawBattleIntro(BossBattleController battle, float w, float h)
        {
            float t = Time.unscaledTime - introAt;
            if (t >= IntroBanner || battle.Battle.Finished)
                return;
            SignalSkin.Outlined(
                new Rect(0, h * .29f, w, 66),
                battle.Captured ? "잡았다!" : battle.MonsterName,
                48,
                SignalSkin.Light,
                TitleOutline,
                3
            );
            SignalSkin.Outlined(
                new Rect(0, h * .29f + 64, w, 34),
                battle.Captured ? "토벌 시작" : "등장!",
                24,
                SignalSkin.Gold,
                TitleOutline,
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

        static void Say(float w, float y, string text, int size) =>
            SignalSkin.Outlined(new Rect(0, y, w, size + 10), text, size, SignalSkin.Light, TitleOutline, 2);

        static readonly Color[] FingerColors =
        {
            Color.yellow,
            Color.cyan,
            Color.green,
            new Color(1, .55f, .15f),
            Color.magenta,
        };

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
                $"{fight.Turn}턴",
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
                $"{(battle.Captured ? "몬스터" : "보스")}  {fight.BossHealth} / {fight.MaximumBossHealth}"
            );
            SignalSkin.Bar(
                new Rect(head.x + 18, head.y + 78, width - 36, 26),
                fight.PlayerHealth / (float)Mathf.Max(1, fight.MaximumPlayerHealth),
                PlayerBar,
                $"나  {fight.PlayerHealth} / {fight.MaximumPlayerHealth}"
            );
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
                    Say(w, h * .5f - 70, "몬스터 위치를 다시 찾는 중이에요", 20);
                return;
            }
            heldSince = -1;
            if (fight.Phase == BattlePhase.PlayerTurn)
            {
                var spell = fight.CanAttack ? SpellAsset(fight.Spell.Id) : null;
                DrawSpellSlot(new Rect(x, head.yMax + 10, width, 76), fight, battle.ComboText, spell);
                const float tall = 84,
                    small = 84,
                    gap = 10;
                // The signs as buttons, above the two actions: when the player asked for them in settings, and
                // whenever the hand cannot be read just now (recognition waiting to retry or silent, or a PC),
                // so that a battle is never stuck on a camera that does not answer.
                bool readable = session.HandForeground && session.HandForeground.InputAvailable;
                if (ManualSigns || !readable)
                {
                    const float signTall = 62;
                    float signY = bottom - tall - gap - signTall,
                        signWide = (width - gap * 2) / 3;
                    if (!ManualSigns && !session.Desktop)
                        Say(w, signY - 34, "손 인식이 잠시 멈췄어요. 버튼으로 입력하세요", 16);
                    for (int i = 0; i < ManualOrder.Length; i++)
                        if (
                            SignalSkin.IconButton(
                                new Rect(x + i * (signWide + gap), signY, signWide, signTall),
                                AttackSpellCatalog.SignName(ManualOrder[i]),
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
                    BareAction(new Rect(x, bottom - tall, small, tall), "다시", CozyIcon.Refresh, fight.Combo.Count > 0)
                )
                    battle.ResetCombo();
                // The spell that the signs make is shown in the slot above; the cast button keeps its own sword.
                var icon = SignalSkin.Icon("action_boss");
                if (
                    ActionButton(
                        new Rect(x + small + gap, bottom - tall, width - small - gap, tall),
                        fight.CanAttack ? "발동!" : "손동작을 보여 주세요",
                        icon,
                        SignalSkin.Tone.Gold,
                        fight.CanAttack,
                        fight.CanAttack ? 30 : 19
                    )
                )
                    battle.Attack();
            }
            else if (fight.Phase == BattlePhase.BossTell)
            {
                // The boss strikes one of three sides, kept secret until the count ends; the player turns to face
                // another one (참참참). The three plates show which side the player is facing now.
                Say(w, h * .5f - 132, fight.AttackName, 28);
                Say(w, h * .5f - 92, $"{fight.Remaining:F1}", 34);
                float py = h * .5f + 74;
                DrawSides(w, py, (int)battle.PlayerDirection, SignalSkin.Gold);
                SignalSkin.Outlined(
                    new Rect(0, py - 40, w, 32),
                    "피하려면 참참참!",
                    22,
                    SignalSkin.Gold,
                    TitleOutline,
                    2
                );
                Say(w, py + 48, "타이머가 0이 될 때 보스가 치는 쪽을 보고 있으면 맞아요", 15);
            }
            else
                DrawOutcome(battle, fight, w, h);
        }

        static readonly HandSign[] ManualOrder = { HandSign.Scissors, HandSign.Rock, HandSign.Paper };
        bool? manualSigns;

        /// <summary>The player's choice (settings) to give the hand signs with buttons instead of the camera. Remembered on the device.</summary>
        public bool ManualSigns
        {
            get
            {
                manualSigns ??= PlayerPrefs.GetInt(session.PreferenceKey("ManualSigns"), 0) == 1;
                return manualSigns.Value;
            }
            set
            {
                if (ManualSigns == value)
                    return;
                manualSigns = value;
                // Discard an in-flight pose from the previous input mode without hiding the hand mask.
                if (session.HandForeground)
                    session.HandForeground.ResetGestureInput();
                PlayerPrefs.SetInt(session.PreferenceKey("ManualSigns"), value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }
        static readonly Color Hurt = new Color32(255, 132, 110, 255),
            Faint = new Color32(206, 214, 226, 255);

        /// <summary>
        /// The three sides as plates in a row: the two outer ones arrows pointing their way, the middle one plain.
        /// One of them is lit in the given colour (the side the player faces, or the side the boss struck).
        /// </summary>
        static void DrawSides(float w, float y, int lit, Color colour)
        {
            const float plate = 96,
                gap = 26;
            float x = w * .5f - (plate * 3 + gap * 2) * .5f;
            for (int side = 0; side < 3; side++)
            {
                var rect = new Rect(x + side * (plate + gap), y, plate, 40);
                SignalSkin.ArrowPlate(rect, side - 1, side == lit ? colour : new Color(.16f, .1f, .06f, .7f));
                CozyGui.Text(
                    rect,
                    AttackSpellCatalog.DirectionName((DodgeDirection)side),
                    18,
                    side == lit ? SignalSkin.Ink : SignalSkin.Light,
                    TextAnchor.MiddleCenter,
                    true
                );
            }
        }

        /// <summary>
        /// What just happened, on two lines: who did what, then how it went, larger and in its own colour (gold for
        /// what went the player's way, red for damage taken). A third, smaller line adds the element's effect.
        /// </summary>
        static void DrawOutcome(BossBattleController battle, BossBattle fight, float w, float h)
        {
            string what,
                result,
                note = null;
            Color tone;
            if (fight.Phase == BattlePhase.PlayerAttack)
            {
                bool miss = fight.LastHitPart == BossPart.Miss;
                what = fight.LastSpell;
                result = miss ? "빗나갔어요" : $"{fight.LastDamage} 피해";
                tone = miss ? Faint : SignalSkin.Gold;
                if (fight.Interrupted)
                    note = "다음 공격을 막았어요!";
                else if (!miss)
                    note =
                        fight.LastAttackElementMultiplier > 1 ? "효과적!"
                        : fight.LastAttackElementMultiplier < 1 ? "효과가 약해요"
                        : null;
            }
            else if (fight.Interrupted)
            {
                what = $"{battle.MonsterName}의 공격";
                result = "차단 성공!";
                tone = SignalSkin.Gold;
            }
            else
            {
                what = $"{battle.MonsterName}의 {AttackSpellCatalog.DirectionName(fight.BossDirection)} 공격";
                result = fight.LastDodged ? "회피 성공!" : $"{fight.LastReceivedDamage} 피해";
                tone = fight.LastDodged ? SignalSkin.Gold : Hurt;
            }
            Say(w, h * .5f - 132, what, 22);
            SignalSkin.Outlined(new Rect(0, h * .5f - 98, w, 46), result, 34, tone, TitleOutline, 3);
            if (note != null)
                Say(w, h * .5f - 50, note, 18);
            // The boss's swing looks the same whichever side it strikes: the three plates show which one it was.
            if (fight.Phase != BattlePhase.PlayerAttack && !fight.Interrupted)
                DrawSides(w, h * .5f + 74, (int)fight.BossDirection, Hurt);
        }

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
                var element = System.Array.Find(catalog.elements, e => e && e.id == spell.elementId);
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
                DrawSigns(new Rect(tx, rect.y + 38, tw, 28), fight.Combo, 16, true);
            }
            else
            {
                CozyGui.Title(cell, "?", 26, SignalSkin.InkSoft, TextAnchor.MiddleCenter, true);
                bool started = fight.Combo.Count > 0;
                if (started)
                    DrawSigns(new Rect(tx, rect.y + 6, tw, 34), fight.Combo, 22, false);
                else
                    SignalSkin.Text(
                        new Rect(tx, rect.y + 8, tw, 32),
                        "손동작으로 마법을 만들어요",
                        18,
                        true,
                        TextAnchor.MiddleLeft
                    );
                SignalSkin.Text(
                    new Rect(tx, rect.y + 40, tw, 24),
                    started ? "아직 마법이 아니에요. 이어서 보여 주세요" : "가위, 바위, 보를 차례로 보여 주세요",
                    15,
                    true,
                    TextAnchor.MiddleLeft
                );
            }
        }

        static string SignIcon(HandSign sign) =>
            sign == HandSign.Rock ? "sign_rock"
            : sign == HandSign.Scissors ? "sign_scissors"
            : "sign_paper";

        /// <summary>Hand signs in a row, each as its picture (when the icon set has one) and its name, with arrows between.</summary>
        static void DrawSigns(Rect rect, IReadOnlyList<HandSign> signs, int size, bool soft)
        {
            float x = rect.x,
                s = Mathf.Min(rect.height, size + 12);
            for (int i = 0; i < signs.Count; i++)
            {
                if (i > 0)
                {
                    SignalSkin.Text(new Rect(x, rect.y, 24, rect.height), "→", size, true, TextAnchor.MiddleCenter);
                    x += 24;
                }
                var icon = SignalSkin.Icon(SignIcon(signs[i]));
                if (icon)
                {
                    SignalSkin.DrawIcon(new Rect(x, rect.center.y - s * .5f, s, s), icon, false, true);
                    x += s + 4;
                }
                string name = AttackSpellCatalog.SignName(signs[i]);
                float width = CozyGui.Style(size, TextAnchor.MiddleLeft, !soft).CalcSize(new GUIContent(name)).x + 4;
                SignalSkin.Text(
                    new Rect(x, rect.y, width, rect.height),
                    name,
                    size,
                    soft,
                    TextAnchor.MiddleLeft,
                    !soft
                );
                x += width + 2;
            }
        }

        /// <summary>An action without a box, for the scene: a line icon over its word, both outlined by a shadow.</summary>
        static bool BareAction(Rect rect, string label, CozyIcon icon, bool enabled)
        {
            bool clicked = CozyGui.Clickable(rect, enabled, out bool hot);
            float sink = hot ? 2 : 0,
                alpha = enabled ? 1 : .35f;
            const float s = 38;
            var at = new Rect(rect.center.x - s * .5f, rect.y + 8 + sink, s, s);
            CozyIcons.Draw(
                new Rect(at.x, at.y + 3, s, s),
                icon,
                new Color(TitleOutline.r, TitleOutline.g, TitleOutline.b, alpha)
            );
            CozyIcons.Draw(at, icon, new Color(SignalSkin.Light.r, SignalSkin.Light.g, SignalSkin.Light.b, alpha));
            if (enabled)
                SignalSkin.Outlined(
                    new Rect(rect.x, rect.y + 50 + sink, rect.width, 26),
                    label,
                    17,
                    SignalSkin.Light,
                    TitleOutline,
                    2
                );
            else
                CozyGui.Title(
                    new Rect(rect.x, rect.y + 50, rect.width, 26),
                    label,
                    17,
                    new Color(SignalSkin.Light.r, SignalSkin.Light.g, SignalSkin.Light.b, alpha),
                    TextAnchor.MiddleCenter,
                    true
                );
            if (clicked)
                SignalAudio.Play("back");
            return clicked;
        }

        /// <summary>Battle button with a pixel icon: stacked on a square button, side by side on a wide one.</summary>
        static bool ActionButton(Rect rect, string label, Texture2D icon, SignalSkin.Tone tone, bool enabled, int size)
        {
            bool clicked = SignalSkin.Button(rect, "", tone, enabled, size);
            Color ink = !enabled ? new Color(1, 1, 1, .85f) : SignalSkin.Ink;
            var face = new Rect(rect.x, rect.y, rect.width, rect.height - 6);
            if (rect.width < 120)
            {
                if (icon)
                    SignalSkin.DrawIcon(new Rect(face.center.x - 20, face.y + 8, 40, 40), icon, !enabled);
                CozyGui.Title(
                    new Rect(face.x, face.yMax - 28, face.width, 24),
                    label,
                    size,
                    ink,
                    TextAnchor.MiddleCenter,
                    true
                );
            }
            else
            {
                const float s = 56;
                float textWidth = CozyGui
                    .Style(size, TextAnchor.MiddleLeft, true, true)
                    .CalcSize(new GUIContent(label))
                    .x;
                float start = face.center.x - (s + 12 + textWidth) * .5f;
                if (icon)
                    SignalSkin.DrawIcon(new Rect(start, face.center.y - s * .5f, s, s), icon, !enabled);
                CozyGui.Title(
                    new Rect(start + s + 12, face.y, textWidth + 6, face.height),
                    label,
                    size,
                    ink,
                    TextAnchor.MiddleLeft,
                    true
                );
            }
            return clicked;
        }

        /// <summary>One line of a result list: what it is against the left edge (with its picture), how much against the right.</summary>
        readonly struct ResultRow
        {
            public readonly Texture2D Icon;
            public readonly CozyIcon? Mark;
            public readonly string Name,
                Amount;
            public readonly bool Highlight,
                Soft;

            public ResultRow(
                Texture2D icon,
                string name,
                string amount,
                bool highlight = false,
                CozyIcon? mark = null,
                bool soft = false
            )
            {
                Icon = icon;
                Name = name;
                Amount = amount;
                Highlight = highlight;
                Mark = mark;
                Soft = soft;
            }
        }

        static readonly Color Earned = new Color32(172, 84, 58, 255),
            Done = new Color32(92, 122, 52, 255);
        readonly List<ResultRow> rewardRows = new List<ResultRow>(),
            scoreRows = new List<ResultRow>();

        /// <summary>What a grant paid, as rows: experience (and a level up), gold, each material, each recipe.</summary>
        void CollectRewards(List<ResultRow> rows, string grantId)
        {
            rows.Clear();
            if (grantId == null || !Progress.Results.TryGetValue(grantId, out var grant))
                return;
            if (!grant.Changed)
            {
                rows.Add(new ResultRow(null, "이미 받은 보상이에요", ""));
                return;
            }
            if (grant.Experience > 0)
                rows.Add(new ResultRow(SignalSkin.Icon("reward_exp"), "경험치", "+" + grant.Experience));
            if (grant.LeveledUp)
                rows.Add(
                    new ResultRow(
                        SignalSkin.Icon("reward_level"),
                        "레벨 업!",
                        $"Lv.{grant.LevelBefore} → Lv.{grant.LevelAfter}",
                        true
                    )
                );
            AppendLoot(rows, grant);
        }

        void AppendLoot(List<ResultRow> rows, ExperienceGrant grant)
        {
            if (grant.Gold > 0)
                rows.Add(new ResultRow(SignalSkin.Icon("gold"), "골드", "+" + grant.Gold.ToString("N0")));
            foreach (var stack in grant.Loot.Materials)
            {
                var material = System.Array.Find(catalog.materials, m => m && m.id == stack.Id);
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
                var recipe = System.Array.Find(catalog.recipes, r => r && r.id == recipeId);
                string made =
                    !recipe ? recipeId
                    : recipe.resultSpell ? recipe.resultSpell.displayName
                    : recipe.resultItem ? recipe.resultItem.displayName
                    : recipe.displayName;
                rows.Add(
                    new ResultRow(
                        recipe && recipe.icon ? recipe.icon.texture : null,
                        made + " 제작법",
                        "새로 배움",
                        true
                    )
                );
            }
        }

        const float RowHeight = 44,
            ResultPad = 18;

        /// <summary>Height of a captioned list box holding up to <paramref name="most"/> rows before it scrolls.</summary>
        static float ListHeight(int count, int most) =>
            count == 0 ? 0 : 30 + Mathf.Min(count, most) * RowHeight + 8 + 12;

        /// <summary>A caption and, under it, the rows in their own recessed box. Returns the y below it.</summary>
        static float DrawList(
            float x,
            float y,
            float width,
            string caption,
            List<ResultRow> rows,
            int most,
            ref Vector2 scroll
        )
        {
            if (rows.Count == 0)
                return y;
            float content = rows.Count * RowHeight,
                shown = Mathf.Min(rows.Count, most) * RowHeight;
            SignalSkin.Text(new Rect(x, y, width, 26), caption, 18, true, TextAnchor.MiddleLeft, true);
            var box = new Rect(x, y + 30, width, shown + 8);
            SignalSkin.Slot(box);
            bool scrolls = content > shown + .5f;
            float inner = width - 16 - (scrolls ? 18 : 0);
            scroll = GUI.BeginScrollView(
                new Rect(box.x + 8, box.y + 4, width - 16, shown),
                scroll,
                new Rect(0, 0, inner, content)
            );
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                float ry = i * RowHeight;
                if (i > 0)
                    CozyGui.Box(new Rect(0, ry, inner, 2), new Color(.55f, .42f, .28f, .35f), 0);
                if (row.Icon)
                    SignalSkin.DrawIcon(new Rect(2, ry + 6, 32, 32), row.Icon);
                else if (row.Mark.HasValue)
                    CozyIcons.Draw(
                        new Rect(6, ry + 10, 24, 24),
                        row.Mark.Value,
                        row.Soft ? new Color32(176, 160, 138, 255) : Done
                    );
                Color amount =
                    row.Highlight ? Earned
                    : row.Soft ? SignalSkin.InkSoft
                    : SignalSkin.Ink;
                float amountWidth = Mathf.Min(
                    inner * .5f,
                    CozyGui.Style(18, TextAnchor.MiddleRight, true).CalcSize(new GUIContent(row.Amount)).x + 8
                );
                SignalSkin.Text(
                    new Rect(44, ry, inner - 44 - amountWidth - 6, RowHeight),
                    row.Name,
                    18,
                    row.Soft,
                    TextAnchor.MiddleLeft,
                    !row.Soft
                );
                CozyGui.Text(
                    new Rect(inner - amountWidth - 4, ry, amountWidth, RowHeight),
                    row.Amount,
                    18,
                    amount,
                    TextAnchor.MiddleRight,
                    true
                );
            }
            GUI.EndScrollView();
            return y + 30 + shown + 8 + 12;
        }

        /// <summary>
        /// Trying again costs a charge. The orbs as they stand now go above the button (how many are left, and the
        /// countdown to the next one); the price sits inside the button, as it does on every button that spends one.
        /// </summary>
        float RetryHeight => (catalog.chargesEnabled ? ChargeLine + 8 : 0) + SignalSkin.MainHeight;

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
            if (catalog.chargesEnabled)
            {
                charges.Refresh(Now);
                DrawCharges(new Rect(x, y, width, ChargeLine), caption, orb, charges);
                y += ChargeLine + 8;
            }
            var rect = new Rect(x, y, width, SignalSkin.MainHeight);
            bool clicked = SignalSkin.Button(
                rect,
                catalog.chargesEnabled ? "" : label,
                SignalSkin.Tone.Gold,
                enabled,
                24
            );
            if (catalog.chargesEnabled)
            {
                Color ink = enabled ? SignalSkin.Ink : new Color(1, 1, 1, .85f);
                CozyGui.Title(
                    new Rect(rect.x, rect.y + 9, rect.width, 30),
                    label,
                    24,
                    ink,
                    TextAnchor.MiddleCenter,
                    true
                );
                Cost(new Rect(rect.x, rect.y + 42, rect.width, 20), orb, ink);
            }
            return clicked;
        }

        /// <summary>The outcome written large over the scene, like the title: gold for a success.</summary>
        static void ResultTitle(float w, float y, string text, bool good) =>
            SignalSkin.Outlined(
                new Rect(0, y, w, 60),
                text,
                44,
                good ? SignalSkin.Gold : SignalSkin.Light,
                TitleOutline,
                3
            );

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
                    battle.LastResult == null ? null : "battle:" + battle.LastResult.encounterId
                );
            const float pad = ResultPad;
            float x = 24,
                width = w - 48,
                bx = x + pad,
                bw = width - pad * 2;
            float list = ListHeight(rewardRows.Count, 6),
                message = rewardRows.Count == 0 ? 44 : 0;
            bool hint = retry && !battle.CanRetry && !string.IsNullOrEmpty(battle.RetryHint);
            float buttons = retry ? RetryHeight + 8 + SignalSkin.LinkHeight : SignalSkin.MainHeight;
            float height = pad + list + message + (hint ? 34 : 0) + buttons + pad + 6;
            var panel = new Rect(x, Mathf.Max(CozyGui.SafeTop + 230, (h - height) * .5f + 40), width, height);
            ResultTitle(w, panel.y - 76, won ? "클리어!" : "전투 패배", won);
            SignalSkin.Panel(panel);
            float y = panel.y + pad;
            if (rewardRows.Count > 0)
                y = DrawList(bx, y, bw, "보상", rewardRows, 6, ref rewardScroll);
            else
            {
                SignalSkin.Text(
                    new Rect(bx, y, bw, 36),
                    won ? "받은 보상이 없어요" : "보스에게 쓰러졌어요",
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
                if (SignalSkin.Main(new Rect(bx, y, bw, SignalSkin.MainHeight), "토벌 종료"))
                    FadeThrough(() => battle.Exit());
            }
            else
            {
                if (
                    DrawRetry(
                        bx,
                        y,
                        bw,
                        "BP",
                        "charge_bp",
                        Progress.Player.Data.bossCharges,
                        "다시 도전",
                        battle.CanRetry
                    )
                )
                {
                    FadeThrough(battle.Retry);
                    return;
                }
                // Leaving is the quieter choice: plain words, not a second button.
                if (
                    SignalSkin.Link(
                        new Rect(bx, y + RetryHeight + 8, bw, SignalSkin.LinkHeight),
                        "토벌 종료",
                        CozyIcon.Back
                    )
                )
                    FadeThrough(() => battle.Exit());
            }
        }

        Vector2 scoreScroll;
        string scoreRound;

        /// <summary>
        /// The end of an exploration, in the same shape as the end of a battle: the outcome written large, then one
        /// card with the experience the hunt earned, item by item (the catch, each quest, the sum; the name left and
        /// the amount right), and under it another go for one AP or the way out. The hunt's score is experience:
        /// there are no separate points. An exploration succeeds only when the monster was caught and its battle
        /// won; a failed one pays nothing, so its card says only why.
        /// </summary>
        public void DrawHuntResult(HuntRound round, float w, float h)
        {
            var result = round.Result.Value;
            var score = session.LastScore;
            var fought = session.Boss.LastResult;
            bool foughtHere = fought != null && fought.sourceRoundId == round.RoundId;
            bool lostBattle = result.Won && foughtHere && fought.outcome != EncounterOutcome.Won;
            bool success = result.Won && !lostBattle;
            if (Event.current.type == EventType.Layout)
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
                    scoreRows.Add(new ResultRow(null, "포획", "+" + (score.Experience - quests), mark: CozyIcon.Check));
                    foreach (var quest in score.Quests)
                        scoreRows.Add(
                            new ResultRow(
                                null,
                                quest.Quest.Name,
                                quest.Achieved ? "+" + quest.Experience : "미달성",
                                mark: CozyIcon.Check,
                                soft: !quest.Achieved
                            )
                        );
                    Progress.Results.TryGetValue("round:" + round.RoundId, out var huntGrant);
                    ExperienceGrant combatGrant = default;
                    if (foughtHere)
                        Progress.Results.TryGetValue("battle:" + fought.encounterId, out combatGrant);
                    if (combatGrant.Experience > 0)
                        scoreRows.Add(
                            new ResultRow(null, "몬스터 처치", "+" + combatGrant.Experience, mark: CozyIcon.Check)
                        );
                    int huntXp = huntGrant.Changed ? huntGrant.Experience : score.Experience;
                    scoreRows.Add(
                        new ResultRow(
                            SignalSkin.Icon("reward_exp"),
                            "받은 경험치",
                            "+" + (huntXp + combatGrant.Experience),
                            true
                        )
                    );
                    if (huntGrant.LeveledUp || combatGrant.LeveledUp)
                        scoreRows.Add(
                            new ResultRow(
                                SignalSkin.Icon("reward_level"),
                                "레벨 업!",
                                $"Lv.{(huntGrant.Changed ? huntGrant.LevelBefore : combatGrant.LevelBefore)} → Lv.{(combatGrant.Changed ? combatGrant.LevelAfter : huntGrant.LevelAfter)}",
                                true
                            )
                        );
                    if (combatGrant.Changed)
                        AppendLoot(scoreRows, combatGrant);
                    scoreRows.Add(
                        new ResultRow(
                            null,
                            "포획 시간",
                            RoundRecord.Clock(result.Seconds),
                            mark: CozyIcon.Clock,
                            soft: true
                        )
                    );
                }
            }
            CozyGui.BlockWorldInput(new Rect(0, 0, w, h));
            const float pad = ResultPad;
            float x = 24,
                width = w - 48,
                bx = x + pad,
                bw = width - pad * 2;
            bool none = scoreRows.Count == 0;
            bool allowed = session.CanStartHunt?.Invoke(round) ?? true;
            string blocked = allowed ? null : session.HuntRetryHint?.Invoke();
            bool hint = !string.IsNullOrEmpty(blocked);
            float height =
                pad
                + ListHeight(scoreRows.Count, 7)
                + (none ? 44 : 0)
                + (hint ? 34 : 0)
                + RetryHeight
                + 8
                + SignalSkin.LinkHeight
                + pad
                + 6;
            var panel = new Rect(x, Mathf.Max(CozyGui.SafeTop + 96, (h - height) * .5f + 30), width, height);
            ResultTitle(w, panel.y - 76, success ? "탐험 성공!" : "탐험 실패", success);
            SignalSkin.Panel(panel);
            float y = panel.y + pad;
            y = DrawList(bx, y, bw, "탐험 보상", scoreRows, 7, ref scoreScroll);
            if (none)
            {
                SignalSkin.Text(
                    new Rect(bx, y, bw, 36),
                    !result.Won ? "몬스터가 달아났어요"
                        : lostBattle ? "전투에서 져서 몬스터를 놓쳤어요"
                        : "받은 보상이 없어요",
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
            if (DrawRetry(bx, y, bw, "AP", "charge_ap", Progress.Player.Data.explorationCharges, "다시 도전", allowed))
            {
                FadeThrough(session.Restart);
                return;
            }
            if (
                SignalSkin.Link(
                    new Rect(bx, y + RetryHeight + 8, bw, SignalSkin.LinkHeight),
                    "탐험 종료",
                    CozyIcon.Back
                )
            )
                FadeThrough(session.ReturnToOpening);
        }
    }
}
