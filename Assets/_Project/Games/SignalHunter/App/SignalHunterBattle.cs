using System.Collections.Generic;
using MoleHunt.Prototype;
using MoleHunt.Prototype.Core;
using UnityEngine;

namespace SignalHunter
{
    /// <summary>
    /// Signal Hunter's battle screen, for a captured monster and a boss stage alike: the fight's rules and model stay
    /// with the shared battle controller; this draws them in the game's own skin. Top: the opponent and both health
    /// bars. Under it: the spell the recognised hand signs make, with its icon. Bottom: start over (small) and cast
    /// (wide, under the thumb).
    /// </summary>
    public sealed partial class SignalHunterApp : IBattleFrontEnd
    {
        static readonly Color BossBar = new Color32(214, 84, 72, 255), PlayerBar = new Color32(120, 200, 110, 255);
        Vector2 rewardScroll;
        string rewardShown;
        Dictionary<string, AttackSpellDefinition> spellAssets;

        public void DrawBattle(BossBattleController battle)
        {
            GUI.depth = -110; CozyGui.Begin();
            try { DrawBattleScreen(battle, CozyGui.Width, CozyGui.Height); }
            finally { CozyGui.End(); }
        }
        AttackSpellDefinition SpellAsset(string id)
        {
            if (spellAssets == null)
            {
                spellAssets = new Dictionary<string, AttackSpellDefinition>();
                foreach (var spell in session.settings.attackSpells.spells) if (spell) spellAssets[spell.id] = spell;
            }
            return id != null && spellAssets.TryGetValue(id, out var found) ? found : null;
        }
        static void Say(float w, float y, string text, int size) => SignalSkin.Outlined(new Rect(0, y, w, size + 10), text, size, SignalSkin.Light, TitleOutline, 2);

