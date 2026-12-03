using System;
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

            public string checking;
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
        }
    }
}
