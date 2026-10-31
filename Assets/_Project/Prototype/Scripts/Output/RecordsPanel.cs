using System.Collections.Generic;
using MoleHunt.Prototype.Core;
using UnityEngine;

namespace MoleHunt.Prototype
{
    /// <summary>
    /// "내 기록" (expansion stage 7): rankings per burrow count (top 10, won rounds, this score rule) and the recent
    /// plays (won and lost, newest first) with a detail card. Reached from the opening and the result screens. The
    /// just-finished round is highlighted. Two-line cards on the phone; a touch on a row opens its quests and score.
    /// </summary>
    public sealed class RecordsPanel
    {
        public bool Open { get; private set; }
        int tab;              // 0 = recent, 1‥5 = 3‥7 burrows
        RoundRecord selected; float scroll;
        bool dragging; float dragMoved;           // a finger drag scrolls the list; a tap (little movement) opens a row
        const float TapSlop = 14;
        public void Show(int holeCountTab = 0) { Open = true; tab = holeCountTab >= HoleCountRule.FirstCount ? holeCountTab - HoleCountRule.FirstCount + 1 : 0; selected = null; scroll = 0; }
        public void Close() { Open = false; selected = null; }

        public void Draw(PrototypeBootstrap app, float w, float h)
        {
            var store = app.Records; string highlight = app.LastRecord?.roundId;
            CozyGui.Box(new Rect(-20, -20, w + 40, h + 40), CozyGui.Cream);
            float top = CozyGui.SafeTop;
            CozyGui.Title(new Rect(CozyGui.Margin, top, w - CozyGui.Margin * 2, 56), "내 기록", CozyGui.TitleSize, CozyGui.Ink, TextAnchor.MiddleLeft, true);
            if (CozyGui.IconButton(new Rect(w - CozyGui.Margin - CozyGui.ToolSize, top, CozyGui.ToolSize, CozyGui.ToolSize), CozyIcon.Back, CozyGui.Sky, CozyGui.SkyDark, hitPadding: 4)) { if (selected != null) selected = null; else Close(); return; }
            if (selected != null) { DrawDetail(selected, w, h, top + 56 + CozyGui.Gap); return; }
            // Tabs: recent, then one per burrow count.
            int tabs = 1 + HoleCountRule.Default.MaximumCount - HoleCountRule.FirstCount + 1;
            float tabW = (w - CozyGui.Margin * 2 - (tabs - 1) * CozyGui.Gap) / tabs, ty = top + 56 + CozyGui.Gap;
            for (int i = 0; i < tabs; i++)
            {
                string label = i == 0 ? "최근" : $"굴 {HoleCountRule.FirstCount + i - 1}";
                if (CozyGui.Button(new Rect(CozyGui.Margin + i * (tabW + CozyGui.Gap), ty, tabW, CozyGui.TouchSmall), label, tab == i ? CozyGui.Leaf : CozyGui.Sky, tab == i ? CozyGui.LeafDark : CozyGui.SkyDark, true, CozyGui.HintSize)) { tab = i; scroll = 0; }
            }
            float y = ty + CozyGui.TouchSmall + CozyGui.Gap;
            List<RoundRecord> rows = tab == 0 ? RecordRanking.Recent(store.Records) : RecordRanking.Ranking(store.Records, HoleCountRule.FirstCount + tab - 1);
            if (tab > 0 && rows.Count > RecordRanking.TopCount) rows = rows.GetRange(0, RecordRanking.TopCount);
            if (rows.Count == 0)
            {
                CozyGui.Text(new Rect(CozyGui.Margin, y + 20, w - CozyGui.Margin * 2, 40), tab == 0 ? "아직 플레이 기록이 없어요." : "이 굴 개수로 성공한 기록이 없어요.", CozyGui.BodySize, CozyGui.InkSoft, TextAnchor.MiddleCenter);
            }
            else
            {
                const float rowH = 96, gap = CozyGui.Gap;
                float viewH = h - y - CozyGui.SafeBottom - 70, contentH = rows.Count * (rowH + gap), maxScroll = Mathf.Max(0, contentH - viewH);
                var view = new Rect(0, y, w, viewH); var e = Event.current;
                // Wheel on the PC; on the phone a finger drag over the list (read here, before the row buttons see the event).
                if (e.type == EventType.ScrollWheel && view.Contains(e.mousePosition)) scroll = Mathf.Clamp(scroll + e.delta.y * 20, 0, maxScroll);
                if (e.type == EventType.MouseDown && view.Contains(e.mousePosition)) { dragging = true; dragMoved = 0; }
                else if (e.type == EventType.MouseDrag && dragging) { scroll = Mathf.Clamp(scroll - e.delta.y, 0, maxScroll); dragMoved += Mathf.Abs(e.delta.y); }
                else if (e.type == EventType.MouseUp || e.type == EventType.Ignore) dragging = false;
                scroll = Mathf.Clamp(scroll, 0, maxScroll);
                GUI.BeginGroup(view);
                for (int i = 0; i < rows.Count; i++)
                {
                    var r = rows[i]; var row = new Rect(CozyGui.Margin, i * (rowH + gap) - scroll, w - CozyGui.Margin * 2, rowH);
                    if (row.yMax < 0 || row.y > viewH) continue;
                    bool mine = r.roundId == highlight;
                    CozyGui.Box(row, mine ? new Color32(226, 243, 214, 255) : Color.white);
                    string rank = tab == 0 ? (r.won ? "성공" : "실패") : $"{i + 1}위";
                    // Line 1: outcome / rank, score and time. Line 2: when, burrow count, "방금" for the round just played.
                    CozyGui.Text(new Rect(row.x + CozyGui.Padding, row.y + CozyGui.Padding, 80, 36), rank, CozyGui.BodySize, tab == 0 ? (r.won ? CozyGui.LeafDark : CozyGui.PeachDark) : CozyGui.Ink, TextAnchor.MiddleLeft, true);
                    CozyGui.Text(new Rect(row.x + 98, row.y + CozyGui.Padding, row.width - 116, 36), $"{r.total}점 · {(r.won ? "포획 " : "플레이 ")}{RoundRecord.Clock(r.playSeconds)}", CozyGui.BodySize, CozyGui.Ink, TextAnchor.MiddleLeft, true);
                    CozyGui.Text(new Rect(row.x + CozyGui.Padding, row.y + CozyGui.Padding + 36 + CozyGui.Gap, row.width - CozyGui.Padding * 2, 30), r.EndedText + $" · 굴 {r.holeCount}개" + (mine ? " · 방금" : ""), CozyGui.HintSize, CozyGui.InkSoft, TextAnchor.MiddleLeft);
                    if (GUI.Button(row, GUIContent.none, GUIStyle.none) && dragMoved < TapSlop) selected = r;
                }
                if (maxScroll > 0)
                {
                    // Scroll indicator at the right edge: shows there is more below and where the view is.
                    float thumb = Mathf.Max(40, viewH * viewH / contentH);
                    CozyGui.Box(new Rect(w - 22, 0, 6, viewH), new Color(CozyGui.Ink.r, CozyGui.Ink.g, CozyGui.Ink.b, .08f));
                    CozyGui.Box(new Rect(w - 22, scroll / maxScroll * (viewH - thumb), 6, thumb), new Color(CozyGui.Ink.r, CozyGui.Ink.g, CozyGui.Ink.b, .35f));
                }
                GUI.EndGroup();
            }
            CozyGui.Text(new Rect(CozyGui.Margin, h - CozyGui.SafeBottom - 60, w - CozyGui.Margin * 2, 36), "기록은 이 기기에만 저장돼요. 앱을 삭제하거나 데이터를 초기화하면 사라질 수 있어요.", CozyGui.SmallSize, CozyGui.InkSoft, TextAnchor.MiddleCenter);
            if (!string.IsNullOrEmpty(store.LastError)) CozyGui.Text(new Rect(CozyGui.Margin, h - CozyGui.SafeBottom - 26, w - CozyGui.Margin * 2, 26), store.LastError, CozyGui.SmallSize, CozyGui.PeachDark, TextAnchor.MiddleCenter);
        }

