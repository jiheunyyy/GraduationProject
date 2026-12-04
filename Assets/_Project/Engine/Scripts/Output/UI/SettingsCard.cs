using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// The built-in settings popup: sound and vibration, the credits, and the ways out of what is going on (again,
    /// home, giving a battle up), each asked once more before it discards anything. A product with a settings popup
    /// of its own (ISettingsFrontEnd) draws that instead; opening, closing and pausing stay with FlowHud.
    /// </summary>
    internal sealed class SettingsCard
    {
        /// <summary>The discarding action that is waiting for its confirmation.</summary>
        enum Confirm
        {
            None,
            Retry,
            Home,
            GiveUp,
        }

        const float Pad = CozyGui.Padding;

        readonly FlowHud hud;
        readonly ISettingsSession app;
        Confirm confirm;
        Vector2 creditsScroll;

        public SettingsCard(FlowHud hud, ISettingsSession app)
        {
            this.hud = hud;
            this.app = app;
        }

        UiText T => app.Text;

        /// <summary>The popup closed: a question left open is dropped.</summary>
        public void Reset() => confirm = Confirm.None;

        /// <summary>Called inside a GUI pass (CozyGui units) while FlowHud.SettingsOpen.</summary>
        public void Draw(float w, float h)
        {
            CozyGui.Scrim(w, h, CozyGui.Faded(CozyGui.Ink, .45f));
            float cardHeight = Mathf.Min(640, h - CozyGui.SafeTop - CozyGui.SafeBottom);
            var card = new Rect(CozyGui.Margin, (h - cardHeight) * .5f, w - CozyGui.Margin * 2, cardHeight);
            if (HuntHud.DismissOutside(card, Event.current))
            {
                if (confirm != Confirm.None)
                    confirm = Confirm.None;
                else
                    hud.CloseSettings();
                return;
            }
            CozyGui.BlockWorldInput(new Rect(0, 0, w, h));
            CozyGui.Card(card, radius: CozyGui.ModalRadius);
            float x = card.x + Pad,
                cw = card.width - Pad * 2;
            CozyGui.IconTitle(new Rect(x, card.y + Pad, cw - 48, 40), T.settings.title, CozyIcon.Gear);
            if (CozyGui.IconButton(CozyGui.CloseRect(card), CozyIcon.Close, CozyGui.Sky))
                hud.CloseSettings();
            float y = card.y + Pad + 40 + CozyGui.Gap;
            bool sound = Toggle(T.settings.sound, hud.SoundOn, CozyIcon.Sound, x, ref y, cw),
                haptics = Toggle(T.settings.haptics, hud.HapticsOn, CozyIcon.Vibration, x, ref y, cw);
            hud.SetOutput(sound, haptics);
            float half = (cw - CozyGui.Gap) * .5f;
            float buttons = card.yMax - Pad - CozyGui.TouchSmall - CozyGui.Gap - CozyGui.Action;
            bool battle = app.BossActive,
                productHome = app.Opening && app.FrontEnd != null && !battle;
            DrawCredits(card, x, y, cw, buttons, productHome);
            if (battle)
            {
                DrawGiveUp(x, cw, half, buttons);
                return;
            }
            // A product's home has nothing to leave from this card.
            if (productHome)
                return;
            DrawLeave(x, cw, half, buttons);
            // Developer test screens, kept out of the way at the bottom of the card.
            if (
                !app.Opening
                && CozyGui.Button(
                    new Rect(x, card.yMax - Pad - CozyGui.TouchSmall, cw, CozyGui.TouchSmall),
                    T.settings.developerScreen,
                    CozyGui.Cream,
                    true
                )
            )
            {
                hud.CloseSettings();
                app.SetDiagnostics(true);
            }
        }

        /// <summary>One setting with its on/off button; returns the value after this pass and moves y to the next row.</summary>
        bool Toggle(string label, bool on, CozyIcon icon, float x, ref float y, float cw)
        {
            CozyIcons.Draw(new Rect(x, y + (CozyGui.Touch - 24) * .5f, 24, 24), icon, CozyGui.InkSoft);
            CozyGui.Text(
                new Rect(x + 32, y, cw - 168, CozyGui.Touch),
                label,
                CozyGui.BodySize,
                CozyGui.Ink,
                TextAnchor.MiddleLeft
            );
            bool clicked = CozyGui.Button(
                new Rect(x + cw - 128, y, 128, CozyGui.Touch),
                on ? T.settings.on : T.settings.off,
                on ? CozyGui.Leaf : CozyGui.Sky,
                true
            );
            y += CozyGui.Touch + CozyGui.Gap;
            return clicked ? !on : on;
        }

        /// <summary>The credits, scrolled in the room between the settings and the buttons.</summary>
        void DrawCredits(Rect card, float x, float y, float cw, float buttons, bool productHome)
        {
            // Model and sound credits (the CC BY models need the line; the rest are CC0), out of the opening screen.
            float creditsWidth = cw - 20;
            float creditsHeight = CozyGui.TextHeight(hud.CreditsText, creditsWidth, CozyGui.SmallSize);
            CozyGui.Title(new Rect(x, y, cw, 24), T.settings.creditsTitle, CozyGui.BodySize, CozyGui.Ink);
            var creditView = new Rect(
                x,
                y + 24 + CozyGui.Gap,
                cw,
                Mathf.Max(24, productHome ? card.yMax - Pad - (y + 24 + CozyGui.Gap) : buttons - 64 - y - 32)
            );
            creditsScroll = GUI.BeginScrollView(creditView, creditsScroll, new Rect(0, 0, creditsWidth, creditsHeight));
            CozyGui.Text(new Rect(0, 0, creditsWidth, creditsHeight), hud.CreditsText, CozyGui.SmallSize, CozyGui.InkSoft);
            GUI.EndScrollView();
        }

        /// <summary>The battle's one button, and the question it asks first.</summary>
        void DrawGiveUp(float x, float cw, float half, float buttons)
        {
            // In a battle the one thing to do here is to give it up (a finished one is left from its result card).
            if (app.Boss.Battle == null || app.Boss.Battle.Finished)
                return;
            if (confirm != Confirm.None)
            {
                CozyGui.Text(
                    new Rect(x, buttons - 48, cw, 40),
                    T.settings.giveUpBattle,
                    CozyGui.HintSize,
                    CozyGui.PeachDark,
                    TextAnchor.MiddleLeft
                );
                if (
                    CozyGui.Secondary(
                        new Rect(x, buttons, half, CozyGui.Action),
                        T.common.cancel,
                        true,
                        CozyIcon.Back
                    )
                )
                    confirm = Confirm.None;
                if (
                    CozyGui.Button(
                        new Rect(x + half + CozyGui.Gap, buttons, half, CozyGui.Action),
                        T.settings.giveUp,
                        CozyGui.AlertRed,
                        true,
                        CozyIcon.Check
                    )
                )
                {
                    hud.CloseSettings();
                    app.Boss.Exit(!app.Boss.Captured);
                }
            }
            else if (
                CozyGui.Button(
                    new Rect(x, buttons, cw, CozyGui.Action),
                    T.settings.giveUp,
                    CozyGui.AlertRed,
                    true,
                    CozyIcon.Back
                )
            )
                confirm = Confirm.GiveUp;
        }

        /// <summary>Outside a battle: the records on the opening, otherwise again and home, each asked once more first.</summary>
        void DrawLeave(float x, float cw, float half, float buttons)
        {
            bool inRound = !app.ScansFloor || app.Round != null && app.Round.Phase != RoundPhase.Ready;
            if (app.Opening)
            {
                if (CozyGui.Secondary(new Rect(x, buttons, cw, CozyGui.Action), T.common.records, true, CozyIcon.Clock))
                {
                    hud.CloseSettings();
                    hud.OpenRecords();
                }
            }
            else if (confirm != Confirm.None)
            {
                string question =
                    confirm == Confirm.Retry
                        ? (
                            inRound
                                ? T.settings.retryRound
                                : T.settings.retryScan
                        )
                        : T.settings.goHome;
                CozyGui.Text(
                    new Rect(x, buttons - 48, cw, 40),
                    question,
                    CozyGui.HintSize,
                    CozyGui.PeachDark,
                    TextAnchor.MiddleLeft
                );
                if (CozyGui.Secondary(new Rect(x, buttons, half, CozyGui.Action), T.common.cancel, true, CozyIcon.Back))
                    confirm = Confirm.None;
                if (
                    CozyGui.Button(
                        new Rect(x + half + CozyGui.Gap, buttons, half, CozyGui.Action),
                        confirm == Confirm.Retry ? T.settings.retry : T.common.home,
                        CozyGui.AlertRed,
                        true,
                        CozyIcon.Check
                    )
                )
                {
                    bool retry = confirm == Confirm.Retry;
                    hud.CloseSettings();
                    if (!retry)
                        app.ReturnToOpening();
                    else if (inRound)
                        app.Restart();
                    else
                        app.NewScan();
                }
            }
            else
            {
                if (
                    CozyGui.Button(
                        new Rect(x, buttons, half, CozyGui.Action),
                        T.settings.retry,
                        CozyGui.Sky,
                        true,
                        CozyIcon.Refresh
                    )
                )
                    confirm = Confirm.Retry;
                if (
                    CozyGui.Button(
                        new Rect(x + half + CozyGui.Gap, buttons, half, CozyGui.Action),
                        T.common.home,
                        CozyGui.AlertRed,
                        true,
                        CozyIcon.Back
                    )
                )
                    confirm = Confirm.Home;
            }
        }
    }
}
