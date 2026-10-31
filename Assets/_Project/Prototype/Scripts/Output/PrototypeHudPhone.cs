using System.Collections.Generic;
using MoleHunt.Prototype.Core;
using UnityEngine;

namespace MoleHunt.Prototype
{
    /// <summary>
    /// Portrait phone play HUD: only a slim mole status bar at the top (plus tool icons); the round flashlight
    /// button appears at the bottom while the mole is out of its hole. The desktop HUD stays in PrototypeHud.cs.
    /// </summary>
    public sealed partial class PrototypeHud
    {
        /// <summary>Editor: draw the phone HUD on the desktop build for previewing.</summary>
        public bool PhonePreview;
        MoleState lastMoleState;
        const float ResultDelay = 1.5f;
        HuntRound resultRound; float resultShownAt;
        /// <summary>Stage 1: the obstacle release card is open (lists registered obstacles with a 해제 button each).</summary>
        public bool Releasing { get; private set; }
        bool questsExpanded, installationMenuOpen;
        float startledAt;

        void DrawPhone(PrototypeBootstrap app)
        {
            var sim = app.Simulation; var round = app.Round;
            if (MolePortrait.Instance) { MolePortrait.Instance.Startled = sim != null && sim.State == MoleState.Startled; MolePortrait.Instance.Calm = true; MolePortrait.Instance.Still = false; MolePortrait.Instance.Moving = sim != null && sim.Moving && !app.GameplayPaused; }
            if (sim == null) return; // preparation screens belong to PrototypeFlowHud
            if (app.FlowHud && (app.FlowHud.SettingsOpen || app.FlowHud.RecordsOpen)) return; // the settings / records screens are drawn by PrototypeFlowHud
            CozyGui.Begin();
            float w = CozyGui.Width, h = CozyGui.Height;
            if (round.Phase == RoundPhase.Confirming) DrawPhoneConfirm(app, w, h, sim, round);
            else if (round.Finished)
            {
                // Let the catch (or the escape) play out on the AR view first; the result card follows.
                if (resultRound != round) { resultRound = round; resultShownAt = Time.unscaledTime + ResultDelay; revealSkipped = false; }
                if (Time.unscaledTime >= resultShownAt) DrawPhoneResult(app, w, h, round);
            }
            else DrawPhonePlay(app, w, h, sim, round);
            if (app.Torch.ScreenAlpha > 0)
            { var saved = GUI.color; GUI.color = new Color(1, 1, .85f, app.Torch.ScreenAlpha); GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture); GUI.color = saved; }
            CozyGui.End();
        }

        void DrawPhoneConfirm(PrototypeBootstrap app, float w, float h, HuntSimulation sim, HuntRound round)
        {
            var card = new Rect(w * .5f - 160, CozyGui.SafeTop, 320, 124);
            CozyGui.Card(card);
            CozyGui.Mole(new Rect(card.x + 20, card.center.y - 42, 84, 84), card);
            CozyGui.Numbers(new Rect(card.x + 130, card.y + 8, 170, 66), Mathf.CeilToInt(round.Remaining).ToString(), 52, CozyGui.LeafDark, TextAnchor.MiddleCenter, true);
            CozyGui.Text(new Rect(card.x + 112, card.y + 78, 200, 28), "덫 · 시작 굴 확인", CozyGui.HintSize, CozyGui.InkSoft, TextAnchor.MiddleCenter);
            // The round's goals under the timer: the one moment the player has time to read them (they left the preparation card).
            var lines = PrototypeFlowHud.GoalLines(app);
            float gw = w - 80, gx = 40, inner = gw - 40, gh = 20;
            var heights = new float[lines.Count];
            for (int i = 0; i < lines.Count; i++) { heights[i] = Mathf.Max(28, CozyGui.TextHeight(lines[i], inner, i == 0 ? CozyGui.BodySize : CozyGui.HintSize) + 4); gh += heights[i] + 4; }
            var goals = new Rect(gx, card.yMax + 12, gw, gh);
            CozyGui.Card(goals);
            float gy = goals.y + 12;
            for (int i = 0; i < lines.Count; i++)
            {
                CozyGui.Text(new Rect(goals.x + 20, gy, inner, heights[i]), lines[i], i == 0 ? CozyGui.BodySize : CozyGui.HintSize, i == 0 ? CozyGui.Ink : CozyGui.InkSoft, TextAnchor.MiddleLeft, i == 0);
                gy += heights[i] + 4;
            }
        }

