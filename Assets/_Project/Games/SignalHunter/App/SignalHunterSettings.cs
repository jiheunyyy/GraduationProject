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
    public sealed partial class SignalHunterApp : ISettingsFrontEnd
    {
        int settingsTab;
        bool settingsAsked;
        Vector2 settingsCredits;
        // The tabs of the settings popup, in the order they are drawn.
        const int GeneralTab = 0,
            CreditsTab = 1;
        static readonly string[] SettingsTabs = { "일반", "출처" };

        public void OnSettingsOpened()
        {
            settingsTab = GeneralTab;
            settingsAsked = false;
            settingsCredits = Vector2.zero;
        }

        public void DrawSettings(float w, float h)
        {
            var hud = session.FlowHud;
            CozyGui.Scrim(w, h, SignalSkin.Scrim);
            var panel = SignalSkin.PopupRect(w, h);
            if (HuntHud.DismissOutside(panel, Event.current))
            {
                if (settingsAsked)
                    settingsAsked = false;
                else
                    hud.CloseSettings();
                return;
            }
            CozyGui.BlockWorldInput(new Rect(0, 0, w, h));
            SignalSkin.Popup(panel);
            if (PopupHead(panel, "설정", CozyIcon.Gear))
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
            if (settingsTab == CreditsTab)
            {
                DrawCredits(hud, a, y);
                return;
            }
            bool sound = Switch(a, ref y, "소리", hud.SoundOn, CozyIcon.Sound),
                haptics = Switch(a, ref y, "진동", hud.HapticsOn, CozyIcon.Vibration);
            hud.SetOutput(sound, haptics);
            // For a place where the camera cannot read a hand (poor light, a hand that is busy): the signs as buttons in a battle.
            ManualSigns = Switch(a, ref y, "버튼으로 손동작 입력", ManualSigns, CozyIcon.Target);

            DrawLeaveAction(hud, a);
        }

        // The two tabs as plain words: the open one is dark over a thick gold line.
        void DrawSettingsTabs(Rect a, float tabWidth, float y)
        {
            for (int i = 0; i < SettingsTabs.Length; i++)
            {
                var tab = new Rect(a.x + i * tabWidth, y, tabWidth, 42);
                bool open = settingsTab == i;
                if (CozyGui.Clickable(tab, !open, out _))
                {
                    settingsTab = i;
                    settingsAsked = false;
                    SignalAudio.Play("click", .7f);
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
                if (SignalSkin.Button(button, "개인정보처리방침", SignalSkin.Tone.Wood, true, 20))
                    Application.OpenURL(policy);
                bottom = button.y - 12;
            }
            string credits = hud.CreditsText;
            float width = a.width - 20,
                height = CozyGui.TextHeight(credits, width, 16);
            settingsCredits = GUI.BeginScrollView(
                new Rect(a.x, y, a.width, bottom - y),
                settingsCredits,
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
            string action = fighting || hunting ? "포기하기" : "게임 종료";
            string question =
                fighting ? "전투를 포기하고 나갈까요?\n보상은 받지 못해요."
                : hunting ? "탐험을 포기하고 나갈까요?\n보상은 받지 못해요."
                : "게임을 종료하시겠습니까?";
            var button = DetailButton(a);
            if (!settingsAsked)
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
                    settingsAsked = true;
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
                    "취소",
                    SignalSkin.Tone.Wood,
                    true,
                    20
                )
            )
            {
                settingsAsked = false;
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
            settingsAsked = false;
            hud.CloseSettings();
            if (fighting)
                FadeThrough(() => battle.Exit(!battle.Captured));
            else if (hunting)
                FadeThrough(session.AbandonHunt);
            else
                QuitGame();
        }

        /// <summary>One row of settings: a line icon, what it is, and a switch against the right edge. The whole row takes the tap.</summary>
        static bool Switch(Rect a, ref float y, string label, bool on, CozyIcon icon)
        {
            const float row = 56;
            bool clicked = CozyGui.Clickable(new Rect(a.x, y, a.width, row), true, out _);
            CozyIcons.Draw(new Rect(a.x, y + (row - 24) * .5f, 24, 24), icon, SignalSkin.InkSoft);
            SignalSkin.Text(new Rect(a.x + 34, y, a.width - 180, row), label, 20, false, TextAnchor.MiddleLeft, true);
            var track = new Rect(a.xMax - 62, y + (row - 26) * .5f, 62, 26);
            float knob = on ? track.xMax - 30 : track.x;
            SignalSkin.Text(new Rect(track.x - 82, y, 70, row), on ? "켜짐" : "꺼짐", 18, true, TextAnchor.MiddleRight);
            CozyGui.Box(track, SignalSkin.Ink, 0);
            CozyGui.Box(
                new Rect(track.x + 3, track.y + 3, track.width - 6, track.height - 6),
                on ? SignalSkin.Gold : new Color32(214, 204, 190, 255),
                0
            );
            CozyGui.Box(new Rect(knob, track.y - 3, 30, track.height + 6), SignalSkin.Ink, 0);
            CozyGui.Box(new Rect(knob + 3, track.y, 24, track.height), SignalSkin.Light, 0);
            y += row + 8;
            if (clicked)
                SignalAudio.Play("click", .7f);
            return clicked ? !on : on;
        }
    }
}