        void DrawBattleScreen(BossBattleController battle, float w, float h)
        {
            var fight = battle.Battle;
            float x = 16, width = w - 32, top = CozyGui.SafeTop + 8, bottom = h - CozyGui.SafeBottom - 16;
            var head = new Rect(x, top, width, 120); SignalSkin.Panel(head, dark: true);
            CozyGui.Title(new Rect(head.x + 18, head.y + 10, width - 80, 30), $"{battle.MonsterName} · {fight.Turn}턴", 22, SignalSkin.Light, TextAnchor.MiddleLeft, true);
            if (SignalSkin.BareIcon(new Rect(head.xMax - 44, head.y + 12, 26, 26), CozyIcon.Close, SignalSkin.Light)) { battle.Exit(!battle.Captured); return; }
            SignalSkin.Bar(new Rect(head.x + 18, head.y + 46, width - 36, 26), fight.BossHealth / (float)Mathf.Max(1, fight.MaximumBossHealth), BossBar,
                $"{(battle.Captured ? "몬스터" : "보스")}  {fight.BossHealth} / {fight.MaximumBossHealth}");
            SignalSkin.Bar(new Rect(head.x + 18, head.y + 78, width - 36, 26), fight.PlayerHealth / (float)Mathf.Max(1, fight.MaximumPlayerHealth), PlayerBar,
                $"나  {fight.PlayerHealth} / {fight.MaximumPlayerHealth}");
            if (fight.Finished) { DrawBattleResult(battle, w, h); return; }
            CozyGui.Crosshair(new Vector2(w * .5f, h * .5f));
            if (!battle.Available) { Say(w, h * .5f - 70, "추적 대기", 20); return; }
            if (fight.Phase == BattlePhase.PlayerTurn)
            {
                var spell = fight.CanAttack ? SpellAsset(fight.Spell.Id) : null;
                DrawSpellSlot(new Rect(x, head.yMax + 10, width, 76), fight, battle.ComboText, spell);
                const float tall = 84, small = 84, gap = 10;
                if (ActionButton(new Rect(x, bottom - tall, small, tall), "다시", SignalSkin.Icon("action_reset"), SignalSkin.Tone.Wood, fight.Combo.Count > 0, 17)) battle.ResetCombo();
                var icon = spell && spell.icon ? spell.icon.texture : SignalSkin.Icon("action_boss");
                if (ActionButton(new Rect(x + small + gap, bottom - tall, width - small - gap, tall), fight.CanAttack ? "발동!" : "손동작을 보여 주세요", icon,
                    SignalSkin.Tone.Gold, fight.CanAttack, fight.CanAttack ? 30 : 19)) battle.Attack();
            }
            else if (fight.Phase == BattlePhase.BossTell)
            {
                Say(w, h * .5f - 104, $"{fight.AttackName}  {fight.Remaining:F1}", 26);
                Say(w, h * .5f - 66, AttackSpellCatalog.DirectionName(battle.PlayerDirection), 20);
            }
            else Say(w, h * .5f - 76, fight.Phase == BattlePhase.PlayerAttack ? BattleHud.AttackResultText(fight) : fight.Interrupted ? "공격 차단" : fight.Message, 24);
        }
        /// <summary>What the hand signs shown so far make: the spell's icon and name once they match one, the signs themselves until then.</summary>
        void DrawSpellSlot(Rect rect, BossBattle fight, string signs, AttackSpellDefinition spell)
        {
            SignalSkin.Panel(rect);
            var cell = new Rect(rect.x + 12, rect.y + 9, 56, 56); SignalSkin.Slot(cell);
            float tx = cell.xMax + 14, tw = rect.xMax - 14 - tx;
            if (spell)
            {
                var element = System.Array.Find(catalog.elements, e => e && e.id == spell.elementId);
                if (element) CozyGui.Box(new Rect(rect.x + 6, rect.y + 8, 4, rect.height - 22), element.color, 0);
                if (spell.icon) SignalSkin.DrawIcon(new Rect(cell.x + 4, cell.y + 4, 48, 48), spell.icon.texture);
                SignalSkin.Text(new Rect(tx, rect.y + 8, tw, 32), spell.displayName, 24, false, TextAnchor.MiddleLeft, true);
                SignalSkin.Text(new Rect(tx, rect.y + 40, tw, 24), signs, 16, true, TextAnchor.MiddleLeft);
            }
            else
            {
                CozyGui.Title(cell, "?", 26, SignalSkin.InkSoft, TextAnchor.MiddleCenter, true);
                bool started = fight.Combo.Count > 0;
                SignalSkin.Text(new Rect(tx, rect.y + 8, tw, 32), started ? signs : "손동작으로 마법을 만들어요", started ? 22 : 18, !started, TextAnchor.MiddleLeft, started);
                SignalSkin.Text(new Rect(tx, rect.y + 40, tw, 24), started ? "아직 마법이 아니에요 · 이어서 보여 주세요" : "가위 · 바위 · 보를 차례로 보여 주세요", 15, true, TextAnchor.MiddleLeft);
            }
        }
        /// <summary>Battle button with a pixel icon: stacked on a square button, side by side on a wide one.</summary>
        static bool ActionButton(Rect rect, string label, Texture2D icon, SignalSkin.Tone tone, bool enabled, int size)
        {
            bool clicked = SignalSkin.Button(rect, "", tone, enabled, size);
            Color ink = !enabled ? new Color(1, 1, 1, .85f) : SignalSkin.Ink;
            var face = new Rect(rect.x, rect.y, rect.width, rect.height - 6);
            if (rect.width < 120)
            {
                if (icon) SignalSkin.DrawIcon(new Rect(face.center.x - 20, face.y + 8, 40, 40), icon, !enabled);
                CozyGui.Title(new Rect(face.x, face.yMax - 28, face.width, 24), label, size, ink, TextAnchor.MiddleCenter, true);
            }
            else
            {
                const float s = 56;
                float textWidth = CozyGui.Style(size, TextAnchor.MiddleLeft, true, true).CalcSize(new GUIContent(label)).x;
                float start = face.center.x - (s + 12 + textWidth) * .5f;
                if (icon) SignalSkin.DrawIcon(new Rect(start, face.center.y - s * .5f, s, s), icon, !enabled);
                CozyGui.Title(new Rect(start + s + 12, face.y, textWidth + 6, face.height), label, size, ink, TextAnchor.MiddleLeft, true);
            }
            return clicked;
        }
        void DrawBattleResult(BossBattleController battle, float w, float h)
        {
            bool won = battle.Battle.Phase == BattlePhase.Won, retry = !won && !battle.Captured;
            if (rewardShown != battle.LastResult?.encounterId) { rewardShown = battle.LastResult?.encounterId; rewardScroll = Vector2.zero; }
            string reward = !string.IsNullOrEmpty(battle.RewardText) ? battle.RewardText : battle.Captured && !won ? "보상 없음" : "";
            float x = 24, width = w - 48, inner = width - 56;
            float textHeight = reward.Length == 0 ? 0 : CozyGui.TextHeight(reward, inner, 18) + 8, room = Mathf.Min(textHeight, h * .3f);
            bool hint = retry && !battle.CanRetry && !string.IsNullOrEmpty(battle.RetryHint);
            float buttons = retry ? SignalSkin.MainHeight + 10 + SignalSkin.ControlHeight : SignalSkin.MainHeight;
            float height = 48 + (room > 0 ? room + 14 : 0) + (hint ? 34 : 0) + buttons + 22;
            var panel = new Rect(x, (h - height) * .5f + 30, width, height); SignalSkin.Panel(panel);
            SignalSkin.Banner(new Rect(panel.x + 50, panel.y - 28, panel.width - 100, 58), won ? (battle.Captured ? "토벌 성공" : "클리어!") : battle.Captured ? "토벌 실패" : "전투 패배", 26);
            float y = panel.y + 44, bx = panel.x + 18, bw = panel.width - 36;
            if (room > 0)
            {
                rewardScroll = GUI.BeginScrollView(new Rect(bx, y, bw, room), rewardScroll, new Rect(0, 0, inner, textHeight));
                SignalSkin.Text(new Rect(0, 0, inner, textHeight), reward, 18, false, TextAnchor.UpperCenter);
                GUI.EndScrollView(); y += room + 14;
            }
            if (hint) { SignalSkin.Text(new Rect(bx, y, bw, 28), battle.RetryHint, 16, true, TextAnchor.MiddleCenter); y += 34; }
            if (battle.Captured) { if (SignalSkin.Main(new Rect(bx, y, bw, SignalSkin.MainHeight), "몰이 결과")) battle.Exit(false); }
            else if (won) { if (SignalSkin.Main(new Rect(bx, y, bw, SignalSkin.MainHeight), "돌아가기")) battle.Exit(); }
            else
            {
                if (SignalSkin.Main(new Rect(bx, y, bw, SignalSkin.MainHeight), battle.RetryText, battle.CanRetry)) { battle.Retry(); return; }
                if (SignalSkin.Small(new Rect(bx, y + SignalSkin.MainHeight + 10, bw, SignalSkin.ControlHeight), "돌아가기")) battle.Exit();
            }
        }
    }
}
