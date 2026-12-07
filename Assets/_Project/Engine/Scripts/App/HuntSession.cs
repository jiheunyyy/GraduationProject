using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// The play session both games run on: it owns the AR and desktop inputs, the field, the round and the battle,
    /// and calls the game's front end at the points a game may decide. One class in several files:
    /// this file holds what the session keeps (scene references, hooks for the front end, state); the others hold
    /// what it does - HuntSessionStartup, HuntSessionFrame, HuntSessionFlow, HuntSessionField and
    /// HuntSessionLayers.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed partial class HuntSession : MonoBehaviour
    {
        public GameSettings settings;

        /// <summary>The running product's screen text (its settings name the asset).</summary>
        public UiText Text => settings.text;
        public ArHunt.GameIdentity gameIdentity;
        public ArHunt.IGameFrontEnd FrontEnd { get; set; }
        public IGameHudPresentation Presentation => FrontEnd as IGameHudPresentation;
        IGameRules rules = GameRules.Default;

        /// <summary>
        /// The game's decisions (see IGameRules). Never null: a scene without a game, or one whose game has left,
        /// runs on the engine's own answers.
        /// </summary>
        public IGameRules Rules
        {
            get => rules;
            set => rules = value ?? GameRules.Default;
        }

        public event System.Action<HuntRound> HuntStarted;
        public event System.Action<HuntRound, string> HuntItemUsed;

        /// <summary>A boss fight was started over (the retry button), with the encounter's ID.</summary>
        public event System.Action<string> BossRestarted;

        internal void NotifyBossRestarted(string encounterId) => BossRestarted?.Invoke(encounterId);

        /// <summary>The player gave the hunt up from settings (any time between leaving the opening screen and the result). Raised before the session returns to the opening screen.</summary>
        public event System.Action HuntAbandoned;

        public Transform boardRoot;
        public GameObject desktopRig;
        public GameObject arRig;
        public GameObject arSession;
        public DesktopInputAdapter desktopInput;
        public ArInputAdapter arInput;
        public AudioOutput audioOutput;

        // Wired in the scene like the fields above, but only the scene's setup sets them: everything else reads.
        [SerializeField]
        BoardView boardView;

        [SerializeField]
        HuntHud hud;
        public BoardView BoardView => boardView;
        public HuntHud Hud => hud;

        /// <summary>The scene's setup gives the session the view and the HUD it made for it.</summary>
        internal void Attach(BoardView view) => boardView = view;

        internal void Attach(HuntHud screen) => hud = screen;

        public HuntInputQueue Inputs { get; private set; }
        FieldLifecycle fields;
        public HuntRound Round => fields?.Round;
        public HuntSimulation Simulation => Round?.Simulation;
        public FloorGrid Grid
        {
            get => fields?.Grid;
            private set => fields.Observe(value);
        }

        /// <summary>The device this session runs on: what it can do, and the steps only it takes (see HuntPlatform).</summary>
        public HuntPlatform Platform { get; internal set; }

        /// <summary>
        /// The player's device as both platforms offer it (see IInputAdapter): the PC rig or the phone in AR. What only
        /// one platform has (the AR anchor, the mouse look) is still asked of desktopInput or arInput directly.
        /// </summary>
        public IInputAdapter Viewer => Platform.Viewer;

        /// <summary>Where the player stands and looks.</summary>
        PlayerPose ViewerPose => Viewer.Pose;

        /// <summary>The camera the player sees through.</summary>
        Camera ViewerCamera => Viewer.Camera;

        public bool Ready => Simulation != null && Viewer.Tracking;
        public string SetupMessage => fields?.Message;

        /// <summary>The guaranteed layout (expansion stage 2) and its HolePlacementResult view for older readers.</summary>
        public FieldPreparer Preparer => fields?.Preparer;
        public PreparedField Prepared => Preparer?.Prepared;
        public HolePlacementResult Placement => Prepared?.Placement;
        public BoardFrame Frame => new BoardFrame(boardRoot.position, boardRoot.eulerAngles.y);
        public string LastInputLabel { get; private set; } = "아직 수신한 입력이 없어요.";
        public PhoneVoiceInput Sensors { get; private set; }
        public TorchOutput Torch { get; private set; }
        public FieldLighting Lighting { get; private set; }

        /// <summary>The biome patches and interactive objects on the field: their layouts, switches and views.</summary>
        public FieldLayers Layers { get; private set; }

        /// <summary>Virtual biome patches of the current field (null when no field exists).</summary>
        public BiomeLayout Biomes => Layers?.Biomes;
        public BiomeView BiomeView { get; private set; }
        readonly SoundSlotStabilizer soundSlot = new SoundSlotStabilizer();
        public int SoundSlot => soundSlot.Current;

        // Stage 4: touchable objects, their runtime states, the touch router and the input-method gate.
        public InteractiveObjectLayout Objects => Layers?.Objects;
        FieldObjectRuntime objectRuntime;
        public IReadOnlyList<InteractiveObjectState> ObjectStates => objectRuntime.States;
        public InteractiveObjectView ObjectView { get; private set; }
        public TouchInputRouter Touch { get; private set; }

        /// <summary>The player's tools: what is being installed, placed or removed, and the bag.</summary>
        public ToolController Tools { get; private set; }

        // Stage 5: the field's two quests (chosen once per applied field, kept on a retry).
        public QuestSet Quests { get; private set; }

        // Stage 6: the device's records; the finished round is saved the moment its score is fixed, before any reveal.
        public RecordStore Records { get; internal set; }
        const string InputMethodName = RoundRecord.VoiceInput;

        /// <summary>
        /// The last round's settled result: its score, its record and rank, and the experience it is worth (one
        /// result per round, so a level service can deduplicate by round ID).
        /// </summary>
        public RoundSettlement Settlement { get; } = new RoundSettlement();

        /// <summary>Live progress of the quests for the HUD; the final judgement is LastScore.</summary>
        public QuestProgress[] QuestProgress =>
            Quests == null || Round == null
                ? System.Array.Empty<QuestProgress>()
                : QuestJudge.Evaluate(Quests, Round.Events, Round.Phase == RoundPhase.Won);

        public DetectionSensorView SensorView { get; private set; }
        bool wasTracking = true,
            wasPaused;

        bool roundTicked;
        public string LastObjectEvent => objectRuntime.LastObjectEvent;

        /// <summary>The hunt starts only with a registered voice word (the touch-only mode was removed 2026-11-01).</summary>
        public bool InputReady => Sensors != null && Sensors.VoiceReady;
        float BiomeLift => boardView.HoleLift + .002f;

        // The chosen layout can predate the most recent vertical anchor correction.
        FloorGrid confirmedGround;

        public PhoneDepthInput Depth { get; private set; }
        public HapticOutput Haptics { get; private set; }
        public VirtualMaterialTrial MaterialTrial { get; private set; }
        public ArFloorScanner FloorScanner { get; private set; }
        public bool Opening { get; private set; }
        UnityEngine.XR.ARFoundation.ARSession arSessionComponent;

        /// <summary>The ARSession component on the AR Session object; its enabled flag pauses and resumes the ARCore session.</summary>
        UnityEngine.XR.ARFoundation.ARSession ArSession =>
            arSessionComponent
                ? arSessionComponent
                : arSessionComponent = arSession.GetComponent<UnityEngine.XR.ARFoundation.ARSession>();
        public bool DiagnosticsOpen { get; private set; }
        public ArHandForeground HandForeground { get; private set; }
        public BossBattleController Boss { get; private set; }
        HuntTargetSelection targetSelection;
        public MonsterDefinition ActiveHuntMonster => targetSelection?.Current;

        /// <summary>The hunt target's animated portrait, which the screens of a hunt draw (CozyGui.Mole).</summary>
        public MonsterPortrait Portrait { get; private set; }
        public CapturedEncounter Capture { get; } = new CapturedEncounter();

        /// <summary>Where the controls a product's guide may point at are on the screen now.</summary>
        public UiMarks Marks { get; } = new UiMarks();

        public bool BossActive => Boss && Boss.Active;
        public GamePauseState Pauses { get; private set; }
        public PreparationFlow Preparation { get; private set; }
        public FlowHud FlowHud { get; private set; }
        int lastInputCount;
        int roundNumber;

        // Each application session starts with a fresh seed; retries keep the existing session and layout seeds.
        readonly int sessionSeed = System.Environment.TickCount & 0x3FFFFFFF;
        int Seed => sessionSeed;

        // Each "굴 다시 배치" press tries a different layout for the same scanned field.
        int layoutShuffle;
        int LayoutSeed => Seed + roundNumber + layoutShuffle * 7919;

        public bool GameplayPaused => Pauses.Paused;

        FloorGrid coverageGrid;
        PreparedField coverageField;
        bool snapshotRequested;
        readonly FieldPreparationTiming preparationTiming = new FieldPreparationTiming();


        /// <summary>Debug: how long a frame's field preparation took.</summary>
        internal FieldPreparationTiming PreparationTiming => preparationTiming;
    }
}
