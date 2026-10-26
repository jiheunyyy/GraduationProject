using System.Collections.Generic;
using MoleHunt.Prototype.Core;
using UnityEngine;

namespace MoleHunt.Prototype
{
    /// <summary>
    /// Opening and preparation flow: 게임 시작 → ① 둘러보기 스캔 → ② 놀래킬 말 정하기 → ③ 몰이 시작.
    /// Compact cards at the bottom so the camera view stays open. The shared round remains the owner of gameplay.
    /// </summary>
    public sealed class PrototypeFlowHud : MonoBehaviour
    {
        public PrototypeBootstrap app;
#if UNITY_EDITOR
        /// <summary>Editor preview of the phone preparation screens (0 scan, 1 voice, 2 ready).</summary>
        public int PreviewStep = -1;
#endif
        int checkedCells = -1;
        float nextCheck;
        PreparedField shownField;
        FloorGrid shownGrid;
        HuntRound shownRound;
        bool shownReady;
        bool resetScanRequested;

        // Player settings card (gear button), with the developer test screens as a small link at the bottom.
        const string SoundKey = "MoleHunt.SoundOn", HapticsKey = "MoleHunt.HapticsOn", SeedKey = "MoleHunt.FixedSeed";
        public bool SettingsOpen { get; private set; }
        /// <summary>Stage 7: the records screen, from the opening and the result card.</summary>
        public readonly RecordsPanel RecordsPanel = new RecordsPanel();
        public bool RecordsOpen => RecordsPanel.Open;
        public void OpenRecords() => RecordsPanel.Show(app.LastRecord?.holeCount ?? 0);
        bool freezeBeforeSettings;
        public bool SoundOn { get; private set; } = true;
        public bool HapticsOn { get; private set; } = true;
        /// <summary>Replays the same layouts and mole choices (behaviourSeed). Takes effect from the next layout or round.</summary>
        public bool FixedSeed { get; private set; }

        void Start()
        {
            SoundOn = PlayerPrefs.GetInt(SoundKey, 1) == 1; HapticsOn = PlayerPrefs.GetInt(HapticsKey, 1) == 1;
            FixedSeed = PlayerPrefs.GetInt(SeedKey, app && app.settings.fixedSeed ? 1 : 0) == 1;
            ApplyOutputSettings();
        }
        void ApplyOutputSettings()
        {
            AudioListener.volume = SoundOn ? 1 : 0;
            if (app && app.Haptics) app.Haptics.Muted = !HapticsOn;
        }
        public void OpenSettings()
        {
            if (SettingsOpen || app.Opening || app.DiagnosticsOpen) return;
            SettingsOpen = true; freezeBeforeSettings = app.Sensors.FreezeGame; app.Sensors.FreezeGame = true;
        }
        public void CloseSettings()
        {
            if (!SettingsOpen) return;
            SettingsOpen = false; app.Sensors.FreezeGame = freezeBeforeSettings;
        }

