using System;
using System.Collections.Generic;
using ArHunt;
using ArHunt.Core;
using UnityEngine;
using static SignalHunter.DetailWidgets;

namespace SignalHunter
{
    // The guide: what the game teaches the first time its moment comes. A card says a rule in two lines; after it
    // the screen goes dim and the controls of that screen are pointed at one by one; a band says a rule during the
    // hunt without stopping it. Each is shown once (remembered on the device) and all of them can be read again
    // in the manual, which home's "i" opens. What they say is data (the catalog's GuideBook); this file decides
    // when one comes up and draws it.
    public sealed partial class SignalHunterApp
    {
        /// <summary>Verifications turn the guide off: it would stand in front of what they drive.</summary>
        public bool GuidesEnabled { get; set; } = true;

        const float BandSeconds = 6,
            // A touch that closed the screen before must not also close the card that comes up under it.
            GuideGrace = .35f;

        // The guide's own colours: a pale sky sheet, so that it is not taken for one of the game's cream cards.
        static readonly Color GuideSheet = new Color(.80f, .91f, 1f),
            GuideTag = new Color32(52, 104, 160, 255),
            GuideDim = new Color(0, 0, 0, .62f),
            GuideVeil = new Color(0, 0, 0, .38f);

        // Leaving the rest of a guide: two arrows at the right end of the row its name is on.
        const string GuideSkip = ">>";

        Guide guide;

        // -1 while the card is up, then the index of the control pointed at.
        int guideStep;
        float guideSince,
            bandUntil;
        int spotWaited;
        HashSet<string> seenGuides;

        // The guide for what was just made, held until its popup is closed.
        string afterCraft;

