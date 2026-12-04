using ArHunt;
using UnityEngine;
using static SignalHunter.DetailWidgets;

namespace SignalHunter
{
    /// <summary>
    /// The settings popup, the same wherever it is opened (the menu, a hunt, a battle) and in the look of the game's
    /// other centre popups: the sheet, the head (here the gear before the name), and the one action at the bottom.
    /// Two tabs: what can be set (sound, vibration, hand signs by button) with the one thing that can be done from here (quit the game on
    /// the menu, give up in a hunt or a battle; asked once more before it is done), and the credits with the way
    /// to the privacy policy under them.
    /// Opening, closing and pausing stay with the shared FlowHud; this only draws.
    /// </summary>
    public sealed class SettingsScreen
    {
        // The inside of a switch that is off.
        static readonly Color SwitchOff = new Color32(214, 204, 190, 255);

        readonly SignalHunterApp game;
        readonly HuntSession session;
        readonly SignalHunterFade fade;
        readonly ManualSignSetting manualSigns;
        internal int openTab;
        internal bool leaveAsked;
        internal Vector2 creditsScroll;

        internal SettingsScreen(SignalHunterApp game, SignalHunterFade fade, ManualSignSetting manualSigns)
        {
            this.game = game;
            session = game.session;
            this.fade = fade;
            this.manualSigns = manualSigns;
        }

        SignalText Words => game.Words;

        // The tabs of the settings popup, in the order they are drawn.
        const int GeneralTab = 0,
            CreditsTab = 1;
        string[] SettingsTabs => Words.settings.tabs;

        /// <summary>The popup was opened: it starts on its first tab, with nothing asked.</summary>
        public void Opened()
        {
            openTab = GeneralTab;
            leaveAsked = false;
            creditsScroll = Vector2.zero;
        }

        public void Draw(float w, float h)
        {
            var hud = session.FlowHud;
            CozyGui.Scrim(w, h, SignalSkin.Scrim);
            var panel = SignalSkin.PopupRect(w, h);
            if (HuntHud.DismissOutside(panel, Event.current))
            {
                if (leaveAsked)
                    leaveAsked = false;
                else
                    hud.CloseSettings();
                return;
            }
            CozyGui.BlockWorldInput(new Rect(0, 0, w, h));
            SignalSkin.Popup(panel);
            if (PopupHead(panel, Words.settings.title, CozyIcon.Gear))
            {
                hud.CloseSettings();
                return;
            }
            var a = PopupArea(panel);
            // The tabs as plain words: the one that is open is dark over a thick gold line.
            float tabWidth = a.width / SettingsTabs.Length,
                y = a.y;
            DrawSettingsTabs(a, tabWidth, y);
            y += 42 + 18;
            if (openTab == CreditsTab)
            {
                DrawCredits(hud, a, y);
                return;
            }
            bool sound = Switch(a, ref y, Words.settings.sound, hud.SoundOn, CozyIcon.Sound),
                haptics = Switch(a, ref y, Words.settings.haptics, hud.HapticsOn, CozyIcon.Vibration);
            hud.SetOutput(sound, haptics);
            // For a place where the camera cannot read a hand (poor light, a hand that is busy): the signs as buttons in a battle.
            manualSigns.On = Switch(a, ref y, Words.settings.manualSigns, manualSigns.On, CozyIcon.Target);

            DrawLeaveAction(hud, a);
        }

        // The two tabs as plain words: the open one is dark over a thick gold line.
        void DrawSettingsTabs(Rect a, float tabWidth, float y)
        {
            for (int i = 0; i < SettingsTabs.Length; i++)
            {
                var tab = new Rect(a.x + i * tabWidth, y, tabWidth, 42);
                bool open = openTab == i;
                if (CozyGui.Clickable(tab, !open, out _))
                {
                    openTab = i;
                    leaveAsked = false;
                    SignalAudio.Play(SignalSound.Click, .7f);
                }
                SignalSkin.Text(tab, SettingsTabs[i], 20, !open, TextAnchor.MiddleCenter, true);
                CozyGui.Box(
                    new Rect(tab.x + 10, tab.yMax - 4, tab.width - 20, open ? 4 : 2),
                    open ? SignalSkin.Gold : DetailRule,
                    0
                );
            }
        }

