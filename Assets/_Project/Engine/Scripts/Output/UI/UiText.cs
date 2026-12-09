using System;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// Every sentence the engine's screens show, as data: a product has one of these and its settings name it.
    /// The screens decide when a line is shown and fill in its numbers ({0}, {1}: each field says what they are);
    /// what the line says is written in the asset and nowhere in code, so a product words its own game.
    /// </summary>
    [CreateAssetMenu(menuName = "AR Hunt/UI Text")]
    public sealed class UiText : ScriptableObject
    {
        [Header("공통")]
        public Common common = new Common();

        [Header("설정")]
        public Settings settings = new Settings();

        [Header("첫 화면")]
        public Home home = new Home();

        [Header("준비 단계")]
        public Flow flow = new Flow();

        [Header("필드 스캔")]
        public Scan scan = new Scan();

        [Header("음성 등록")]
        public Voice voice = new Voice();

        [Header("몰이 시작")]
        public Start start = new Start();

        [Header("몰이 화면")]
        public Hunt hunt = new Hunt();

        [Header("설치와 철거")]
        public Tools tools = new Tools();

        [Header("입력 결과")]
        public InputResult inputResult = new InputResult();

        [Header("필드 오브젝트")]
        public Objects objects = new Objects();

        [Header("인벤토리")]
        public Inventory inventory = new Inventory();

        [Header("몰이 결과")]
        public Result result = new Result();

        [Header("내 기록")]
        public Records records = new Records();

        [Header("보스전")]
        public Battle battle = new Battle();

        [TextArea(2, 11), Tooltip("설정의 출처 칸에 그대로 나옵니다. 한 줄에 한 갈래씩 적습니다.")]
        public string credits;

        /// <summary>The areas a quest sends the player to, each marked once entered; null for a quest that names none.</summary>
        public string QuestAreas(QuestProgress progress)
        {
            if (progress.Visited == null)
                return null;
            var ids = progress.Quest.BiomeIds;
            var parts = new string[ids.Length];
            for (int i = 0; i < ids.Length; i++)
                parts[i] = string.Format(
                    progress.Visited[i] ? hunt.areaVisited : hunt.areaUnvisited,
                    progress.Quest.BiomeName(ids[i], records.unknownArea)
                );
            return string.Join("  ", parts);
        }

        /// <summary>Words more than one screen uses.</summary>
        [Serializable]
        public sealed class Common
        {
            public string cancel;
            public string records;
            public string home;
            public string paused;
            public string retry;
            public string cannotStart;
            public string trackingLost;
        }

        /// <summary>The settings card and its confirmations.</summary>
        [Serializable]
        public sealed class Settings
        {
            public string title;
            public string sound;
            public string haptics;
            public string on;
            public string off;
            public string creditsTitle;
            public string giveUpBattle;
            public string giveUp;
            public string retryRound;
            public string retryScan;
            public string goHome;
            public string retry;
            public string developerScreen;
        }

        /// <summary>The opening screen.</summary>
        [Serializable]
        public sealed class Home
        {
            [Tooltip("{0}은 몰이 대상의 이름입니다.")]
            public string title;

            [Tooltip("첫 화면의 번호 붙은 놀이 방법입니다. 한 줄에 한 단계씩 적습니다.")]
            public string[] howToPlay;

            [TextArea(2, 3)]
            public string extra;

            [TextArea(2, 3)]
            public string safety;

            public string start;
            public string boss;
            public string exitAgain;
        }

        /// <summary>The steps between the opening screen and the hunt.</summary>
        [Serializable]
        public sealed class Flow
        {
            [Tooltip("준비 단계의 이름입니다. 스캔, 음성, 시작 순서입니다.")]
            public string[] steps;
        }

        /// <summary>The floor scan step.</summary>
        [Serializable]
        public sealed class Scan
        {
            public string title;
            public string done;

            [TextArea(2, 3)]
            public string resetConfirm;

            public string reset;
            public string dark;
            public string tooFast;

            [TextArea(2, 3)]
            public string scannedMax;

            public string scanned;

            [Tooltip("{0}은 스캔한 넓이입니다.")]
            public string area;

            [TextArea(2, 3), Tooltip("{0}은 스캔한 넓이, {1}은 준비된 굴 개수입니다.")]
            public string areaWithHoles;

            [Header("스캔 안내")]
            public string hintWider;

            [TextArea(2, 3), Tooltip("{0}은 준비된 굴 개수, {1}은 확인 중인 굴 개수입니다.")]
            public string hintPreparedChecking;

            [TextArea(2, 3), Tooltip("{0}은 준비된 굴 개수입니다.")]
            public string hintPreparedGrow;

            [TextArea(2, 3), Tooltip("{0}은 준비된 굴 개수입니다.")]
            public string hintPreparedDone;

            [Tooltip("{0}은 확인 중인 굴 개수입니다.")]
            public string hintChecking;
            public string hintSideways;

            /// <summary>The scan card's guidance for a readiness state, with the burrow counts filled in.</summary>
            public string Hint(ScanHint hint, int prepared, int target) =>
                hint switch
                {
                    ScanHint.ScanWider => hintWider,
                    ScanHint.PreparedChecking => string.Format(hintPreparedChecking, prepared, target),
                    ScanHint.PreparedCanGrow => string.Format(hintPreparedGrow, prepared),
                    ScanHint.PreparedDone => string.Format(hintPreparedDone, prepared),
                    ScanHint.Checking => string.Format(hintChecking, target),
                    _ => hintSideways,
                };

            public string checking;

            [Header("기준점 정하기")]
            public string setupCamera;
            public string setupTracking;
            public string setupFindSurface;
            public string setupSurfaceFound;
            public string setupFloorBelow;
            public string setupFloorFound;
            public string setupPlaced;
            public string setupFailed;

            /// <summary>The scan card's line while the board has no anchor yet.</summary>
            public string Setup(BoardSetup setup) =>
                setup switch
                {
                    BoardSetup.WaitingForTracking => setupTracking,
                    BoardSetup.FindSurface => setupFindSurface,
                    BoardSetup.SurfaceFound => setupSurfaceFound,
                    BoardSetup.FindingFloorBelow => setupFloorBelow,
                    BoardSetup.FloorBelowFound => setupFloorFound,
                    BoardSetup.Placed => setupPlaced,
                    BoardSetup.PlacementFailed => setupFailed,
                    _ => setupCamera,
                };

            [Header("더 비출 곳")]
            public string coverWider;
            public string coverBehind;
            public string coverLeft;
            public string coverRight;
            public string coverAhead;
            public string tooScattered;

            [Header("굴 배치 실패")]
            public string failedAreaShort;
            public string failedSearch;

            /// <summary>The scan card's line for why no layout came of the last attempt; null when there is nothing to say.</summary>
            public string Failure(PreparationFailure failure) =>
                failure switch
                {
                    PreparationFailure.AreaShort => failedAreaShort,
                    PreparationFailure.SearchFailed => failedSearch,
                    _ => null,
                };
        }

        /// <summary>The step that registers the word, and the voice check.</summary>
        [Serializable]
        public sealed class Voice
        {
            public string sayIt;
            public string listening;
            public string notHeard;
            public string sayTheWord;
            public string registerWord;
            public string tryAgain;

            [Tooltip("{0}은 시험하는 초입니다.")]
            public string tryForSeconds;

            public string title;
            public string heard;
            public string unregistered;
            public string hearingSpeech;
            public string speak;
            public string confirm;
            public string checkTitle;
            public string openSettings;
            public string retry;

            [Header("시험")]
            public string practiceHeard;
            public string practiceRetry;
            public string practiceSayAgain;

            [Header("음성 인식 문제")]
            public string needPermission;
            public string unsupportedDevice;
            public string serviceUnavailable;
            public string languageMissing;
            public string startFailed;
            public string settingsUnopened;

            /// <summary>What to do about a voice problem; null when there is none.</summary>
            public string Guidance(VoiceIssue issue) =>
                issue switch
                {
                    VoiceIssue.Permission => needPermission,
                    VoiceIssue.UnsupportedDevice => unsupportedDevice,
                    VoiceIssue.ServiceUnavailable => serviceUnavailable,
                    VoiceIssue.LanguageMissing => languageMissing,
                    VoiceIssue.StartFailed => startFailed,
                    _ => null,
                };
        }

        /// <summary>The start step: the prepared layout and the start button.</summary>
        [Serializable]
        public sealed class Start
        {
            public string title;
            public string checking;
            public string noLayout;
            public string rearrange;

            [Tooltip("{0}은 굴 개수입니다.")]
            public string holes;

            [Tooltip("{0}은 바이옴 개수입니다.")]
            public string biomes;

            public string rearranging;
            public string sameLayout;
        }

        /// <summary>The hunt screen: notes under the status bar and the aim hints.</summary>
        [Serializable]
        public sealed class Hunt
        {
            public string confirmTitle;
            public string shine;
            public string trapEscaped;
            public string exhausted;
            public string shineNow;

            [TextArea(2, 3), Tooltip("{0}은 손전등이 닿는 거리입니다.")]
            public string comeCloser;

            public string aimAtHole;

            [Tooltip("{0}은 달성한 퀘스트 수, {1}은 전체 수입니다.")]
            public string quests;

            [Tooltip("퀘스트가 가라는 지역 가운데 다녀온 곳입니다. {0}은 지역 이름입니다.")]
            public string areaVisited;

            [Tooltip("아직 가지 않은 곳입니다. {0}은 지역 이름입니다.")]
            public string areaUnvisited;
        }

        /// <summary>Placing and removing obstacles and sensors.</summary>
        [Serializable]
        public sealed class Tools
        {
            public string placeSensorTitle;
            public string placeObstacleTitle;
            public string checkingResult;
            public string onlyWhilePlaying;
            public string aimAtBase;
            public string registering;
            public string registerHere;
            public string installOrRemove;
            public string install;
            public string obstacle;
            public string obstacleHint;
            public string sensor;
            public string sensorHint;
            public string removeThis;
            public string remove;
            public string aimToRemove;
            public string recoverTracking;
            public string aimAtInstalled;
            public string canRemove;
            public string clearThenRemove;

            [Tooltip("{0}은 설치한 수, {1}은 설치할 수 있는 수입니다.")]
            public string installed;

            [Tooltip("{0}은 조준이 닿는 거리(m)입니다.")]
            public string aimWithin;
            public string confirmOutline;
            public string checkingOutline;
            public string confirming;
            public string registrationCancelled;
            public string registeredNoOutline;

            [Tooltip("{0}은 장애물 번호입니다.")]
            public string obstacleNamed;

            [Tooltip("{0}은 센서 번호입니다.")]
            public string sensorNamed;
        }

        /// <summary>
        /// What became of something the player did: the sentence for each reason the rules give (see InputReason).
        /// </summary>
        [Serializable]
        public sealed class InputResult
        {
            [Tooltip("음성이 통했을 때입니다. {0}은 몬스터 이름입니다.")]
            public string scared;

            [Tooltip("음성은 들었지만 통하지 않았을 때입니다. {0}은 아래 이유 가운데 하나입니다.")]
            public string heardBut;
            public string heard;
            public string voicePaused;

            [Header("이유")]
            public string notTaken;
            public string notPlaying;
            public string invalidPosition;
            public string cancelled;
            public string surfaced;
            public string exhausted;
            public string startled;
            public string tooFar;

            [Header("장애물")]
            public string obstacleRegistered;
            public string obstacleOutsideBoard;
            public string obstacleLimit;
            public string obstacleNearHole;
            public string obstacleOccupied;
            public string obstacleIsolating;

            [Header("센서")]
            [Tooltip("{0}은 센서 번호입니다.")]
            public string sensorDetecting;

            [Tooltip("{0}은 센서 번호입니다.")]
            public string sensorWaiting;
            public string sensorOutsideBoard;

            [Tooltip("{0}은 함께 둘 수 있는 센서 수입니다.")]
            public string sensorLimit;
            public string sensorOccupied;

            /// <summary>The sentence for a reason, with its number filled in; null when there is nothing to say.</summary>
            public string Reason(InputReason reason, int number = 0) =>
                reason switch
                {
                    InputReason.NotTaken => notTaken,
                    InputReason.NotPlaying => notPlaying,
                    InputReason.InvalidPosition => invalidPosition,
                    InputReason.Cancelled => cancelled,
                    InputReason.Surfaced => surfaced,
                    InputReason.Exhausted => exhausted,
                    InputReason.Startled => startled,
                    InputReason.TooFar => tooFar,
                    InputReason.ObstacleRegistered => obstacleRegistered,
                    InputReason.ObstacleOutsideBoard => obstacleOutsideBoard,
                    InputReason.ObstacleLimit => obstacleLimit,
                    InputReason.ObstacleNearHole => obstacleNearHole,
                    InputReason.ObstacleOccupied => obstacleOccupied,
                    InputReason.ObstacleIsolating => obstacleIsolating,
                    InputReason.SensorDetecting => string.Format(sensorDetecting, number),
                    InputReason.SensorWaiting => string.Format(sensorWaiting, number),
                    InputReason.SensorOutsideBoard => sensorOutsideBoard,
                    InputReason.SensorLimit => string.Format(sensorLimit, number),
                    InputReason.SensorOccupied => sensorOccupied,
                    _ => null,
                };
        }

        /// <summary>The label over a field object that was touched.</summary>
        [Serializable]
        public sealed class Objects
        {
            public string comeCloser;

            [Tooltip("{0}은 다시 쓸 수 있을 때까지 남은 초입니다.")]
            public string cooldown;
            public string depleted;
            public string unavailable;
            public string lures;
            public string scares;

            [Tooltip("{0}은 효과가 닿는 거리(m)입니다.")]
            public string reach;

            [Tooltip("{0}은 남은 사용 횟수입니다.")]
            public string usesLeft;
        }

        /// <summary>The items carried into a hunt.</summary>
        [Serializable]
        public sealed class Inventory
        {
            public string title;
            public string empty;
            public string pausedHint;

            [Tooltip("{0}은 효과가 남은 초입니다.")]
            public string remaining;

            [Tooltip("{0}은 효과가 남은 초입니다.")]
            public string inUse;

            public string tapForDetail;
            public string use;

            [Header("부르는 아이템을 쓴 뒤의 알림")]
            public string lureActive;
            public string lureUnheard;
            public string lureStartled;
            public string lureExhausted;
            public string lureUnreachable;

            /// <summary>What to tell the player about the last item use; null when there is nothing to say.</summary>
            public string Note(ItemNote note) =>
                note switch
                {
                    ItemNote.LureActive => lureActive,
                    ItemNote.LureUnheard => lureUnheard,
                    ItemNote.LureStartled => lureStartled,
                    ItemNote.LureExhausted => lureExhausted,
                    ItemNote.LureUnreachable => lureUnreachable,
                    _ => null,
                };
        }

        /// <summary>The result of a hunt; the records read the same lines.</summary>
        [Serializable]
        public sealed class Result
        {
            public string won;
            public string ended;
            public string caught;
            public string escaped;
            public string captureScore;
            public string captureFailed;

            [TextArea(2, 3), Tooltip("{0}은 시간의 이름(포획 시간, 플레이 시간), {1}은 걸린 시간입니다.")]
            public string total;

            public string captureTime;
            public string playTime;

            [Tooltip("{0}은 점수입니다.")]
            public string points;

            public string noRankOnFail;

            [TextArea(2, 3), Tooltip("{0}은 굴 개수입니다.")]
            public string personalBest;

            [Tooltip("{0}은 굴 개수, {1}은 순위입니다.")]
            public string rank;

            [Tooltip("{0}은 굴 개수입니다.")]
            public string outOfRank;

            public string achieved;
            public string notAchieved;
        }

        /// <summary>The records panel.</summary>
        [Serializable]
        public sealed class Records
        {
            public string recent;

            [Tooltip("{0}은 굴 개수입니다.")]
            public string holeTab;

            public string empty;
            public string emptyForCount;
            public string success;
            public string failure;

            [Tooltip("{0}은 순위입니다.")]
            public string rank;

            [TextArea(2, 3), Tooltip("{0}은 점수, {1}은 시간의 이름(포획, 플레이), {2}는 걸린 시간입니다.")]
            public string rowScore;

            public string capture;
            public string play;

            [Tooltip("{0}은 굴 개수입니다.")]
            public string holes;

            public string justNow;

            [TextArea(2, 3)]
            public string storageNote;

            public string touchOnly;
            public string voice;
            public string unknownQuest;
            public string unknownArea;

            [Tooltip("기록한 시각의 오전과 오후입니다.")]
            public string am;
            public string pm;

            [Header("기록 파일 문제")]
            public string problemRead;
            public string problemSetAside;
            public string problemRecovered;
            public string problemSave;

            /// <summary>What to tell about the record file; null when it is fine.</summary>
            public string Problem(RecordProblem problem) =>
                problem switch
                {
                    RecordProblem.ReadFailed => problemRead,
                    RecordProblem.SetAside => problemSetAside,
                    RecordProblem.Recovered => problemRecovered,
                    RecordProblem.SaveFailed => problemSave,
                    _ => null,
                };

            [Tooltip("{0}은 지역 이름들입니다.")]
            public string visitAreas;

            [TextArea(2, 4), Tooltip("{0}은 손전등, {1}은 음성, {2}는 물건 효과, {3}은 모두 더한 횟수입니다.")]
            public string stimuli;

            [TextArea(2, 3), Tooltip("{0}은 설치, {1}은 해제, {2}는 길이 바뀐 횟수입니다.")]
            public string obstacles;

            [TextArea(2, 3), Tooltip("{0}은 설치, {1}은 해제, {2}는 감지한 횟수입니다.")]
            public string sensors;

            [TextArea(2, 3), Tooltip("{0}은 배치 시드, {1}은 기록 형식, {2}는 점수 규칙의 판 번호입니다.")]
            public string technical;
        }

        /// <summary>The boss battle screen.</summary>
        [Serializable]
        public sealed class Battle
        {
            [Tooltip("{0}은 상대의 이름, {1}은 턴 수입니다.")]
            public string turnTitle;

            public string monster;
            public string boss;
            public string me;
            public string captureWon;
            public string won;
            public string captureLost;
            public string lost;
            public string toHuntResult;
            public string back;
            public string waitingTracking;
            public string blocked;

            [Tooltip("{0}은 준 피해량입니다.")]
            public string damage;
            public string miss;

            [Tooltip("속성이 잘 통했을 때 피해 문구 뒤에 붙습니다.")]
            public string effective;

            [Tooltip("속성이 잘 통하지 않았을 때 피해 문구 뒤에 붙습니다.")]
            public string weak;

            [Header("전투 진행 알림")]
            public string showSign;
            public string comboFull;
            public string sameSign;
            public string aim;
            public string unknownSpell;
            public string comboCleared;

            [Tooltip("{0}은 쓴 마법의 이름입니다.")]
            public string attackMissed;

            [Tooltip("{0}은 쓴 마법의 이름, {1}은 맞힌 부위, {2}는 피해량입니다.")]
            public string attackHit;

            [Tooltip("상대의 다음 공격을 막았을 때 공격 결과 뒤에 붙습니다.")]
            public string blocksNext;

            [Tooltip("상대가 버텨서 공격을 막지 못했을 때 공격 결과 뒤에 붙습니다.")]
            public string braced;
            public string newCombo;
            public string attackStopped;

            [Tooltip("{0}은 공격 방향, {1}은 받은 피해량입니다.")]
            public string bossHit;

            [Tooltip("{0}은 공격 방향입니다.")]
            public string bossDodged;
            public string myTurn;

            [Header("손동작, 부위, 방향의 이름")]
            public string scissors;

            [Tooltip("한 손동작 마법이 펀치이고 테스트 안내도 주먹이라 하므로 바위가 아니라 주먹입니다.")]
            public string rock;
            public string paper;
            public string noSign;
            public string head;
            public string body;
            public string hand;
            public string foot;
            public string missedPart;
            public string left;
            public string centre;
            public string right;

            public string Sign(HandSign sign) =>
                sign switch
                {
                    HandSign.Scissors => scissors,
                    HandSign.Rock => rock,
                    HandSign.Paper => paper,
                    _ => noSign,
                };

            public string Part(BossPart part) =>
                part switch
                {
                    BossPart.Head => head,
                    BossPart.Body => body,
                    BossPart.Hand => hand,
                    BossPart.Foot => foot,
                    _ => missedPart,
                };

            public string Direction(DodgeDirection direction) =>
                direction switch
                {
                    DodgeDirection.Left => left,
                    DodgeDirection.Right => right,
                    _ => centre,
                };

            /// <summary>The battle's current notice in words; its numbers and names are read from the battle.</summary>
            public string Notice(BossBattle battle) =>
                battle.Notice switch
                {
                    BattleNotice.ComboFull => comboFull,
                    BattleNotice.SameSign => sameSign,
                    BattleNotice.Aim => aim,
                    BattleNotice.UnknownSpell => unknownSpell,
                    BattleNotice.ComboCleared => comboCleared,
                    BattleNotice.Attacked => Attacked(battle),
                    BattleNotice.NewCombo => newCombo,
                    BattleNotice.AttackStopped => attackStopped,
                    BattleNotice.BossAttacking => battle.AttackName,
                    BattleNotice.BossAttacked => string.Format(
                        battle.LastDodged ? bossDodged : bossHit,
                        Direction(battle.BossDirection),
                        battle.LastReceivedDamage
                    ),
                    BattleNotice.MyTurn => myTurn,
                    _ => showSign,
                };

            string Attacked(BossBattle battle)
            {
                string line =
                    battle.LastHitPart == BossPart.Miss
                        ? string.Format(attackMissed, battle.LastSpell)
                        : string.Format(attackHit, battle.LastSpell, Part(battle.LastHitPart), battle.LastDamage);
                return line
                    + (
                        battle.Interrupted ? blocksNext
                        : battle.InterruptRefused ? braced
                        : ""
                    );
            }
        }
    }
}
