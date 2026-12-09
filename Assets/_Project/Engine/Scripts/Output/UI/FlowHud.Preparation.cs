using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>The three preparation steps: looking around (scan), the word to scare with, and the start.</summary>
    public sealed partial class FlowHud
    {
        // The disc behind the microphone that swells with the voice.
        static readonly Color MicrophoneHalo = new Color(1, 1, 1, .85f);

        void DrawPreparation(float w, float h)
        {
            int step = Step;
            // Same frame as the play status bar: the card spans exactly the settings and debug buttons on the right.
            var header = CozyGui.HeaderRect(w, CozyGui.SafeTop);
            // The steps stand on the header card; a skinned product makes that its dark bar.
            using (CozyGui.DarkScope(CozyGui.DarkCard(CozyGui.HeaderFrameRect(w, CozyGui.SafeTop))))
            {
                CozyGui.Steps(new Rect(header.x + 12, header.center.y - 28, header.width - 24, 56), StepNames, step);
                DrawToolColumn(app, w, CozyGui.SafeTop, OpenSettings);
            }
            // Under the header; the start card moves it below its quest toggle.
            fieldNoteTop = header.yMax + CozyGui.Gap;
            if (step == 0)
                DrawScanStep(w, h);
            else if (step == 1)
                DrawVoiceStep(w, h);
            else
                DrawReadyStep(w, h);
            // The monster is chosen the moment the scan is confirmed, so what the product has to say about this
            // field (its floor, what lives on it) goes up then, under the steps, and stays until the hunt starts.
            string note = step == 0 ? null : app.Presentation?.FieldNote;
            if (!string.IsNullOrEmpty(note))
            {
                float width = w - CozyGui.Margin * 2,
                    height = Mathf.Max(56, CozyGui.TextHeight(note, width - 40, CozyGui.BodySize) + 20);
                HuntHud.Note(new Rect(CozyGui.Margin, fieldNoteTop, width, height), note, CozyGui.Leaf);
            }
            // The crosshair only matters while scanning the floor.
            if (app.BoardView.DebugVisible)
            {
                CozyGui.Crosshair(new Vector2(w * .5f, h * .45f));
                DrawCrosshairMaterial(app, w, h * .45f);
            }
        }

        // Preparation cards share one frame: same size, title top-left, one icon slot top-right (scan: reset,
        // later steps: back), and a bottom action row with a secondary button on the left and the main action
        // (결정 / 몰이 시작) on the right.
        // Where the field note goes this frame: under whatever a step drew below the header.
        float fieldNoteTop;
        const float PrepCardHeight = 240,
            ActionHeight = CozyGui.Action,
            ActionLeftWidth = 192,
            CardPad = CozyGui.Padding;

        Rect PrepCard(float w, float h, float height = PrepCardHeight)
        {
            var card = new Rect(CozyGui.Margin, h - CozyGui.SafeBottom - height, w - CozyGui.Margin * 2, height);
            CozyGui.Card(card);
            return card;
        }

        // The icon is given, not read off the title: a product rewords the titles (Wording).
        static void PrepTitle(Rect card, string title, CozyIcon icon) =>
            CozyGui.IconTitle(
                new Rect(card.x + CardPad, card.y + CardPad, card.width - CardPad * 2 - 48, 32),
                title,
                icon
            );

        static bool TopRight(Rect card, CozyIcon icon, bool enabled = true) =>
            (icon == CozyIcon.Back || icon == CozyIcon.Refresh)
                ? CozyGui.BareIconButton(CozyGui.CloseRect(card), icon, enabled, hitPadding: 4)
                : CozyGui.IconButton(CozyGui.CloseRect(card), icon, CozyGui.Sky, enabled, hitPadding: 4);

        static Rect ActionLeft(Rect card) =>
            new Rect(card.x + CardPad, card.yMax - CardPad - ActionHeight, ActionLeftWidth, ActionHeight);

        static Rect ActionRight(Rect card)
        {
            float x = card.x + CardPad + ActionLeftWidth + CozyGui.Gap;
            return new Rect(x, card.yMax - CardPad - ActionHeight, card.xMax - CardPad - x, ActionHeight);
        }

        static bool Secondary(Rect r, string label, CozyIcon icon, bool enabled = true) =>
            CozyGui.Button(r, label, CozyGui.Sky, enabled, icon);

        static bool Main(Rect r, string label, CozyIcon icon, bool enabled = true) =>
            CozyGui.Button(r, label, CozyGui.Leaf, enabled, icon);

        void DrawScanStep(float w, float h)
        {
            var scan = app.FloorScanner;
            var preparer = app.Preparer;
            float x = CozyGui.Margin + CardPad,
                cw = w - (CozyGui.Margin + CardPad) * 2;
            app.Sensors.CancelPractice();
            if (resetScanRequested)
            {
                var confirm = new Rect(20, h - CozyGui.SafeBottom - 260, w - 40, 260);
                if (HuntHud.DismissOutside(confirm, Event.current))
                {
                    resetScanRequested = false;
                    return;
                }
                CozyGui.BlockWorldInput(new Rect(0, 0, w, h));
                CozyGui.Card(confirm, radius: CozyGui.ModalRadius);
                CozyGui.Text(
                    new Rect(x, confirm.y + 20, cw, 90),
                    T.scan.resetConfirm,
                    CozyGui.TitleSize,
                    CozyGui.Ink,
                    TextAnchor.MiddleLeft
                );
                float half = (cw - 32) * .5f;
                if (CozyGui.Secondary(new Rect(x, confirm.y + 140, half, 84), T.common.cancel))
                    resetScanRequested = false;
                if (CozyGui.Primary(new Rect(x + half + 32, confirm.y + 140, half, 84), T.scan.reset))
                    app.NewScan();
                return;
            }
            int prepared = preparer.PreparedCount,
                target = preparer.TargetCount;
            if (prepared > lastPreparedCount)
            {
                unlockAt = Time.unscaledTime;
                unlockedCount = prepared;
            }
            lastPreparedCount = prepared;
            string hint =
                !app.arInput.BoardPlaced ? T.scan.Setup(app.arInput.Setup)
                : !app.arInput.Tracking ? T.common.trackingLost
                : scan.DarkWarning != null ? T.scan.dark
                : scan.TooFast ? T.scan.tooFast
                : prepared > 0 && !scan.PlayAreaReady ? scan.CoverageHint
                : ReadinessHint(prepared, target);
            hint = StableHint(hint, !app.arInput.Tracking);
            float hintHeight = Mathf.Max(24, CozyGui.TextHeight(hint, cw, CozyGui.BodySize));
            float cardHeight = Mathf.Max(
                PrepCardHeight,
                56 + hintHeight + CozyGui.Gap + AreaBarHeight + CozyGui.Gap + ActionHeight + CardPad
            );
            var card = PrepCard(w, h, cardHeight);
            PrepTitle(card, T.scan.title, CozyIcon.Floor);
            if (TopRight(card, CozyIcon.Refresh))
                resetScanRequested = true;
            float y = card.y + 56;
            CozyGui.Text(new Rect(x, y, cw, hintHeight), hint, CozyGui.BodySize, CozyGui.InkSoft, TextAnchor.UpperLeft);
            y += hintHeight + CozyGui.Gap;
            y += DrawAreaBar(new Rect(x, y, cw, AreaBarHeight));
            // One action: the scan ends only on a prepared field (the burrows themselves are shown on the preparation card).
            var action = new Rect(
                card.x + CardPad,
                card.yMax - CardPad - ActionHeight,
                card.width - CardPad * 2,
                ActionHeight
            );
            if (Main(action, T.scan.done, CozyIcon.Check, app.Preparation.ShownReady && app.arInput.Tracking))
                ConfirmScan();
            if (Event.current.type == EventType.Repaint)
            {
                app.Preparation.ObserveShownField();
            }
        }

        const float AreaBarHeight = 128;

        /// <summary>
        /// The one scan bar (decision 4): readiness, not square metres. The fill follows the area but holds just under
        /// the next tick until that count is prepared (ScanReadiness.BarValue); a burrow dot group sits over each
        /// count's tick — filled green = prepared, hollow green = allowed by area and being checked, grey = not yet.
        /// A newly prepared count pulses its dots for a moment.
        /// </summary>
        float DrawAreaBar(Rect rect)
        {
            var scan = app.FloorScanner;
            var s = app.settings;
            var preparer = app.Preparer;
            var rule = s.HoleRule;
            float area = scan.Area,
                max = s.maximumScanArea > 0 ? s.maximumScanArea : s.recommendedScanArea;
            int prepared = preparer.PreparedCount,
                target = preparer.TargetCount;
            string right =
                prepared > 0 ? string.Format(T.scan.areaWithHoles, area, prepared) : string.Format(T.scan.area, area);
            if (preparer.Searching)
                right += "\n" + T.scan.checking;
            CozyGui.Text(
                new Rect(rect.x, rect.y, rect.width * .4f, 76),
                scan.AreaLocked ? T.scan.scannedMax : T.scan.scanned,
                CozyGui.BodySize,
                CozyGui.InkSoft,
                TextAnchor.MiddleLeft
            );
            CozyGui.Text(
                new Rect(rect.x + rect.width * .35f, rect.y, rect.width * .65f, 76),
                right,
                CozyGui.BodySize,
                prepared > 0 ? CozyGui.LeafDark : CozyGui.Ink,
                TextAnchor.MiddleRight,
                true
            );
            float dotY = rect.y + 88,
                barY = dotY + 22,
                d = 14,
                gap = 3;
            var bar = new Rect(rect.x, barY, rect.width, 16);
            float X(float value) => bar.x + bar.width * Mathf.Clamp01(value / max);
            CozyGui.Box(bar, CozyGui.Shades.Track);
            float fill = ScanReadiness.BarValue(area, prepared, target, rule, max);
            if (fill > 0)
                CozyGui.Box(new Rect(bar.x, bar.y, Mathf.Max(16, X(fill) - bar.x), bar.height), CozyGui.Leaf);
            float pulse = Mathf.Clamp01(1 - (Time.unscaledTime - unlockAt) / 1.2f);
            int index = 0;
            for (int step = 0; step < rule.AreaSteps.Length; step++)
            {
                int count = HoleCountRule.FirstCount + step;
                float tick = X(rule.AreaSteps[step]);
                CozyGui.Box(new Rect(tick - 1, bar.y, 2, bar.height), CozyGui.Cream);
                int dots = step == 0 ? HoleCountRule.FirstCount : 1;
                float start = tick - (dots * d + (dots - 1) * gap) * .5f;
                for (int k = 0; k < dots; k++, index++)
                {
                    var state = ScanReadiness.DotState(index, prepared, target);
                    float grow = state == ScanDotState.Prepared && count == unlockedCount ? pulse * 8 : 0;
                    var dot = new Rect(start + k * (d + gap) - grow * .5f, dotY - grow * .5f, d + grow, d + grow);
                    CozyGui.Circle(dot, state == ScanDotState.Locked ? CozyGui.DisabledDark : CozyGui.Leaf);
                    if (state != ScanDotState.Prepared)
                        CozyGui.Circle(new Rect(dot.x + 3, dot.y + 3, dot.width - 6, dot.height - 6), CozyGui.Cream);
                }
            }
            return AreaBarHeight;
        }

        public void ConfirmScan() => app.Preparation.ConfirmScan();

        // Word pill shared by the voice and ready cards.
        bool WordPill(Rect pill, string word, bool heard = false, bool interactive = false, bool listening = false)
        {
            bool pressed = interactive && CozyGui.Button(pill, "", CozyGui.Leaf);
            bool has = !string.IsNullOrEmpty(word);
            CozyGui.Box(
                pill,
                heard ? CozyGui.Leaf
                    : has ? CozyGui.Shades.OwnFace
                    : CozyGui.Shades.PlainFace
            );
            Color ink =
                heard ? Color.white
                : has ? CozyGui.LeafDark
                : CozyGui.InkSoft;
            float s = pill.height * .5f;
            CozyIcons.Draw(new Rect(pill.x + 12, pill.center.y - s * .5f, s, s), CozyIcon.Mic, ink);
            CozyGui.Text(
                new Rect(pill.x + 12 + s + 10, pill.y, pill.width - s - 30, pill.height),
                heard ? T.voice.heard
                    : listening ? T.voice.sayIt
                    : has ? $"‘{Short(First(word))}’"
                    : T.voice.unregistered,
                CozyGui.BodySize,
                ink,
                TextAnchor.MiddleLeft,
                true
            );
            return pressed;
        }

        /// <summary>
        /// Step 2 (restored 2026-10-31): the word only. Say it, see it in the pill, confirm. The input method is always
        /// voice on the phone; the touch-only mode stays in the settings data but is no longer offered here.
        /// </summary>
        void DrawVoiceStep(float w, float h)
        {
            var sensors = app.Sensors;
            var card = PrepCard(w, h, sensors.VoiceGuidance != null ? 280 : 224);
            float x = card.x + CardPad,
                cw = card.width - CardPad * 2,
                content = card.y + 56;
            if (DrawVoiceProblem(card, sensors))
                return;
            if (sensors.Enrolling && string.IsNullOrEmpty(sensors.Candidate))
            {
                PrepTitle(card, T.voice.listening, CozyIcon.Mic);
                if (TopRight(card, CozyIcon.Close))
                    sensors.CancelEnrollment();
                bool missed = !sensors.SpeechActive && sensors.RecentlyMissed;
                string say =
                    sensors.SpeechActive ? T.voice.hearingSpeech
                    : missed ? T.voice.notHeard
                    : T.voice.sayTheWord;
                CozyGui.Text(
                    new Rect(x, content, cw, 56),
                    say,
                    CozyGui.BodySize,
                    missed ? CozyGui.PeachDark : CozyGui.InkSoft,
                    TextAnchor.UpperLeft
                );
                float pulse = 54;
                var centre = new Vector2(card.center.x, card.yMax - 66);
                CozyGui.Circle(
                    new Rect(centre.x - pulse * .5f - 10, centre.y - pulse * .5f - 10, pulse + 20, pulse + 20),
                    MicrophoneHalo
                );
                Color micFace = CozyGui.Skin?.MicrophoneFace(sensors.SpeechActive)
                    ?? (sensors.SpeechActive ? CozyGui.Leaf : CozyGui.Sun);
                CozyGui.Circle(new Rect(centre.x - pulse * .5f, centre.y - pulse * .5f, pulse, pulse), micFace);
                CozyIcons.Draw(new Rect(centre.x - 26, centre.y - 26, 52, 52), CozyIcon.Mic, CozyGui.Ink);
                return;
            }
            PrepTitle(card, T.voice.title, CozyIcon.Mic);
            if (TopRight(card, CozyIcon.Back))
                StepBack(1);
            CozyGui.Text(
                new Rect(x, content, cw, 26),
                T.voice.registerWord,
                CozyGui.BodySize,
                CozyGui.InkSoft,
                TextAnchor.MiddleLeft
            );
            // The word heard last (or saved earlier), confirmed with 결정.
            string candidate = sensors.Candidate;
            WordPill(new Rect(x, content + 32, cw, 44), candidate);
            if (Secondary(ActionLeft(card), T.voice.speak, CozyIcon.Mic))
            {
                app.Sensors.CancelPractice();
                sensors.BeginEnrollment();
            }
            if (Main(ActionRight(card), T.voice.confirm, CozyIcon.Check, !string.IsNullOrEmpty(candidate)))
            {
                app.Preparation.ConfirmVoice();
            }
        }

        /// <summary>
        /// Step 3: the burrows, biomes and objects are already on the scanned floor; this card names what is there and
        /// offers a re-roll (same floor and count, new seed; the old field stays until a valid new one exists) and the
        /// start. "이전" (top right) shows the word step again.
        /// </summary>
        void DrawReadyStep(float w, float h)
        {
            var sensors = app.Sensors;
            var field = app.Prepared;
            var preparer = app.Preparer;
            // The burrows, biomes and objects appear only now, on the start card (device test 2026-10-31).
            string blocked =
                !app.Viewer.Tracking ? T.common.trackingLost
                : preparer.Searching ? T.start.checking
                : null;
            string help = blocked
                ?? (sensors.PracticeSucceeded ? T.voice.tryAgain : sensors.PracticeMessage)
                ?? string.Format(T.voice.tryForSeconds, PhoneVoiceInput.PracticeSeconds);
            bool pointsAvailable = app.Rules.CanStartHunt(app.Round);
            if (!pointsAvailable)
            {
                blocked = app.Presentation?.HuntRetryHint ?? T.common.cannotStart;
                help = blocked;
            }
            float helpHeight = Mathf.Max(
                24,
                CozyGui.TextHeight(help, w - CozyGui.Margin * 2 - CardPad * 2, CozyGui.HintSize)
            );
            var card = PrepCard(w, h, sensors.VoiceGuidance != null ? 280 : 256 + Mathf.Max(0, helpHeight - 24));
            var header = CozyGui.HeaderRect(w, CozyGui.SafeTop);
            fieldNoteTop = app.Hud.Quests.Draw(app, header.yMax + CozyGui.Gap, w - CozyGui.Margin * 2, h, true);
            float x = card.x + CardPad,
                cw = card.width - CardPad * 2,
                content = card.y + 56;
            if (DrawVoiceProblem(card, sensors))
                return;
            PrepTitle(card, T.start.title, CozyIcon.Play);
            if (TopRight(card, CozyIcon.Back))
                StepBack(2);
            int biomes = app.BiomesEnabled && field?.Biomes != null ? field.Biomes.Patches.Count : 0;
            string layout =
                field == null
                    ? T.start.noLayout
                    : string.Format(T.start.holes, field.HoleCount)
                        + (biomes > 0 ? "\n" + string.Format(T.start.biomes, biomes) : "")
                        + (
                            preparer.Searching ? "\n" + T.start.rearranging
                            : preparer.LastFailureKind == PreparationFailure.SameLayout ? "\n" + T.start.sameLayout
                            : ""
                        );
            CozyGui.Text(
                new Rect(x, content, cw * .43f, 80),
                layout,
                CozyGui.BodySize,
                CozyGui.InkSoft,
                TextAnchor.MiddleLeft
            );
            if (
                WordPill(
                    new Rect(x + cw * .45f, content, cw * .55f, 48),
                    sensors.Keyword.Keyword,
                    sensors.PracticeSucceeded,
                    true,
                    sensors.Practicing
                )
            )
            {
                if (sensors.Practicing)
                    sensors.CancelPractice();
                else
                    sensors.BeginPractice();
            }
            // Why the start is blocked, if it is.
            CozyGui.Text(
                new Rect(x, content + 88, cw, helpHeight),
                help,
                CozyGui.HintSize,
                blocked != null ? CozyGui.PeachDark : CozyGui.InkSoft,
                TextAnchor.UpperLeft
            );
            if (Secondary(ActionLeft(card), T.start.rearrange, CozyIcon.Dice, field != null && !preparer.Searching))
                app.ShuffleLayout();
            // Not while a reshuffle is still searching: a round started then would get the new layout on its retry, not this one.
            bool canStart =
                pointsAvailable
                && app.Round != null
                && app.Round.CanStart
                && app.Viewer.Tracking
                && app.InputReady
                && !preparer.Searching;
            if (Main(ActionRight(card), T.start.title, CozyIcon.Play, canStart))
            {
                app.Sensors.CancelPractice();
                StartFromScan();
            }
        }

        bool DrawVoiceProblem(Rect card, PhoneVoiceInput sensors)
        {
            if (sensors.VoiceGuidance == null)
                return false;
            PrepTitle(card, T.voice.checkTitle, CozyIcon.Mic);
            if (TopRight(card, CozyIcon.Back))
            {
                sensors.CancelEnrollment();
                StepBack(sensors.VoiceReady ? 2 : 1);
            }
            CozyGui.Text(
                new Rect(card.x + CardPad, card.y + 62, card.width - CardPad * 2, 120),
                sensors.VoiceGuidance,
                CozyGui.BodySize,
                CozyGui.InkSoft,
                TextAnchor.UpperLeft
            );
            if (sensors.CanOpenVoiceSettings && Secondary(ActionLeft(card), T.voice.openSettings, CozyIcon.Gear))
                sensors.OpenVoiceSettings();
            if (Main(ActionRight(card), T.voice.retry, CozyIcon.Mic))
            {
                if (sensors.VoiceReady)
                    sensors.BeginPractice();
                else
                    sensors.BeginEnrollment();
            }
            return true;
        }

        string shownHint,
            pendingHint;
        double hintChangedAt;

        /// <summary>The scan card's guidance once nothing more urgent is in the way.</summary>
        string ReadinessHint(int prepared, int target)
        {
            var scan = app.FloorScanner;
            var preparer = app.Preparer;
            var hint = ScanReadiness.HintFor(scan.Area, app.settings.minimumArea, prepared, target, preparer.Searching);
            if (hint != ScanHint.ScanSideways)
                return T.scan.Hint(hint, prepared, target);
            // Nothing prepared and nothing being tried: what the scan or the last search lacks says more.
            string lacking = target >= HoleCountRule.FirstCount ? scan.CoverageHint : null;
            return lacking ?? T.scan.Failure(preparer.LastFailureKind) ?? T.scan.hintSideways;
        }

        string StableHint(string hint, bool urgent)
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (pendingHint != hint)
            {
                pendingHint = hint;
                hintChangedAt = now;
            }
            if (shownHint == null || urgent || now - hintChangedAt >= .5)
                shownHint = hint;
            return shownHint;
        }

        static string First(string phrase)
        {
            int comma = phrase.IndexOf(',');
            return comma < 0 ? phrase : phrase.Substring(0, comma);
        }

        static string Short(string text) => text.Length <= 8 ? text : text.Substring(0, 7) + "…";
    }
}
