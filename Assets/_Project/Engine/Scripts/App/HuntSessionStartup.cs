using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>Startup: builds the session's parts in the order they depend on each other, and takes them down.</summary>
    public sealed partial class HuntSession
    {
        void OnDestroy()
        {
            if (capturedMonster)
                capturedMonster.ReleaseRuntimeCopy();
            if (settings)
                settings.ReleaseHuntSessionCopy();
        }

        void BindHuntMonster()
        {
            activeHuntMonster = settings.HuntTarget;
            boardView.ConfigureTarget(activeHuntMonster);
            var portrait = GetComponent<MonsterPortrait>();
            if (portrait)
                portrait.Initialize(activeHuntMonster.Portrait, activeHuntMonster.portrait);
        }

        void Awake()
        {
            InitializeSettings();
            SelectPlatform();
            CreateFieldLifecycle();
            CreateBoard();
            CreateFieldLayers();
            CreateInputsAndOutputs();
            ConfigurePhoneScreen();
            DecideOpening();
            FlowHud = gameObject.AddComponent<FlowHud>();
            FlowHud.app = this;
            Restart();
            UpdateHudVisibility();
        }

        // Checks the settings and takes a private copy of them, so that a session never edits the asset.
        void InitializeSettings()
        {
            if (gameIdentity)
                gameIdentity.Validate();
            settings.ValidateFoundation();
            settings.ValidateDataAssets();
            settings = settings.CreateHuntSessionCopy();
            settings.inventorySource = () => HuntInventorySource?.Invoke();
            activeHuntMonster = settings.HuntTarget;
            Pauses = new GamePauseState(() => Tools?.Paused ?? false);
            Pauses.Set(PauseReason.Manual, true);
            Preparation = new PreparationFlow(this);
        }

        void SelectPlatform()
        {
            // Platform selects adapters only; both use the same Core assembly.
            Desktop = Application.isEditor || Application.platform != RuntimePlatform.Android;
            if (!Desktop)
                Application.targetFrameRate = settings.mobileFrameRate;
            desktopRig.SetActive(Desktop);
            arRig.SetActive(!Desktop);
        }

        // The field lifecycle, and the moment it lets the game choose which monster hides in a newly confirmed field.
        void CreateFieldLifecycle()
        {
            Inputs = new HuntInputQueue();
            fields = new FieldLifecycle(settings, Inputs);
            bool selectionErrorLogged = false;
            fields.BeforeReplace = (grid, seed, confirming) =>
            {
                if (SelectMonster == null || !confirming || !reselectMonster)
                    return;
                try
                {
                    var selected = SelectMonster(grid, seed);
                    if (!selected)
                        return;
                    settings.ReplaceHuntTarget(selected);
                }
                catch (System.Exception error)
                {
                    if (!selectionErrorLogged)
                    {
                        selectionErrorLogged = true;
                        Debug.LogWarning("몬스터 선택 실패. 현재 대상을 유지합니다: " + error.Message);
                    }
                    return;
                }
                reselectMonster = false;
                BindHuntMonster();
            };
        }

        // The floor grid (a made-up one on a PC) and the board view that draws the burrows and the hunt target on it.
        void CreateBoard()
        {
            Grid = Desktop ? DesktopFloorProvider.Create(settings) : null;
            if (Desktop && settings.desktopMaterialZones)
                Grid = Grid.WithVirtualMaterials();
            if (Desktop)
                desktopInput.Initialize(settings, Frame);
            boardView.SetViewer(ViewerCamera.transform);
            boardView.HoleLift = Desktop || !settings.arOcclusion ? 0 : settings.holeOcclusionLift;
            gameObject.AddComponent<MonsterPortrait>();
            BindHuntMonster();
            boardView.Initialize(Grid, settings.debugInitiallyVisible, settings.contactShadowDiameter);
        }

        // Lighting, biome patches and interactive objects: what is drawn on the field besides the board.
        void CreateFieldLayers()
        {
            Lighting = gameObject.AddComponent<FieldLighting>();
            Lighting.Initialize(
                settings,
                Desktop ? null : arInput.playerCamera.GetComponent<UnityEngine.XR.ARFoundation.ARCameraManager>(),
                boardRoot
            );
            Lighting.SetGrid(Grid);
            BiomeView = new GameObject("Biome patches").AddComponent<BiomeView>();
            BiomeView.transform.SetParent(boardRoot, false);
            BiomeView.Initialize();
            ObjectView = new GameObject("Touch objects").AddComponent<InteractiveObjectView>();
            ObjectView.transform.SetParent(boardRoot, false);
            ObjectView.Initialize();
            ObjectView.SetFeedbackCamera(ViewerCamera);
            objectRuntime = new FieldObjectRuntime(
                () =>
                    new FieldObjectContext(
                        Objects,
                        Round,
                        ViewerPose,
                        BiomesEnabled,
                        settings.objectTouchRange,
                        settings.objectRetapSeconds,
                        settings.objectObstacleMargin
                    ),
                ObjectView,
                Inputs,
                (point, clip, channel, volume) => audioOutput.PlayAt(Frame, point, clip, channel, volume),
                boardView.ShowRequest
            );
            // The layers take both switches from the settings; a change of biomes resets the movement sound's slot.
            Layers = new FieldLayers(
                settings,
                BiomeView,
                ObjectView,
                objectRuntime,
                () => new FieldLayerContext(Grid, confirmedGround, Placement, Round, BiomeLift),
                soundSlot.Reset
            );
        }

        // Touch, voice, depth and floor scanning in; sound, torch and haptics out; then the tools and the battle that use them.
        // Order matters: Depth is created before Tools and the hand foreground before the boss battle, which subscribe to them.
        void CreateInputsAndOutputs()
        {
            Touch = gameObject.AddComponent<TouchInputRouter>();
            Touch.Initialize(this);
            Records = new RecordStore(StorageDirectory);
            Records.Load();
            if (Records.LastError != null)
                Debug.LogWarning("[Record] " + Records.LastError);
            SensorView = new GameObject("Detection sensors").AddComponent<DetectionSensorView>();
            SensorView.transform.SetParent(boardRoot, false);
            SensorView.Initialize(boardView, p => Depth ? Depth.OutlineAt(p) : null);
            audioOutput.Initialize(settings);
            audioOutput.SetBiomes(settings.biomeDefinitions);
            audioOutput.Listener = ViewerCamera.transform;
            Sensors = gameObject.AddComponent<PhoneVoiceInput>();
            Sensors.Initialize(this);
            Torch = gameObject.AddComponent<TorchOutput>();
            Torch.Initialize(
                settings,
                Desktop ? null : arInput.playerCamera.GetComponent<UnityEngine.XR.ARFoundation.ARCameraManager>()
            );
            Depth = gameObject.AddComponent<PhoneDepthInput>();
            Depth.Initialize(this);
            Tools = new ToolController(
                () =>
                    new ToolContext(
                        Round,
                        ViewerPose,
                        ViewerCamera,
                        Frame,
                        !Opening && !BossActive && (Desktop || arInput.Tracking) && !Pauses.Suspended,
                        settings.obstacleScanRange,
                        settings.obstacleRadius
                    ),
                Inputs,
                Depth.MeasureOutline,
                Depth.RememberOutline,
                () => Depth.DepthTimestamp,
                DiscardInputs
            );
            Tools.ItemUsed = (round, id) => HuntItemUsed?.Invoke(round, id);
            boardView.ObstacleOutline = Depth.OutlineAt;
            Haptics = gameObject.AddComponent<HapticOutput>();
            Haptics.Initialize(settings);
            Haptics.MovementAudio = audioOutput;
            FloorScanner = gameObject.AddComponent<ArFloorScanner>();
            FloorScanner.Initialize(this);
            HandForeground = gameObject.AddComponent<ArHandForeground>();
            HandForeground.Initialize(this);
            Boss = gameObject.AddComponent<BossBattleController>();
            Boss.Initialize(this);
            gameObject.AddComponent<FieldPerformance>().Initialize(this);
            MaterialTrial = gameObject.AddComponent<VirtualMaterialTrial>();
            MaterialTrial.Initialize(this);
        }

        void ConfigurePhoneScreen()
        {
            if (!Desktop)
                boardView.SetCameraBackground(true);
            if (!Desktop)
            {
                Screen.orientation = ScreenOrientation.Portrait;
                hud.enabled = false;
                var phoneHud = gameObject.AddComponent<PhoneTestHud>();
                phoneHud.app = this;
                phoneHud.scanTab = true;
                phoneHud.enabled = false;
                FloorScanner.ProbeObserved += phoneHud.RecordFloorProbe;
            }
        }

        // The AR Session object is activated once, here, after the opening decides whether the ARSession component
        // starts. Deactivating the object while ARSession is checking ARCore availability kills its Initialize coroutine;
        // the static ARSession.state then stays CheckingAvailability and the next enable makes ARSession disable itself
        // (pausing the ARCore session right after the camera opened).
        void DecideOpening()
        {
            Opening = !settings.skipOpening;
            // The opening is opaque and needs no tracking: the AR session (camera + tracking) waits for the scan.
            // Only the ARSession component is toggled (never the object): disabling a component keeps its coroutines.
            if (!Desktop)
            {
                ArSession.enabled = !Opening;
                arSession.SetActive(true);
            }
        }

        void Start()
        {
            if (!Opening)
                BeginScanning();
        }
    }
}