        bool revealSkipped;
        const float RevealStep = .7f;
        /// <summary>
        /// Result card (stage 7): the items appear one after another (outcome, capture points, quest 1, quest 2,
        /// total and time, rank / personal best) and the total counts up with them; a tap on the card skips the
        /// reveal only: the score and the record were fixed and saved when the round ended, nothing is recomputed.
        /// </summary>
        void DrawPhoneResult(PrototypeBootstrap app, float w, float h, HuntRound round)
        {
            var result = round.Result.Value; var score = app.LastScore;
            // Height from the content: header (mole, outcome, reason), the score rows, rank (+ save error), two button rows.
            float rowsH = 0;
            if (score != null)
            {
                rowsH = 26;
                foreach (var q in score.Quests) rowsH += QuestResultHeight(q, w - 246);
                rowsH += 34 + 28 + (app.Records.LastError != null ? 26 : 0);
            }
            float height = 318 + rowsH + 24 + CozyGui.Action + 12 + CozyGui.Touch + 30;
            var card = new Rect(CozyGui.Margin, h * .5f - height * .5f, w - CozyGui.Margin * 2, height);
            CozyGui.Card(card);
            float x = card.x + CozyGui.Padding, cw = card.width - CozyGui.Padding * 2;
            int items = 2 + (score?.Quests.Length ?? 0) + 2;
            float elapsed = Time.unscaledTime - resultShownAt;
            int shown = revealSkipped ? items : Mathf.Min(items, 1 + (int)(elapsed / RevealStep));
            if (!revealSkipped && Event.current.type == EventType.MouseDown && card.Contains(Event.current.mousePosition)) { revealSkipped = true; shown = items; Event.current.Use(); }
            // Caught mole sways dizzily; a mole that got away hops and waves.
            if (MolePortrait.Instance) MolePortrait.Instance.SetMood(result.Won ? PortraitMood.Caught : PortraitMood.Escaped);
            // The enlarged portrait (slot x Spread) must sit wholly inside the card so moving arms are never cut off.
            CozyGui.Mole(new Rect(card.center.x - 55, card.y + 67, 110, 110), card);
            CozyGui.Title(new Rect(x, card.y + 228, cw, 48), result.Won ? "포획 성공" : "몰이 종료", 40, result.Won ? CozyGui.LeafDark : CozyGui.PeachDark, TextAnchor.MiddleCenter, true);
            string reason = result.Won ? "두더지를 잡았어요" : "두더지가 탈출했어요";
            CozyGui.Text(new Rect(x, card.y + 278, cw, 36), reason, CozyGui.BodySize, CozyGui.InkSoft, TextAnchor.MiddleCenter);
            // Items in order; the running total adds each item as it appears and counts up to it.
            float ly = card.y + 318; int running = 0, item = 1;
            if (score != null)
            {
                if (shown > item++)
                {
                    CozyGui.Text(new Rect(x, ly, cw - 90, 26), result.Won ? "기본 포획 점수" : "포획 실패", CozyGui.SmallSize, CozyGui.Ink, TextAnchor.MiddleLeft);
                    CozyGui.Numbers(new Rect(card.xMax - CozyGui.Padding - 90, ly, 90, 26), $"+{score.Capture}", CozyGui.SmallSize, CozyGui.Ink, TextAnchor.MiddleRight, true); running += score.Capture;
                }
                ly += 26;
                foreach (var q in score.Quests)
                {
                    float rowHeight = QuestResultHeight(q, cw - 90);
                    if (shown > item++)
                    {
                        CozyGui.Text(new Rect(x, ly, cw - 90, rowHeight - 6), QuestResultText(q), CozyGui.SmallSize, q.Achieved ? CozyGui.LeafDark : CozyGui.InkSoft, TextAnchor.UpperLeft);
                        CozyGui.Numbers(new Rect(card.xMax - CozyGui.Padding - 90, ly, 90, 26), $"+{q.Points}", CozyGui.SmallSize, q.Achieved ? CozyGui.LeafDark : CozyGui.InkSoft, TextAnchor.MiddleRight, true); running += q.Points;
                    }
                    ly += rowHeight;
                }
                if (shown > item++)
                {
                    // The total ticks up to the running sum over the step after it appears.
                    // item was incremented past this entry: it appeared when elapsed reached (item - 1) × step.
                    float t = revealSkipped ? 1 : Mathf.Clamp01((elapsed - (item - 1) * RevealStep) / RevealStep);
                    int lastGain = score.Quests.Length > 0 ? score.Quests[score.Quests.Length - 1].Points : score.Capture;
                    int counted = Mathf.RoundToInt(Mathf.Lerp(Mathf.Max(0, running - lastGain), running, t));
                    CozyGui.Text(new Rect(x, ly, cw - 120, 30), $"총점 · {(result.Won ? "포획 시간" : "플레이 시간")} {RoundRecord.Clock(result.Seconds)}", CozyGui.BodySize, CozyGui.Ink, TextAnchor.MiddleLeft, true);
                    CozyGui.Numbers(new Rect(card.xMax - CozyGui.Padding - 120, ly, 120, 30), $"{counted}점", CozyGui.TitleSize, CozyGui.LeafDark, TextAnchor.MiddleRight, true);
                }
                ly += 34;
                if (shown >= items)
                {
                    int holes = app.LastRecord?.holeCount ?? 0;
                    string rank = !result.Won ? "실패한 판은 랭킹에 오르지 않아요" : app.LastPersonalBest ? $"개인 최고 기록! · 굴 {holes}개 랭킹 1위" : app.LastRank > 0 ? $"굴 {holes}개 랭킹 {app.LastRank}위" : $"굴 {holes}개 랭킹 10위 밖";
                    bool best = app.LastPersonalBest && result.Won;
                    CozyGui.Text(new Rect(x, ly, cw, 28), rank, CozyGui.SmallSize, best ? CozyGui.LeafDark : CozyGui.InkSoft, TextAnchor.MiddleLeft, best);
                    if (app.Records.LastError != null) CozyGui.Text(new Rect(x, ly + 26, cw, 24), app.Records.LastError, CozyGui.SmallSize, CozyGui.PeachDark, TextAnchor.MiddleLeft);
                }
            }
            if (shown < items) return;
            // Same field again on its own row; the records and the opening share the row under it.
            float half = (cw - 12) * .5f, second = card.yMax - 30 - CozyGui.Touch, first = second - 12 - CozyGui.Action;
            if (CozyGui.Primary(new Rect(x, first, cw, CozyGui.Action), "다시 도전", true, CozyIcon.Refresh)) { app.Restart(); refreshAt = 0; }
            if (CozyGui.Secondary(new Rect(x, second, half, CozyGui.Touch), "내 기록", true, CozyIcon.Clock)) app.FlowHud.OpenRecords();
            if (CozyGui.Button(new Rect(x + half + 12, second, half, CozyGui.Touch), "처음으로", CozyGui.AlertRed,
                new Color32(170, 45, 40, 255), true, CozyGui.BodySize, CozyIcon.Back)) { app.ReturnToOpening(); refreshAt = 0; }
        }