        GuideBook Book => catalog.guides;
        string GuidesKey => session.PreferenceKey("GuidesSeen");
        HashSet<string> SeenGuides =>
            seenGuides ??= new HashSet<string>(
                PlayerPrefs.GetString(GuidesKey, "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
            );

        /// <summary>A card or a pointer is up: the game under it waits.</summary>
        public bool GuideShowing => guide != null && !guide.band;

        /// <summary>The guide on the screen now (a card, a pointer or a band), or null.</summary>
        public Guide CurrentGuide => guide;

        /// <summary>The guide of that name if it has not been shown yet, otherwise null.</summary>
        Guide Fresh(string id) => SeenGuides.Contains(id) ? null : Book.Find(id);

        /// <summary>Forgets what was shown: every guide comes up again at its moment.</summary>
        public void ReplayGuides()
        {
            SeenGuides.Clear();
            PlayerPrefs.DeleteKey(GuidesKey);
            PlayerPrefs.Save();
        }

        void QueueCraftGuide(RecipeDefinition recipe)
        {
            if (recipe && recipe.resultItem)
                afterCraft = recipe.resultItem.kind == ItemKind.Consumable ? SignalGuides.Bag : SignalGuides.Gear;
        }

        void ShowGuide(Guide next)
        {
            guide = next;
            if (SeenGuides.Add(next.id))
            {
                PlayerPrefs.SetString(GuidesKey, string.Join(",", SeenGuides));
                PlayerPrefs.Save();
            }
            guideStep = string.IsNullOrWhiteSpace(next.title) ? 0 : -1;
            guideSince = Time.unscaledTime;
            spotWaited = 0;
            if (next.band)
                bandUntil = Time.unscaledTime + BandSeconds;
            // In a hunt, and while a boss is about to strike, the clock stops while a card is read. The player's
            // own turn in a battle has no clock, and a paused battle puts its controls away: that one is left running.
            else if (!session.Opening && !PlayersTurn)
                session.Pauses.Set(PauseReason.Guide, true);
        }

        bool PlayersTurn =>
            session.Boss.Active && session.Boss.Battle != null && session.Boss.Battle.Phase == BattlePhase.PlayerTurn;

        void CloseGuide()
        {
            guide = null;
            session.Pauses.Set(PauseReason.Guide, false);
        }

        void AdvanceGuide()
        {
            if (guide == null || Time.unscaledTime - guideSince < GuideGrace)
                return;
            guideStep++;
            guideSince = Time.unscaledTime;
            spotWaited = 0;
            SignalAudio.Play("click");
            if (guideStep >= guide.spots.Length)
                CloseGuide();
        }

        void SkipGuide()
        {
            SignalAudio.Play("back");
            CloseGuide();
        }

        void TickGuides()
        {
            if (guide != null && guide.band && Time.unscaledTime >= bandUntil)
                guide = null;
            if (GuideShowing)
                return;
            if (!GuidesEnabled || !Hunter.Guided || Fading || Progress == null)
            {
                guide = null;
                return;
            }
            var next = NextGuide();
            // A guide that points at controls waits until the first of them is on the screen.
            if (next != null && next.spots.Length > 0 && !session.Marks.TryGet(next.spots[0].mark, out _))
                return;
            // A band waits for the band before it; a card takes the band's place.
            if (next != null && (guide == null || !next.band))
                ShowGuide(next);
        }

        /// <summary>The guide whose moment this is and which has not been shown, or null.</summary>
        Guide NextGuide()
        {
            var boss = session.Boss;
            if (boss.Active)
            {
                var fight = boss.Battle;
                // Not over the words a battle opens with.
                if (
                    fight == null
                    || PopupOpen
                    || introFor != boss.Encounter?.Id
                    || Time.unscaledTime - introAt < IntroBanner + .4f
                )
                    return null;
                if (fight.Phase == BattlePhase.BossTell)
                    return Fresh(SignalGuides.Dodge);
                // The turn's controls are put away while the battle looks for the monster again: wait for them.
                if (fight.Phase != BattlePhase.PlayerTurn || !session.Marks.TryGet(SignalGuides.MarkCast, out _))
                    return null;
                return Fresh(SignalGuides.Battle) ?? (boss.Captured ? null : Fresh(SignalGuides.Boss));
            }
            if (session.Opening)
                return MenuGuide();
            if (PopupOpen)
                return null;
            // The preparation cards are the phone's; a PC goes straight to the round.
            if (session.Simulation == null)
            {
                if (session.Desktop)
                    return null;
                int step = session.Preparation.Step;
                return step == 0 ? Fresh(SignalGuides.Scan)
                    : step == 1 ? Fresh(SignalGuides.Voice)
                    : null;
            }
            switch (session.Round.Phase)
            {
                case RoundPhase.Confirming:
                    return Fresh(SignalGuides.Trap);
                case RoundPhase.Playing:
                    return Fresh(SignalGuides.Hunt)
                        ?? (session.Simulation.ScareCount > 0 ? Fresh(SignalGuides.Drive) : null);
                case RoundPhase.AwaitingLight:
                    return Fresh(SignalGuides.Light);
                default:
                    return null;
            }
        }

        Guide MenuGuide()
        {
            // Under nothing else: a guide waits for the title to clear and for every popup to be closed.
            if (
                CurrentPage == Page.Title
                || titleLeft >= 0
                || HuntMenuOpen
                || PopupOpen
                || LevelUpShowing
                || CraftedShowing
                || DetailShowing
                || quitAsked
                || cameraRefused
                || manualOpen
            )
                return null;
            if (afterCraft != null)
            {
                var made = Fresh(afterCraft);
                afterCraft = null;
                if (made != null)
                    return made;
            }
            // On home, once there is something to craft with, the workbench is pointed out (the bench itself says
            // the rest on its own page).
            return CurrentPage != Page.Home ? null
                : Fresh(SignalGuides.Home)
                    ?? (Progress.Player.Data.inventory.materials.Count > 0 ? Fresh(SignalGuides.Craft) : null);
        }

        /// <summary>Drawn over every other screen and asked first for every touch: nothing under a card takes it.</summary>
        void DrawGuide()
        {
            if (guide == null)
                return;
            GUI.depth = -900;
            CozyGui.Begin();
            try
            {
                float w = CozyGui.Width,
                    h = CozyGui.Height;
                if (guide.band)
                {
                    DrawGuideBand(w, h);
                    return;
                }
                CozyGui.BlockWorldInput(new Rect(0, 0, w, h));
                bool inert = CozyGui.Inert;
                CozyGui.Inert = false;
                try
                {
                    if (guideStep < 0)
                        DrawGuideCard(w, h);
                    else
                        DrawGuideSpot(w, h);
                }
                finally
                {
                    CozyGui.Inert = inert;
                }
                var e = Event.current;
                if (
                    e.isMouse
                    || e.isScrollWheel
                    || e.type == EventType.TouchDown
                    || e.type == EventType.TouchUp
                    || e.type == EventType.TouchMove
                )
                    e.Use();
            }
            finally
            {
                CozyGui.End();
            }
        }

        /// <summary>
        /// The row every card, pointer and band opens with: at its left the guide's mark (a small plate with an
        /// "i" and its name), and, where there is more of the guide to leave, the two arrows at its right.
        /// Returns whether the arrows were pressed.
        /// </summary>
        bool GuideHead(Rect sheet, bool skippable)
        {
            var plate = new Rect(sheet.x + 18, sheet.y + 14, 96, 28);
            CozyGui.Box(plate, GuideTag, 14);
            CozyGui.Box(new Rect(plate.x + 5, plate.y + 4, 20, 20), SignalSkin.Light, 10);
            CozyGui.Title(new Rect(plate.x + 5, plate.y + 3, 20, 20), "i", 16, GuideTag, TextAnchor.MiddleCenter, true);
            CozyGui.Title(
                new Rect(plate.x + 28, plate.y, plate.width - 34, plate.height),
                Book.guideName,
                16,
                SignalSkin.Light,
                TextAnchor.MiddleCenter,
                true
            );
            if (!skippable)
                return false;
            var arrows = new Rect(sheet.xMax - 18 - 52, plate.y - 4, 52, 36);
            CozyGui.Title(arrows, GuideSkip, 22, GuideTag, TextAnchor.MiddleRight, true);
            return CozyGui.Clickable(new Rect(arrows.x - 10, arrows.y - 6, arrows.width + 20, arrows.height + 12), true, out _);
        }

        // At the bottom of a card or a pointer: how to go on. A touch anywhere does it.
        void GuideFoot(Rect sheet) =>
            SignalSkin.Text(
                new Rect(sheet.x + 20, sheet.yMax - 36, sheet.width - 40, 24),
                Book.continueHint,
                14,
                true,
                TextAnchor.MiddleRight
            );

        void DrawGuideCard(float w, float h)
        {
            if (Event.current.type == EventType.Repaint)
                CozyGui.Box(new Rect(-20, -20, w + 40, h + 40), GuideVeil, 0);
            // As tall as its words: two lines as a rule, more where a guide has more to say.
            float words = Mathf.Max(52, CozyGui.TextHeight(guide.body, w - 56 - 44, 18)),
                tall = 88 + words + 56;
            var card = new Rect(28, (h - tall) * .5f, w - 56, tall);
            SignalSkin.Panel(card, false, GuideSheet);
            // The arrows leave the pointers that follow the card; a card with none has nothing to leave.
            if (GuideHead(card, guide.spots.Length > 0))
            {
                SkipGuide();
                return;
            }
            CozyGui.Title(
                new Rect(card.x + 22, card.y + 50, card.width - 44, 32),
                guide.title,
                24,
                SignalSkin.Ink,
                TextAnchor.MiddleLeft,
                true
            );
            SignalSkin.Text(
                new Rect(card.x + 22, card.y + 88, card.width - 44, words + 12),
                guide.body,
                18,
                false,
                TextAnchor.UpperLeft
            );
            GuideFoot(card);
            if (CozyGui.Clickable(new Rect(0, 0, w, h), true, out _))
                AdvanceGuide();
        }

        void DrawGuideSpot(float w, float h)
        {
            var spot = guide.spots[guideStep];
            if (!session.Marks.TryGet(spot.mark, out var target))
            {
                // The control is not on the screen (yet): wait a few frames for it, then go on without it.
                if (Event.current.type == EventType.Repaint && ++spotWaited > 20)
                {
                    guideSince = -GuideGrace;
                    AdvanceGuide();
                }
                return;
            }
            target = new Rect(target.x - 6, target.y - 6, target.width + 12, target.height + 12);
            if (Event.current.type == EventType.Repaint)
            {
                // Dim everything but the control, and frame it.
                CozyGui.Box(new Rect(-20, -20, w + 40, target.y + 20), GuideDim, 0);
                CozyGui.Box(new Rect(-20, target.yMax, w + 40, h - target.yMax + 20), GuideDim, 0);
                CozyGui.Box(new Rect(-20, target.y, target.x + 20, target.height), GuideDim, 0);
                CozyGui.Box(new Rect(target.xMax, target.y, w - target.xMax + 20, target.height), GuideDim, 0);
                const float line = 3;
                CozyGui.Box(new Rect(target.x - line, target.y - line, target.width + line * 2, line), SignalSkin.Gold, 0);
                CozyGui.Box(new Rect(target.x - line, target.yMax, target.width + line * 2, line), SignalSkin.Gold, 0);
                CozyGui.Box(new Rect(target.x - line, target.y, line, target.height), SignalSkin.Gold, 0);
                CozyGui.Box(new Rect(target.xMax, target.y, line, target.height), SignalSkin.Gold, 0);
            }
            // The words go under the control when there is room there, otherwise over it; the note is as tall as they are.
            float words = Mathf.Max(26, CozyGui.TextHeight(spot.text, w - 56 - 40, 18)),
                tall = 48 + words + 42;
            float under = target.yMax + 14;
            var note = new Rect(28, under + tall <= h - CozyGui.SafeBottom - 8 ? under : target.y - 14 - tall, w - 56, tall);
            SignalSkin.Panel(note, false, GuideSheet);
            if (GuideHead(note, guideStep < guide.spots.Length - 1))
            {
                SkipGuide();
                return;
            }
            SignalSkin.Text(
                new Rect(note.x + 20, note.y + 48, note.width - 40, words + 8),
                spot.text,
                18,
                false,
                TextAnchor.UpperLeft
            );
            GuideFoot(note);
            if (CozyGui.Clickable(new Rect(0, 0, w, h), true, out _))
                AdvanceGuide();
        }

        // A band says its rule while the hunt goes on: under the status card, taking no touch.
        void DrawGuideBand(float w, float h)
        {
            var band = new Rect(28, h * .27f, w - 56, 118);
            SignalSkin.Panel(band, false, GuideSheet);
            GuideHead(band, false);
            CozyGui.Title(
                new Rect(band.x + 124, band.y + 14, band.width - 144, 28),
                guide.title,
                20,
                SignalSkin.Ink,
                TextAnchor.MiddleLeft,
                true
            );
            SignalSkin.Text(
                new Rect(band.x + 20, band.y + 50, band.width - 40, 56),
                guide.body,
                17,
                false,
                TextAnchor.UpperLeft
            );
        }

        // The manual: a window of its own over the menu, opened by home's "i".
        bool manualOpen;
        Vector2 manualScroll;
        string manualNote;

        /// <summary>Opens the manual over the menu.</summary>
        public void OpenManual()
        {
            if (!OnMenu || GuideShowing)
                return;
            manualOpen = true;
            manualScroll = Vector2.zero;
            manualNote = null;
            SignalAudio.Play("click");
        }

        void CloseManual() => manualOpen = false;

        void DrawManualWindow(float w, float h)
        {
            if (!manualOpen)
                return;
            if (!OnMenu)
            {
                CloseManual();
                return;
            }
            CozyGui.Scrim(w, h, SignalSkin.Scrim);
            var panel = SignalSkin.PopupRect(w, h);
            if (HuntHud.DismissOutside(panel, Event.current))
            {
                CloseManual();
                return;
            }
            CozyGui.BlockWorldInput(new Rect(0, 0, w, h));
            SignalSkin.Popup(panel);
            // The same mark as the one on home that opened it.
            if (PopupHead(panel, Book.manualName, CozyIcon.Info))
            {
                CloseManual();
                return;
            }
            var a = PopupArea(panel);
            DrawManual(a, a.y);
        }

        /// <summary>Every rule by subject, and under them the way to see the guide again.</summary>
        void DrawManual(Rect a, float y)
        {
            float width = a.width - 20;
            const int headingSize = 20,
                lineSize = 16;
            string Fill(string line) =>
                line.Replace("{minutes}", (catalog.chargeRefillSeconds / 60).ToString())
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
            manualScroll = GUI.BeginScrollView(
                new Rect(a.x, y, a.width, a.yMax - y),
                manualScroll,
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
                ReplayGuides();
                manualNote = Book.replayed;
            }
            if (!string.IsNullOrEmpty(manualNote))
                SignalSkin.Text(
                    new Rect(0, at + 6 + SignalSkin.ControlHeight + 6, width, 24),
                    manualNote,
                    15,
                    true,
                    TextAnchor.MiddleCenter
                );
            GUI.EndScrollView();
        }
    }
}
