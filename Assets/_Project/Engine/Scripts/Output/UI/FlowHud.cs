using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// Opening and preparation flow: 게임 시작 → ① 둘러보기 스캔 → ② 놀래킬 말 정하기 → ③ 몰이 시작.
    /// Compact cards at the bottom so the camera view stays open. The shared round remains the owner of gameplay.
    /// </summary>
    public sealed class FlowHud : MonoBehaviour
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
        string SoundKey => app.PreferenceKey("SoundOn");
        string HapticsKey => app.PreferenceKey("HapticsOn");
        public bool SettingsOpen { get; private set; }

        /// <summary>Stage 7: the records screen, from the opening and the result card.</summary>
        public readonly RecordsPanel RecordsPanel = new RecordsPanel();
        public bool RecordsOpen => RecordsPanel.Open;

        public void OpenRecords() => RecordsPanel.Show(app.LastRecord?.holeCount ?? 0);

        // Settings card: which discarding action is waiting for its confirmation ("retry" / "home"), if any.
        string settingsConfirm;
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
            settingsConfirm = null;
            app.Pauses.Set(PauseReason.Settings, false);
        }

        Vector2 creditsScroll;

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
            CozyGui.Scrim(w, h, new Color(CozyGui.Ink.r, CozyGui.Ink.g, CozyGui.Ink.b, .45f));
            float cardHeight = Mathf.Min(640, h - CozyGui.SafeTop - CozyGui.SafeBottom);
            var card = new Rect(CozyGui.Margin, (h - cardHeight) * .5f, w - CozyGui.Margin * 2, cardHeight);
            if (HuntHud.DismissOutside(card, Event.current))
            {
                if (settingsConfirm != null)
                    settingsConfirm = null;
                else
                    CloseSettings();
                return;
            }
            CozyGui.BlockWorldInput(new Rect(0, 0, w, h));
            CozyGui.Card(card, radius: CozyGui.ModalRadius);
            float x = card.x + CardPad,
                cw = card.width - CardPad * 2;
            CozyGui.IconTitle(new Rect(x, card.y + CardPad, cw - 48, 40), "설정", CozyIcon.Gear);
            if (CozyGui.IconButton(CozyGui.CloseRect(card), CozyIcon.Close, CozyGui.Sky, CozyGui.SkyDark))
                CloseSettings();
            float y = card.y + CardPad + 40 + CozyGui.Gap;
            bool Toggle(string label, bool on, CozyIcon icon)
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
                    on ? "켜짐" : "꺼짐",
                    on ? CozyGui.Leaf : CozyGui.Sky,
                    on ? CozyGui.LeafDark : CozyGui.SkyDark,
                    true,
                    24
                );
                y += CozyGui.Touch + CozyGui.Gap;
                return clicked ? !on : on;
            }
            bool sound = Toggle("소리", SoundOn, CozyIcon.Sound),
                haptics = Toggle("진동", HapticsOn, CozyIcon.Vibration);
            SetOutput(sound, haptics);
            // Model and sound credits (the CC BY models need the line; the rest are CC0), out of the opening screen.
            float half = (cw - CozyGui.Gap) * .5f;
            float buttons = card.yMax - CardPad - CozyGui.TouchSmall - CozyGui.Gap - CozyGui.Action;
            bool battle = app.BossActive,
                productHome = app.Opening && app.FrontEnd != null && !battle;
            float creditsWidth = cw - 20;
            float creditsHeight = CozyGui.TextHeight(CreditsText, creditsWidth, CozyGui.SmallSize);
            CozyGui.Title(new Rect(x, y, cw, 24), "모델과 소리 출처", CozyGui.BodySize, CozyGui.Ink);
            var creditView = new Rect(
                x,
                y + 24 + CozyGui.Gap,
                cw,
                Mathf.Max(24, productHome ? card.yMax - CardPad - (y + 24 + CozyGui.Gap) : buttons - 64 - y - 32)
            );
            creditsScroll = GUI.BeginScrollView(creditView, creditsScroll, new Rect(0, 0, creditsWidth, creditsHeight));
            CozyGui.Text(new Rect(0, 0, creditsWidth, creditsHeight), CreditsText, CozyGui.SmallSize, CozyGui.InkSoft);
            GUI.EndScrollView();
            bool inRound = app.Desktop || app.Round != null && app.Round.Phase != RoundPhase.Ready;
            if (battle)
            {
                // In a battle the one thing to do here is to give it up (a finished one is left from its result card).
                if (app.Boss.Battle == null || app.Boss.Battle.Finished)
                    return;
                if (settingsConfirm != null)
                {
                    CozyGui.Text(
                        new Rect(x, buttons - 48, cw, 40),
                        "전투를 포기하고 나갈까요? 보상은 받지 못해요.",
                        CozyGui.HintSize,
                        CozyGui.PeachDark,
                        TextAnchor.MiddleLeft
                    );
                    if (CozyGui.Secondary(new Rect(x, buttons, half, CozyGui.Action), "취소", true, CozyIcon.Back))
                        settingsConfirm = null;
                    if (
                        CozyGui.Button(
                            new Rect(x + half + CozyGui.Gap, buttons, half, CozyGui.Action),
                            "포기하기",
                            CozyGui.AlertRed,
                            new Color32(170, 45, 40, 255),
                            true,
                            24,
                            CozyIcon.Check
                        )
                    )
                    {
                        CloseSettings();
                        app.Boss.Exit(!app.Boss.Captured);
                    }
                }
                else if (
                    CozyGui.Button(
                        new Rect(x, buttons, cw, CozyGui.Action),
                        "포기하기",
                        CozyGui.AlertRed,
                        new Color32(170, 45, 40, 255),
                        true,
                        24,
                        CozyIcon.Back
                    )
                )
                    settingsConfirm = "giveup";
                return;
            }
            // A product's home has nothing to leave from this card.
            if (productHome)
                return;
            if (app.Opening)
            {
                if (CozyGui.Secondary(new Rect(x, buttons, cw, CozyGui.Action), "내 기록", true, CozyIcon.Clock))
                {
                    CloseSettings();
                    OpenRecords();
                }
            }
            else if (settingsConfirm != null)
            {
                string question =
                    settingsConfirm == "retry"
                        ? (
                            inRound
                                ? "지금 판을 버리고 같은 배치로 다시 시작할까요?"
                                : "스캔한 바닥을 버리고 처음부터 다시 스캔할까요?"
                        )
                        : "진행 중인 내용을 버리고 첫 화면으로 갈까요?";
                CozyGui.Text(
                    new Rect(x, buttons - 48, cw, 40),
                    question,
                    CozyGui.HintSize,
                    CozyGui.PeachDark,
                    TextAnchor.MiddleLeft
                );
                if (CozyGui.Secondary(new Rect(x, buttons, half, CozyGui.Action), "취소", true, CozyIcon.Back))
                    settingsConfirm = null;
                if (
                    CozyGui.Button(
                        new Rect(x + half + CozyGui.Gap, buttons, half, CozyGui.Action),
                        settingsConfirm == "retry" ? "재시도" : "처음으로",
                        CozyGui.AlertRed,
                        new Color32(170, 45, 40, 255),
                        true,
                        24,
                        CozyIcon.Check
                    )
                )
                {
                    bool retry = settingsConfirm == "retry";
                    CloseSettings();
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
                        "재시도",
                        CozyGui.Sky,
                        CozyGui.SkyDark,
                        true,
                        24,
                        CozyIcon.Refresh
                    )
                )
                    settingsConfirm = "retry";
                if (
                    CozyGui.Button(
                        new Rect(x + half + CozyGui.Gap, buttons, half, CozyGui.Action),
                        "처음으로",
                        CozyGui.AlertRed,
                        new Color32(170, 45, 40, 255),
                        true,
                        24,
                        CozyIcon.Back
                    )
                )
                    settingsConfirm = "home";
            }
            // Developer test screens, kept out of the way at the bottom of the card.
            if (
                !app.Opening
                && CozyGui.Button(
                    new Rect(x, card.yMax - CardPad - CozyGui.TouchSmall, cw, CozyGui.TouchSmall),
                    "개발자 시험 화면",
                    CozyGui.Cream,
                    CozyGui.CreamEdge,
                    true,
                    18
                )
            )
            {
                CloseSettings();
                app.SetDiagnostics(true);
            }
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
            if (!app.boardView.DebugVisible || !app.TryCrosshairFloor(out var color, out var material))
                return;
            CozyGui.MaterialChip(
                new Rect(w * .5f - 170, crosshairY + 40, 340, 56),
                color,
                $"{FloorMaterials.Korean(material)} · {FloorMaterials.Rgb(color)}"
            );
        }

        // Three steps again (device test 2026-10-31: the merged "게임 준비" card was too much at once): scan → word → start.
        static readonly string[] StepNames = { "필드 스캔", "음성 등록", "몰이 시작" };
        public string GameTitle => app.ActiveHuntMonster.displayName + " 몰이";

        /// <summary>How to play, one line per numbered step on the opening screen.</summary>
        public static readonly string[] HowToPlay =
        {
            "바닥을 스캔하고 놀래킬 말을 등록해요.",
            "소리가 들리는 방향으로 몰이 대상을 찾아요.",
            "목소리와 주변 물건으로 몰이 대상을 덫 굴로 몰아요.",
            "다른 굴로 나오면 가까이 가서 손전등을 비춰요.",
        };

        void Update()
        {
            if (
                !app
                || app.BossActive
                || app.Opening
                || app.Desktop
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
        /// <summary>Product wording: a front end may rename shared prompts (the text itself is the key).</summary>
        string W(string text) => app.Wording?.Invoke(text) ?? text;

        public void StartGame()
        {
            if (!app.Opening)
                return;
            app.BeginScanning();
            if (!app.Desktop)
                app.arInput.PlaceAtStart();
        }

        public bool StartFromScan()
        {
            if (app.Opening || app.DiagnosticsOpen || (!app.Desktop && !app.arInput.Tracking))
                return false;
            app.Sensors.CancelPractice();
            if (!app.Desktop)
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
            if (MonsterPortrait.Instance && (app.Opening || Previewing || !app.Desktop && app.Simulation == null))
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
                if (
                    CozyGui.IconButton(
                        new Rect(w - 88, CozyGui.SafeTop, 64, 64),
                        CozyIcon.Back,
                        CozyGui.Sky,
                        CozyGui.SkyDark
                    )
                )
                    app.SetDiagnostics(false);
                CozyGui.End();
                return;
            }
            if (!app.Desktop && app.Simulation == null || Previewing)
                DrawPreparation(w, h);
            CozyGui.End();
        }

        float quitArmedUntil = -10;

        /// <summary>Shared credits plus the running product's own (assets only that product ships).</summary>
        /// <summary>The credits the settings card shows: the product's own when it gives them, else the shared lines.</summary>
        public string CreditsText =>
            !string.IsNullOrEmpty(app.ProductCredits) ? app.ProductCredits
            : string.IsNullOrEmpty(app.ExtraCredits) ? ModelCredits
            : ModelCredits + "\n" + app.ExtraCredits;
        /// <summary>What Google asks an ARCore app to tell its users, somewhere easy to reach.</summary>
        public const string ArCoreNotice =
            "이 앱은 Google Play Services for AR(ARCore)에서 실행됩니다. ARCore는 Google이 제공하며 Google 개인정보처리방침(policies.google.com/privacy)이 적용됩니다.";

        /// <summary>The fonts every product ships (they are in the shared Resources folder).</summary>
        public const string FontCredits =
            "넥슨 메이플스토리체 (넥슨 글꼴 라이선스), Noto Sans CJK KR (Google, SIL OFL 1.1)";

        /// <summary>What every product ships besides fonts: the field's models and sounds, and the libraries.</summary>
        public const string SharedCredits =
            "오브젝트 모델: Kenney - Nature Kit, Food Kit (CC0), Quaternius - Bucket, BlenderVoyage - Fruit Crate (CC0), Poly by Google - Scarecrow, Pine Cone, Acorn, Daisuke Takeoka - Beehive, Sean Morris - Snowman, madtrollstudio - Frog (CC BY 3.0, 형식 변환, 애니메이션 제거), SunnyBuns - Bell (CC BY 4.0, 기본 색 텍스처만 사용)\n"
            + "두더지 모델: gabrielmendesm, hugoolisanti - Whack-A-Mole Animations (CC BY 4.0, 색 변경)\n"
            + "굴 모델: ajay123499210 - Dirt_ Hole (CC BY 4.0, 조각으로 분리, 형식 변환)\n"
            + "덫 모델: Nerreya - Low poly asset of ancient survival (CC BY 4.0, 덫 하나만 사용)\n"
            + "CC BY 모델은 Sketchfab과 poly.pizza에 공개된 작품입니다\n"
            + "소리: rubberduck, TinyWorlds, IgnasD, qubodup, EZduzziteh, Kenney (CC0), IMadeIt - Single Bee Sound (CC BY 3.0, 편집), Universfield - New Notification 010 (Pixabay)\n"
            + "라이브러리: Steam Audio (Valve, Apache 2.0), MediaPipe (Google, Apache 2.0), MediaPipeUnityPlugin (homuler, MIT), 손 영역 분리 방식 (itap-robotica-medica, MIT)\n"
            + "음성 인식: Android 기기 내 한국어 음성 인식\n음성은 서버로 전송하거나 파일로 저장하지 않습니다";
        public const string ModelCredits = ArCoreNotice + "\n글꼴: " + FontCredits + "\n" + SharedCredits;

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
            const string extra =
                "센서로 위치를 감지하고, 장애물로 길을 바꿀 수 있어요.\n퀘스트를 달성하면 추가 점수를 받아요.";
            float extraHeight = CozyGui.TextHeight(extra, w - 80, CozyGui.HintSize);
            CozyGui.Text(
                new Rect(40, y + 6, w - 80, extraHeight),
                extra,
                CozyGui.HintSize,
                CozyGui.InkSoft,
                TextAnchor.MiddleCenter
            );
            const string safety = "이어폰을 끼면 더 잘 들려요\n발밑을 조심해 주세요";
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
                CozyGui.Primary(normalStart, "게임 시작", true, CozyIcon.Play)
                || app.Desktop && Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return
            )
                StartGame();
            if (CozyGui.Secondary(bossStart, "보스전"))
                app.Boss.Begin();
            if (CozyGui.Secondary(records, "내 기록", true, CozyIcon.Clock))
                OpenRecords();
            // Quiet power button in the top-left corner: leaves the app (Android) on a second tap within two seconds.
            bool quitArmed = Time.unscaledTime < quitArmedUntil;
            if (
                CozyGui.IconButton(
                    new Rect(20, CozyGui.SafeTop + 16, CozyGui.Touch, CozyGui.Touch),
                    CozyIcon.Power,
                    quitArmed ? CozyGui.AlertRed : CozyGui.Sky,
                    quitArmed ? new Color32(170, 45, 40, 255) : CozyGui.SkyDark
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
                    "한 번 더 누르면 종료해요",
                    CozyGui.HintSize,
                    CozyGui.PeachDark,
                    TextAnchor.MiddleLeft
                );
        }

        void DrawPreparation(float w, float h)
        {
            int step = Step;
            // Same frame as the play status bar: the card spans exactly the settings and debug buttons on the right.
            var header = CozyGui.HeaderRect(w, CozyGui.SafeTop);
            // The steps stand on the header card; a skinned product makes that its dark bar.
            CozyGui.OnDark = CozyGui.DarkCard(CozyGui.HeaderFrameRect(w, CozyGui.SafeTop));
            try
            {
                CozyGui.Steps(new Rect(header.x + 12, header.center.y - 28, header.width - 24, 56), StepNames, step);
                DrawToolColumn(app, w, CozyGui.SafeTop, OpenSettings);
            }
            finally
            {
                CozyGui.OnDark = false;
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
            string note = step == 0 ? null : app.FieldNote?.Invoke();
            if (!string.IsNullOrEmpty(note))
            {
                float width = w - CozyGui.Margin * 2,
                    height = Mathf.Max(56, CozyGui.TextHeight(note, width - 40, CozyGui.BodySize) + 20);
                HuntHud.Note(new Rect(CozyGui.Margin, fieldNoteTop, width, height), note, CozyGui.Leaf);
            }
            // The crosshair only matters while scanning the floor.
            if (app.boardView.DebugVisible)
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
                : CozyGui.IconButton(
                    CozyGui.CloseRect(card),
                    icon,
                    CozyGui.Sky,
                    CozyGui.SkyDark,
                    enabled,
                    hitPadding: 4
                );

        static Rect ActionLeft(Rect card) =>
            new Rect(card.x + CardPad, card.yMax - CardPad - ActionHeight, ActionLeftWidth, ActionHeight);

        static Rect ActionRight(Rect card)
        {
            float x = card.x + CardPad + ActionLeftWidth + CozyGui.Gap;
            return new Rect(x, card.yMax - CardPad - ActionHeight, card.xMax - CardPad - x, ActionHeight);
        }

        static bool Secondary(Rect r, string label, CozyIcon icon, bool enabled = true) =>
            CozyGui.Button(r, label, CozyGui.Sky, CozyGui.SkyDark, enabled, 24, icon);

        static bool Main(Rect r, string label, CozyIcon icon, bool enabled = true) =>
            CozyGui.Button(r, label, CozyGui.Leaf, CozyGui.LeafDark, enabled, 24, icon);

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
                    app.DebugToggleOffered
                    && CozyGui.BareIconButton(bug, CozyIcon.Bug, true, 4, debug ? lit : icon, outline)
                )
                    app.ToggleDebug();
                return;
            }
            if (CozyGui.IconButton(gear, CozyIcon.Gear, CozyGui.ToolFace, CozyGui.ToolShade, hitPadding: 4))
                openSettings();
            if (
                app.DebugToggleOffered
                && CozyGui.IconButton(
                    bug,
                    CozyIcon.Bug,
                    debug ? CozyGui.Leaf : CozyGui.ToolFace,
                    debug ? CozyGui.LeafDark : CozyGui.ToolShade,
                    hitPadding: 4
                )
            )
                app.ToggleDebug();
        }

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
                    "스캔한 바닥을 모두 지우고\n처음부터 다시 스캔할까요?",
                    CozyGui.TitleSize,
                    CozyGui.Ink,
                    TextAnchor.MiddleLeft
                );
                float half = (cw - 32) * .5f;
                if (CozyGui.Secondary(new Rect(x, confirm.y + 140, half, 84), "취소"))
                    resetScanRequested = false;
                if (CozyGui.Primary(new Rect(x + half + 32, confirm.y + 140, half, 84), "지우고 다시 스캔"))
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
                !app.arInput.BoardPlaced ? app.arInput.Status
                : !app.arInput.Tracking ? "방금 비추던 바닥을 천천히 다시 비춰 주세요"
                : scan.DarkWarning != null ? "조명을 켜고 바닥을 비춰 주세요"
                : scan.TooFast ? "휴대폰을 천천히 움직여 주세요."
                : prepared > 0 && !scan.PlayAreaReady ? scan.CoverageHint
                : ScanReadiness.Hint(
                    scan.Area,
                    app.settings.minimumArea,
                    prepared,
                    target,
                    preparer.Searching,
                    preparer.LastFailure,
                    target >= HoleCountRule.FirstCount && prepared == 0 && !preparer.Searching
                        ? scan.CoverageHint
                        : null
                );
            hint = StableHint(hint?.Replace(" · ", "\n"), !app.arInput.Tracking);
            float hintHeight = Mathf.Max(24, CozyGui.TextHeight(hint, cw, CozyGui.BodySize));
            float cardHeight = Mathf.Max(
                PrepCardHeight,
                56 + hintHeight + CozyGui.Gap + AreaBarHeight + CozyGui.Gap + ActionHeight + CardPad
            );
            var card = PrepCard(w, h, cardHeight);
            PrepTitle(card, "필드 스캔", CozyIcon.Floor);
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
            if (Main(action, "스캔 완료", CozyIcon.Check, app.Preparation.ShownReady && app.arInput.Tracking))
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
            string right = prepared > 0 ? $"{area:F1}㎡\n굴 {prepared}개" : $"{area:F1}㎡";
            if (preparer.Searching)
                right += "\n확인 중";
            CozyGui.Text(
                new Rect(rect.x, rect.y, rect.width * .4f, 76),
                scan.AreaLocked ? "스캔한 바닥\n최대" : "스캔한 바닥",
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
            CozyGui.Box(bar, new Color32(236, 224, 196, 255));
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
            bool pressed = interactive && CozyGui.Button(pill, "", CozyGui.Leaf, CozyGui.LeafDark);
            bool has = !string.IsNullOrEmpty(word);
            CozyGui.Box(
                pill,
                heard ? CozyGui.Leaf
                    : has ? new Color32(226, 243, 214, 255)
                    : new Color32(240, 232, 214, 255)
            );
            Color ink =
                heard ? Color.white
                : has ? CozyGui.LeafDark
                : CozyGui.InkSoft;
            float s = pill.height * .5f;
            CozyIcons.Draw(new Rect(pill.x + 12, pill.center.y - s * .5f, s, s), CozyIcon.Mic, ink);
            CozyGui.Text(
                new Rect(pill.x + 12 + s + 10, pill.y, pill.width - s - 30, pill.height),
                heard ? "들렸어요!"
                    : listening ? W("말해 보세요")
                    : has ? $"‘{Short(First(word))}’"
                    : "미등록",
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
                PrepTitle(card, W("음성을 입력받고 있어요"), CozyIcon.Mic);
                if (TopRight(card, CozyIcon.Close))
                    sensors.CancelEnrollment();
                bool missed = !sensors.SpeechActive && sensors.RecentlyMissed;
                string say =
                    sensors.SpeechActive ? "말소리를 듣고 있어요"
                    : missed ? W("알아듣지 못했어요. 등록할 말을 다시 말해 주세요.")
                    : W("놀래킬 말을 한 번 말해 주세요.");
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
                    new Color(1, 1, 1, .85f)
                );
                Color micFace = CozyGui.Skin?.MicrophoneFace(sensors.SpeechActive)
                    ?? (sensors.SpeechActive ? CozyGui.Leaf : CozyGui.Sun);
                CozyGui.Circle(new Rect(centre.x - pulse * .5f, centre.y - pulse * .5f, pulse, pulse), micFace);
                CozyIcons.Draw(new Rect(centre.x - 26, centre.y - 26, 52, 52), CozyIcon.Mic, CozyGui.Ink);
                return;
            }
            PrepTitle(card, "음성 등록", CozyIcon.Mic);
            if (TopRight(card, CozyIcon.Back))
                StepBack(1);
            CozyGui.Text(
                new Rect(x, content, cw, 26),
                W("몰이에 사용할 말을 등록해요."),
                CozyGui.BodySize,
                CozyGui.InkSoft,
                TextAnchor.MiddleLeft
            );
            // The word heard last (or saved earlier), confirmed with 결정.
            string candidate = sensors.Candidate;
            WordPill(new Rect(x, content + 32, cw, 44), candidate);
            if (Secondary(ActionLeft(card), "말하기", CozyIcon.Mic))
            {
                app.Sensors.CancelPractice();
                sensors.BeginEnrollment();
            }
            if (Main(ActionRight(card), "결정", CozyIcon.Check, !string.IsNullOrEmpty(candidate)))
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
                !app.Desktop && !app.arInput.Tracking ? "방금 비추던 바닥을 천천히 다시 비춰 주세요"
                : preparer.Searching ? "배치를 확인하는 중이에요"
                : null;
            string help = blocked
                ?? (sensors.PracticeSucceeded ? W("단어 칸을 누르면 다시 시험해요") : sensors.PracticeMessage)
                ?? W("단어 칸을 누르면 5초 동안 시험해요");
            bool pointsAvailable = app.CanStartHunt?.Invoke(app.Round) ?? true;
            if (!pointsAvailable)
            {
                blocked = app.HuntRetryHint?.Invoke() ?? "지금은 시작할 수 없어요";
                help = blocked;
            }
            float helpHeight = Mathf.Max(
                24,
                CozyGui.TextHeight(help, w - CozyGui.Margin * 2 - CardPad * 2, CozyGui.HintSize)
            );
            var card = PrepCard(w, h, sensors.VoiceGuidance != null ? 280 : 256 + Mathf.Max(0, helpHeight - 24));
            var header = CozyGui.HeaderRect(w, CozyGui.SafeTop);
            fieldNoteTop = app.hud.DrawQuestToggle(app, header.yMax + CozyGui.Gap, w - CozyGui.Margin * 2, h, true);
            float x = card.x + CardPad,
                cw = card.width - CardPad * 2,
                content = card.y + 56;
            if (DrawVoiceProblem(card, sensors))
                return;
            PrepTitle(card, "몰이 시작", CozyIcon.Play);
            if (TopRight(card, CozyIcon.Back))
                StepBack(2);
            int biomes = app.BiomesEnabled && field?.Biomes != null ? field.Biomes.Patches.Count : 0;
            string layout =
                field == null
                    ? "배치 없음"
                    : $"굴 {field.HoleCount}개"
                        + (biomes > 0 ? $"\n바이옴 {biomes}곳" : "")
                        + (
                            preparer.Searching ? "\n다시 배치 중"
                            : preparer.LastFailure == FieldPreparer.SameLayout ? "\n같은 배치 유지"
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
            if (Secondary(ActionLeft(card), "다시 배치", CozyIcon.Dice, field != null && !preparer.Searching))
                app.ShuffleLayout();
            // Not while a reshuffle is still searching: a round started then would get the new layout on its retry, not this one.
            bool canStart =
                pointsAvailable
                && app.Round != null
                && app.Round.CanStart
                && (app.Desktop || app.arInput.Tracking)
                && app.InputReady
                && !preparer.Searching;
            if (Main(ActionRight(card), "몰이 시작", CozyIcon.Play, canStart))
            {
                app.Sensors.CancelPractice();
                StartFromScan();
            }
        }

        bool DrawVoiceProblem(Rect card, PhoneVoiceInput sensors)
        {
            if (sensors.VoiceGuidance == null)
                return false;
            PrepTitle(card, "음성 입력 확인", CozyIcon.Mic);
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
            if (sensors.CanOpenVoiceSettings && Secondary(ActionLeft(card), "설정 열기", CozyIcon.Gear))
                sensors.OpenVoiceSettings();
            if (Main(ActionRight(card), "다시 시도", CozyIcon.Mic))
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
