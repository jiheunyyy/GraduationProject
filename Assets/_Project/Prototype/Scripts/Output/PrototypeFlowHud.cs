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
        static readonly string[] StepNames = { "필드 스캔", "음성 등록", "몰이 시작" };
        public const string GameTitle = "두더지 몰이";
        /// <summary>How to play, one line per numbered step on the opening screen.</summary>
        public static readonly string[] HowToPlay =
        {
            "소리의 방향과 거리를 이용해 두더지를 찾습니다.",
            "두더지는 숨이 차면 가까운 굴로 나옵니다.",
            "장애물을 등록해 길을 막고,\n목소리로 덫 굴까지 유도합니다.",
            "다른 굴로 나오면 손전등을 사용해 몰이를 이어갑니다."
        };

        void Update()
        {
            if (!app || app.Opening || app.Desktop || app.DiagnosticsOpen || app.FloorScanner.Frozen || !app.arInput.Tracking) return;
            int count = app.FloorScanner.ObservedCount;
            if (count == 0) { checkedCells = -1; ScanConfirmed = false; return; }
            if (count == checkedCells || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 1;
            if (app.FloorScanner.Area < app.settings.minimumArea) return;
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
        public void ResetConfirmation() { ScanConfirmed = false; checkedCells = -1; }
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
                return !ScanDone || !ScanConfirmed ? 0 : !app.Sensors.VoiceReady ? 1 : 2;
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
        }

        void DrawPreparation(float w, float h)
        {
            int step = Step;
            var header = new Rect(20, CozyGui.SafeTop, w - 40 - 76, 96);
            CozyGui.Card(header);
            CozyGui.Steps(new Rect(header.x + 6, header.y + 12, header.width - 12, 72), StepNames, step);
            if (CozyGui.IconButton(new Rect(w - 84, CozyGui.SafeTop + 16, 64, 64), CozyIcon.Gear, CozyGui.Cream, CozyGui.CreamEdge)) app.SetDiagnostics(true);
            if (app.boardView.DebugVisible && CozyGui.IconButton(new Rect(w - 84, CozyGui.SafeTop + 92, 64, 64), CozyIcon.Bug, CozyGui.Leaf, CozyGui.LeafDark)) app.ToggleDebug();
            if (step == 0) DrawScanStep(w, h);
            else if (step == 1) DrawVoiceStep(w, h);
            else DrawReadyStep(w, h);
            CozyGui.Text(new Rect(w * .5f - 20, h * .45f - 30, 40, 60), "+", 40, Color.white, TextAnchor.MiddleCenter, true);
        }

        void DrawScanStep(float w, float h)
        {
            var scan = app.FloorScanner;
            var card = new Rect(20, h - CozyGui.SafeBottom - 278, w - 40, 278);
            CozyGui.Card(card);
            float x = card.x + 26, cw = card.width - 52;
            CozyGui.Text(new Rect(x, card.y + 16, cw - 80, 44), "필드를 천천히 스캔합니다", 30, CozyGui.Ink, TextAnchor.MiddleLeft, true);
            if (CozyGui.IconButton(new Rect(card.xMax - 84, card.y + 12, 64, 64), CozyIcon.Refresh, CozyGui.Sky, CozyGui.SkyDark)) { app.NewScan(); checkedCells = -1; ScanConfirmed = false; }
            string hint = !app.arInput.BoardPlaced ? app.arInput.Status
                : !app.arInput.Tracking ? "위치를 다시 찾고 있습니다"
                : scan.TooFast ? "휴대폰을 천천히 움직이십시오."
                : scan.Area < app.settings.minimumArea ? "바닥이 보이게 비춰 주십시오"
                : !scan.PlayAreaReady ? scan.CoverageHint
                : !ScanDone ? app.SetupMessage ?? "굴 자리를 고르는 중입니다"
                : "스캔 조건을 충족했습니다. 완료 버튼을 누르십시오.";
            CozyGui.Text(new Rect(x, card.y + 62, cw, 34), hint, 22, scan.TooFast ? CozyGui.PeachDark : CozyGui.InkSoft, TextAnchor.MiddleLeft);
            float area = scan.Area, need = app.settings.minimumArea;
            CozyGui.Progress(new Rect(x, card.y + 102, cw, 32), CozyIcon.Floor, area / need, $"{area:F1}/{need:F0}㎡", CozyGui.Sky);
            CozyGui.Progress(new Rect(x, card.y + 146, cw, 32), CozyIcon.Floor, scan.PlayCoverage / .9f,
                $"굴·연결 길 {scan.PlayCoverage:P0}", CozyGui.Sun, 230);
            // The player decides when the field is good enough; grey until the scan conditions are met.
            if (CozyGui.Primary(new Rect(x, card.y + 194, cw, 64), "결정", ScanDone, CozyIcon.Check)) ConfirmScan();
        }
        public void ConfirmScan() { if (ScanDone) { ScanConfirmed = true; app.FloorScanner.Freeze(); } }

        void DrawVoiceStep(float w, float h)
        {
            var sensors = app.Sensors;
            var card = new Rect(20, h - CozyGui.SafeBottom - 244, w - 40, 244);
            CozyGui.Card(card);
            float x = card.x + 20, cw = card.width - 40;
            CozyGui.Mole(new Rect(x + 8, card.y + 32, 100, 100), card);
            if (sensors.Enrolling)
            {
                CozyGui.Text(new Rect(x + 150, card.y + 22, cw - 240, 44), "음성을 입력받고 있습니다.", 30, CozyGui.Ink, TextAnchor.MiddleLeft, true);
                string say = sensors.RecentlyMissed ? "음성을 인식하지 못했습니다. 다시 말하십시오." : "등록할 단어를 명확하게 말하십시오.";
                CozyGui.Text(new Rect(x + 150, card.y + 66, cw - 150, 70), say, 22, sensors.RecentlyMissed ? CozyGui.PeachDark : CozyGui.InkSoft, TextAnchor.UpperLeft);
                if (CozyGui.IconButton(new Rect(card.xMax - 84, card.y + 14, 64, 64), CozyIcon.Close, CozyGui.Disabled, CozyGui.DisabledDark)) sensors.CancelEnrollment();
                // Mic bubble: breathes while waiting, turns green while speech is heard.
                float pulse = 56;
                var centre = new Vector2(card.center.x, card.y + 196);
                CozyGui.Circle(new Rect(centre.x - pulse * .5f - 10, centre.y - pulse * .5f - 10, pulse + 20, pulse + 20), new Color(1, 1, 1, .85f));
                CozyGui.Circle(new Rect(centre.x - pulse * .5f, centre.y - pulse * .5f, pulse, pulse), sensors.SpeechActive ? CozyGui.Leaf : CozyGui.Peach);
                CozyIcons.Draw(new Rect(centre.x - 28, centre.y - 28, 56, 56), CozyIcon.Mic, Color.white);
                return;
            }
            CozyGui.Text(new Rect(x + 150, card.y + 22, cw - 150, 44), "음성 등록", 30, CozyGui.Ink, TextAnchor.MiddleLeft, true);
            CozyGui.Text(new Rect(x + 150, card.y + 66, cw - 150, 40), "몰이에 사용할 단어를 등록합니다.", 22, CozyGui.InkSoft, TextAnchor.UpperLeft);
            // The word heard last (or saved earlier), confirmed with 결정.
            string candidate = sensors.Candidate;
            bool has = !string.IsNullOrEmpty(candidate);
            var pill = new Rect(x + 150, card.y + 104, Mathf.Min(cw - 150, 300), 44);
            CozyGui.Box(pill, has ? new Color32(226, 243, 214, 255) : new Color32(240, 232, 214, 255));
            CozyIcons.Draw(new Rect(pill.x + 10, pill.y + 7, 30, 30), CozyIcon.Mic, has ? CozyGui.LeafDark : CozyGui.InkSoft);
            CozyGui.Text(new Rect(pill.x + 48, pill.y, pill.width - 54, pill.height), has ? $"‘{Short(First(candidate))}’" : "미등록",
                22, has ? CozyGui.LeafDark : CozyGui.InkSoft, TextAnchor.MiddleLeft, true);
            float main = cw * .58f;
            if (CozyGui.Primary(new Rect(x, card.y + 160, main, 64), "말하기", true, CozyIcon.Mic)) sensors.BeginEnrollment();
            if (CozyGui.Secondary(new Rect(x + main + 16, card.y + 160, cw - main - 16, 64), "결정", has, CozyIcon.Check)) sensors.ConfirmCandidate();
        }

        void DrawReadyStep(float w, float h)
        {
            var sensors = app.Sensors;
            var card = new Rect(20, h - CozyGui.SafeBottom - 216, w - 40, 216);
            CozyGui.Card(card);
            float x = card.x + 20, cw = card.width - 40;
            CozyGui.Mole(new Rect(x + 8, card.center.y - 50, 100, 100), card);
            CozyGui.Text(new Rect(x + 140, card.y + 18, cw - 300, 44), "준비 완료", 32, CozyGui.Ink, TextAnchor.MiddleLeft, true);
            var pill = new Rect(x + 140, card.y + 72, Mathf.Min(cw - 300, 260), 48);
            CozyGui.Box(pill, new Color32(226, 243, 214, 255));
            CozyIcons.Draw(new Rect(pill.x + 10, pill.y + 8, 32, 32), CozyIcon.Mic, CozyGui.LeafDark);
            CozyGui.Text(new Rect(pill.x + 50, pill.y, pill.width - 56, pill.height), $"‘{Short(First(sensors.Keyword.Keyword))}’", 24, CozyGui.LeafDark, TextAnchor.MiddleLeft, true);
            if (CozyGui.IconButton(new Rect(card.xMax - 160, card.y + 16, 64, 64), CozyIcon.Mic, CozyGui.Sky, CozyGui.SkyDark)) sensors.BeginEnrollment();
            if (CozyGui.IconButton(new Rect(card.xMax - 84, card.y + 16, 64, 64), CozyIcon.Refresh, CozyGui.Sky, CozyGui.SkyDark)) { app.NewScan(); checkedCells = -1; ScanConfirmed = false; }
            bool canStart = app.Round != null && app.Round.CanStart && (app.Desktop || app.arInput.Tracking);
            if (CozyGui.Warm(new Rect(x + 140, card.y + 132, cw - 140, 64), "몰이 시작", canStart, CozyIcon.Play)) StartFromScan();
        }
        static string First(string phrase) { int comma = phrase.IndexOf(','); return comma < 0 ? phrase : phrase.Substring(0, comma); }
        static string Short(string text) => text.Length <= 8 ? text : text.Substring(0, 7) + "…";

    }
}