        static string QuestResultText(QuestProgress q) => $"{QuestCatalog.Name(q.Quest.Kind)} {(q.Achieved ? "달성" : "미달성")}" +
            (q.Quest.Kind == QuestKind.AllAsPlanned ? "\n" + q.Detail : "");
        static float QuestResultHeight(QuestProgress q, float width) => Mathf.Max(26, CozyGui.TextHeight(QuestResultText(q), width, CozyGui.SmallSize) + 6);

        void DrawPhonePlay(PrototypeBootstrap app, float w, float h, HuntSimulation sim, HuntRound round)
        {
            // Slim top bar: mole model, breath, time / lights / objects. Tool icons on the right.
            // The bar spans exactly the two tool buttons on the right (top of the first to bottom of the second).

            float top = CozyGui.SafeTop;
            var bar = CozyGui.HeaderRect(w, top);
            // Dismiss before drawing any background button, so the same press cannot activate it or the world.
            float popupBottom = app.boardView.DebugVisible ? h - 28 - Mathf.Min(380, h * .26f) : h - CozyGui.SafeBottom;
            Rect? openPopup = null;
            if (installationMenuOpen) openPopup = InstallationPanel(w, popupBottom);
            else if (Releasing) openPopup = ReleasePanel(w, popupBottom, sim, round);
            else if (questsExpanded)
            {
                openPopup = new Rect(CozyGui.Margin, bar.yMax + CozyGui.Gap, bar.width,
                    40 + 8 + Mathf.Min(QuestListHeight(app, QuestContentWidth(app, bar.width, h)), h * .32f));
            }
            if (openPopup.HasValue && DismissOutside(openPopup.Value, Event.current))
                installationMenuOpen = Releasing = questsExpanded = false;
            CozyGui.Card(bar);
            // Body slot centred on the bar height; only the flapping arms may reach past the card.
            float slot = 52;
            CozyGui.Mole(new Rect(bar.x + 10, bar.center.y - slot * .5f, slot, slot), bar);
            bool tired = sim.Breath <= app.settings.exhaustedThreshold;
            float x = bar.x + 72, bw = bar.xMax - 18 - x;
            var breath = new Rect(x, bar.y + 12, bw - 64, 22);
            CozyGui.Box(breath, CozyGui.Disabled);
            CozyGui.Box(new Rect(breath.x, breath.y, Mathf.Max(26, breath.width * Mathf.Clamp01(sim.Breath)), breath.height), tired ? CozyGui.Peach : CozyGui.Sun);
            CozyGui.Box(new Rect(breath.x + breath.width * app.settings.exhaustedThreshold - 2, breath.y - 4, 4, breath.height + 8), new Color(CozyGui.Ink.r, CozyGui.Ink.g, CozyGui.Ink.b, .35f));
            CozyGui.Numbers(new Rect(breath.xMax + 6, bar.y + 4, 58, 36), $"{sim.Breath * 100:F0}%", CozyGui.BodySize, tired ? CozyGui.PeachDark : CozyGui.InkSoft, TextAnchor.MiddleRight, true);
            float chip = (bw - 16) / 3;
            CozyGui.Chip(new Rect(x, bar.y + 44, chip, 32), CozyIcon.Clock, $"{round.Elapsed:F0}");
            CozyGui.Chip(new Rect(x + chip + 8, bar.y + 44, chip, 32), CozyIcon.Flashlight, $"{round.LightsRemaining}/{app.settings.flashUses}");
            CozyGui.Chip(new Rect(x + (chip + 8) * 2, bar.y + 44, chip, 32), CozyIcon.Obstacle,
                $"{sim.Navigation.Obstacles.Count}/{app.settings.ObstacleLimitForHoles(sim.Navigation.Holes.Count)}");
            PrototypeFlowHud.DrawToolColumn(app, w, top, app.FlowHud.OpenSettings);
            var depth = app.Depth;

            if (feedbackSimulation != sim) { feedbackSimulation = sim; feedbackDecision = 0; feedbackUntil = 0; trapPasses = 0; trapNoteUntil = 0; questsExpanded = installationMenuOpen = Releasing = false; }
            if (feedbackDecision != sim.ObstacleDecisions) { feedbackDecision = sim.ObstacleDecisions; feedbackUntil = Time.unscaledTime + 3; }
            // The mole crossed the trap with too much breath: teach the rule once, right when it happens.
            if (trapPasses != sim.TrapPasses) { trapPasses = sim.TrapPasses; trapNoteUntil = Time.unscaledTime + 4; }
            // The crosshair is the one aiming tool: flashlight, obstacle placement and debug. During the plain
            // chase there is nothing to aim at, so it stays hidden. Flashlight state goes in the note under the bar.
            bool aiming = round.Phase == RoundPhase.AwaitingLight;
            if (aiming || depth.CorrectionArmed || app.boardView.DebugVisible) CozyGui.Crosshair(new Vector2(w * .5f, h * .5f));
            PrototypeFlowHud.DrawCrosshairMaterial(app, w, h * .5f);
            // Startled: an opaque red alert just above the screen centre, popping in so it is noticed at once.
            if (sim.State == MoleState.Startled)
            {
                if (lastMoleState != MoleState.Startled) startledAt = Time.unscaledTime;
                float age = Time.unscaledTime - startledAt;
                float pop = age < .25f ? Mathf.SmoothStep(.4f, 1.15f, age / .25f) : 1 + .04f * Mathf.Sin(age * 10);
                float d = 76 * pop; var c = new Vector2(w * .5f, h * .36f);
                CozyGui.Circle(new Rect(c.x - d * .5f - 8, c.y - d * .5f, d + 16, d + 16), new Color(.4f, .08f, .05f, .3f));
                CozyGui.Circle(new Rect(c.x - d * .5f - 8, c.y - d * .5f - 8, d + 16, d + 16), Color.white);
                CozyGui.Circle(new Rect(c.x - d * .5f, c.y - d * .5f, d, d), CozyGui.AlertRed);
                CozyIcons.Draw(new Rect(c.x - d * .3f, c.y - d * .3f, d * .6f, d * .6f), CozyIcon.Alert, Color.white);
            }
            lastMoleState = sim.State;

            bool debug = app.boardView.DebugVisible;
            // Debug panel: translucent strip at the bottom, about a quarter of the screen, scrollable.
            float bottom = h - CozyGui.SafeBottom;
            if (debug)
            {
                if (Time.unscaledTime >= refreshAt || debugText == null)
                { RefreshDebug(sim); refreshAt = Time.unscaledTime + Mathf.Max(.05f, app.settings.debugRefreshSeconds); }
                var panel = new Rect(16, h - 16 - Mathf.Min(380, h * .26f), w - 32, Mathf.Min(380, h * .26f));
                CozyGui.Glass(panel);
                var view = new Rect(panel.x + 14, panel.y + 10, panel.width - 28, panel.height - 20);
                float content = CozyGui.TextHeight(debugText, view.width - 20, CozyGui.SmallSize);
                phoneDebugScroll = GUI.BeginScrollView(view, phoneDebugScroll, new Rect(0, 0, view.width - 20, content));
                CozyGui.Text(new Rect(0, 0, view.width - 20, content), debugText, CozyGui.SmallSize, CozyGui.Ink, TextAnchor.UpperLeft);
                GUI.EndScrollView();
                bottom = panel.y - 12;
            }

            // Bottom: nothing unless needed. Flashlight while the mole is out, or the confirm button while registering
            // (kept above the debug panel when it is open).
            if (round.LightEnabled && app.Ready && !app.Sensors.FreezeGame)
            {
                // Large round button raised into the thumb's resting zone; the remaining count is in the top bar.
                const float light = 168;
                if (CozyGui.CircleButton(new Rect(w * .5f - light * .5f, bottom - light - 150, light, light), CozyIcon.Flashlight,
                    CozyGui.Leaf, CozyGui.LeafDark)) app.SubmitButton(PrototypeInputKind.FlashRequested);
            }
            else if (depth.CorrectionArmed)
            {
                var panel = new Rect(CozyGui.Margin, bottom - 202, w - CozyGui.Margin * 2, 202);
                if (!depth.RegistrationPending && DismissOutside(panel, Event.current)) { depth.CancelPlacement(); return; }
                CozyGui.Card(panel, radius: CozyGui.ModalRadius);
                CozyGui.Title(new Rect(panel.x + CozyGui.Padding, panel.y + 14, panel.width - CozyGui.Padding * 2, 32), app.PendingInstallation == InstallationKind.Sensor ? "감지 센서 위치 지정 · 일시정지" : "장애물 위치 지정 · 일시정지", CozyGui.TitleSize, CozyGui.Ink, TextAnchor.MiddleLeft, true);
                string instruction = depth.RegistrationPending ? "등록 결과를 확인하고 있어요."
                    : !depth.CanDeliver ? "게임 진행 중에 등록할 수 있어요."
                    : depth.PlacementHint ?? "화면 중앙을 물체 밑부분에 맞춰 주세요.";
                CozyGui.Text(new Rect(panel.x + CozyGui.Padding, panel.y + 52, panel.width - CozyGui.Padding * 2, 56), instruction, CozyGui.BodySize, CozyGui.InkSoft, TextAnchor.MiddleLeft);
                if (CozyGui.Secondary(new Rect(panel.x + CozyGui.Padding, panel.yMax - 84, 150, 64), "취소", !depth.RegistrationPending, CozyIcon.Back)) depth.CancelPlacement();
                if (CozyGui.Primary(new Rect(panel.x + 182, panel.yMax - 84, panel.width - 202, 64), depth.RegistrationPending ? "등록 중" : "이 위치에 등록",
                    depth.CanDeliver && depth.PlacementValid && !depth.RegistrationPending, CozyIcon.Check)) depth.CorrectAtCentre();
            }
            else if (round.Phase == RoundPhase.Playing && installationMenuOpen)
            {
                CozyGui.BlockWorldInput(new Rect(0, 0, w, h));
                CozyGui.Box(new Rect(0, 0, w, h), new Color(0, 0, 0, .18f));
                var panel = InstallationPanel(w, bottom);
                CozyGui.Card(panel, radius: CozyGui.ModalRadius);
                CozyGui.IconTitle(new Rect(panel.x + CozyGui.Padding, panel.y + CozyGui.Padding, panel.width - CozyGui.Padding * 2 - 48, 40), "도구 설치", CozyIcon.Hammer, iconSize: 32);
                if (CozyGui.IconButton(CozyGui.CloseRect(panel), CozyIcon.Close, CozyGui.Cream, CozyGui.CreamEdge)) installationMenuOpen = false;
                int obstacleLimit = app.settings.ObstacleLimitForHoles(sim.Navigation.Holes.Count);
                var detection = round.Detection;
                int sensorCount = detection?.Count ?? 0, sensorLimit = detection?.Rules.Limit ?? 0;
                float tileWidth = (panel.width - CozyGui.Padding * 2 - CozyGui.Gap) * .5f;
                if (ToolChoice(new Rect(panel.x + CozyGui.Padding, panel.y + 64, tileWidth, 144), "장애물", "이동 경로를 막아요", CozyIcon.Obstacle,
                    sim.Navigation.Obstacles.Count, obstacleLimit, depth.CanDeliver && sim.Navigation.Obstacles.Count < obstacleLimit, CozyGui.Sky))
                { installationMenuOpen = false; app.BeginInstallation(InstallationKind.Obstacle); }
                if (ToolChoice(new Rect(panel.x + CozyGui.Padding + CozyGui.Gap + tileWidth, panel.y + 64, tileWidth, 144), "센서", "주변 움직임을 알려줘요", CozyIcon.Sensor,
                    sensorCount, sensorLimit, depth.CanDeliver && sensorCount < sensorLimit, CozyGui.Leaf))
                { installationMenuOpen = false; app.BeginInstallation(InstallationKind.Sensor); }
            }
            else if (round.Phase == RoundPhase.Playing && Releasing)
            {
                // Release card (stage 1): registered obstacles nearest first; the player confirms the real thing was moved away.
                var nav = sim.Navigation; var pose = app.arInput ? app.arInput.Pose : default; var field = round.Detection;
                int sensorRows = field?.Count ?? 0; int obstacleRowsShown = Mathf.Min(nav.Obstacles.Count, 3), rows = obstacleRowsShown + sensorRows;
                int more = nav.Obstacles.Count - obstacleRowsShown;
                // Title, a two-line subtitle, then the rows from y + 100 (64 tall, 72 apart); the close button (64) sits 20 under the last row, 20 above the card's bottom.
                const float rowsTop = 100;
                CozyGui.BlockWorldInput(new Rect(0, 0, w, h));
                CozyGui.Box(new Rect(0, 0, w, h), new Color(0, 0, 0, .18f));
                var panel = ReleasePanel(w, bottom, sim, round);
                CozyGui.Card(panel, radius: CozyGui.ModalRadius);
                CozyGui.IconTitle(new Rect(panel.x + CozyGui.Padding, panel.y + 14, panel.width - CozyGui.Padding * 2, 32), "장애물·센서 치우기", CozyIcon.Close);
                string subtitle = rows == 0 ? "설치한 물건이 없어요." : "물건을 치운 뒤 해제해 주세요. 두더지는 다음 결정부터 그 길을 써요." + (more > 0 ? $" 가까운 3개만 표시 · 외 {more}개" : "");
                CozyGui.Text(new Rect(panel.x + CozyGui.Padding, panel.y + 48, panel.width - CozyGui.Padding * 2, 48), subtitle, CozyGui.HintSize, CozyGui.InkSoft, TextAnchor.UpperLeft);
                var order = new List<int>(); for (int i = 0; i < nav.Obstacles.Count; i++) order.Add(i);
                order.Sort((a, b) => Vector2.Distance(nav.Obstacles[a], pose.Ground).CompareTo(Vector2.Distance(nav.Obstacles[b], pose.Ground)));
                int obstacleRows = rows - sensorRows;
                for (int r = 0; r < obstacleRows; r++)
                {
                    int i = order[r]; var row = new Rect(panel.x + CozyGui.Padding, panel.y + rowsTop + r * 72, panel.width - CozyGui.Padding * 2, 64);
                    CozyGui.Text(new Rect(row.x, row.y, row.width - 170, row.height), $"물건 #{nav.ObstacleIds[i]} · {Vector2.Distance(nav.Obstacles[i], pose.Ground):F1}m", CozyGui.BodySize, CozyGui.Ink, TextAnchor.MiddleLeft);
                    if (CozyGui.Secondary(new Rect(row.xMax - 160, row.y, 160, row.height), "해제", true, CozyIcon.Check)) app.ReleaseObstacle(nav.ObstacleIds[i]);
                }
                for (int r = 0; r < sensorRows; r++)
                {
                    var sensor = field.Sensors[r]; var row = new Rect(panel.x + CozyGui.Padding, panel.y + rowsTop + (obstacleRows + r) * 72, panel.width - CozyGui.Padding * 2, 64);
                    CozyGui.Text(new Rect(row.x, row.y, row.width - 170, row.height), $"센서 #{sensor.Id} · {Vector2.Distance(sensor.Position, pose.Ground):F1}m · 감지 {sensor.Detections}회", CozyGui.BodySize, CozyGui.LeafDark, TextAnchor.MiddleLeft);
                    if (CozyGui.Secondary(new Rect(row.xMax - 160, row.y, 160, row.height), "해제", true, CozyIcon.Check)) app.ReleaseSensor(sensor.Id);
                }
                if (CozyGui.Secondary(new Rect(panel.x + CozyGui.Padding, panel.yMax - 84, panel.width - CozyGui.Padding * 2, 64), "닫기", true, CozyIcon.Back)) Releasing = false;
            }
            else if (round.Phase == RoundPhase.Playing)
            {
                var detection = round.Detection;
                if (CozyGui.IconButton(new Rect(w - CozyGui.Margin - CozyGui.Touch, bottom - CozyGui.Touch, CozyGui.Touch, CozyGui.Touch), CozyIcon.Hammer, CozyGui.Sky, CozyGui.SkyDark,
                    depth.CanDeliver)) { installationMenuOpen = true; questsExpanded = false; }
                if (CozyGui.IconButton(new Rect(CozyGui.Margin, bottom - CozyGui.Touch, CozyGui.Touch, CozyGui.Touch), CozyIcon.Close, CozyGui.Peach, CozyGui.PeachDark,
                    sim.Navigation.Obstacles.Count > 0 || detection != null && detection.Count > 0)) { Releasing = true; questsExpanded = false; }
            }
            if (round.Phase != RoundPhase.Playing) Releasing = installationMenuOpen = false;
            // One short note at a time, under the status bar; the voice box, when there is one, goes under the note so nothing moves.
            string note = SelectNote(app, sim, round, depth, aiming, out Color accent);
            var sensors = app.Sensors;
            bool matched = Time.realtimeSinceStartupAsDouble - sensors.LastKeywordAt < .7;
            string voice = Time.realtimeSinceStartupAsDouble < sensors.VoiceFeedbackUntil ? sensors.VoiceFeedback : null;
            float notesTop = bar.yMax + CozyGui.Gap;
            var progress = app.QuestProgress;
            if (progress.Length > 0)
            {
                int achieved = 0; foreach (var quest in progress) if (quest.Achieved) achieved++;
                var toggle = new Rect(CozyGui.Margin, notesTop, bar.width, 40);
                if (CozyGui.Button(toggle, $"퀘스트 {achieved}/{progress.Length}", CozyGui.Cream, CozyGui.CreamEdge, true, 18, CozyIcon.Check)) questsExpanded = !questsExpanded;
                notesTop = toggle.yMax + 8;
                if (questsExpanded)
                {
                    float contentWidth = QuestContentWidth(app, bar.width, h);
                    float contentHeight = QuestListHeight(app, contentWidth);
                    float listHeight = Mathf.Min(contentHeight, h * .32f);
                    var listRect = new Rect(CozyGui.Margin, notesTop, bar.width, listHeight);
                    CozyGui.BlockWorldInput(listRect);
                    questScroll = GUI.BeginScrollView(listRect, questScroll, new Rect(0, 0, contentWidth, contentHeight));
                    DrawQuestList(app, new Rect(0, 0, contentWidth, contentHeight));
                    GUI.EndScrollView();
                    notesTop = listRect.yMax + 8;
                }
            }
            // One message slot: tracking/placement guidance takes priority over recognition feedback.
            string message = !string.IsNullOrEmpty(note) ? note : voice;
            if (!string.IsNullOrEmpty(message) && !questsExpanded && !installationMenuOpen && !Releasing)
            {
                float height = Mathf.Max(48, CozyGui.TextHeight(message, bar.width - 40, CozyGui.BodySize) + 16);
                Note(new Rect(CozyGui.Margin, notesTop, bar.width, height), message, note != null ? accent : CozyGui.Leaf);
            }
        }

