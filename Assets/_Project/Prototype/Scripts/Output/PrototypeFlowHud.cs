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
            "땅속을 돌아다니는 두더지를 소리로 쫓아가 보세요.",
            "두더지는 숨이 차면 땅 위로 고개를 내밀어요.",
            "장애물과 목소리로 깜짝 놀라게 해서 덫이 놓인 굴로 몰면 승리!",
            "다른 굴로 나와도 걱정 마세요. 손전등을 비추면 다시 쏙 들어가요."
        };

        void Update()
        {
            if (!app || app.Opening || app.Desktop || app.DiagnosticsOpen || app.FloorScanner.Frozen || !app.arInput.Tracking) return;
            int count = app.FloorScanner.ObservedCount;
            if (count == 0) { checkedCells = -1; return; }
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
        bool ScanDone => app.arInput.BoardPlaced && app.FloorScanner.Area >= app.settings.minimumArea
            && app.FloorScanner.LookAroundDone && app.Round != null && app.Round.CanStart;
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
                return !ScanDone ? 0 : !app.Sensors.VoiceReady ? 1 : 2;
            }
        }

        void OnGUI()
        {
            if (!app) return;
            GUI.depth = -100;
            CozyGui.Begin();
            float w = CozyGui.Width, h = CozyGui.Height;
            if (MolePortrait.Instance && (app.Opening || Previewing || !app.Desktop && app.Simulation == null)) MolePortrait.Instance.Calm = false;
            if (app.Opening) { DrawOpening(w, h); CozyGui.End(); return; }
            if (app.DiagnosticsOpen)
            {
                if (CozyGui.IconButton(new Rect(w - 100, 24, 76, 76), CozyIcon.Close, CozyGui.Peach, CozyGui.PeachDark)) app.SetDiagnostics(false);
                CozyGui.End(); return;
            }
            if (!app.Desktop && app.Simulation == null || Previewing) DrawPreparation(w, h);
            CozyGui.End();
        }

        void DrawOpening(float w, float h)
        {
            CozyGui.Box(new Rect(-20, -20, w + 40, h + 40), new Color32(255, 241, 214, 255));
            CozyGui.Box(new Rect(-40, h * .66f, w + 80, h * .4f), new Color32(170, 214, 128, 255));
            CozyGui.Circle(new Rect(w * .5f - 190, h * .66f - 46, 380, 96), new Color32(150, 110, 72, 255));
            CozyGui.Mole(new Rect(w * .5f - 150, h * .66f - 215, 300, 300));
            CozyGui.Text(new Rect(30, h * .06f, w - 60, 80), GameTitle, 60, CozyGui.Ink, TextAnchor.MiddleCenter, true);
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
            CozyGui.Text(new Rect(30, y + 6, w - 60, 34), "이어폰을 끼면 더 잘 들려요 · 발밑을 조심하세요", 20, CozyGui.InkSoft, TextAnchor.MiddleCenter);
            if (CozyGui.Primary(new Rect(90, h - 210, w - 180, 110), "게임 시작", true, CozyIcon.Play)
                || app.Desktop && Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return)
                StartGame();
            CozyGui.Text(new Rect(30, h - 84, w - 60, 40), app.Desktop ? "PC: Enter" : "지금 서 있는 곳이 게임판 가운데가 돼요", 22, CozyGui.InkSoft, TextAnchor.MiddleCenter);
        }

        void DrawPreparation(float w, float h)
        {
            int step = Step;
            var header = new Rect(24, 24, w - 48 - 92, 84);
            CozyGui.Card(header);
            CozyGui.Steps(new Rect(header.x + 6, header.y + 8, header.width - 12, 72), StepNames, step);
            if (CozyGui.IconButton(new Rect(w - 100, 28, 76, 76), CozyIcon.Gear, CozyGui.Disabled, CozyGui.DisabledDark)) app.SetDiagnostics(true);
            DrawExistingMarks();
            if (step == 0) DrawScanStep(w, h);
            else if (step == 1) DrawVoiceStep(w, h);
            else DrawReadyStep(w, h);
            CozyGui.Text(new Rect(w * .5f - 20, h * .45f - 30, 40, 60), "+", 40, Color.white, TextAnchor.MiddleCenter, true);
        }

        void DrawScanStep(float w, float h)
        {
            var scan = app.FloorScanner;
            var card = new Rect(24, h - 254, w - 48, 230);
            CozyGui.Card(card);
            float x = card.x + 26, cw = card.width - 52;
            CozyGui.Text(new Rect(x, card.y + 16, cw - 80, 44), "필드를 천천히 스캔해요", 30, CozyGui.Ink, TextAnchor.MiddleLeft, true);
            if (CozyGui.IconButton(new Rect(card.xMax - 84, card.y + 12, 64, 64), CozyIcon.Refresh, CozyGui.Sky, CozyGui.SkyDark)) { app.NewScan(); checkedCells = -1; }
            string hint = !app.arInput.BoardPlaced ? app.arInput.Status
                : !app.arInput.Tracking ? "위치를 다시 찾고 있어요"
                : scan.TooFast ? "조금만 더 천천히!"
                : scan.Area < app.settings.minimumArea ? "바닥이 보이게 비춰 주세요"
                : !scan.LookAroundDone ? "주변 가구도 보이게 빙 둘러봐요"
                : app.SetupMessage ?? "굴 자리를 고르는 중이에요";
            CozyGui.Text(new Rect(x, card.y + 62, cw, 34), hint, 22, scan.TooFast ? CozyGui.PeachDark : CozyGui.InkSoft, TextAnchor.MiddleLeft);
            float area = scan.Area, need = app.settings.minimumArea;
            CozyGui.Progress(new Rect(x, card.y + 108, cw, 44), CozyIcon.Floor, area / need, $"{area:F1}/{need:F0}㎡", CozyGui.Sky);
            CozyGui.Progress(new Rect(x, card.y + 164, cw, 44), CozyIcon.LookAround, scan.RequiredSectors == 0 ? 1 : scan.CoveredSectors / (float)scan.RequiredSectors,
                $"{Mathf.Min(scan.CoveredSectors, scan.RequiredSectors)}/{scan.RequiredSectors}", CozyGui.Sun);
        }

        void DrawVoiceStep(float w, float h)
        {
            var sensors = app.Sensors;
            var card = new Rect(24, h - 284, w - 48, 260);
            CozyGui.Card(card);
            float x = card.x + 20, cw = card.width - 40;
            CozyGui.Mole(new Rect(x + 8, card.y + 30, 122, 122));
            if (sensors.Enrolling)
            {
                CozyGui.Text(new Rect(x + 150, card.y + 22, cw - 240, 44), "듣고 있어요…", 30, CozyGui.Ink, TextAnchor.MiddleLeft, true);
                string say = sensors.RecentlyMissed ? "잘 못 알아들었어요 · 한 번 더!" : "원하는 말을 크게 외쳐요";
                CozyGui.Text(new Rect(x + 150, card.y + 66, cw - 150, 70), say, 22, sensors.RecentlyMissed ? CozyGui.PeachDark : CozyGui.InkSoft, TextAnchor.UpperLeft);
                if (CozyGui.IconButton(new Rect(card.xMax - 84, card.y + 14, 64, 64), CozyIcon.Close, CozyGui.Disabled, CozyGui.DisabledDark)) sensors.CancelEnrollment();
                // Mic bubble: breathes while waiting, turns green while speech is heard.
                float pulse = 96 * (1 + .08f * Mathf.Sin(Time.unscaledTime * 5));
                var centre = new Vector2(card.center.x, card.y + 196);
                CozyGui.Circle(new Rect(centre.x - pulse * .5f - 10, centre.y - pulse * .5f - 10, pulse + 20, pulse + 20), new Color(1, 1, 1, .85f));
                CozyGui.Circle(new Rect(centre.x - pulse * .5f, centre.y - pulse * .5f, pulse, pulse), sensors.SpeechActive ? CozyGui.Leaf : CozyGui.Peach);
                CozyIcons.Draw(new Rect(centre.x - 28, centre.y - 28, 56, 56), CozyIcon.Mic, Color.white);
                return;
            }
            CozyGui.Text(new Rect(x + 150, card.y + 22, cw - 150, 44), "음성 등록", 30, CozyGui.Ink, TextAnchor.MiddleLeft, true);
            CozyGui.Text(new Rect(x + 150, card.y + 66, cw - 150, 40), "두더지를 깜짝 놀라게 만들 단어를 정해 주세요.", 22, CozyGui.InkSoft, TextAnchor.UpperLeft);
            // The word heard last (or saved earlier), confirmed with 결정.
            string candidate = sensors.Candidate;
            bool has = !string.IsNullOrEmpty(candidate);
            var pill = new Rect(x + 150, card.y + 104, Mathf.Min(cw - 150, 300), 44);
            CozyGui.Box(pill, has ? new Color32(226, 243, 214, 255) : new Color32(240, 232, 214, 255));
            CozyIcons.Draw(new Rect(pill.x + 10, pill.y + 7, 30, 30), CozyIcon.Mic, has ? CozyGui.LeafDark : CozyGui.InkSoft);
            CozyGui.Text(new Rect(pill.x + 48, pill.y, pill.width - 54, pill.height), has ? $"‘{Short(First(candidate))}’" : "아직 없어요",
                22, has ? CozyGui.LeafDark : CozyGui.InkSoft, TextAnchor.MiddleLeft, true);
            float main = cw * .58f;
            if (CozyGui.Primary(new Rect(x, card.y + 164, main, 76), "말하기", true, CozyIcon.Mic)) sensors.BeginEnrollment();
            if (CozyGui.Secondary(new Rect(x + main + 16, card.y + 164, cw - main - 16, 76), "결정", has, CozyIcon.Check)) sensors.ConfirmCandidate();
        }

        void DrawReadyStep(float w, float h)
        {
            var sensors = app.Sensors;
            var card = new Rect(24, h - 264, w - 48, 240);
            CozyGui.Card(card);
            float x = card.x + 20, cw = card.width - 40;
            CozyGui.Mole(new Rect(x + 8, card.y + 26, 114, 114));
            CozyGui.Text(new Rect(x + 140, card.y + 18, cw - 300, 44), "준비 완료!", 32, CozyGui.Ink, TextAnchor.MiddleLeft, true);
            var pill = new Rect(x + 140, card.y + 72, Mathf.Min(cw - 300, 260), 48);
            CozyGui.Box(pill, new Color32(226, 243, 214, 255));
            CozyIcons.Draw(new Rect(pill.x + 10, pill.y + 8, 32, 32), CozyIcon.Mic, CozyGui.LeafDark);
            CozyGui.Text(new Rect(pill.x + 50, pill.y, pill.width - 56, pill.height), $"‘{Short(First(sensors.Keyword.Keyword))}’", 24, CozyGui.LeafDark, TextAnchor.MiddleLeft, true);
            if (CozyGui.IconButton(new Rect(card.xMax - 160, card.y + 16, 64, 64), CozyIcon.Mic, CozyGui.Sky, CozyGui.SkyDark)) sensors.BeginEnrollment();
            if (CozyGui.IconButton(new Rect(card.xMax - 84, card.y + 16, 64, 64), CozyIcon.Refresh, CozyGui.Sky, CozyGui.SkyDark)) { app.NewScan(); checkedCells = -1; }
            bool canStart = app.Round != null && app.Round.CanStart && (app.Desktop || app.arInput.Tracking);
            if (CozyGui.Warm(new Rect(x, card.y + 142, cw, 82), "몰이 시작", canStart, CozyIcon.Play)) StartFromScan();
        }
        static string First(string phrase) { int comma = phrase.IndexOf(','); return comma < 0 ? phrase : phrase.Substring(0, comma); }
        static string Short(string text) => text.Length <= 8 ? text : text.Substring(0, 7) + "…";

        // Small tags over furniture recorded before the game: these never become obstacles.
        void DrawExistingMarks()
        {
            if (app.Desktop || !app.arInput.Tracking) return;
            var camera = app.arInput.playerCamera;
            foreach (var m in app.Depth.ExistingMarks)
            {
                var p = camera.WorldToScreenPoint(app.Frame.ToWorld(new Vector3(m.x, m.y, m.z)));
                if (p.z <= 0) continue;
                var g = CozyGui.ToGui(p);
                var tag = new Rect(g.x - 46, g.y - 20, 92, 40);
                CozyGui.Box(tag, new Color(1, .97f, .88f, .85f));
                CozyIcons.Draw(new Rect(tag.x + 8, tag.y + 7, 26, 26), CozyIcon.Box, CozyGui.InkSoft);
                CozyGui.Text(new Rect(tag.x + 36, tag.y, 52, tag.height), "원래", 18, CozyGui.InkSoft, TextAnchor.MiddleLeft, true);
            }
        }
    }
}