        void DrawSettings(float w, float h)
        {
            CozyGui.Box(new Rect(-20, -20, w + 40, h + 40), new Color(CozyGui.Ink.r, CozyGui.Ink.g, CozyGui.Ink.b, .45f));
            var card = new Rect(40, h * .5f - 286, w - 80, 572);
            CozyGui.Card(card);
            float x = card.x + 30, cw = card.width - 60;
            CozyGui.Text(new Rect(x, card.y + 20, cw - 80, 64), "설정", 30, CozyGui.Ink, TextAnchor.MiddleLeft, true);
            if (CozyGui.IconButton(new Rect(card.xMax - 94, card.y + 20, 64, 64), CozyIcon.Close, CozyGui.Sky, CozyGui.SkyDark))
                CloseSettings();
            float y = card.y + 110;
            bool Toggle(string label, bool on)
            {
                CozyGui.Text(new Rect(x, y, cw - 190, 72), label, 26, CozyGui.Ink, TextAnchor.MiddleLeft, true);
                bool clicked = CozyGui.Button(new Rect(x + cw - 170, y + 4, 170, 64), on ? "켜짐" : "꺼짐",
                    on ? CozyGui.Leaf : CozyGui.Sky, on ? CozyGui.LeafDark : CozyGui.SkyDark, true, 24);
                y += 92;
                return clicked ? !on : on;
            }
            bool sound = Toggle("소리", SoundOn), haptics = Toggle("진동", HapticsOn), seed = Toggle("고정 시드", FixedSeed);
            if (sound != SoundOn || haptics != HapticsOn || seed != FixedSeed)
            {
                SoundOn = sound; HapticsOn = haptics; FixedSeed = seed;
                PlayerPrefs.SetInt(SoundKey, SoundOn ? 1 : 0); PlayerPrefs.SetInt(HapticsKey, HapticsOn ? 1 : 0);
                PlayerPrefs.SetInt(SeedKey, FixedSeed ? 1 : 0); PlayerPrefs.Save();
                ApplyOutputSettings();
            }
            // During a round this replays the same field; before one it starts the scan over.
            float half = (cw - 16) * .5f, buttons = card.yMax - 164;
            if (CozyGui.Button(new Rect(x, buttons, half, 72), "재시도", CozyGui.Sky, CozyGui.SkyDark, true, 24, CozyIcon.Refresh))
            {
                CloseSettings();
                if (app.Desktop || app.Round != null && app.Round.Phase != RoundPhase.Ready) app.Restart(); else app.NewScan();
            }
            if (CozyGui.Button(new Rect(x + half + 16, buttons, half, 72), "처음으로", CozyGui.AlertRed,
                new Color32(170, 45, 40, 255), true, 24, CozyIcon.Back))
            { CloseSettings(); app.ReturnToOpening(); }
            // Developer test screens, kept out of the way at the bottom of the card.
            if (CozyGui.Button(new Rect(x + cw * .5f - 110, card.yMax - 72, 220, 48), "개발자 시험 화면",
                CozyGui.Cream, CozyGui.CreamEdge, true, 18))
            { CloseSettings(); app.SetDiagnostics(true); }
        }

        /// <summary>Debug-only: the recognised floor colour and material just under the crosshair.</summary>
        public static void DrawCrosshairMaterial(PrototypeBootstrap app, float w, float crosshairY)
        {
            if (!app.boardView.DebugVisible || !app.TryCrosshairFloor(out var color, out var material)) return;
            CozyGui.MaterialChip(new Rect(w * .5f - 170, crosshairY + 40, 340, 56), color,
                $"{FloorMaterials.Korean(material)} · {FloorMaterials.Rgb(color)}");
        }
        static readonly string[] StepNames = { "필드 스캔", "게임 준비" };
        public const string GameTitle = "두더지 몰이";
        /// <summary>How to play, one line per numbered step on the opening screen.</summary>
        public static readonly string[] HowToPlay =
        {
            "소리의 방향과 거리를 이용해 두더지를 찾습니다.",
            "두더지는 숨이 차면 가까운 굴로 나옵니다.",
            "장애물로 길을 막고 목소리로 덫 굴로 유도합니다.",
            "다른 굴로 나오면 손전등을 사용해 몰이를 이어갑니다."
        };