        Vector2 questScroll;
        Vector2 phoneDebugScroll;
        static Rect InstallationPanel(float width, float bottom) => new Rect(CozyGui.Margin, bottom - 224, width - CozyGui.Margin * 2, 224);
        static Rect ReleasePanel(float width, float bottom, HuntSimulation sim, HuntRound round)
        {
            int rows = Mathf.Min(sim.Navigation.Obstacles.Count, 3) + (round.Detection?.Count ?? 0);
            float height = 176 + rows * 72;
            return new Rect(CozyGui.Margin, bottom - height, width - CozyGui.Margin * 2, height);
        }
        /// <summary>Consume the down event: dismissal must not also select a background control or touch the field.</summary>
        public static bool DismissOutside(Rect popup, Event input)
        {
            if (input == null || input.type != EventType.MouseDown || input.button != 0 || popup.Contains(input.mousePosition)) return false;
            GUIUtility.hotControl = 0;
            input.Use();
            return true;
        }
        static bool ToolChoice(Rect rect, string name, string description, CozyIcon icon, int count, int limit, bool enabled, Color color)
        {
            bool selected = CozyGui.Button(rect, "", color, color, enabled);
            Color ink = !enabled ? CozyGui.InkSoft : color.grayscale > .72f ? CozyGui.Ink : Color.white;
            Color detail = enabled && color.grayscale <= .72f ? Color.Lerp(Color.white, color, .12f) : CozyGui.InkSoft;
            // Four rows with an eight-unit gap; keep the existing 144-unit card height.
            CozyIcons.Draw(new Rect(rect.center.x - 16, rect.y + 40, 32, 32), icon, ink);
            CozyGui.Title(new Rect(rect.x + 8, rect.y + 8, rect.width - 16, 24), name, CozyGui.BodySize, ink, TextAnchor.MiddleCenter, true);
            CozyGui.Text(new Rect(rect.x + 8, rect.y + 80, rect.width - 16, 24), description, CozyGui.SmallSize, detail, TextAnchor.MiddleCenter);
            CozyGui.Text(new Rect(rect.x + 8, rect.y + 112, rect.width - 16, 24), $"설치 {count}/{limit}", CozyGui.SmallSize, detail, TextAnchor.MiddleCenter);
            return selected;
        }
        int trapPasses; float trapNoteUntil;
        const string TrapNote = "아직 숨이 남아 덫을 빠져나갔어요";

