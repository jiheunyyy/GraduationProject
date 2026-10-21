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
        HolePlacementResult shownPlacement;
        FloorGrid shownGrid;
        HuntRound shownRound;
        bool shownReady;
        bool resetScanRequested;

        // Player settings card (gear button), with the developer test screens as a small link at the bottom.
        const string SoundKey = "MoleHunt.SoundOn", HapticsKey = "MoleHunt.HapticsOn", SeedKey = "MoleHunt.FixedSeed", TunnelKey = "MoleHunt.TunnelNetwork";
        public bool SettingsOpen { get; private set; }
        bool freezeBeforeSettings;
        public bool SoundOn { get; private set; } = true;
        public bool HapticsOn { get; private set; } = true;
        /// <summary>Replays the same layouts and mole choices (behaviourSeed). Takes effect from the next layout or round.</summary>
        public bool FixedSeed { get; private set; }
        /// <summary>Test option: fixed displayed tunnel network instead of free movement. Applies from the next round.</summary>
        public bool UseTunnels { get; private set; }

        void Start()
        {
            SoundOn = PlayerPrefs.GetInt(SoundKey, 1) == 1; HapticsOn = PlayerPrefs.GetInt(HapticsKey, 1) == 1;
            FixedSeed = PlayerPrefs.GetInt(SeedKey, app && app.settings.fixedSeed ? 1 : 0) == 1;
            UseTunnels = PlayerPrefs.GetInt(TunnelKey, app && app.settings.useTunnelNetwork ? 1 : 0) == 1;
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
            var card = new Rect(40, h * .5f - 332, w - 80, 664);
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
            bool sound = Toggle("소리", SoundOn), haptics = Toggle("진동", HapticsOn), seed = Toggle("고정 시드", FixedSeed),
                tunnels = Toggle("터널망", UseTunnels);
            if (sound != SoundOn || haptics != HapticsOn || seed != FixedSeed || tunnels != UseTunnels)
            {
                SoundOn = sound; HapticsOn = haptics; FixedSeed = seed; UseTunnels = tunnels;
                PlayerPrefs.SetInt(SoundKey, SoundOn ? 1 : 0); PlayerPrefs.SetInt(HapticsKey, HapticsOn ? 1 : 0);
                PlayerPrefs.SetInt(SeedKey, FixedSeed ? 1 : 0); PlayerPrefs.SetInt(TunnelKey, UseTunnels ? 1 : 0); PlayerPrefs.Save();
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
        static readonly string[] StepNames = { "필드 스캔", "음성 등록", "몰이 시작" };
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
            checkedCells = count; app.PrepareScannedBoard();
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
        public bool ScanDone => app.arInput.BoardPlaced && app.FloorScanner.Area >= app.settings.minimumArea
            && app.arInput.Tracking && app.FloorScanner.PlayAreaReady;
        public void ResetConfirmation()
        { ScanConfirmed = false; checkedCells = -1; shownPlacement = null; shownGrid = null; shownRound = null; shownReady = false; resetScanRequested = false; voiceReview = false; }
        // Ready step "이전" shows the voice step again even though a word is already registered.
        bool voiceReview;
        /// <summary>"이전" button: ready → voice, voice → scan (the scan resumes with its observations and layout kept).</summary>
        void StepBack(int step)
        {
            if (step == 2) { voiceReview = true; return; }
            if (step != 1) return;
            if (app.Sensors.Enrolling) app.Sensors.CancelEnrollment();
            app.FloorScanner.Unfreeze(); ResetConfirmation();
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
                return !ScanDone || !ScanConfirmed ? 0 : !app.Sensors.VoiceReady || voiceReview ? 1 : 2;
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
            else if (step == 1) DrawVoiceStep(w, h);
            else DrawReadyStep(w, h);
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
            var scan = app.FloorScanner;
            float x = 46, cw = w - 92;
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
            string hint = !app.arInput.BoardPlaced ? app.arInput.Status
                : !app.arInput.Tracking ? "위치를 다시 찾고 있습니다"
                : scan.TooFast ? "휴대폰을 천천히 움직이십시오."
                : !scan.HasPlayArea && scan.CollectedArea >= app.settings.minimumArea
                    ? "놀이할 곳 가운데에 서서 ‘여기를 중심으로’를 누르십시오."
                : !scan.HasPlayArea ? "바닥을 이어서 천천히 비추십시오."
                : scan.Area < app.settings.minimumArea ? $"{(scan.PlayAreaLimited ? "원 안의 " : "")}바닥을 최소 {app.settings.minimumArea:F0}㎡ 비춰 주십시오"
                : !scan.PlayAreaReady ? scan.CoverageHint
                : !ScanDone ? app.SetupMessage ?? "굴 자리를 고르는 중입니다"
                : "시작할 수 있습니다. 결정 버튼을 누르십시오.";
            float hintHeight = Mathf.Max(30, CozyGui.Style(22).CalcHeight(new GUIContent(hint), cw));
            string guidance = app.Placement?.Guidance ?? "";
            float guidanceHeight = string.IsNullOrEmpty(guidance) ? 0 :
                CozyGui.Style(22).CalcHeight(new GUIContent(guidance), cw) + 6;
            // Shared card height; grows only when the hint or guidance needs extra lines.
            float cardHeight = Mathf.Max(PrepCardHeight, 240 + AreaBarHeight + hintHeight + guidanceHeight);
            var card = PrepCard(w, h, cardHeight);
            PrepTitle(card, "필드 스캔");
            if (TopRight(card, CozyIcon.Refresh)) resetScanRequested = true;
            float y = card.y + 80;
            CozyGui.Text(new Rect(x, y, cw, hintHeight), hint, 22, CozyGui.InkSoft, TextAnchor.UpperLeft);
            y += hintHeight + 8;
            y += DrawAreaBar(new Rect(x, y, cw, AreaBarHeight));
            if (guidanceHeight > 0)
            {
                CozyGui.Text(new Rect(x, y, cw, guidanceHeight), guidance, 22, CozyGui.InkSoft, TextAnchor.UpperLeft);
                y += guidanceHeight;
            }
            float routeNeed = app.settings.requiredRouteCoverage;
            CozyGui.Progress(new Rect(x, y, cw, 32), CozyIcon.Floor, scan.PlayCoverage / routeNeed,
                $"길 {scan.PlayCoverage * 100:F0}% / {routeNeed * 100:F0}%", CozyGui.Sun, 150, 20);
            // Re-roll the burrow layout on the same scanned field, then confirm.
            if (Secondary(ActionLeft(card), "굴 배치", CozyIcon.Dice, app.Placement?.Holes != null && !scan.Frozen && !ScanConfirmed))
                app.ShuffleLayout();
            if (Main(ActionRight(card), "결정", CozyIcon.Check, shownReady && app.arInput.Tracking)) ConfirmScan();
            if (Event.current.type == EventType.Repaint)
            { shownPlacement = app.Placement; shownGrid = app.Grid; shownRound = app.Round; shownReady = ScanDone; }
        }
        const float AreaBarHeight = 110;

        /// <summary>
        /// Floor area bar up to the real maximum (the whole-cell area of the selected circle), with ticks at
        /// the minimum and recommended areas and a burrow dot group over each hole-count step (3 dots at the
        /// minimum area, then one more per step). Filled dots are burrows actually placed, hollow green dots are
        /// allowed by the area but not placed yet, grey dots are not reached.
        /// </summary>
        float DrawAreaBar(Rect rect)
        {
            var scan = app.FloorScanner; var s = app.settings;
            // Before the circle exists show raw progress, so the first scanning seconds are not a frozen 0.0.
            bool circle = scan.HasPlayArea, limited = scan.PlayAreaLimited;
            float recommended = s.recommendedScanArea, area = circle ? scan.Area : scan.CollectedArea;
            // The bar ends at the real maximum: the circle's area, else the maximum scan area, else the recommended area.
            bool hasMax = limited || s.maximumScanArea > 0;
            float max = limited ? MaximumPlayArea() : hasMax ? s.maximumScanArea : recommended;
            int allowed = s.HoleCountForArea(area), placed = circle ? app.Placement?.ActualCount ?? 0 : 0;
            bool enough = circle && area >= recommended;
            CozyGui.Text(new Rect(rect.x, rect.y, rect.width * .5f, 28), !circle ? "모은 바닥" : limited ? "원 안 바닥" : scan.AreaLocked ? "스캔한 바닥 · 최대" : "스캔한 바닥",
                22, CozyGui.InkSoft, TextAnchor.MiddleLeft);
            CozyGui.Text(new Rect(rect.x + rect.width * .4f, rect.y, rect.width * .6f, 28),
                $"{area:F1}㎡ · 굴 {placed}개", 22, enough ? CozyGui.LeafDark : CozyGui.Ink, TextAnchor.MiddleRight, true);
            float dotY = rect.y + 36, barY = dotY + 26, d = 18, gap = 4;
            var bar = new Rect(rect.x, barY, rect.width, 16);
            float X(float value) => bar.x + bar.width * Mathf.Clamp01(value / max);
            CozyGui.Box(bar, new Color32(236, 224, 196, 255));
            if (area > 0) CozyGui.Box(new Rect(bar.x, bar.y, Mathf.Max(16, X(area) - bar.x), bar.height), CozyGui.Leaf);
            var steps = new[] { (s.minimumArea, s.smallBoardHoleCount), (s.fourHoleArea, s.mediumBoardHoleCount),
                (s.fiveHoleArea, s.largeBoardHoleCount) };
            int index = 0;
            foreach (var (at, count) in steps)
            {
                float tick = X(at);
                CozyGui.Box(new Rect(tick - 1, bar.y, 2, bar.height), CozyGui.Cream);
                int dots = count - index;
                float start = tick - (dots * d + (dots - 1) * gap) * .5f;
                for (int k = 0; k < dots; k++, index++)
                {
                    var dot = new Rect(start + k * (d + gap), dotY, d, d);
                    bool isPlaced = index < placed, isAllowed = index < allowed;
                    CozyGui.Circle(dot, isPlaced || isAllowed ? CozyGui.Leaf : CozyGui.DisabledDark);
                    if (!isPlaced) CozyGui.Circle(new Rect(dot.x + 3, dot.y + 3, d - 6, d - 6), CozyGui.Cream);
                }
            }
            float recommendedTick = X(recommended);
            CozyGui.Box(new Rect(recommendedTick - 1, bar.y, 2, bar.height), CozyGui.Cream);
            CozyGui.Text(new Rect(X(s.minimumArea) - 80, barY + 20, 160, 24), "최소 넓이", 18, CozyGui.InkSoft, TextAnchor.MiddleCenter);
            // The recommended label sits at the bar end when there is no maximum to show.
            CozyGui.Text(hasMax ? new Rect(recommendedTick - 80, barY + 20, 160, 24) : new Rect(bar.xMax - 160, barY + 20, 160, 24),
                "권장 넓이", 18, enough ? CozyGui.LeafDark : CozyGui.InkSoft, hasMax ? TextAnchor.MiddleCenter : TextAnchor.MiddleRight, enough);
            bool full = scan.AreaLocked || area >= max - .0001f;
            if (hasMax) CozyGui.Text(new Rect(bar.xMax - 160, barY + 20, 160, 24), "최대 넓이", 18,
                full ? CozyGui.LeafDark : CozyGui.InkSoft, TextAnchor.MiddleRight, full);
            return AreaBarHeight;
        }

        Vector2? maximumAreaCentre;
        float maximumArea;
        /// <summary>Largest observable area: whole cells inside the selected circle (or the nominal circle before one exists).</summary>
        float MaximumPlayArea()
        {
            var s = app.settings; var centre = app.FloorScanner.PlayAreaCentre;
            float r = s.playAreaRadius, size = s.cellSize;
            if (!centre.HasValue) return Mathf.PI * r * r;
            if (maximumAreaCentre == centre) return maximumArea;
            int count = 0;
            var c = centre.Value;
            for (int x = Mathf.FloorToInt((c.x - r) / size); x <= Mathf.CeilToInt((c.x + r) / size); x++)
            for (int z = Mathf.FloorToInt((c.y - r) / size); z <= Mathf.CeilToInt((c.y + r) / size); z++)
                if (MoleHunt.Prototype.Core.FloorGridBuilder.CellInsideCircle(new Vector2(x + .5f, z + .5f) * size, size, c, r)) count++;
            maximumAreaCentre = centre; maximumArea = count * size * size;
            return maximumArea;
        }

        public void ConfirmScan()
        {
            if (ScanConfirmed || app.FloorScanner.Frozen) return;
            if (shownReady && app.ConfirmShownBoard(shownGrid, shownPlacement, shownRound)) ScanConfirmed = true;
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

        void DrawVoiceStep(float w, float h)
        {
            var sensors = app.Sensors;
            var card = PrepCard(w, h);
            float x = card.x + CardPad, cw = card.width - CardPad * 2, content = card.y + 88;
            if (sensors.Enrolling)
            {
                PrepTitle(card, "음성을 입력받고 있습니다");
                if (TopRight(card, CozyIcon.Close)) sensors.CancelEnrollment();
                string say = sensors.RecentlyMissed ? "음성을 인식하지 못했습니다. 다시 말하십시오." : "등록할 단어를 명확하게 말하십시오.";
                CozyGui.Text(new Rect(x, content, cw, 36), say, 22, sensors.RecentlyMissed ? CozyGui.PeachDark : CozyGui.InkSoft, TextAnchor.MiddleLeft);
                // Mic bubble: green while speech is heard.
                float pulse = 96;
                var centre = new Vector2(card.center.x, (content + 44 + card.yMax - 20) * .5f);
                CozyGui.Circle(new Rect(centre.x - pulse * .5f - 12, centre.y - pulse * .5f - 12, pulse + 24, pulse + 24), new Color(1, 1, 1, .85f));
                CozyGui.Circle(new Rect(centre.x - pulse * .5f, centre.y - pulse * .5f, pulse, pulse), sensors.SpeechActive ? CozyGui.Leaf : CozyGui.Peach);
                CozyIcons.Draw(new Rect(centre.x - 30, centre.y - 30, 60, 60), CozyIcon.Mic, Color.white);
                return;
            }
            PrepTitle(card, "음성 등록");
            if (TopRight(card, CozyIcon.Back)) StepBack(1);
            CozyGui.Mole(new Rect(x + 4, content + 14, 110, 110), card);
            CozyGui.Text(new Rect(x + 140, content + 4, cw - 140, 36), "몰이에 사용할 단어를 등록합니다.", 22, CozyGui.InkSoft, TextAnchor.MiddleLeft);
            // The word heard last (or saved earlier), confirmed with 결정.
            string candidate = sensors.Candidate;
            WordPill(new Rect(x + 140, content + 56, Mathf.Min(cw - 140, 320), 48), candidate);
            if (Secondary(ActionLeft(card), "말하기", CozyIcon.Mic)) sensors.BeginEnrollment();
            if (Main(ActionRight(card), "결정", CozyIcon.Check, !string.IsNullOrEmpty(candidate)))
            { sensors.ConfirmCandidate(); voiceReview = false; }
        }

        void DrawReadyStep(float w, float h)
        {
            var sensors = app.Sensors;
            var card = PrepCard(w, h);
            float x = card.x + CardPad, cw = card.width - CardPad * 2, content = card.y + 88;
            PrepTitle(card, "준비 완료");
            if (TopRight(card, CozyIcon.Back)) StepBack(2);
            CozyGui.Mole(new Rect(x + 4, content + 14, 110, 110), card);
            CozyGui.Text(new Rect(x + 140, content + 4, cw - 140, 36), "이 단어로 두더지를 놀래킵니다.", 22, CozyGui.InkSoft, TextAnchor.MiddleLeft);
            WordPill(new Rect(x + 140, content + 56, Mathf.Min(cw - 140, 320), 48), sensors.Keyword.Keyword);
            // Re-roll the burrow layout on the confirmed field (only layouts that keep the routes scanned are taken).
            if (Secondary(ActionLeft(card), "굴 배치", CozyIcon.Dice)) app.ShuffleLayout();
            bool canStart = app.Round != null && app.Round.CanStart && (app.Desktop || app.arInput.Tracking);
            if (Main(ActionRight(card), "몰이 시작", CozyIcon.Play, canStart)) StartFromScan();
        }
        static string First(string phrase) { int comma = phrase.IndexOf(','); return comma < 0 ? phrase : phrase.Substring(0, comma); }
        static string Short(string text) => text.Length <= 8 ? text : text.Substring(0, 7) + "…";

    }
}