        void Update()
        {
            if (!app || app.Opening || app.Desktop || app.DiagnosticsOpen || app.FloorScanner.Frozen || !app.arInput.Tracking) return;
            int count = app.FloorScanner.ObservationRevision;
            if (app.FloorScanner.ObservedCount == 0) { checkedCells = -1; ScanConfirmed = false; return; }
            if (count == checkedCells || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 1;
            checkedCells = count; app.RequestSnapshot();   // applied by the bootstrap's own preparation step, once per frame
        }
        /// <summary>Opening button: the player's current spot becomes the board centre.</summary>
        public void StartGame()
        {
            if (!app.Opening) return;
            app.BeginScanning();
            if (!app.Desktop) app.arInput.PlaceAtStart();
        }
        public bool StartFromScan()
        {
            if (app.Opening || app.DiagnosticsOpen || (!app.Desktop && !app.arInput.Tracking)) return false;
            if (!app.Desktop) app.PrepareScannedBoard();
            return app.StartRound();
        }
        /// <summary>The player pressed 결정 on the scan card; the scan never advances by itself.</summary>
        public bool ScanConfirmed { get; private set; }
        /// <summary>A prepared field exists and its routes are scanned enough: 스캔 완료 may be pressed (decision 2).</summary>
        public bool ScanDone => app.arInput.BoardPlaced && app.Prepared != null && app.FloorScanner.Area >= app.settings.minimumArea
            && app.arInput.Tracking && app.FloorScanner.PlayAreaReady;
        /// <summary>Preparation card: the microphone listens so the registered word can be tested before the round.</summary>
        public bool VoiceTesting { get; private set; }
        int lastPreparedCount; float unlockAt = -100; int unlockedCount;
        public void ResetConfirmation()
        {
            ScanConfirmed = false; checkedCells = -1; shownField = null; shownGrid = null; shownRound = null; shownReady = false; resetScanRequested = false; voiceReview = false;
            // The voice test and an enrolment belong to the preparation card: a new scan or the opening screen ends them.
            VoiceTesting = false; if (app.Sensors.Enrolling) app.Sensors.CancelEnrollment();
        }
        // Ready step "이전" shows the voice step again even though a word is already registered.
        bool voiceReview;
        /// <summary>"이전" button: ready → voice, voice → scan (the scan resumes with its observations and layout kept).</summary>
        /// <summary>"스캔 더 하기": back to the scan with observations and the prepared field kept; it is revalidated on the next snapshot.</summary>
        void StepBack(int step)
        {
            if (step != 1) return;
            if (app.Sensors.Enrolling) app.Sensors.CancelEnrollment();
            VoiceTesting = false;
            app.FloorScanner.Unfreeze(); ResetConfirmation(); app.HideBoardForScan();
        }
        /// <summary>True while the editor previews the phone preparation screens.</summary>
        public bool Previewing
        {
            get
            {
#if UNITY_EDITOR
                return PreviewStep >= 0;
#else
                return false;
#endif
            }
        }
        int Step
        {
            get
            {
#if UNITY_EDITOR
                if (PreviewStep >= 0) return PreviewStep;
#endif
                return !ScanConfirmed ? 0 : 1;
            }
        }

        void OnGUI()
        {
            if (!app) return;
            GUI.depth = -100;
            CozyGui.Begin();
            float w = CozyGui.Width, h = CozyGui.Height;
            if (MolePortrait.Instance && (app.Opening || Previewing || !app.Desktop && app.Simulation == null))
            {
                MolePortrait.Instance.Calm = !app.Opening;
                MolePortrait.Instance.Still = false;
                MolePortrait.Instance.Moving = false;
                MolePortrait.Instance.Startled = false;
            }
            if (RecordsOpen) { RecordsPanel.Draw(app, w, h); CozyGui.End(); return; }
            if (app.Opening) { DrawOpening(w, h); CozyGui.End(); return; }
            if (SettingsOpen) { DrawSettings(w, h); CozyGui.End(); return; }
            if (app.DiagnosticsOpen)
            {
                if (CozyGui.IconButton(new Rect(w - 88, CozyGui.SafeTop, 64, 64), CozyIcon.Back, CozyGui.Sky, CozyGui.SkyDark)) app.SetDiagnostics(false);
                CozyGui.End(); return;
            }
            if (!app.Desktop && app.Simulation == null || Previewing) DrawPreparation(w, h);
            CozyGui.End();
        }

        void DrawOpening(float w, float h)
        {
            CozyGui.Box(new Rect(-20, -20, w + 40, h + 40), CozyGui.Cream);
            CozyGui.Mole(new Rect(w * .5f - 95, h * .68f - 100, 190, 190));
            CozyGui.Text(new Rect(30, h * .06f, w - 60, 80), GameTitle, 46, CozyGui.Ink, TextAnchor.MiddleCenter, true);
            // Numbered how-to-play: small leaf-green number dots with one short line each.
            float y = h * .06f + 100;
            for (int i = 0; i < HowToPlay.Length; i++)
            {
                CozyGui.Circle(new Rect(56, y + 4, 40, 40), CozyGui.Leaf);
                CozyGui.Text(new Rect(56, y + 4, 40, 40), (i + 1).ToString(), 22, Color.white, TextAnchor.MiddleCenter, true);
                float lines = CozyGui.Style(24).CalcHeight(new GUIContent(HowToPlay[i]), w - 160);
                CozyGui.Text(new Rect(110, y + 8, w - 160, lines), HowToPlay[i], 24, CozyGui.Ink, TextAnchor.UpperLeft);
                y += Mathf.Max(48, lines + 8) + 18;
            }
            CozyGui.Text(new Rect(30, y + 6, w - 60, 34), "이어폰을 끼면 더 잘 들립니다 · 발밑을 조심하십시오", 20, CozyGui.InkSoft, TextAnchor.MiddleCenter);
            if (CozyGui.Primary(new Rect(100, h - CozyGui.SafeBottom - 124, w - 200, 72), "게임 시작", true, CozyIcon.Play)
                || app.Desktop && Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return)
                StartGame();
            if (CozyGui.Secondary(new Rect(100, h - CozyGui.SafeBottom - 44, w - 200, 40), "내 기록", true, CozyIcon.Clock)) OpenRecords();
            // Quiet power button in the top-left corner: leaves the app (Android); in the editor this does nothing.
            if (CozyGui.IconButton(new Rect(20, CozyGui.SafeTop + 16, 64, 64), CozyIcon.Power, CozyGui.Sky, CozyGui.SkyDark))
                Application.Quit();
        }

        void DrawPreparation(float w, float h)
        {
            int step = Step;
            // Same frame as the play status bar: the card spans exactly the settings and debug buttons on the right.
            var header = new Rect(20, CozyGui.SafeTop, w - 40 - 64 - 12, 64 * 2 + 8);
            CozyGui.Card(header);
            CozyGui.Steps(new Rect(header.x + 6, header.center.y - 36, header.width - 12, 72), StepNames, step);
            DrawToolColumn(app, w, CozyGui.SafeTop, OpenSettings);
            if (step == 0) DrawScanStep(w, h);
            else DrawPrepStep(w, h);
            // The crosshair only matters while scanning the floor.
            if (app.boardView.DebugVisible)
            { CozyGui.Crosshair(new Vector2(w * .5f, h * .45f)); DrawCrosshairMaterial(app, w, h * .45f); }
        }

        // Preparation cards share one frame: same size, title top-left, one icon slot top-right (scan: reset,
        // later steps: back), and a bottom action row with a secondary button on the left and the main action
        // (결정 / 몰이 시작) on the right.
        const float PrepCardHeight = 380, ActionHeight = 84, ActionLeftWidth = 220, CardPad = 26;
        Rect PrepCard(float w, float h, float height = PrepCardHeight)
        {
            var card = new Rect(20, h - CozyGui.SafeBottom - height, w - 40, height);
            CozyGui.Card(card);
            return card;
        }
        static void PrepTitle(Rect card, string title) =>
            CozyGui.Text(new Rect(card.x + CardPad, card.y + 12, card.width - CardPad * 2 - 90, 64), title, 30, CozyGui.Ink, TextAnchor.MiddleLeft, true);
        static bool TopRight(Rect card, CozyIcon icon, bool enabled = true) =>
            CozyGui.IconButton(new Rect(card.xMax - 84, card.y + 8, 64, 64), icon, CozyGui.Sky, CozyGui.SkyDark, enabled);
        static Rect ActionLeft(Rect card) => new Rect(card.x + CardPad, card.yMax - 20 - ActionHeight, ActionLeftWidth, ActionHeight);
        static Rect ActionRight(Rect card)
        {
            float x = card.x + CardPad + ActionLeftWidth + 10;
            return new Rect(x, card.yMax - 20 - ActionHeight, card.xMax - CardPad - x, ActionHeight);
        }
        static bool Secondary(Rect r, string label, CozyIcon icon, bool enabled = true) =>
            CozyGui.Button(r, label, CozyGui.Sky, CozyGui.SkyDark, enabled, 24, icon);
        static bool Main(Rect r, string label, CozyIcon icon, bool enabled = true) =>
            CozyGui.Button(r, label, CozyGui.Leaf, CozyGui.LeafDark, enabled, 24, icon);

        /// <summary>
        /// Right-hand tool column shared by preparation and play: settings and the debug toggle.
        /// </summary>
        public static void DrawToolColumn(PrototypeBootstrap app, float w, float top, System.Action openSettings)
        {
            const float size = 64, gap = 8;
            if (CozyGui.IconButton(new Rect(w - 20 - size, top, size, size), CozyIcon.Gear, CozyGui.Cream, CozyGui.CreamEdge)) openSettings();
            bool debug = app.boardView.DebugVisible;
            if (CozyGui.IconButton(new Rect(w - 20 - size, top + size + gap, size, size), CozyIcon.Bug,
                debug ? CozyGui.Leaf : CozyGui.Cream, debug ? CozyGui.LeafDark : CozyGui.CreamEdge)) app.ToggleDebug();
        }

        void DrawScanStep(float w, float h)
        {
            var scan = app.FloorScanner; var preparer = app.Preparer;
            float x = 46, cw = w - 92;
            VoiceTesting = false;
            if (resetScanRequested)
            {
                var confirm = new Rect(20, h - CozyGui.SafeBottom - 260, w - 40, 260);
                CozyGui.Card(confirm);
                CozyGui.Text(new Rect(x, confirm.y + 20, cw, 90),
                    "스캔한 바닥을 모두 지우고\n처음부터 다시 스캔하시겠습니까?", 26, CozyGui.Ink, TextAnchor.MiddleLeft);
                float half = (cw - 32) * .5f;
                if (CozyGui.Secondary(new Rect(x, confirm.y + 140, half, 84), "취소")) resetScanRequested = false;
                if (CozyGui.Primary(new Rect(x + half + 32, confirm.y + 140, half, 84), "지우고 다시 스캔"))
                    app.NewScan();
                return;
            }
            int prepared = preparer.PreparedCount, target = preparer.TargetCount;
            if (prepared > lastPreparedCount) { unlockAt = Time.unscaledTime; unlockedCount = prepared; }
            lastPreparedCount = prepared;
            string hint = !app.arInput.BoardPlaced ? app.arInput.Status
                : !app.arInput.Tracking ? "위치를 다시 찾고 있습니다"
                : scan.TooFast ? "휴대폰을 천천히 움직이십시오."
                : prepared > 0 && !scan.PlayAreaReady ? scan.CoverageHint
                : ScanReadiness.Hint(scan.Area, app.settings.minimumArea, prepared, target, preparer.Searching, preparer.LastFailure,
                    target >= HoleCountRule.FirstCount && prepared == 0 && !preparer.Searching ? scan.CoverageHint : null);
            float hintHeight = Mathf.Max(30, CozyGui.Style(22).CalcHeight(new GUIContent(hint), cw));
            float cardHeight = Mathf.Max(PrepCardHeight, 220 + AreaBarHeight + hintHeight);
            var card = PrepCard(w, h, cardHeight);
            PrepTitle(card, "필드 스캔");
            if (TopRight(card, CozyIcon.Refresh)) resetScanRequested = true;
            float y = card.y + 80;
            CozyGui.Text(new Rect(x, y, cw, hintHeight), hint, 22, CozyGui.InkSoft, TextAnchor.UpperLeft);
            y += hintHeight + 8;
            y += DrawAreaBar(new Rect(x, y, cw, AreaBarHeight));
            // One action: the scan ends only on a prepared field (the burrows themselves are shown on the preparation card).
            var action = new Rect(card.x + CardPad, card.yMax - 20 - ActionHeight, card.width - CardPad * 2, ActionHeight);
            if (Main(action, prepared > 0 ? $"스캔 완료 · 굴 {prepared}개" : "스캔 완료", CozyIcon.Check, shownReady && app.arInput.Tracking)) ConfirmScan();
            if (Event.current.type == EventType.Repaint)
            { shownField = app.Prepared; shownGrid = app.Grid; shownRound = app.Round; shownReady = ScanDone; }
        }
        const float AreaBarHeight = 110;

        /// <summary>
        /// The one scan bar (decision 4): readiness, not square metres. The fill follows the area but holds just under
        /// the next tick until that count is prepared (ScanReadiness.BarValue); a burrow dot group sits over each
        /// count's tick — filled green = prepared, hollow green = allowed by area and being checked, grey = not yet.
        /// A newly prepared count pulses its dots for a moment.
        /// </summary>
        float DrawAreaBar(Rect rect)
        {
            var scan = app.FloorScanner; var s = app.settings; var preparer = app.Preparer; var rule = s.HoleRule;
            float area = scan.Area, max = s.maximumScanArea > 0 ? s.maximumScanArea : s.recommendedScanArea;
            int prepared = preparer.PreparedCount, target = preparer.TargetCount;
            string right = prepared > 0 ? $"{area:F1}㎡ · 굴 {prepared}개" : $"{area:F1}㎡";
            if (preparer.Searching) right += " · 확인 중";
            CozyGui.Text(new Rect(rect.x, rect.y, rect.width * .4f, 28), scan.AreaLocked ? "스캔한 바닥 · 최대" : "스캔한 바닥", 22, CozyGui.InkSoft, TextAnchor.MiddleLeft);
            CozyGui.Text(new Rect(rect.x + rect.width * .35f, rect.y, rect.width * .65f, 28), right, 22, prepared > 0 ? CozyGui.LeafDark : CozyGui.Ink, TextAnchor.MiddleRight, true);
            float dotY = rect.y + 36, barY = dotY + 26, d = 18, gap = 4;
            var bar = new Rect(rect.x, barY, rect.width, 16);
            float X(float value) => bar.x + bar.width * Mathf.Clamp01(value / max);
            CozyGui.Box(bar, new Color32(236, 224, 196, 255));
            float fill = ScanReadiness.BarValue(area, prepared, target, rule, max);
            if (fill > 0) CozyGui.Box(new Rect(bar.x, bar.y, Mathf.Max(16, X(fill) - bar.x), bar.height), CozyGui.Leaf);
            float pulse = Mathf.Clamp01(1 - (Time.unscaledTime - unlockAt) / 1.2f);
            int index = 0;
            for (int step = 0; step < rule.AreaSteps.Length; step++)
            {
                int count = HoleCountRule.FirstCount + step; float tick = X(rule.AreaSteps[step]);
                CozyGui.Box(new Rect(tick - 1, bar.y, 2, bar.height), CozyGui.Cream);
                int dots = step == 0 ? HoleCountRule.FirstCount : 1;
                float start = tick - (dots * d + (dots - 1) * gap) * .5f;
                for (int k = 0; k < dots; k++, index++)
                {
                    var state = ScanReadiness.DotState(index, prepared, target);
                    float grow = state == ScanDotState.Prepared && count == unlockedCount ? pulse * 8 : 0;
                    var dot = new Rect(start + k * (d + gap) - grow * .5f, dotY - grow * .5f, d + grow, d + grow);
                    CozyGui.Circle(dot, state == ScanDotState.Locked ? CozyGui.DisabledDark : CozyGui.Leaf);
                    if (state != ScanDotState.Prepared) CozyGui.Circle(new Rect(dot.x + 3, dot.y + 3, dot.width - 6, dot.height - 6), CozyGui.Cream);
                }
            }
            if (pulse > 0) CozyGui.Text(new Rect(rect.x, barY + 20, rect.width, 24), $"굴 {unlockedCount}개 해금!", 18, CozyGui.LeafDark, TextAnchor.MiddleCenter, true);
            else
            {
                CozyGui.Text(new Rect(X(s.minimumArea) - 80, barY + 20, 160, 24), "최소 넓이", 18, CozyGui.InkSoft, TextAnchor.MiddleCenter);
                bool full = scan.AreaLocked || area >= max - .0001f;
                CozyGui.Text(new Rect(bar.xMax - 160, barY + 20, 160, 24), "최대 넓이", 18, full ? CozyGui.LeafDark : CozyGui.InkSoft, TextAnchor.MiddleRight, full);
            }
            return AreaBarHeight;
        }

        public void ConfirmScan()
        {
            if (ScanConfirmed || app.FloorScanner.Frozen) return;
            if (shownReady && app.ConfirmShownBoard(shownField)) ScanConfirmed = true;
        }

        // Word pill shared by the voice and ready cards.
        static void WordPill(Rect pill, string word)
        {
            bool has = !string.IsNullOrEmpty(word);
            CozyGui.Box(pill, has ? new Color32(226, 243, 214, 255) : new Color32(240, 232, 214, 255));
            CozyIcons.Draw(new Rect(pill.x + 10, pill.y + 8, 32, 32), CozyIcon.Mic, has ? CozyGui.LeafDark : CozyGui.InkSoft);
            CozyGui.Text(new Rect(pill.x + 50, pill.y, pill.width - 56, pill.height), has ? $"‘{Short(First(word))}’" : "미등록",
                24, has ? CozyGui.LeafDark : CozyGui.InkSoft, TextAnchor.MiddleLeft, true);
        }

        /// <summary>
        /// Game preparation (expansion stage 3), one card: the prepared burrows, biomes and objects are on the floor;
        /// here the input method, the registered word (register / change / test) and the round's goals. Buttons:
        /// 게임 시작 (confirms the shown field), 다시 배치 (same floor and count, new seed; the old field stays until a
        /// valid new one exists), 스캔 더 하기 (top-right back). No separate "굴 배치 확정" button.
        /// </summary>
        void DrawPrepStep(float w, float h)
        {
            var sensors = app.Sensors;
            if (sensors.Enrolling)
            {
                var enrol = PrepCard(w, h);
                float ex = enrol.x + CardPad, ecw = enrol.width - CardPad * 2, econtent = enrol.y + 88;
                PrepTitle(enrol, "음성을 입력받고 있습니다");
                if (TopRight(enrol, CozyIcon.Close)) sensors.CancelEnrollment();
                string say = sensors.RecentlyMissed ? "음성을 인식하지 못했습니다. 다시 말하십시오." : "등록할 단어를 명확하게 말하십시오.";
                CozyGui.Text(new Rect(ex, econtent, ecw, 36), say, 22, sensors.RecentlyMissed ? CozyGui.PeachDark : CozyGui.InkSoft, TextAnchor.MiddleLeft);
                float pulse = 96;
                var centre = new Vector2(enrol.center.x, (econtent + 44 + enrol.yMax - 20) * .5f);
                CozyGui.Circle(new Rect(centre.x - pulse * .5f - 12, centre.y - pulse * .5f - 12, pulse + 24, pulse + 24), new Color(1, 1, 1, .85f));
                CozyGui.Circle(new Rect(centre.x - pulse * .5f, centre.y - pulse * .5f, pulse, pulse), sensors.SpeechActive ? CozyGui.Leaf : CozyGui.Peach);
                CozyIcons.Draw(new Rect(centre.x - 30, centre.y - 30, 60, 60), CozyIcon.Mic, Color.white);
                return;
            }
            const float height = 520;
            var card = PrepCard(w, h, height);
            float x = card.x + CardPad, cw = card.width - CardPad * 2, y = card.y + 80;
            PrepTitle(card, "게임 준비");
            if (TopRight(card, CozyIcon.Back)) StepBack(1);
            var field = app.Prepared; var preparer = app.Preparer;
            // 1. The field: what is on the floor right now.
            string layout = field == null ? "배치 없음"
                : $"굴 {field.HoleCount}개 · 바이옴 {field.Biomes?.Patches.Count ?? 0} · 물건 {field.Objects?.Objects.Count ?? 0}개{(preparer.Searching ? " · 다시 배치 중" : preparer.LastFailure == "같은 배치" ? " · 같은 배치가 나와 유지" : "")}";
            CozyGui.Text(new Rect(x, y, cw, 30), layout, 21, CozyGui.InkSoft, TextAnchor.MiddleLeft); y += 34;
            // 2. Input method: voice or touch-only; changing it re-checks the start condition on the same field (decision 16).
            float half = (cw - 10) * .5f;
            if (CozyGui.Button(new Rect(x, y, half, 52), "음성", !app.TouchOnly ? CozyGui.Leaf : CozyGui.Sky, !app.TouchOnly ? CozyGui.LeafDark : CozyGui.SkyDark, true, 21, CozyIcon.Mic)) { app.TouchOnly = false; }
            if (CozyGui.Button(new Rect(x + half + 10, y, half, 52), "터치 전용", app.TouchOnly ? CozyGui.Leaf : CozyGui.Sky, app.TouchOnly ? CozyGui.LeafDark : CozyGui.SkyDark, app.ObjectsEnabled, 21, CozyIcon.Obstacle)) { app.TouchOnly = true; VoiceTesting = false; }
            y += 60;
            // 3. The word (voice) or the touch note.
            if (!app.TouchOnly)
            {
                string candidate = sensors.Candidate; string word = sensors.VoiceReady ? sensors.Keyword.Keyword : candidate;
                bool heard = Time.realtimeSinceStartupAsDouble - sensors.LastKeywordAt < .7;
                WordPill(new Rect(x, y, Mathf.Min(cw - 250, 300), 48), word);
                if (heard && VoiceTesting) CozyGui.Text(new Rect(x + Mathf.Min(cw - 250, 300) + 8, y, 120, 48), "들렸어요!", 20, CozyGui.LeafDark, TextAnchor.MiddleLeft, true);
                if (CozyGui.Button(new Rect(card.xMax - CardPad - 236, y, 112, 48), sensors.VoiceReady ? "변경" : "등록", CozyGui.Sky, CozyGui.SkyDark, true, 20, CozyIcon.Mic)) { VoiceTesting = false; sensors.BeginEnrollment(); }
                if (CozyGui.Button(new Rect(card.xMax - CardPad - 116, y, 116, 48), VoiceTesting ? "테스트 끝" : "테스트", VoiceTesting ? CozyGui.Leaf : CozyGui.Sky, VoiceTesting ? CozyGui.LeafDark : CozyGui.SkyDark, sensors.VoiceReady, 20)) VoiceTesting = !VoiceTesting;
                y += 56;
                if (!string.IsNullOrEmpty(candidate) && !sensors.VoiceReady)
                {
                    if (CozyGui.Button(new Rect(x, y, cw, 44), $"‘{Short(First(candidate))}’로 결정", CozyGui.Leaf, CozyGui.LeafDark, true, 20, CozyIcon.Check)) sensors.ConfirmCandidate();
                    y += 50;
                }
            }
            else
            {
                string note = app.InputBlockReason ?? "터치할 물건이 준비됐습니다. 말 없이 몰이합니다.";
                CozyGui.Text(new Rect(x, y, cw, 48), note, 20, app.InputBlockReason != null ? CozyGui.PeachDark : CozyGui.InkSoft, TextAnchor.MiddleLeft);
                y += 56;
            }
            // 4. Goals: the base goal now, two bonus quests from stage 5.
            CozyGui.Text(new Rect(x, y, cw, 28), "기본 목표 · 두더지를 덫 굴로 몰아 포획 (+500)", 20, CozyGui.Ink, TextAnchor.MiddleLeft, true); y += 30;
            var quests = app.Quests;
            if (quests == null || quests.Quests.Length == 0) CozyGui.Text(new Rect(x, y, cw, 28), "추가 퀘스트 없음", 19, CozyGui.InkSoft, TextAnchor.MiddleLeft);
            else foreach (var q in quests.Quests)
            {
                string extra = q.BiomeIds.Length > 0 ? " · " + string.Join(", ", q.BiomeIds) : "";
                CozyGui.Text(new Rect(x, y, cw, 26), $"{QuestCatalog.Name(q.Kind)} (+100) · {QuestCatalog.Description(q.Kind, app.settings.carefulDriveStimulusLimit)}{extra}", 18, CozyGui.InkSoft, TextAnchor.MiddleLeft); y += 26;
            }
            // Buttons.
            string blocked = !app.arInput.Tracking ? "위치를 다시 찾는 중" : preparer.Searching ? "배치를 확인하는 중입니다" : app.InputBlockReason;
            if (blocked != null) CozyGui.Text(new Rect(x, card.yMax - 20 - ActionHeight - 30, cw, 28), blocked, 18, CozyGui.PeachDark, TextAnchor.MiddleLeft);
            if (Secondary(ActionLeft(card), "다시 배치", CozyIcon.Dice, field != null && !preparer.Searching)) app.ShuffleLayout();
            // Not while a reshuffle is still searching: a round started then would get the new layout on its retry, not this one.
            bool canStart = app.Round != null && app.Round.CanStart && app.arInput.Tracking && app.InputReady && !preparer.Searching;
            if (Main(ActionRight(card), "게임 시작", CozyIcon.Play, canStart)) { VoiceTesting = false; StartFromScan(); }
        }
        static string First(string phrase) { int comma = phrase.IndexOf(','); return comma < 0 ? phrase : phrase.Substring(0, comma); }
        static string Short(string text) => text.Length <= 8 ? text : text.Substring(0, 7) + "…";

    }
}