        /// <summary>
        /// The one note under the status bar, by priority: tracking lost → flashlight aim → the trap lesson → the
        /// hand-registration result → (nothing while the placement card is open) → the obstacle verdict → the quests.
        /// The accent names the kind: green/yellow for the aim, yellow for the lesson, green while placing, sky otherwise.
        /// </summary>
        string SelectNote(PrototypeBootstrap app, HuntSimulation sim, HuntRound round, PhoneDepthInput depth, bool aiming, out Color accent)
        {
            accent = CozyGui.Sky;
            if (!app.Desktop && !app.arInput.Tracking) return "방금 비추던 바닥을 천천히 다시 비춰 주세요";
            if (aiming) { string aim = AimHint(app, sim, round, out bool hit); accent = hit ? CozyGui.Leaf : CozyGui.Sun; return aim; }
            if (sim.State == MoleState.Exhausted && !sim.Surfaced && sim.Moving)
            { accent = CozyGui.Sun; return "두더지가 숨이 부족해 위로 올라오려고 해요"; }
            if (Time.unscaledTime < trapNoteUntil) { accent = CozyGui.Sun; return TrapNote; }
            if (depth.CorrectionArmed) accent = CozyGui.Leaf;
            if (depth.Feedback != null && Time.realtimeSinceStartupAsDouble < depth.FeedbackUntil) return depth.Feedback;
            if (depth.CorrectionArmed) return null;
            if (Time.unscaledTime < feedbackUntil) return sim.ObstacleFeedback;
            return null;
        }

