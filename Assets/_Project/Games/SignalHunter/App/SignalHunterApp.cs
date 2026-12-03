using ArHunt;
using ArHunt.Core;
using UnityEngine;

namespace SignalHunter
{
    /// <summary>Signal Hunter's product flow. Hunt, AR and combat are supplied by the existing session host.</summary>
    [DefaultExecutionOrder(-250)]
    [RequireComponent(typeof(HuntSession))]
    public sealed partial class SignalHunterApp
        : MonoBehaviour,
            IGameFrontEnd,
            ISettingsFrontEnd,
            IBattleFrontEnd,
            IHuntResultFrontEnd
    {
        public HuntSession session;

        public enum Page
        {
            Title,
            Home,
            Inventory,
            Codex,
            Crafting,
            BossStages,
        }

        public Page CurrentPage { get; private set; } = Page.Title;

        /// <summary>
        /// Development aids - the debug toggle that shows the hidden monster, and the F9/F10 keys - exist in the
        /// editor and in the test build only; the build players get has neither.
        /// </summary>
#if UNITY_EDITOR || SIGNAL_TEST_UNLOCK
        public static readonly bool DeveloperTools = true;
#else
        public static readonly bool DeveloperTools = false;
#endif

        /// <summary>The hunt target asset the catalog falls back to; verification restores the session to it.</summary>
        public MonsterDefinition FallbackMonster { get; private set; }
        int tab;
        bool wasOpening;

        // Where returning to the opening lands: the stage list after a boss fight, otherwise home.
        Page afterOpening = Page.Home;

        SignalHunterFade fade;
        ManualSignSetting manualSigns;
        CameraGate cameraGate;
        CelebrationPopups celebrations;
        BattleScreen battleScreen;
        GuideOverlay guides;
        ManualWindow manualWindow;

        /// <summary>Verifications turn the guide off: it would stand in front of what they drive.</summary>
        public bool GuidesEnabled { get; set; } = true;

        /// <summary>Whether the guide teaches this hunter (the first-time cards and pointers).</summary>
        internal bool Guided => Hunter.Guided;

        /// <summary>
        /// The menu page is all that is up: past the title, with nothing open over it. A guide waits for this.
        /// </summary>
        internal bool MenuClear =>
            CurrentPage != Page.Title
            && titleLeft < 0
            && !HuntMenuOpen
            && !PopupOpen
            && !celebrations.Showing
            && !DetailShowing
            && !quitAsked
            && !cameraGate.Refused
            && !manualWindow.Open;

        public void DrawBattle(BossBattleController battle) => battleScreen.Draw(battle);

        public void DrawHuntResult(HuntRound round, float w, float h) => battleScreen.DrawHuntResult(round, w, h);

        /// <summary>Whether the hand signs are given with buttons instead of the camera (see ManualSignSetting).</summary>
        public bool ManualSigns
        {
            get => manualSigns.On;
            set => manualSigns.On = value;
        }

        /// <summary>The settings popup, the same wherever it is opened; FlowHud opens, closes and pauses, this draws.</summary>
        public SettingsScreen Settings { get; private set; }

        public void OnSettingsOpened() => Settings.Opened();

        public void DrawSettings(float w, float h) => Settings.Draw(w, h);

        /// <summary>On the menu proper: past the title, and not in a hunt or a battle.</summary>
        internal bool OnMenu => session.Opening && CurrentPage != Page.Title && !session.Boss.Active;

        /// <summary>Whether this hunter's device is asked for its permissions (the verification's open hunter is not).</summary>
        internal bool NeedsDevice => Hunter.NeedsDevice;
        /// <summary>Enables transitions when previewing them with verification saves disabled.</summary>
        public bool FadeInVerification;
        public bool Fading => fade != null && fade.Fading;
        public float FadeAlpha => fade?.Alpha ?? 0;
        bool CameraSees => session.Viewer.Tracking;

        void OnGUI()
        {
            guides?.Draw();
            fade?.Draw();
        }

        void Awake()
        {
            if (!session)
                session = GetComponent<HuntSession>();
            if (!session.gameIdentity)
                throw new System.InvalidOperationException("Signal Hunter identity is required.");
            session.gameIdentity.Validate();
            // The layout event is kept: without it Unity does not order this behaviour by its GUI depth, and the
            // guide and the fade must be drawn over every other screen.
            fade = new SignalHunterFade(() => session.Boss.Active, () => !Hunter.Fades && !FadeInVerification);
            manualSigns = new ManualSignSetting(session);
            Settings = new SettingsScreen(this, fade, manualSigns);
            cameraGate = new CameraGate(this);
            celebrations = new CelebrationPopups(this);
            battleScreen = new BattleScreen(this, fade, manualSigns);
            guides = new GuideOverlay(this, battleScreen);
            manualWindow = new ManualWindow(this, guides);
            session.FrontEnd = this;
            gameObject.AddComponent<SignalAudio>().Initialize(catalog.presentation);
            SignalSkin.Apply(catalog.presentation);
            InitializeProgress();
            SignalAudio.EffectVolume = catalog.effectVolume;
            SignalAudio.MusicVolume = catalog.musicVolume;
        }

        void Update()
        {
            TickProgress();
            cameraGate.Tick();
            guides.Tick();
            fade.Tick();
            var battle = session.Boss;
            if (
                !Fading
                && battle
                && battle.Active
                && battle.Captured
                && battle.Battle.Finished
                && battle.LastResult != null
            )
                fade.Through(() => battle.Exit(false));
            // Development aid (see DeveloperTools): F9 opens everything on this save and leaves the crafting to do by
            // hand; Shift+F9 also crafts everything once (see UnlockEverythingForTesting).
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            bool developerKeys = DeveloperTools && keyboard != null && session.Opening && CurrentPage != Page.Title;
            if (developerKeys && keyboard.f9Key.wasPressedThisFrame)
            {
                notice = UnlockEverythingForTesting(keyboard.shiftKey.isPressed);
                SignalAudio.Play("levelup");
            }
            // The back key (Escape on a PC): closes what is open, goes back to home, and on home asks before quitting.
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                OnBackKey();
            // F10 shows the level-up popup for the level the save is at (nothing changes), to look at it at any level.
            if (developerKeys && keyboard.f10Key.wasPressedThisFrame)
                celebrations.PreviewLevelUp(Mathf.Max(1, Progress.Player.Level - 1), Mathf.Max(2, Progress.Player.Level));
            SignalAudio.Music(Hunter.Music ? MusicFor(session) : null);
            if (session.Opening && !wasOpening && CurrentPage != Page.Title)
            {
                Navigate(afterOpening);
                afterOpening = Page.Home;
            }
            wasOpening = session.Opening;
        }

        /// <summary>
        /// The menus, a captured monster's battle and a boss stage each have a music set; a battle draws one track of
        /// its set at random. Scanning and the hunt have none (the player listens for the monster), and a decided
        /// battle goes quiet for its win or lose jingle.
        /// </summary>
        public static string MusicFor(HuntSession session)
        {
            var battle = session.Boss;
            if (battle.Active)
                return battle.Battle != null && battle.Battle.Phase is BattlePhase.Won or BattlePhase.Lost ? null
                    : battle.Captured ? SignalAudio.BattleMusic
                    : SignalAudio.BossMusic;
            return session.Opening ? SignalAudio.MenuMusic : null;
        }

        void OnDestroy()
        {
            SignalSkin.Remove();
            StopProgress();
            if (session && ReferenceEquals(session.FrontEnd, this))
                session.FrontEnd = null;
        }

        public void Navigate(Page page)
        {
            ClearPreviews();
            CurrentPage = page;
            HuntMenuOpen = false;
            tab = 0;
            listScroll = Vector2.zero;
            notice = "";
            detail = null;
            manualWindow.Close();
            celebrations.CloseCrafted();
        }

        /// <summary>Home's hunt choice (탐험 / 토벌): a popup over the home screen, not a page of its own.</summary>
        public bool HuntMenuOpen { get; private set; }

        public void OpenHuntMenu()
        {
            if (CurrentPage == Page.Home)
            {
                HuntMenuOpen = true;
                notice = "";
            }
        }

        public void CloseHuntMenu()
        {
            HuntMenuOpen = false;
            notice = "";
        }

        /// <summary>Back to home. The boss stages were reached through the hunt choice, so that is where "뒤로" lands.</summary>
        public void Back()
        {
            Navigate(Page.Home);
        }

        /// <summary>Settings or the records are open over the menu: the menu under them takes no action.</summary>
        internal bool PopupOpen => session.FlowHud.SettingsOpen || session.FlowHud.RecordsOpen;

        /// <summary>Whether a hunt can be entered now; when it cannot for a reason worth telling, the notice says why.</summary>
        bool ExplorationAllowed()
        {
            if (!session.Opening || PopupOpen)
                return false;
            string refusal = Hunter.ExplorationRefusal();
            if (refusal != null)
            {
                notice = refusal;
                return false;
            }
            return true;
        }

        public void BeginExploration()
        {
            if (!ExplorationAllowed() || !cameraGate.Allowed(BeginExploration))
                return;
            session.FlowHud.StartGame();
        }

        public void BeginBoss()
        {
            if (!session.Opening || PopupOpen)
                return;
            BeginStage(1);
        }

        // What the 탐험 and 도전 buttons do. The camera permission is settled before the screen fades, so that the
        // fade only starts on a way that is open; once the permission is given the same entry runs again.
        void EnterExploration()
        {
            if (ExplorationAllowed() && cameraGate.Allowed(EnterExploration))
                fade.Through(BeginExploration, () => CameraSees);
        }

        void EnterStage(int stage)
        {
            if (StageAllowed(stage) && cameraGate.Allowed(() => EnterStage(stage)))
                fade.Through(() => BeginStage(stage), () => session.Boss.BattleRoot != null);
        }

        // The title screen has no button: the logo drops in over the scenery and a touch anywhere washes the
        // screen out to the home screen.
        const float TitleDrop = .55f,
            TitleWash = .22f;
        static readonly Color TitleWashColor = new Color32(255, 246, 224, 255);
        float titleShown = -1,
            titleLeft = -1;

        /// <summary>
        /// Leaves the title screen for the home screen (what a touch on the title does). This is also where the game
        /// asks for the camera and the microphone, once and together, if either is still missing.
        /// </summary>
        public void EnterFromTitle()
        {
            if (CurrentPage != Page.Title || titleLeft >= 0)
                return;
            titleLeft = Time.unscaledTime;
            SignalAudio.Play("confirm");
            if (Hunter.NeedsDevice)
                DevicePermissions.RequestMissing();
        }

        void DrawTitle(float w, float h, float top, float bottom)
        {
            float now = Time.unscaledTime;
            if (titleShown < 0)
                titleShown = now;
            // Movement snaps to whole pixels of the pixel art (two screen units).
            float Snap(float value) => Mathf.Round(value * .5f) * 2;
            float age = now - titleShown,
                fall = 1 - Mathf.Clamp01(age / TitleDrop);
            // Drops from above the screen, overshoots a little and settles; afterwards it floats.
            float settle =
                age < TitleDrop
                    ? -fall * fall * h * .45f
                    : Mathf.Sin(Mathf.Min(1, (age - TitleDrop) / .25f) * Mathf.PI) * 10;
            float logo = Snap(top + h * .09f + settle + (age > TitleDrop + .25f ? Mathf.Sin(now * 1.6f) * 4 : 0));
            // The logo is the game's title as its identity gives it: the first word on the ribbon, the rest under it.
            string title = session.gameIdentity.title;
            int space = title.IndexOf(' ');
            if (space > 0)
                SignalSkin.Banner(new Rect(w * .5f - 120, logo, 240, 60), title.Substring(0, space), 30);
            SignalSkin.Outlined(
                new Rect(0, logo + 62, w, 84),
                title.Substring(space + 1),
                56,
                SignalSkin.Light,
                SignalSkin.TitleOutline,
                3
            );
            SignalSkin.Outlined(
                new Rect(0, logo + 146, w, 30),
                session.gameIdentity.englishTitle,
                18,
                SignalSkin.Gold,
                SignalSkin.TitleOutline,
                2
            );

            if (titleLeft < 0 && age > TitleDrop && Mathf.Repeat(now, 1.1f) < .75f)
                SignalSkin.Outlined(
                    new Rect(0, bottom - 54, w, 40),
                    Words.home.tapToStart,
                    24,
                    SignalSkin.Light,
                    SignalSkin.TitleOutline,
                    2
                );
            if (titleLeft < 0)
            {
                if (CozyGui.Clickable(new Rect(0, 0, w, h), age > TitleDrop, out _))
                    EnterFromTitle();
            }
            else if (now - titleLeft >= TitleWash)
            {
                Navigate(Page.Home);
            }
        }

        /// <summary>The wash that carries the title screen into the home screen: up to full on the title, down again on home.</summary>
        void DrawTitleWash(float w, float h)
        {
            if (titleLeft < 0 || Event.current.type != EventType.Repaint)
                return;
            float t = (Time.unscaledTime - titleLeft) / TitleWash;
            if (t >= 2)
            {
                titleLeft = -1;
                return;
            }
            var color = TitleWashColor;
            color.a = t < 1 ? t : 2 - t;
            CozyGui.Box(new Rect(-20, -20, w + 40, h + 40), color, 0);
        }

        bool quitAsked;

        /// <summary>
        /// The device's back key. In the menu: whatever is open closes first, then the page goes back to home, and
        /// on home (or the title) the game asks before it quits. On a phone, in a hunt or a battle, it opens and
        /// closes settings, where leaving is; on a PC Escape there only frees the pointer, as before.
        /// </summary>
        void OnBackKey()
        {
            if (Fading)
                return;
            // A guide card is the topmost thing: the back key reads it on.
            if (guides.Showing)
            {
                guides.Advance();
                return;
            }
            if (!session.Opening || session.Boss.Active)
            {
                if (session.Desktop)
                    return;
                if (session.FlowHud.SettingsOpen)
                    session.FlowHud.CloseSettings();
                else
                    session.FlowHud.OpenSettings();
                return;
            }
            if (quitAsked)
            {
                quitAsked = false;
                return;
            }
            if (cameraGate.Refused)
            {
                cameraGate.CloseNotice();
                return;
            }
            if (manualWindow.Open)
            {
                manualWindow.Close();
                return;
            }
            if (session.FlowHud.SettingsOpen)
            {
                session.FlowHud.CloseSettings();
                return;
            }
            if (celebrations.CraftedShowing)
            {
                celebrations.CloseCrafted();
                return;
            }
            if (celebrations.LevelUpShowing)
            {
                celebrations.CloseLevelUp();
                return;
            }
            if (DetailShowing)
            {
                CloseDetail();
                return;
            }
            if (HuntMenuOpen)
            {
                CloseHuntMenu();
                return;
            }
            if (CurrentPage != Page.Home && CurrentPage != Page.Title)
            {
                Navigate(Page.Home);
                return;
            }
            quitAsked = true;
            SignalAudio.Play("click");
        }

        internal static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>The question before quitting: a small window (a question is not an entry to read), two answers.</summary>
        void DrawQuitAsk(float w, float h)
        {
            if (!quitAsked)
                return;
            if (!session.Opening || session.Boss.Active)
            {
                quitAsked = false;
                return;
            }
            if (Event.current.type == EventType.Repaint)
                CozyGui.Box(new Rect(-20, -20, w + 40, h + 40), SignalSkin.Scrim, 0);
            var panel = new Rect(48, (h - 212) * .5f, w - 96, 212);
            SignalSkin.Popup(panel);
            CozyGui.Title(
                new Rect(panel.x + 20, panel.y + 26, panel.width - 40, 70),
                Words.common.quitConfirm,
                22,
                SignalSkin.Ink,
                TextAnchor.MiddleCenter,
                true
            );
            float half = (panel.width - 52) * .5f,
                by = panel.yMax - 28 - SignalSkin.ControlHeight - 6;
            if (
                SignalSkin.Button(
                    new Rect(panel.x + 20, by, half, SignalSkin.ControlHeight + 6),
                    Words.common.cancel,
                    SignalSkin.Tone.Wood,
                    true,
                    20
                )
            )
            {
                quitAsked = false;
                return;
            }
            if (
                SignalSkin.Button(
                    new Rect(panel.x + 32 + half, by, half, SignalSkin.ControlHeight + 6),
                    Words.home.quit,
                    SignalSkin.Tone.Red,
                    true,
                    20
                )
            )
            {
                quitAsked = false;
                QuitGame();
                return;
            }
            if (CozyGui.Clickable(new Rect(0, 0, w, h), true, out _) && !panel.Contains(Event.current.mousePosition))
                quitAsked = false;
        }

        public void DrawHome(float w, float h)
        {
            // The level-up popup is a modal over whichever menu page is up: the page under it takes no input.
            bool inert = CozyGui.Inert;
            if (celebrations.Showing || DetailShowing || quitAsked || cameraGate.Refused || manualWindow.Open)
                CozyGui.Inert = true;
            try
            {
                DrawPage(w, h);
            }
            finally
            {
                CozyGui.Inert = inert;
            }
            DrawDetail(w, h);
            celebrations.DrawLevelUp(w, h);
            celebrations.DrawCrafted(w, h);
            manualWindow.Draw(w, h);
            cameraGate.DrawNotice(w, h);
            DrawQuitAsk(w, h);
            DrawTitleWash(w, h);
        }

        void DrawPage(float w, float h)
        {
            SignalSkin.Backdrop(w, h);
            CozyGui.BlockWorldInput(new Rect(0, 0, w, h));
            float x = 24,
                width = w - 48,
                top = CozyGui.SafeTop + 12,
                bottom = h - CozyGui.SafeBottom - 12;
            if (CurrentPage == Page.Title)
            {
                DrawTitle(w, h, top, bottom);
                return;
            }
            // Home, inventory, codex and crafting are the four places of the bottom bar. The boss stages are a
            // step into a hunt: entered from home's hunt choice, left with "뒤로", and shown without the bar.
            int place = System.Array.IndexOf(BarPages, CurrentPage);
            // The hunt choice is a modal: everything of home under it is drawn but takes no input.
            bool inert = CozyGui.Inert;
            CozyGui.Inert = inert || HuntMenuOpen;
            if (place >= 0)
            {
                float barTop = bottom - BarHeight;
                session.Marks.Set(SignalGuides.MarkBar, new Rect(x, barTop, width, BarHeight));
                int picked = SignalSkin.NavBar(
                    new Rect(-4, barTop - 10, w + 8, h - barTop + 14),
                    new Rect(x, barTop, width, BarHeight),
                    BarLabels,
                    BarIcons,
                    place
                );
                if (picked >= 0 && picked != place)
                {
                    CozyGui.Inert = inert;
                    Navigate(BarPages[picked]);
                    return;
                }
                bottom = barTop - 22;
            }
            if (CurrentPage == Page.Home)
            {
                // Top: who you are and what you can spend. Under it: how far along you are. The scenery stays open
                // in the middle, and the one large button within thumb reach opens the hunt choice in place.
                DrawStatus(x, top, width);
                CozyGui.Inert = inert;
                session.Marks.Set(
                    SignalGuides.MarkHunt,
                    new Rect(x, bottom - SignalSkin.MainHeight, width, SignalSkin.MainHeight)
                );
                if (HuntMenuOpen)
                    DrawHuntMenu(x, width, bottom, w, h);
                else if (
                    SignalSkin.IconButton(
                        new Rect(x, bottom - SignalSkin.MainHeight, width, SignalSkin.MainHeight),
                        Words.home.hunt,
                        "menu_hunting",
                        SignalSkin.Tone.Gold,
                        true,
                        30
                    )
                )
                    OpenHuntMenu();
                return;
            }
            CozyGui.Inert = inert;
            string title =
                CurrentPage == Page.Inventory ? Words.home.inventory
                : CurrentPage == Page.Codex ? Words.home.codex
                : CurrentPage == Page.Crafting ? Words.home.crafting
                : Words.home.boss;
            // The title ribbon is a label, not the loudest thing on the page: one control tall, no wider than it needs.
            const float bar = SignalSkin.ControlHeight;
            if (place >= 0)
                SignalSkin.Banner(new Rect(x + 108, top, width - 216, bar), title, 24);
            else
            {
                // Leaving is a plain arrow, as closing is a plain X.
                if (SignalSkin.Back(new Rect(x + 8, top + (bar - 34) * .5f, 34, 34)))
                {
                    Back();
                    return;
                }
                // Centred on the screen like the ribbon of the tabbed pages, clear of the back button.
                SignalSkin.Banner(new Rect(x + 108, top, width - 216, bar), title, 24);
            }
            float body = top + bar + 14;
            // Folder tabs stand on the sheet's top edge: the unselected ones behind it, the selected one joined to it.
            const float tabHeight = 46;
            float sheetTop = place >= 0 ? body + tabHeight - 2 : body,
                full = bottom - sheetTop;
            // Every sheet is the same size, down to the bar: a short list leaves the rest of it empty.
            var sheet = new Rect(x, sheetTop, width, full);
            var tabRow = new Rect(x + 12, body, width - 24, tabHeight);
            if (place >= 0)
                DrawTabs(tabRow, false);
            SignalSkin.Panel(sheet);
            if (place >= 0)
                DrawTabs(tabRow, true);
            DrawSheet(sheet);
        }

        static readonly Page[] BarPages = { Page.Home, Page.Inventory, Page.Codex, Page.Crafting };
        static readonly string[] BarIcons = { "menu_home", "menu_inventory", "menu_codex", "menu_crafting" };
        string[] BarLabels => Words.home.bar;
        const float BarHeight = 88;

        // What each page's tabs stand for, in the order they are drawn. The selected one is `tab`, an index into
        // the page's row: the labels below are written in the order of these names.
        enum InventoryTab
        {
            Materials,
            Items,
            Equipment,
        }

        enum CodexTab
        {
            Monsters,
            Bosses,
            Spells,
        }

        string[] InventoryTabs => Words.inventory.tabs;
        string[] CodexTabs => Words.codex.tabs;
        string[] CraftTabs => Words.crafting.tabs;

        string[] PageTabs =>
            CurrentPage == Page.Inventory ? InventoryTabs
            : CurrentPage == Page.Codex ? CodexTabs
            : CraftTabs;

        /// <summary>The page's categories as folder tabs. Drawn in two passes around the sheet: unselected first, the selected one last.</summary>
        void DrawTabs(Rect row, bool selected)
        {
            string[] tabs = PageTabs;
            const float gap = 4;
            float tw = (row.width - gap * (tabs.Length - 1)) / tabs.Length;
            for (int i = 0; i < tabs.Length; i++)
            {
                if ((tab == i) != selected)
                    continue;
                if (
                    SignalSkin.Tab(new Rect(row.x + i * (tw + gap), row.y, tw, row.height), tabs[i], selected)
                    && !selected
                )
                {
                    SelectTab(i);
                    return;
                }
            }
        }

        public void SelectTab(int index)
        {
            if (index < 0 || index >= PageTabs.Length)
                throw new System.ArgumentOutOfRangeException(nameof(index));
            ClearPreviews();
            tab = index;
            listScroll = Vector2.zero;
            notice = "";
            detail = null;
            Workbench.Select(null);
        }

        void DrawSheet(Rect sheet)
        {
            float ix = sheet.x + 22,
                iw = sheet.width - 44,
                iy = sheet.y + 22,
                ih = sheet.height - 44;
            if (CurrentPage == Page.BossStages)
            {
                DrawBossStages(ix, iy, iw, ih);
                return;
            }
            DrawCatalogPage(ix, iy, iw, ih);
        }

        // The list of boss stages: who waits at each, and the way in.
        void DrawBossStages(float ix, float iy, float iw, float ih)
        {
            // Only BP is spent here. Each stage shows who waits there, like the codex: a silhouette until it opens.
            ChargeWidgets.Draw(
                Progress,
                new Rect(ix, iy, iw, ChargeWidgets.Line),
                "BP",
                "charge_bp",
                Progress.BossCharges(Now)
            );
            const float row = 120,
                tall = 108,
                portrait = 84;
            float listTop = iy + ChargeWidgets.Line + 12,
                content = catalog.bosses.Length * row - (row - tall),
                room = ih - ChargeWidgets.Line - 12 - (string.IsNullOrEmpty(notice) ? 0 : 68);
            bool scrolls = content > room + .5f;
            float listHeight = scrolls ? Mathf.Max(80, room) : content,
                cardWidth = scrolls ? iw - 25 : iw;
            listScroll = GUI.BeginScrollView(
                new Rect(ix, listTop, iw, listHeight),
                listScroll,
                new Rect(0, 0, cardWidth, content)
            );
            for (int i = 0; i < catalog.bosses.Length; i++)
            {
                var stage = catalog.bosses[i];
                int cleared = Progress.Player.Data.bossStagesCleared;
                bool open = stage.stage <= cleared + 1;
                var card = new Rect(0, i * row, cardWidth, tall);
                // The whole card is the way in; a closed stage is not tappable.
                bool chosen = SignalSkin.Card(card, false, open);
                var face = new Rect(card.x + 12, card.y + 9, portrait, portrait);
                SignalSkin.Slot(face);
                if (stage.boss && Event.current.type == EventType.Repaint)
                {
                    var tint = GUI.color;
                    GUI.color = open ? Color.white : Color.black;
                    GUI.DrawTexture(
                        new Rect(face.x + 3, face.y + 3, portrait - 6, portrait - 6),
                        Preview(stage.boss),
                        ScaleMode.ScaleToFit,
                        true
                    );
                    GUI.color = tint;
                }
                float tx = face.xMax + 14,
                    button = 104,
                    tw = card.xMax - 14 - button - 10 - tx;
                SignalSkin.Text(
                    new Rect(tx, card.y + 10, tw, 24),
                    string.Format(Words.common.stage, stage.stage),
                    15,
                    true,
                    TextAnchor.MiddleLeft
                );
                SignalSkin.Text(
                    new Rect(tx, card.y + 32, tw, 30),
                    open ? stage.displayName : "???",
                    21,
                    false,
                    TextAnchor.MiddleLeft,
                    true
                );
                // Under the name: only where the stage stands (cleared, or what opens it). What it pays is not listed.
                string state =
                    stage.stage <= cleared ? Words.common.cleared
                    : open ? ""
                    : string.Format(Words.home.unlockAfter, stage.stage - 1);
                SignalSkin.Text(new Rect(tx, card.y + 62, tw, 34), state, 15, true, TextAnchor.UpperLeft);
                // At the card's right edge, written on it rather than boxed: what a tap does, and what it takes (one BP orb).
                float bx = card.xMax - 14 - button;
                if (open)
                {
                    CozyGui.Title(
                        new Rect(bx, card.y + 22, button - 24, 32),
                        Words.home.challenge,
                        22,
                        SignalSkin.Ink,
                        TextAnchor.MiddleRight,
                        true
                    );
                    CozyIcons.Draw(new Rect(card.xMax - 14 - 18, card.y + 29, 18, 18), CozyIcon.Play, SignalSkin.Ink);
                    if (catalog.chargesEnabled)
                        ChargeWidgets.Cost(new Rect(bx + 24, card.y + 58, button - 24, 22), "charge_bp", SignalSkin.InkSoft);
                }
                else
                    SignalSkin.DrawIcon(new Rect(bx + button - 44, card.y + 34, 32, 32), SignalSkin.Icon("lock"), true);
                if (chosen)
                {
                    EnterStage(stage.stage);
                    break;
                }
            }
            GUI.EndScrollView();
            SignalSkin.Text(new Rect(ix, listTop + listHeight + 8, iw, 60), notice, 17, true);
        }

        const float StatusHeight = 136;

        /// <summary>
        /// Home's top, one wooden panel with nothing boxed inside it: level, experience and settings; then what can
        /// be spent (AP and BP as orbs with the countdown to the next one, gold as a coin).
        /// </summary>
        void DrawStatus(float x, float y, float width)
        {
            var p = Progress.Player;
            var d = p.Data;
            SignalSkin.Panel(new Rect(x, y, width, StatusHeight), dark: true);
            // One row on one centre line: level, experience, settings.
            const float row = 44,
                gear = 44;
            float rowY = y + 14,
                left = x + 20,
                right = x + width - 20;
            CozyGui.Title(
                new Rect(left, rowY, 96, row),
                $"Lv.{p.Level}",
                26,
                SignalSkin.Gold,
                TextAnchor.MiddleLeft,
                true
            );
            // Beside the gear: the manual, as a small "i".
            const float info = 30;
            float barX = x + 116,
                barW = right - gear - 10 - info - 8 - barX;
            SignalSkin.Bar(
                new Rect(barX, rowY + 8, barW, row - 16),
                p.AtMaxLevel ? 1 : p.ExperienceIntoLevel / (float)Mathf.Max(1, p.ExperienceToNextLevel),
                SignalSkin.Experience,
                p.AtMaxLevel
                    ? Words.home.maxLevel
                    : string.Format(Words.home.experience, p.ExperienceIntoLevel, p.ExperienceToNextLevel)
            );
            // Settings is the gear itself, not a button with a gear on it.
            if (SignalSkin.BareIcon(new Rect(right - gear + 8, rowY + 7, 30, 30), CozyIcon.Gear, SignalSkin.Light))
                session.FlowHud.OpenSettings();
            var manual = new Rect(right - gear - info, rowY + 7, info, info);
            session.Marks.Set(SignalGuides.MarkManual, manual);
            // Drawn like the gear beside it: the icon itself, same size and colour.
            if (SignalSkin.BareIcon(manual, CozyIcon.Info, SignalSkin.Light, 4))
                manualWindow.Show();
            // What can be spent, written on the wood: AP and BP as orbs with the countdown to the next one under
            // them, and gold at the right edge with its coin.
            float spendY = y + 68;
            const float slot = 164,
                lines = 44;
            session.Marks.Set(SignalGuides.MarkCharges, new Rect(left, spendY, slot * 2 + 6, lines));
            ChargeWidgets.Draw(
                Progress,
                new Rect(left, spendY, slot, lines),
                "AP",
                "charge_ap",
                Progress.ExplorationCharges(Now),
                false,
                SignalSkin.Light
            );
            ChargeWidgets.Draw(
                Progress,
                new Rect(left + slot + 6, spendY, slot, lines),
                "BP",
                "charge_bp",
                Progress.BossCharges(Now),
                false,
                SignalSkin.Light
            );
            string gold = d.gold.ToString("N0");
            float goldWidth = CozyGui.Style(20, TextAnchor.MiddleRight, true, true).CalcSize(new GUIContent(gold)).x;
            // On the orbs' line (its middle is 12 below spendY), not between the two lines.
            CozyGui.Title(
                new Rect(right - goldWidth - 4, spendY - 4, goldWidth + 4, 32),
                gold,
                20,
                SignalSkin.Light,
                TextAnchor.MiddleRight,
                true
            );
            SignalSkin.DrawIcon(new Rect(right - goldWidth - 4 - 38, spendY - 4, 32, 32), SignalSkin.Icon("gold"));
            if (Progress.HasUnsaved || !Progress.CanWrite)
                SignalSkin.Outlined(
                    new Rect(x, y + StatusHeight + 4, width, 24),
                    Words.home.saving,
                    15,
                    SignalSkin.Light,
                    SignalSkin.TitleOutline,
                    1
                );
        }

        /// <summary>
        /// The hunt choice, opened in place over the home screen: 탐험 on the left, 토벌 on the right. The whole
        /// screen dims under it; the status panel stays where it is, so AP and BP are still read at the top.
        /// </summary>
        void DrawHuntMenu(float x, float width, float bottom, float w, float h)
        {
            bool warn = !string.IsNullOrEmpty(notice);
            const float pad = 18,
                head = 44,
                choice = 148;
            float height = pad + head + 10 + choice + (warn ? 10 + 52 : 0) + pad;
            var panel = new Rect(x, bottom - height, width, height);
            if (Event.current.type == EventType.Repaint)
                CozyGui.Box(new Rect(-20, -20, w + 40, h + 40), new Color(.16f, .1f, .06f, .55f), 0);
            SignalSkin.Panel(panel);
            SignalSkin.Text(
                new Rect(panel.x + pad, panel.y + pad, panel.width - pad * 2, head),
                Words.home.whereTo,
                22,
                false,
                TextAnchor.MiddleLeft,
                true
            );
            float half = (panel.width - pad * 2 - 12) / 2,
                cy = panel.y + pad + head + 10;
            // The two places to go are the popup's whole point, so each is a big button of its own colour
            // (tried as plain pictures on the parchment on 2026-11-26: the buttons were liked better).
            bool Choice(float cx, string label, string icon, string orb, SignalSkin.Tone tone)
            {
                var rect = new Rect(cx, cy, half, choice);
                bool clicked = SignalSkin.Button(rect, "", tone);
                Color ink = tone == SignalSkin.Tone.Gold ? SignalSkin.Ink : SignalSkin.Light;
                SignalSkin.DrawIcon(new Rect(rect.center.x - 28, rect.y + 12, 56, 56), SignalSkin.Icon(icon));
                CozyGui.Title(
                    new Rect(rect.x, rect.y + 68, rect.width, 38),
                    label,
                    28,
                    ink,
                    TextAnchor.MiddleCenter,
                    true
                );
                if (catalog.chargesEnabled)
                    ChargeWidgets.Cost(new Rect(rect.x, rect.y + 108, rect.width, 22), orb, ink);
                return clicked;
            }
            if (Choice(panel.x + pad, Words.home.explore, "action_explore", "charge_ap", SignalSkin.Tone.Gold))
            {
                EnterExploration();
                return;
            }
            if (Choice(panel.x + pad + half + 12, Words.home.boss, "action_boss", "charge_bp", SignalSkin.Tone.Red))
            {
                Navigate(Page.BossStages);
                return;
            }
            if (warn)
                SignalSkin.Text(
                    new Rect(panel.x + pad, cy + choice + 10, panel.width - pad * 2, 52),
                    notice,
                    17,
                    true,
                    TextAnchor.MiddleCenter
                );
            // A touch on the dimmed screen closes the choice. Asked last: the buttons above have had their turn.
            if (CozyGui.Clickable(new Rect(0, 0, w, h), true, out _) && !panel.Contains(Event.current.mousePosition))
                CloseHuntMenu();
        }
    }
}
