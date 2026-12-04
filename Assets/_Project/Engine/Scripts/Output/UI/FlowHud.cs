using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// Opening and preparation flow: 게임 시작 → ① 둘러보기 스캔 → ② 놀래킬 말 정하기 → ③ 몰이 시작.
    /// Compact cards at the bottom so the camera view stays open. The shared round remains the owner of gameplay.
    /// </summary>
    public sealed partial class FlowHud : MonoBehaviour
    {
        public HuntSession app;

#if UNITY_EDITOR
        /// <summary>Editor preview of the phone preparation screens (0 scan, 1 voice, 2 ready).</summary>
        public int PreviewStep = -1;
#endif
        int checkedCells = -1;
        float nextCheck;
        bool resetScanRequested;

        // Player settings card (gear button), with the developer test screens as a small link at the bottom.
        string SoundKey => GameIdentity.KeyOf(app.gameIdentity, "SoundOn");
        string HapticsKey => GameIdentity.KeyOf(app.gameIdentity, "HapticsOn");
        public bool SettingsOpen { get; private set; }

        /// <summary>Stage 7: the records screen, from the opening and the result card.</summary>
        public readonly RecordsPanel RecordsPanel = new RecordsPanel();
        public bool RecordsOpen => RecordsPanel.Open;

        public void OpenRecords() => RecordsPanel.Show(app.Settlement.LastRecord?.holeCount ?? 0);

        /// <summary>The built-in settings popup, made when it is first drawn.</summary>
        SettingsCard builtInSettings;
        public bool SoundOn { get; private set; } = true;
        public bool HapticsOn { get; private set; } = true;

        void Start()
        {
            app.Preparation.ResetOccurred += ResetPresentation;
            SoundOn = PlayerPrefs.GetInt(SoundKey, 1) == 1;
            HapticsOn = PlayerPrefs.GetInt(HapticsKey, 1) == 1;
            ApplyOutputSettings();
        }

        void OnDestroy()
        {
            if (app)
                app.Preparation.ResetOccurred -= ResetPresentation;
        }

        void ApplyOutputSettings()
        {
            AudioListener.volume = SoundOn ? 1 : 0;
            if (app && app.Haptics)
                app.Haptics.Muted = !HapticsOn;
        }

        public void OpenSettings()
        {
            if (SettingsOpen || (app.Opening && app.FrontEnd == null) || app.DiagnosticsOpen)
                return;
            app.Sensors.CancelPractice();
            SettingsOpen = true;
            app.Pauses.Set(PauseReason.Settings, true);
            if (app.FrontEnd is ISettingsFrontEnd product)
                product.OnSettingsOpened();
        }

        public void CloseSettings()
        {
            if (!SettingsOpen)
                return;
            SettingsOpen = false;
            builtInSettings?.Reset();
            app.Pauses.Set(PauseReason.Settings, false);
        }

        /// <summary>The settings popup, for a screen this HUD does not draw itself (a product's battle screen).</summary>
        public void DrawSettingsPopup(float w, float h) => DrawSettings(w, h);

        void DrawSettings(float w, float h)
        {
            // A product with a settings popup of its own draws it in its own look; this card is the built-in one.
            if (app.FrontEnd is ISettingsFrontEnd product)
            {
                product.DrawSettings(w, h);
                return;
            }
            builtInSettings ??= new SettingsCard(this);
            builtInSettings.Draw(w, h);
        }

        /// <summary>Sets and remembers whether sound and vibration are on (the settings card, or a product's own settings popup).</summary>
        public void SetOutput(bool sound, bool haptics)
        {
            if (sound == SoundOn && haptics == HapticsOn)
                return;
            SoundOn = sound;
            HapticsOn = haptics;
            PlayerPrefs.SetInt(SoundKey, SoundOn ? 1 : 0);
            PlayerPrefs.SetInt(HapticsKey, HapticsOn ? 1 : 0);
            PlayerPrefs.Save();
            ApplyOutputSettings();
        }

        /// <summary>Debug-only: the recognised floor colour and material just under the crosshair.</summary>
        public static void DrawCrosshairMaterial(HuntSession app, float w, float crosshairY)
        {
            if (!app.boardView.DebugVisible || !TryCrosshairFloor(app, out var color, out var material))
                return;
            CozyGui.MaterialChip(
                new Rect(w * .5f - 170, crosshairY + 40, 340, 56),
                color,
                $"{FloorMaterials.Korean(material)} · {FloorMaterials.Rgb(color)}"
            );
        }

        /// <summary>
        /// Debug: what the floor under the crosshair was recognised as. While scanning this is the live camera
        /// probe; once a board exists it is the stored cell the screen centre points at.
        /// </summary>
        static bool TryCrosshairFloor(HuntSession app, out Color color, out FloorMaterial material)
        {
            color = Color.clear;
            material = FloorMaterial.Earth;
            if (app.Platform.ScansFloor && app.Simulation == null && app.FloorScanner.HasProbe)
            {
                color = app.FloorScanner.ProbeColor;
                material = app.FloorScanner.ProbeMaterial;
                return true;
            }
            var grid = app.Grid;
            if (grid == null)
                return false;
            var ray = app.Viewer.Camera.ViewportPointToRay(new Vector3(.5f, .5f, 0));
            if (!new Plane(Vector3.up, app.boardRoot.position).Raycast(ray, out float distance))
                return false;
            var point = app.Frame.GroundPoint(ray.GetPoint(distance));
            int index = grid.Index(point);
            if (index < 0 || !grid[index].Observed)
                return false;
            color = grid[index].Color;
            material = grid.MaterialAt(point);
            return true;
        }

        // Three steps again (device test 2026-10-31: the merged "게임 준비" card was too much at once): scan → word → start.
        string[] StepNames => T.flow.steps;
        public string GameTitle => string.Format(T.home.title, app.ActiveHuntMonster.displayName);

        /// <summary>How to play, one line per numbered step on the opening screen.</summary>
        string[] HowToPlay => T.home.howToPlay;

        void Update()
        {
            if (
                !app
                || app.BossActive
                || app.Opening
                || !app.Platform.ScansFloor
                || app.DiagnosticsOpen
                || app.FloorScanner.Frozen
                || !app.arInput.Tracking
            )
                return;
            int count = app.FloorScanner.ObservationRevision;
            if (app.FloorScanner.ObservedCount == 0)
            {
                checkedCells = -1;
                app.Preparation.InvalidateScan();
                return;
            }
            if (count == checkedCells || Time.unscaledTime < nextCheck)
                return;
            nextCheck = Time.unscaledTime + 1;
            checkedCells = count;
            app.RequestSnapshot(); // applied by the bootstrap's own preparation step, once per frame
        }

        /// <summary>Opening button: the player's current spot becomes the board centre.</summary>
        /// <summary>The running product's screen text.</summary>
        UiText T => app.Text;

        public void StartGame()
        {
            if (!app.Opening)
                return;
            app.BeginScanning();
            if (app.Platform.ScansFloor)
                app.arInput.PlaceAtStart();
        }

        public bool StartFromScan()
        {
            if (app.Opening || app.DiagnosticsOpen || !app.Viewer.Tracking)
                return false;
            app.Sensors.CancelPractice();
            if (app.Platform.ScansFloor)
                app.PrepareScannedBoard();
            return app.StartRound();
        }

        /// <summary>The player pressed 결정 on the scan card; the scan never advances by itself.</summary>
        public bool ScanConfirmed => app.Preparation.ScanConfirmed;

        /// <summary>A prepared field exists and its routes are scanned enough: 스캔 완료 may be pressed (decision 2).</summary>
        public bool ScanDone => app.Preparation.ScanDone;

        /// <summary>Preparation card: the microphone listens so the registered word can be tested before the round.</summary>
        public bool VoiceTesting => app && app.Sensors && app.Sensors.Practicing;
        int lastPreparedCount;
        float unlockAt = -100;
        int unlockedCount;

        void ResetPresentation()
        {
            shownHint = pendingHint = null;
            checkedCells = -1;
            resetScanRequested = false;
        }

        // Ready step "이전" shows the voice step again even though a word is already registered.
        /// <summary>"이전" button: ready → voice, voice → scan (the scan resumes with its observations and layout kept).</summary>
        /// <summary>"스캔 더 하기": back to the scan with observations and the prepared field kept; it is revalidated on the next snapshot.</summary>
        // Whether the start card has put the prepared field on the floor (it goes away again on "이전").
        public bool FieldShown => app.Preparation.FieldShown;

        void StepBack(int step)
        {
            app.Preparation.StepBack(step);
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
                if (PreviewStep >= 0)
                    return PreviewStep;
#endif
                // A word saved from an earlier session skips the voice step; "이전" on the start card shows it again.
                return app.Preparation.Step;
            }
        }

        void OnGUI()
        {
            if (!app || app.BossActive)
                return;
            GUI.depth = -100;
            CozyGui.Begin();
            float w = CozyGui.Width,
                h = CozyGui.Height;
            if (MonsterPortrait.Instance && (app.Opening || Previewing || app.Platform.ScansFloor && app.Simulation == null))
            {
                MonsterPortrait.Instance.Calm = !app.Opening;
                MonsterPortrait.Instance.Still = false;
                MonsterPortrait.Instance.Moving = false;
                MonsterPortrait.Instance.Startled = false;
            }
            // Records and settings are popups: on the product's home screen they open over it (drawn inert), not
            // over the bare camera view.
            if (RecordsOpen || SettingsOpen)
            {
                if (app.Opening && app.FrontEnd != null)
                {
                    CozyGui.Inert = true;
                    try
                    {
                        app.FrontEnd.DrawHome(w, h);
                    }
                    finally
                    {
                        CozyGui.Inert = false;
                    }
                }
                if (RecordsOpen)
                    RecordsPanel.Draw(app, w, h);
                else
                    DrawSettings(w, h);
                CozyGui.End();
                return;
            }
            if (app.Opening)
            {
                if (app.FrontEnd != null)
                    app.FrontEnd.DrawHome(w, h);
                else
                    DrawOpening(w, h);
                CozyGui.End();
                return;
            }
            if (app.DiagnosticsOpen)
            {
                if (CozyGui.IconButton(new Rect(w - 88, CozyGui.SafeTop, 64, 64), CozyIcon.Back, CozyGui.Sky))
                    app.SetDiagnostics(false);
                CozyGui.End();
                return;
            }
            if (app.Platform.ScansFloor && app.Simulation == null || Previewing)
                DrawPreparation(w, h);
            CozyGui.End();
        }

        float quitArmedUntil = -10;

        /// <summary>The credits the settings card shows: the running product's own, from its text asset.</summary>
        public string CreditsText => T.credits;

        void DrawOpening(float w, float h)
        {
            CozyGui.Box(new Rect(-20, -20, w + 40, h + 40), CozyGui.Cream);
            CozyGui.Title(
                new Rect(30, h * .06f, w - 60, 80),
                GameTitle,
                40,
                CozyGui.Ink,
                TextAnchor.MiddleCenter,
                true
            );
            // Numbered how-to-play: small leaf-green number dots with one short line each.
            float y = h * .06f + 100;
            for (int i = 0; i < HowToPlay.Length; i++)
            {
                const float diameter = 56;
                float textWidth = w - 56 - 56 - diameter - CozyGui.Padding;
                float textHeight = CozyGui.TextHeight(HowToPlay[i], textWidth, CozyGui.BodySize);
                float rowHeight = Mathf.Max(diameter, textHeight);
                var badge = new Rect(56, y + (rowHeight - diameter) * .5f, diameter, diameter);
                CozyGui.Circle(badge, CozyGui.Leaf);
                CozyGui.Numbers(badge, (i + 1).ToString(), CozyGui.TitleSize, Color.white, TextAnchor.MiddleCenter);
                CozyGui.Text(
                    new Rect(badge.xMax + CozyGui.Padding, y, textWidth, rowHeight),
                    HowToPlay[i],
                    CozyGui.BodySize,
                    CozyGui.Ink,
                    TextAnchor.MiddleLeft
                );
                y += rowHeight + CozyGui.Padding;
            }
            string extra = T.home.extra;
            float extraHeight = CozyGui.TextHeight(extra, w - 80, CozyGui.HintSize);
            CozyGui.Text(
                new Rect(40, y + 6, w - 80, extraHeight),
                extra,
                CozyGui.HintSize,
                CozyGui.InkSoft,
                TextAnchor.MiddleCenter
            );
            string safety = T.home.safety;
            float safetyHeight = CozyGui.TextHeight(safety, w - 60, CozyGui.HintSize);
            var footer = new Rect(30, h - CozyGui.SafeBottom - safetyHeight, w - 60, safetyHeight);
            CozyGui.Text(footer, safety, CozyGui.HintSize, CozyGui.InkSoft, TextAnchor.MiddleCenter);
            // The model/sound credits moved to the settings card (device test 2026-10-31: they crowded the opening).
            float textEnd = y + 6 + extraHeight;
            // Buttons from the bottom up; the mole takes whatever room is left between the text and the buttons.
            var records = new Rect(100, footer.y - 16 - CozyGui.TouchSmall, w - 200, CozyGui.TouchSmall);
            var start = new Rect(100, records.y - 12 - CozyGui.Action, w - 200, CozyGui.Action);
            float moleSize = Mathf.Clamp(start.y - textEnd - 24, 110, 190);
            CozyGui.Mole(
                new Rect(w * .5f - moleSize * .5f, textEnd + (start.y - textEnd - moleSize) * .5f, moleSize, moleSize)
            );
            var normalStart = new Rect(start.x, start.y, (start.width - 8) * .5f, start.height);
            var bossStart = new Rect(normalStart.xMax + 8, start.y, normalStart.width, start.height);
            if (
                CozyGui.Primary(normalStart, T.home.start, true, CozyIcon.Play)
                || app.Platform.HasPointer && Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return
            )
                StartGame();
            if (CozyGui.Secondary(bossStart, T.home.boss))
                app.Boss.Begin();
            if (CozyGui.Secondary(records, T.common.records, true, CozyIcon.Clock))
                OpenRecords();
            // Quiet power button in the top-left corner: leaves the app (Android) on a second tap within two seconds.
            bool quitArmed = Time.unscaledTime < quitArmedUntil;
            if (
                CozyGui.IconButton(
                    new Rect(20, CozyGui.SafeTop + 16, CozyGui.Touch, CozyGui.Touch),
                    CozyIcon.Power,
                    quitArmed ? CozyGui.AlertRed : CozyGui.Sky
                )
            )
            {
                if (quitArmed)
                    Application.Quit();
                else
                    quitArmedUntil = Time.unscaledTime + 2;
            }
            if (quitArmed)
                CozyGui.Text(
                    new Rect(20 + CozyGui.Touch + 12, CozyGui.SafeTop + 16, w - 200, CozyGui.Touch),
                    T.home.exitAgain,
                    CozyGui.HintSize,
                    CozyGui.PeachDark,
                    TextAnchor.MiddleLeft
                );
        }

        /// <summary>
        /// Right-hand tool column shared by preparation and play: settings and, where the product offers it, the
        /// debug toggle.
        /// </summary>
        public static void DrawToolColumn(HuntSession app, float w, float top, System.Action openSettings)
        {
            const float size = 44,
                gap = 8,
                inset = 8;
            bool debug = app.boardView.DebugVisible;
            var gear = new Rect(w - CozyGui.Margin - inset - size, top + inset, size, size);
            var bug = new Rect(gear.x, top + inset + size + gap, size, size);
            if (CozyGui.Skin != null)
            {
                // A skinned product shows these as plain outlined icons, like the gear on its home screen: dark with a
                // light outline on a card or the camera view, light with a dark outline on the dark header bar.
                Color icon = CozyGui.OnDark ? CozyGui.Cream : CozyGui.Ink,
                    outline = CozyGui.OnDark ? CozyGui.Ink : CozyGui.Cream;
                Color lit = CozyGui.OnDark ? CozyGui.Leaf : CozyGui.LeafDark;
                if (CozyGui.BareIconButton(gear, CozyIcon.Gear, true, 4, icon, outline))
                    openSettings();
                if (
                    app.Rules.DebugToggleOffered
                    && CozyGui.BareIconButton(bug, CozyIcon.Bug, true, 4, debug ? lit : icon, outline)
                )
                    app.boardView.ToggleDebug();
                return;
            }
            if (CozyGui.IconButton(gear, CozyIcon.Gear, CozyGui.ToolFace, hitPadding: 4))
                openSettings();
            if (
                app.Rules.DebugToggleOffered
                && CozyGui.IconButton(bug, CozyIcon.Bug, debug ? CozyGui.Leaf : CozyGui.ToolFace, hitPadding: 4)
            )
                app.boardView.ToggleDebug();
        }
    }
}
