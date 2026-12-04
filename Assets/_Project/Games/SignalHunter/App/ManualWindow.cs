using ArHunt;
using ArHunt.Core;
using UnityEngine;
using static SignalHunter.DetailWidgets;

namespace SignalHunter
{
    /// <summary>
    /// The manual: a window of its own over the menu, opened by home's "i". Every rule by subject (the catalog's
    /// GuideBook), and under them the way to see the guide again.
    /// </summary>
    internal sealed class ManualWindow
    {
        readonly SignalHunterApp game;
        readonly GuideOverlay guides;
        Vector2 scroll;
        string note;

        public ManualWindow(SignalHunterApp game, GuideOverlay guides)
        {
            this.game = game;
            this.guides = guides;
        }

        GuideBook Book => game.catalog.guides;

        public bool Open { get; private set; }

        /// <summary>Opens the manual over the menu.</summary>
        public void Show()
        {
            if (!game.OnMenu || guides.Showing)
                return;
            Open = true;
            scroll = Vector2.zero;
            note = null;
            SignalAudio.Play(SignalSound.Click);
        }

        public void Close() => Open = false;

        public void Draw(float w, float h)
        {
            if (!Open)
                return;
            if (!game.OnMenu)
            {
                Close();
                return;
            }
            CozyGui.Scrim(w, h, SignalSkin.Scrim);
            var panel = SignalSkin.PopupRect(w, h);
            if (HuntHud.DismissOutside(panel, Event.current))
            {
                Close();
                return;
            }
            CozyGui.BlockWorldInput(new Rect(0, 0, w, h));
            SignalSkin.Popup(panel);
            // The same mark as the one on home that opened it.
            if (PopupHead(panel, Book.manualName, CozyIcon.Info))
            {
                Close();
                return;
            }
            var a = PopupArea(panel);
            DrawRules(a, a.y);
        }

        /// <summary>Every rule by subject, and under them the way to see the guide again.</summary>
        void DrawRules(Rect a, float y)
        {
            float width = a.width - 20;
            const int headingSize = 20,
                lineSize = 16;
            string Fill(string line) =>
                line.Replace("{minutes}", (game.catalog.chargeRefillSeconds / 60).ToString())
                    .Replace("{carried}", PlayerInventoryData.CarriedLimit.ToString());
            float height = 0;
            foreach (var section in Book.manual)
            {
                height += 34;
                foreach (string line in section.lines)
                    height += CozyGui.TextHeight(Fill(line), width - 16, lineSize) + 8;
                height += 12;
            }
            height += SignalSkin.ControlHeight + 44;
            scroll = GUI.BeginScrollView(
                new Rect(a.x, y, a.width, a.yMax - y),
                scroll,
                new Rect(0, 0, width, height)
            );
            float at = 0;
            foreach (var section in Book.manual)
            {
                CozyGui.Title(
                    new Rect(0, at, width, 28),
                    section.heading,
                    headingSize,
                    SignalSkin.Ink,
                    TextAnchor.MiddleLeft,
                    true
                );
                CozyGui.Box(new Rect(0, at + 29, width, 2), SignalSkin.Gold, 0);
                at += 34;
                foreach (string line in section.lines)
                {
                    string text = Fill(line);
                    float tall = CozyGui.TextHeight(text, width - 16, lineSize);
                    CozyGui.Box(new Rect(2, at + 8, 5, 5), SignalSkin.InkSoft, 2);
                    SignalSkin.Text(new Rect(16, at, width - 16, tall), text, lineSize, true, TextAnchor.UpperLeft);
                    at += tall + 8;
                }
                at += 12;
            }
            if (
                SignalSkin.Button(
                    new Rect(0, at + 6, width, SignalSkin.ControlHeight),
                    Book.replay,
                    SignalSkin.Tone.Wood,
                    true,
                    18
                )
            )
            {
                guides.Replay();
                note = Book.replayed;
            }
            if (!string.IsNullOrEmpty(note))
                SignalSkin.Text(
                    new Rect(0, at + 6 + SignalSkin.ControlHeight + 6, width, 24),
                    note,
                    15,
                    true,
                    TextAnchor.MiddleCenter
                );
            GUI.EndScrollView();
        }
    }
}
