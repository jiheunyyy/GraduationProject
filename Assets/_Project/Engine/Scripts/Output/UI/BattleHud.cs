using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>A product front end that draws the battle screen itself; without one the shared BattleHud is used.</summary>
    public interface IBattleFrontEnd
    {
        void DrawBattle(BossBattleController battle);
    }

    /// <summary>A product front end that draws the end of a hunt itself; without one the shared result card is used.</summary>
    public interface IHuntResultFrontEnd
    {
        /// <summary>Called inside the HUD's GUI pass (CozyGui units), once the catch or the escape has played out.</summary>
        void DrawHuntResult(Core.HuntRound round, float width, float height);
    }

    /// <summary>
    /// A product front end that draws the settings popup itself, wherever it is opened (its menu, a hunt, a battle);
    /// without one the shared settings card is used. Opening, closing and pausing stay with FlowHud.
    /// </summary>
    public interface ISettingsFrontEnd
    {
        void OnSettingsOpened();

        /// <summary>Called inside a GUI pass (CozyGui units) while FlowHud.SettingsOpen.</summary>
        void DrawSettings(float width, float height);
    }

    public sealed class BattleHud
    {
        Vector2 rewardScroll;
        string rewardId;

        public void Draw(BossBattleController controller)
        {
            if (!controller.Active)
                return;
            var text = controller.Text;
            GUI.depth = -110;
            CozyGui.Begin();
            float w = CozyGui.Width,
                h = CozyGui.Height;
            // A skinned panel has a drawn rim at the bottom: the lower bar gets that much more room.
            var top = new Rect(16, CozyGui.SafeTop, w - 32, CozyGui.Skin != null ? 114 : 106);
            if (DrawStatus(controller, text, top, w))
            {
                controller.Exit(!controller.Captured);
                CozyGui.End();
                return;
            }
            if (!controller.Battle.Finished)
                CozyGui.Crosshair(new Vector2(w * .5f, h * .5f));
            if (controller.Battle.Finished)
                DrawFinished(controller, text, w, h);
            else if (!controller.Available)
                AimText(w, h * .5f - 60, text.battle.waitingTracking, 18);
            else if (controller.Battle.Phase == BattlePhase.PlayerTurn)
                DrawPlayerTurn(controller, w, h, top.yMax);
            else if (controller.Battle.Phase == BattlePhase.BossTell)
            {
                AimText(w, h * .5f - 82, $"{controller.Battle.AttackName} {controller.Battle.Remaining:F1}", 20);
                AimText(w, h * .5f - 54, text.battle.Direction(controller.PlayerDirection), 18);
            }
            else
            {
                string result =
                    controller.Battle.Phase == BattlePhase.PlayerAttack ? AttackResultText(text, controller.Battle)
                    : controller.Battle.Interrupted ? text.battle.blocked
                    : text.battle.Notice(controller.Battle);
                AimText(w, h * .5f - 60, result, 18);
            }
            CozyGui.End();
        }

        /// <summary>The card at the top: whose turn, the two health bars and the way out; true when the way out was pressed.</summary>
        static bool DrawStatus(BossBattleController controller, UiText text, Rect top, float w)
        {
            CozyGui.Card(top);
            CozyGui.Title(
                new Rect(32, top.y + 10, w - 112, 28),
                string.Format(text.battle.turnTitle, controller.MonsterName, controller.Battle.Turn),
                22
            );
            if (CozyGui.IconButton(new Rect(w - 64, top.y + 6, 36, 36), CozyIcon.Back, CozyGui.Sky, hitPadding: 6))
                return true;
            Bar(
                new Rect(32, top.y + 46, w - 64, 22),
                controller.Captured ? text.battle.monster : text.battle.boss,
                controller.Battle.BossHealth,
                controller.Battle.MaximumBossHealth,
                CozyGui.AlertRed
            );
            Bar(
                new Rect(32, top.y + 76, w - 64, 22),
                text.battle.me,
                controller.Battle.PlayerHealth,
                controller.Battle.MaximumPlayerHealth,
                CozyGui.Leaf
            );
            return false;
        }

        /// <summary>A battle that ended: how it ended, what it gave, and the buttons that leave it.</summary>
        void DrawFinished(BossBattleController controller, UiText text, float w, float h)
        {
            bool won = controller.Battle.Phase == BattlePhase.Won;
            AimText(
                w,
                h * .5f - 80,
                won ? (controller.Captured ? text.battle.captureWon : text.battle.won)
                    : controller.Captured ? text.battle.captureLost
                    : text.battle.lost,
                24
            );
            if (rewardId != controller.LastResult?.encounterId)
            {
                rewardId = controller.LastResult?.encounterId;
                rewardScroll = Vector2.zero;
            }
            if (!string.IsNullOrEmpty(controller.RewardText))
            {
                float areaHeight = Mathf.Max(60, h * .5f - CozyGui.SafeBottom - 100);
                float textHeight =
                    CozyGui
                        .Style(18, TextAnchor.UpperCenter)
                        .CalcHeight(new GUIContent(controller.RewardText), w - 64) + 8;
                rewardScroll = GUI.BeginScrollView(
                    new Rect(16, h * .5f - 44, w - 32, areaHeight),
                    rewardScroll,
                    new Rect(0, 0, w - 52, textHeight)
                );
                AimText(w - 52, 0, controller.RewardText, 18, textHeight);
                GUI.EndScrollView();
            }
            DrawResultButtons(controller, text, won, w, h);
        }

        /// <summary>After a capture on to the hunt's result; after a won stage back; after a lost one again or back.</summary>
        static void DrawResultButtons(BossBattleController controller, UiText text, bool won, float w, float h)
        {
            if (controller.Captured)
            {
                if (
                    CozyGui.Primary(
                        new Rect(w * .5f - 140, h - CozyGui.SafeBottom - 80, 280, 56),
                        text.battle.toHuntResult
                    )
                )
                    controller.Exit(false);
            }
            else if (won)
            {
                // A cleared stage is not replayed from here; the stage list decides what opens next.
                if (
                    CozyGui.Primary(
                        new Rect(w * .5f - 140, h - CozyGui.SafeBottom - 80, 280, 56),
                        text.battle.back
                    )
                )
                    controller.Exit();
            }
            else
            {
                bool retryEnabled = controller.CanRetry;
                if (!retryEnabled)
                    AimText(w, h - CozyGui.SafeBottom - 118, controller.RetryHint, 18);
                if (
                    CozyGui.Primary(
                        new Rect(w * .5f - 140, h - CozyGui.SafeBottom - 80, 280, 56),
                        controller.RetryText,
                        retryEnabled
                    )
                )
                    controller.Retry();
                if (
                    CozyGui.Secondary(
                        new Rect(w * .5f - 140, h - CozyGui.SafeBottom - 144, 280, 48),
                        text.battle.back
                    )
                )
                    controller.Exit();
            }
        }

        /// <summary>The player's turn: the combo so far and the spell it makes, the attack button and the one that clears the combo.</summary>
        static void DrawPlayerTurn(BossBattleController controller, float w, float h, float below)
        {
            if (controller.Battle.Combo.Count > 0)
                AimText(w, below + 16, controller.ComboText, 18);
            if (controller.Battle.CanAttack)
                AimText(w, below + 44, controller.Battle.Spell.Name, 20);
            const float action = 96,
                reset = 48;
            float bottom = h - CozyGui.SafeBottom;
            var attackRect = new Rect(w * .5f - action * .5f, bottom - action - 110, action, action);
            if (
                CozyGui.CircleButton(
                    attackRect,
                    CozyIcon.Target,
                    CozyGui.Leaf,
                    CozyGui.LeafDark,
                    controller.Battle.CanAttack
                )
            )
                controller.Attack();
            if (
                CozyGui.CircleButton(
                    new Rect(w * .5f - reset * .5f, bottom - reset - 16, reset, reset),
                    CozyIcon.Refresh,
                    CozyGui.Sky,
                    CozyGui.SkyDark,
                    controller.Battle.Combo.Count > 0
                )
            )
                controller.ResetCombo();
        }

        /// <summary>What the last attack did: a miss, or the damage and how well its element worked.</summary>
        public static string AttackResultText(UiText text, BossBattle battle)
        {
            if (battle.LastHitPart == BossPart.Miss)
                return text.battle.miss;
            double multiplier = battle.LastAttackElementMultiplier;
            string effect =
                multiplier > 1 ? text.battle.effective
                : multiplier < 1 ? text.battle.weak
                : "";
            return string.Format(text.battle.damage, battle.LastDamage) + effect;
        }

        static void AimText(float width, float y, string text, int size, float height = 26)
        {
            var rect = new Rect(16, y, width - 32, height);
            var shadow = rect;
            shadow.position += new Vector2(1, 1);
            CozyGui.Text(shadow, text, size, new Color(0, 0, 0, .85f), TextAnchor.MiddleCenter);
            CozyGui.Text(rect, text, size, Color.white, TextAnchor.MiddleCenter);
        }

        static void Bar(Rect rect, string label, int value, int max, Color color)
        {
            CozyGui.Box(rect, CozyGui.Sky);
            var fill = rect;
            fill.width *= Mathf.Clamp01(value / (float)Mathf.Max(1, max));
            CozyGui.Box(fill, color);
            CozyGui.Text(rect, $"{label}  {value} / {max}", 18, CozyGui.Ink, TextAnchor.MiddleCenter);
        }
    }
}