        void DrawCredits(FlowHud hud, Rect a, float y)
        {
            // Against the bottom of the sheet, where the other tab has its one action: the way to the privacy
            // policy (the store's page links to the same address, and asks for the way to it inside the app too).
            string policy = session.gameIdentity ? session.gameIdentity.privacyPolicyUrl : null;
            float bottom = a.yMax;
            if (!string.IsNullOrWhiteSpace(policy))
            {
                var button = DetailButton(a);
                if (SignalSkin.Button(button, Words.settings.privacy, SignalSkin.Tone.Wood, true, 20))
                    Application.OpenURL(policy);
                bottom = button.y - 12;
            }
            string credits = hud.CreditsText;
            float width = a.width - 20,
                height = CozyGui.TextHeight(credits, width, 16);
            creditsScroll = GUI.BeginScrollView(
                new Rect(a.x, y, a.width, bottom - y),
                creditsScroll,
                new Rect(0, 0, width, height)
            );
            SignalSkin.Text(new Rect(0, 0, width, height), credits, 16, true, TextAnchor.UpperLeft);
            GUI.EndScrollView();
        }

        // Giving up the battle or the exploration, or quitting from the menu: one red button, asked once more.
        void DrawLeaveAction(FlowHud hud, Rect a)
        {
            // The one thing to do from here, against the bottom of the sheet; red, and asked once more.
            var battle = session.Boss;
            bool fighting = battle.Active;
            if (fighting && (battle.Battle == null || battle.Battle.Finished))
                return; // a decided battle is left from its result card
            bool hunting = !fighting && !session.Opening;
            string action = fighting || hunting ? Words.settings.giveUp : Words.settings.quit;
            string question =
                fighting ? Words.settings.giveUpBattle
                : hunting ? Words.settings.giveUpHunt
                : Words.common.quitConfirm;
            var button = DetailButton(a);
            if (!leaveAsked)
            {
                if (
                    SignalSkin.Button(
                        button,
                        action,
                        SignalSkin.Tone.Red,
                        true,
                        22,
                        fighting || hunting ? CozyIcon.Back : CozyIcon.Power
                    )
                )
                    leaveAsked = true;
                return;
            }
            SignalSkin.Text(
                new Rect(a.x, button.y - 64, a.width, 56),
                question,
                18,
                false,
                TextAnchor.MiddleCenter,
                true
            );
            float half = (a.width - 12) * .5f;
            if (
                SignalSkin.Button(
                    new Rect(button.x, button.y, half, button.height),
                    Words.common.cancel,
                    SignalSkin.Tone.Wood,
                    true,
                    20
                )
            )
            {
                leaveAsked = false;
                return;
            }
            if (
                !SignalSkin.Button(
                    new Rect(button.x + half + 12, button.y, half, button.height),
                    action,
                    SignalSkin.Tone.Red,
                    true,
                    20
                )
            )
                return;
            leaveAsked = false;
            hud.CloseSettings();
            if (fighting)
                fade.Through(() => battle.Exit(!battle.Captured));
            else if (hunting)
                fade.Through(session.AbandonHunt);
            else
                SignalHunterApp.QuitGame();
        }

        /// <summary>One row of settings: a line icon, what it is, and a switch against the right edge. The whole row takes the tap.</summary>
        bool Switch(Rect a, ref float y, string label, bool on, CozyIcon icon)
        {
            const float row = 56;
            bool clicked = CozyGui.Clickable(new Rect(a.x, y, a.width, row), true, out _);
            CozyIcons.Draw(new Rect(a.x, y + (row - 24) * .5f, 24, 24), icon, SignalSkin.InkSoft);
            SignalSkin.Text(new Rect(a.x + 34, y, a.width - 180, row), label, 20, false, TextAnchor.MiddleLeft, true);
            var track = new Rect(a.xMax - 62, y + (row - 26) * .5f, 62, 26);
            float knob = on ? track.xMax - 30 : track.x;
            SignalSkin.Text(
                new Rect(track.x - 82, y, 70, row),
                on ? Words.settings.on : Words.settings.off,
                18,
                true,
                TextAnchor.MiddleRight
            );
            CozyGui.Box(track, SignalSkin.Ink, 0);
            CozyGui.Box(
                new Rect(track.x + 3, track.y + 3, track.width - 6, track.height - 6),
                on ? SignalSkin.Gold : SwitchOff,
                0
            );
            CozyGui.Box(new Rect(knob, track.y - 3, 30, track.height + 6), SignalSkin.Ink, 0);
            CozyGui.Box(new Rect(knob + 3, track.y, 24, track.height), SignalSkin.Light, 0);
            y += row + 8;
            if (clicked)
                SignalAudio.Play(SignalSound.Click, .7f);
            return clicked ? !on : on;
        }
    }
}
