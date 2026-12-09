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
            IGameHudPresentation,
            ISettingsFrontEnd,
            IBattleFrontEnd,
            IHuntResultFrontEnd,
            IVerifiableFrontEnd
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

        /// <summary>The shared verifications set this: the session then runs on the open hunter.</summary>
        public bool VerificationMode { get; set; }

        IHunter saved;
        static readonly IHunter open = new OpenHunter();

        /// <summary>Who the game runs on (see IHunter); the one place that reads VerificationMode.</summary>
        internal IHunter Hunter => VerificationMode ? open : saved ??= new SavedHunter(this);

        bool wasOpening;

        // Where returning to the opening lands: the stage list after a boss fight, otherwise home.
        Page afterOpening = Page.Home;

        SignalHunterFade fade;
        ManualSignSetting manualSigns;
        CameraGate cameraGate;
        CelebrationPopups celebrations;
        internal BattleScreen battleScreen;
        GuideOverlay guides;
        ManualWindow manualWindow;

        // The menu: what its pages share, and the pages themselves.
        MenuState menu;
        internal MonsterPortraits portraits;
        internal HunterLoadout loadout;
        DetailPopup detailPopup;
        InventoryPage inventoryPage;
        CodexPage codexPage;
        CraftingPage craftingPage;
        BossStagesPage bossStagesPage;

        // What verifications and reviews drive directly, as the screens do by a tap.
        public EquipStatus Equip(string slotId, string itemId) => loadout.Equip(slotId, itemId);

        /// <summary>Takes a consumable along on hunts (up to four), or leaves it at home. In the menu's inventory only.</summary>
        public EquipStatus Carry(string itemId, bool carry) => loadout.Carry(itemId, carry);

        /// <summary>The battle rules for the hunter as saved now (see PlayerLoadout.BattleRules).</summary>
        public PlayerBattleSettings EquippedPlayerRules(PlayerBattleSettings original) =>
            Hunter.BattleRules(original);

        public CraftingWorkbench Workbench => craftingPage.Workbench;

        public CraftStatus CraftAvailability(string recipeId) => craftingPage.Availability(recipeId);

        public CraftStatus Craft(string recipeId, string operationId) => craftingPage.Craft(recipeId, operationId);

        /// <summary>Whether there is a save the menus may change (the verification's open hunter has none).</summary>
        internal bool Saves => Hunter.Saves;

        /// <summary>Verifications turn the guide off: it would stand in front of what they drive.</summary>
        public bool GuidesEnabled { get; set; } = true;

        /// <summary>Whether the guide teaches this hunter (the first-time cards and pointers).</summary>
        internal bool Guided => Hunter.Guided;

        /// <summary>
        /// The menu page is all that is up: past the title, with nothing open over it. A guide waits for this.
        /// </summary>
        internal bool MenuClear => CurrentPage != Page.Title && titleLeft < 0 && TopMenuLayer == MenuLayer.Page;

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
            fade = new SignalHunterFade(() => session.Boss.Active, () => !Hunter.Fades);
            manualSigns = new ManualSignSetting(session);
            Settings = new SettingsScreen(this, fade, manualSigns);
            cameraGate = new CameraGate(this);
            celebrations = new CelebrationPopups(this);
            battleScreen = new BattleScreen(this, fade, manualSigns);
            guides = new GuideOverlay(this, battleScreen);
            manualWindow = new ManualWindow(this, guides);
            menu = new MenuState();
            portraits = new MonsterPortraits(transform);
            loadout = new HunterLoadout(this, menu);
            detailPopup = new DetailPopup(this, menu, portraits, loadout);
            inventoryPage = new InventoryPage(this, menu, detailPopup, loadout);
            codexPage = new CodexPage(this, menu, detailPopup, portraits);
            craftingPage = new CraftingPage(this, menu, celebrations, guides);
            bossStagesPage = new BossStagesPage(this, menu, portraits, EnterStage);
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
                menu.Notice = UnlockEverythingForTesting(keyboard.shiftKey.isPressed);
                SignalAudio.Play(SignalSound.LevelUp);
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
            portraits.Clear();
            CurrentPage = page;
            HuntMenuOpen = false;
            menu.Open(0);
            detailPopup.Close();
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
                menu.Notice = "";
            }
        }

        public void CloseHuntMenu()
        {
            HuntMenuOpen = false;
            menu.Notice = "";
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
                menu.Notice = refusal;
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

        // The veil under the choice of a hunt, which opens over the home page.
        static readonly Color HuntMenuScrim = new Color(.16f, .1f, .06f, .55f);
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
            SignalAudio.Play(SignalSound.Confirm);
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
            CozyGui.Box(CozyGui.Overscan(w, h), color, 0);
        }

        bool quitAsked;

        // Bottom to top. The shared HUD draws records/settings above DrawHome; the guide and fade draw last.
        internal enum MenuLayer
        {
            Page,
            HuntChoice,
            Detail,
            LevelUp,
            Crafted,
            Manual,
            Camera,
            Quit,
            Settings,
            Records,
            Guide,
            Fade,
        }

        bool IsOpen(MenuLayer layer) => layer switch
        {
            MenuLayer.HuntChoice => HuntMenuOpen,
            MenuLayer.Detail => detailPopup.Showing,
            MenuLayer.LevelUp => celebrations.LevelUpShowing,
            MenuLayer.Crafted => celebrations.CraftedShowing,
            MenuLayer.Manual => manualWindow.Open,
            MenuLayer.Camera => cameraGate.Refused,
            MenuLayer.Quit => quitAsked,
            MenuLayer.Settings => session.FlowHud.SettingsOpen,
            MenuLayer.Records => session.FlowHud.RecordsOpen,
            MenuLayer.Guide => guides.Showing,
            MenuLayer.Fade => Fading,
            _ => false,
        };

        internal MenuLayer TopMenuLayer
        {
            get
            {
                for (var layer = MenuLayer.Fade; layer > MenuLayer.Page; layer--)
                    if (IsOpen(layer))
                        return layer;
                return MenuLayer.Page;
            }
        }

        internal void OnBackKey()
        {
            var top = TopMenuLayer;
            if (top == MenuLayer.Fade)
                return;
            if (top == MenuLayer.Guide)
            {
                guides.Advance();
                return;
            }
            if (!session.Opening || session.Boss.Active)
            {
                if (session.Platform.HasPointer)
                    return;
                if (top == MenuLayer.Records)
                    session.FlowHud.RecordsPanel.Close();
                else if (session.FlowHud.SettingsOpen)
                    session.FlowHud.CloseSettings();
                else
                    session.FlowHud.OpenSettings();
                return;
            }
            switch (top)
            {
                case MenuLayer.Records:
                    session.FlowHud.RecordsPanel.Close();
                    break;
                case MenuLayer.Settings:
                    session.FlowHud.CloseSettings();
                    break;
                case MenuLayer.Quit:
                    quitAsked = false;
                    break;
                case MenuLayer.Camera:
                    cameraGate.CloseNotice();
                    break;
                case MenuLayer.Manual:
                    manualWindow.Close();
                    break;
                case MenuLayer.Crafted:
                    celebrations.CloseCrafted();
                    break;
                case MenuLayer.LevelUp:
                    celebrations.CloseLevelUp();
                    break;
                case MenuLayer.Detail:
                    detailPopup.Close();
                    break;
                case MenuLayer.HuntChoice:
                    CloseHuntMenu();
                    break;
                case MenuLayer.Page:
                    if (CurrentPage != Page.Home && CurrentPage != Page.Title)
                        Navigate(Page.Home);
                    else
                    {
                        quitAsked = true;
                        SignalAudio.Play(SignalSound.Click);
                    }
                    break;
            }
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
                CozyGui.Box(CozyGui.Overscan(w, h), SignalSkin.Scrim, 0);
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
            var top = TopMenuLayer;
            using (CozyGui.InertScope(CozyGui.Inert || top > MenuLayer.HuntChoice))
                DrawPage(w, h);
            for (var layer = MenuLayer.Detail; layer <= MenuLayer.Quit; layer++)
            {
                if (!IsOpen(layer))
                    continue;
                using (CozyGui.InertScope(CozyGui.Inert || layer != top))
                {
                    switch (layer)
                    {
                        case MenuLayer.Detail:
                            detailPopup.Draw(w, h);
                            break;
                        case MenuLayer.LevelUp:
                            celebrations.DrawLevelUp(w, h);
                            break;
                        case MenuLayer.Crafted:
                            celebrations.DrawCrafted(w, h);
                            break;
                        case MenuLayer.Manual:
                            manualWindow.Draw(w, h);
                            break;
                        case MenuLayer.Camera:
                            cameraGate.DrawNotice(w, h);
                            break;
                        case MenuLayer.Quit:
                            DrawQuitAsk(w, h);
                            break;
                    }
                }
            }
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
            // The hunt choice is a modal: the bar and the status of home under it are drawn but take no input.
            int picked = -1;
            using (CozyGui.InertScope(CozyGui.Inert || HuntMenuOpen))
            {
                if (place >= 0)
                {
                    float barTop = bottom - BarHeight;
                    session.Marks.Set(SignalGuides.MarkBar, new Rect(x, barTop, width, BarHeight));
                    picked = SignalSkin.NavBar(
                        new Rect(-4, barTop - 10, w + 8, h - barTop + 14),
                        new Rect(x, barTop, width, BarHeight),
                        BarLabels,
                        BarIcons,
                        place
                    );
                    if (picked == place)
                        picked = -1;
                    bottom = barTop - 22;
                }
                // Top: who you are and what you can spend. Under it: how far along you are. The scenery stays open
                // in the middle, and the one large button within thumb reach opens the hunt choice in place.
                if (picked < 0 && CurrentPage == Page.Home)
                    DrawStatus(x, top, width);
            }
            if (picked >= 0)
            {
                Navigate(BarPages[picked]);
                return;
            }
            if (CurrentPage == Page.Home)
            {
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
                        SignalIconId.MenuHunting,
                        SignalSkin.Tone.Gold,
                        true,
                        30
                    )
                )
                    OpenHuntMenu();
                return;
            }
            string title = Sheet.Title;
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
        static readonly string[] BarIcons = { SignalIconId.MenuHome, SignalIconId.MenuInventory, SignalIconId.MenuCodex, SignalIconId.MenuCrafting };
        string[] BarLabels => Words.home.bar;
        const float BarHeight = 88;

        /// <summary>The page that is on the sheet now: it says its own title and tabs and draws itself. Home and the title screen are no sheet.</summary>
        ISheetPage Sheet
        {
            get
            {
                switch (CurrentPage)
                {
                    case Page.Inventory:
                        return inventoryPage;
                    case Page.Codex:
                        return codexPage;
                    case Page.Crafting:
                        return craftingPage;
                    case Page.BossStages:
                        return bossStagesPage;
                    default:
                        throw new System.InvalidOperationException($"{CurrentPage} is not a page of the sheet.");
                }
            }
        }

        /// <summary>The page's categories as folder tabs. Drawn in two passes around the sheet: unselected first, the selected one last.</summary>
        void DrawTabs(Rect row, bool selected)
        {
            string[] tabs = Sheet.Tabs;
            const float gap = 4;
            float tw = (row.width - gap * (tabs.Length - 1)) / tabs.Length;
            for (int i = 0; i < tabs.Length; i++)
            {
                if ((menu.Tab == i) != selected)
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
            if (index < 0 || index >= Sheet.Tabs.Length)
                throw new System.ArgumentOutOfRangeException(nameof(index));
            portraits.Clear();
            menu.Open(index);
            detailPopup.Close();
            Workbench.Select(null);
        }

        void DrawSheet(Rect sheet)
        {
            float ix = sheet.x + 22,
                iw = sheet.width - 44,
                iy = sheet.y + 22,
                ih = sheet.height - 44;
            Sheet.Draw(ix, iy, iw, ih);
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
                Words.common.LevelOf(p.Level),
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
                Words.common.ap,
                SignalIconId.ChargeAp,
                Progress.ExplorationCharges(Now),
                false,
                SignalSkin.Light
            );
            ChargeWidgets.Draw(
                Progress,
                new Rect(left + slot + 6, spendY, slot, lines),
                Words.common.bp,
                SignalIconId.ChargeBp,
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
            SignalSkin.DrawIcon(new Rect(right - goldWidth - 4 - 38, spendY - 4, 32, 32), SignalSkin.Icon(SignalIconId.Gold));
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
            bool warn = !string.IsNullOrEmpty(menu.Notice);
            const float pad = 18,
                head = 44,
                choice = 148;
            float height = pad + head + 10 + choice + (warn ? 10 + 52 : 0) + pad;
            var panel = new Rect(x, bottom - height, width, height);
            if (Event.current.type == EventType.Repaint)
                CozyGui.Box(CozyGui.Overscan(w, h), HuntMenuScrim, 0);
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
            if (Choice(panel.x + pad, Words.home.explore, SignalIconId.ActionExplore, SignalIconId.ChargeAp, SignalSkin.Tone.Gold))
            {
                EnterExploration();
                return;
            }
            if (Choice(panel.x + pad + half + 12, Words.home.boss, SignalIconId.ActionBoss, SignalIconId.ChargeBp, SignalSkin.Tone.Red))
            {
                Navigate(Page.BossStages);
                return;
            }
            if (warn)
                SignalSkin.Text(
                    new Rect(panel.x + pad, cy + choice + 10, panel.width - pad * 2, 52),
                    menu.Notice,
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
