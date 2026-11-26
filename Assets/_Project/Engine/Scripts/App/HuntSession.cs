using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// The play session both games run on: it owns the AR and desktop inputs, the field, the round and the battle,
    /// and calls the game's front end at the points a game may decide. One class in several files:
    /// this file holds what the session keeps (scene references, hooks for the front end, state); the others hold
    /// what it does - HuntSessionStartup, HuntSessionFrame, HuntSessionFlow, HuntSessionField, HuntSessionLayers
    /// and HuntSessionTools.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed partial class HuntSession : MonoBehaviour
    {
        public GameSettings settings;
        public ArHunt.GameIdentity gameIdentity;
        public ArHunt.IGameFrontEnd FrontEnd { get; set; }
        public System.Func<FloorGrid, int, MonsterDefinition> SelectMonster;
        public System.Func<HuntRound, bool> CanStartHunt;
        public event System.Action<HuntRound> HuntStarted;
        public System.Func<PlayerBattleSettings, PlayerBattleSettings> PlayerRules;
        public System.Func<MonsterDefinition, int, LootTable> BattleDrops;
        public System.Func<MonsterDefinition, int, BattleElements> BattleElementRules;
        public System.Func<AttackSpellDefinition, bool> SpellAvailable;

        /// <summary>Whether camera gestures may feed battle combos. Null allows them; button input and hand rendering are independent.</summary>
        public System.Func<bool> CameraSignsAllowed;
        public System.Func<string, string> BattleResultText;
        public System.Func<string, string> HuntResultText;
        public System.Func<bool> CanRetryBoss;
        public System.Func<string> BossRetryHint;
        public System.Func<string> HuntRetryHint,
            HuntRetryText,
            BossRetryText;
        public System.Action<string> BossRestarted;

        /// <summary>Items a round starts with (owned stock in a product). Null or a null result keeps the fixed loadout.</summary>
        public System.Func<HuntInventory> HuntInventorySource;

        /// <summary>Optional product wording for shared prompts, keyed by the default text. Null result keeps the default.</summary>
        public System.Func<string, string> Wording;

        /// <summary>Credit lines for assets only this product uses; appended to the shared credits in settings.</summary>
        public string ExtraCredits;

        /// <summary>A product's complete credits, shown instead of the shared text plus ExtraCredits (a product with its own font and art lists what it really ships).</summary>
        public string ProductCredits;

        /// <summary>A line or two a product shows while the player checks the field before the hunt (what the floor is, what that means).</summary>
        public System.Func<string> FieldNote;
        public event System.Action<HuntRound, string> HuntItemUsed;

        /// <summary>The player gave the hunt up from settings (any time between leaving the opening screen and the result). Raised before the session returns to the opening screen.</summary>
        public event System.Action HuntAbandoned;

        /// <summary>A won round whose captured battle could not start (round ID). The hunt result stands on its own.</summary>
        public event System.Action<string> CapturedBattleUnavailable;
        public string StorageDirectory => gameIdentity ? gameIdentity.StorageDirectory : RecordStore.DefaultDirectory;

        public string PreferenceKey(string name) =>
            (gameIdentity ? gameIdentity.preferencePrefix : "MoleHunt") + "." + name;

        public Transform boardRoot;
        public GameObject desktopRig;
        public GameObject arRig;
        public GameObject arSession;
        public DesktopInputAdapter desktopInput;
        public ArInputAdapter arInput;
        public AudioOutput audioOutput;
        public BoardView boardView;
        public HuntHud hud;
        public HuntInputQueue Inputs { get; private set; }
        FieldLifecycle fields;
        public HuntRound Round => fields?.Round;
        public HuntSimulation Simulation => Round?.Simulation;
        public FloorGrid Grid
        {
            get => fields?.Grid;
            private set => fields.Observe(value);
        }
        public bool Desktop { get; private set; }

        /// <summary>Where the player stands and looks: the PC rig's pose or the phone's in AR.</summary>
        PlayerPose ViewerPose => Desktop ? desktopInput.Pose : arInput.Pose;

        /// <summary>The camera the player sees through: the PC rig's or the AR camera.</summary>
        Camera ViewerCamera => Desktop ? desktopInput.playerCamera : arInput.playerCamera;

        public bool Ready => Simulation != null && (Desktop || arInput.Tracking);
        public string SetupMessage => fields?.Message;

        /// <summary>The guaranteed layout (expansion stage 2) and its HolePlacementResult view for older readers.</summary>
        public FieldPreparer Preparer => fields?.Preparer;
        public PreparedField Prepared => Preparer?.Prepared;
        public HolePlacementResult Placement => Prepared?.Placement;
        PreparedField appliedField;
        public BoardFrame Frame => new BoardFrame(boardRoot.position, boardRoot.eulerAngles.y);
        public string LastInputLabel { get; private set; } = "아직 수신한 입력이 없어요.";
        public PhoneVoiceInput Sensors { get; private set; }
        public TorchOutput Torch { get; private set; }
        public FieldLighting Lighting { get; private set; }

        /// <summary>Virtual biome patches of the current field (null when the feature is off or no field exists).</summary>
        public BiomeLayout Biomes { get; private set; }
        public BiomeView BiomeView { get; private set; }
        readonly IBiomeLayoutProvider biomeProvider = new RuleBasedBiomeLayoutProvider();
        readonly SoundSlotStabilizer soundSlot = new SoundSlotStabilizer();
        public int SoundSlot => soundSlot.Current;
        bool biomesEnabled;

        HolePlacementResult biomesPlacementFor;
        int biomeShuffle;

        // Stage 4: touchable objects, their runtime states, the touch router and the input-method gate.
        public InteractiveObjectLayout Objects { get; private set; }
        FieldObjectRuntime objectRuntime;
        public IReadOnlyList<InteractiveObjectState> ObjectStates => objectRuntime.States;
        public InteractiveObjectView ObjectView { get; private set; }
        public TouchInputRouter Touch { get; private set; }

        // Stage 4: which installation the phone placement flow registers next, the sensor markers, and resync bookkeeping.
        public ToolController Tools { get; private set; }
        public InstallationKind PendingInstallation => Tools.Installation;

        // Stage 5: the field's two quests (chosen once per applied field, kept on a retry), the biome visit tracker per round, the score at the end.
        public QuestSet Quests { get; private set; }
        public BiomeVisitTracker BiomeVisits => Round?.Visits;
        public RoundScore LastScore => settlement.LastScore;

        /// <summary>One settled result per round. A future level service can deduplicate by round ID.</summary>
        public event System.Action<string, int> ExperienceRewardReady
        {
            add => settlement.ExperienceRewardReady += value;
            remove => settlement.ExperienceRewardReady -= value;
        }

        // Stage 6: the device's records; the finished round is saved the moment its score is fixed, before any reveal.
        public RecordStore Records { get; private set; }
        public RoundRecord LastRecord => settlement.LastRecord;
        public int LastRank => settlement.LastRank;
        public bool LastPersonalBest => settlement.LastPersonalBest;
        public string InputMethodName => "voice";
        readonly RoundSettlement settlement = new RoundSettlement();

        /// <summary>Live progress of the quests for the HUD; the final judgement is LastScore.</summary>
        public QuestProgress[] QuestProgress =>
            Quests == null || Round == null
                ? System.Array.Empty<QuestProgress>()
                : QuestJudge.Evaluate(Quests, Round.Events, Round.Phase == RoundPhase.Won);

        public DetectionSensorView SensorView { get; private set; }
        bool wasTracking = true,
            wasPaused;

        bool objectsEnabled;
        bool roundTicked;
        const int ObjectSeedSalt = 0x0B1EC7;
        public string LastObjectEvent => objectRuntime.LastObjectEvent;

        public bool ObjectsUsable => objectRuntime.ObjectsUsable;

        /// <summary>The hunt starts only with a registered voice word (the touch-only mode was removed 2026-11-01).</summary>
        public bool InputReady => Sensors != null && Sensors.VoiceReady;
        float BiomeLift => boardView.HoleLift + .002f;

        // The chosen layout can predate the most recent vertical anchor correction.
        FloorGrid confirmedGround;

        const int BiomeSeedSalt = 0x5B10A3;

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
        MonsterDefinition activeHuntMonster,
            capturedMonster;
        HuntRound capturedBattleRound;
        public MonsterDefinition ActiveHuntMonster => activeHuntMonster;

        /// <summary>A product may hold a caught monster's battle back for a moment (to show the catch, to fade): asked every frame until it answers false.</summary>
        public System.Func<HuntRound, bool> CapturedBattleHold;

        // The monster is chosen once per scan, when the field is confirmed (PC: when the field is prepared);
        // retries keep it, a new scan picks again. Scan previews never reselect.
        bool reselectMonster = true;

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
        readonly System.Diagnostics.Stopwatch preparerClock = new System.Diagnostics.Stopwatch();
        double pendingViewMs;
        bool snapshotRequested;
        int preparerFrame = -1;
        bool preparerFrameSlow;

        /// <summary>Whole-frame cost of field preparation (search slice + revalidation + round + coverage), for the device check.</summary>
        public double PreparerFrameMs { get; private set; }
        public double PreparerFrameMaxMs { get; private set; }
        public const double PreparerSlowFrameMs = 8;

        /// <summary>Frames measured and frames over PreparerSlowFrameMs since the scene started (device check: repeated stutter vs one spike).</summary>
        public int PreparerFrames { get; private set; }
        public int PreparerSlowFrames { get; private set; }
        float nextSlowFrameLog;
    }
}