        static float QuestCardHeight(QuestProgress quest, float width, int stimulusLimit)
        {
            return CozyGui.Padding * 2 + Mathf.Max(24, CozyGui.TextHeight(QuestCatalog.Name(quest.Quest.Kind), width - 64, CozyGui.BodySize, true, true))
                + CozyGui.Gap + CozyGui.TextHeight(QuestCatalog.Description(quest.Quest.Kind, stimulusLimit), width - 32, CozyGui.SmallSize)
                + (quest.Quest.BiomeIds.Length > 0 ? CozyGui.Gap + CozyGui.TextHeight(quest.Detail, width - 32, CozyGui.SmallSize) : 0);
        }
        static float QuestContentWidth(PrototypeBootstrap app, float width, float screenHeight)
            => QuestListHeight(app, width) > screenHeight * .32f ? width - 18 : width;
        static float QuestListHeight(PrototypeBootstrap app, float width)
        {
            var progress = app.QuestProgress; float height = Mathf.Max(0, progress.Length - 1) * 8;
            foreach (var quest in progress) height += QuestCardHeight(quest, width, app.settings.carefulDriveStimulusLimit);
            return height;
        }
        static void DrawQuestList(PrototypeBootstrap app, Rect bounds)
        {
            float y = bounds.y;
            foreach (var quest in app.QuestProgress)
            {
                float height = QuestCardHeight(quest, bounds.width, app.settings.carefulDriveStimulusLimit);
                var card = new Rect(bounds.x, y, bounds.width, height);
                CozyGui.Card(card, false, face: CozyGui.QuestFace); // The scroll viewport owns input blocking in screen coordinates.
                float x = card.x + 16, width = card.width - 32;
                Color accent = quest.Achieved ? CozyGui.LeafDark : quest.Failed ? CozyGui.PeachDark : CozyGui.InkSoft;
                float titleHeight = Mathf.Max(24, CozyGui.TextHeight(QuestCatalog.Name(quest.Quest.Kind), width - 32, CozyGui.BodySize, true, true));
                float lineY = card.y + CozyGui.Padding;
                CozyIcons.Draw(new Rect(x, lineY + 1, 24, 24), CozyIcon.Check,
                    quest.Achieved ? CozyGui.LeafDark : new Color32(150, 154, 150, 255));
                CozyGui.Title(new Rect(x + 32, lineY, width - 32, titleHeight), QuestCatalog.Name(quest.Quest.Kind), CozyGui.BodySize, CozyGui.Ink, TextAnchor.UpperLeft, true);
                lineY += titleHeight + CozyGui.Gap;
                string description = QuestCatalog.Description(quest.Quest.Kind, app.settings.carefulDriveStimulusLimit);
                float descriptionHeight = CozyGui.TextHeight(description, width, CozyGui.SmallSize);
                CozyGui.Text(new Rect(x, lineY, width, descriptionHeight), description, CozyGui.SmallSize, CozyGui.InkSoft);
                if (quest.Quest.BiomeIds.Length > 0)
                {
                    lineY += descriptionHeight + CozyGui.Gap;
                    CozyGui.Text(new Rect(x, lineY, width, CozyGui.TextHeight(quest.Detail, width, CozyGui.SmallSize)), quest.Detail, CozyGui.SmallSize, accent);
                }
                y += height + 8;
            }
        }
        static void Note(Rect r, string text, Color accent)
        {
            CozyGui.Card(r); CozyGui.Box(new Rect(r.x + 12, r.y + 12, 4, r.height - 24), accent);
            CozyGui.Text(new Rect(r.x + 24, r.y, r.width - 40, r.height), text, CozyGui.BodySize, CozyGui.Ink, TextAnchor.MiddleLeft);
        }

        /// <summary>Flashlight hint: the hit test still uses the central viewport box (flashCentralViewportSize).</summary>
        static string AimHint(PrototypeBootstrap app, HuntSimulation sim, HuntRound round, out bool hit)
        {
            hit = round.CanHitLight(round.Player);
            var ground = sim.Navigation.Holes[sim.CurrentHole];
            float distance = Vector3.Distance(round.Player.Position, new Vector3(ground.x, 0, ground.y));
            return hit ? "지금! 빛 공격!" : distance > app.settings.flashRange ? $"더 가까이 ({distance:F1}m)" : "두더지를 가운데로";
        }
    }
}