        void DrawDetail(RoundRecord r, float w, float h, float y)
        {
            var card = new Rect(CozyGui.Margin, y, w - CozyGui.Margin * 2, h - y - CozyGui.SafeBottom);
            CozyGui.Card(card);
            float x = card.x + CozyGui.Padding, cw = card.width - CozyGui.Padding * 2; y = card.y + CozyGui.Padding;
            CozyGui.Title(new Rect(x, y, cw, 40), r.won ? "포획 성공" : "몰이 종료", CozyGui.TitleSize, r.won ? CozyGui.LeafDark : CozyGui.PeachDark, TextAnchor.MiddleLeft, true); y += 40 + CozyGui.Gap;
            CozyGui.Text(new Rect(x, y, cw, 28), $"{r.EndedDetailText} · 굴 {r.holeCount}개 · {(r.inputMethod == "touch" ? "터치 전용" : "음성")}", CozyGui.HintSize, CozyGui.InkSoft, TextAnchor.MiddleLeft); y += 28 + CozyGui.Gap;
            Line(x, ref y, cw, r.won ? "기본 포획 점수" : "포획 실패", $"+{r.capture}", CozyGui.Ink);
            foreach (var q in r.quests)
            {
                string name = System.Enum.TryParse(q.kind, out QuestKind kind) ? QuestCatalog.Name(kind) : "알 수 없는 퀘스트";
                string extra = q.biomeIds != null && q.biomeIds.Length > 0 ? "\n방문할 지역: " + QuestCatalog.BiomeNames(q.biomeIds) : "";
                Line(x, ref y, cw, $"{name} {(q.achieved ? "달성" : "미달성")}{extra}", $"+{q.points}", q.achieved ? CozyGui.LeafDark : CozyGui.InkSoft);
            }
            y += CozyGui.Gap; Line(x, ref y, cw, $"총점 · {(r.won ? "포획 시간" : "플레이 시간")} {RoundRecord.Clock(r.playSeconds)}", $"{r.total}점", CozyGui.Ink, 24);
            y += CozyGui.Gap;
            // The stats wrap to two lines on a phone: each gets a two-line box.
            CozyGui.Text(new Rect(x, y, cw, 48), $"손전등 {r.lights}회 · 음성 {r.voiceScares}회 · 물건 효과 {r.objectScares + r.lures}회 · 자극 합계 {r.stimuli}회", CozyGui.HintSize, CozyGui.InkSoft, TextAnchor.UpperLeft); y += 48 + CozyGui.Gap;
            CozyGui.Text(new Rect(x, y, cw, 48), $"장애물 설치 {r.obstaclesRegistered}·해제 {r.obstaclesRemoved}·길 변경 {r.routeChanges} · 센서 설치 {r.sensorsPlaced}·해제 {r.sensorsRemoved}·감지 {r.detections}", CozyGui.HintSize, CozyGui.InkSoft, TextAnchor.UpperLeft); y += 48 + CozyGui.Gap;
            CozyGui.Text(new Rect(x, y, cw, 26), $"배치 시드 {r.layoutSeed} · 형식 v{r.formatVersion} · 점수 규칙 v{r.scoreRuleVersion}", CozyGui.SmallSize, CozyGui.InkSoft, TextAnchor.MiddleLeft);
        }
        static void Line(float x, ref float y, float cw, string left, string right, Color color, int size = 20)
        {
            float height = Mathf.Max(30, CozyGui.TextHeight(left, cw - 110, size, size > 20));
            CozyGui.Text(new Rect(x, y, cw - 110, height), left, size, color, TextAnchor.MiddleLeft, size > 20);
            CozyGui.Numbers(new Rect(x + cw - 110, y, 110, height), right, size, color, TextAnchor.MiddleRight, true); y += height + 8;
        }
    }
}
