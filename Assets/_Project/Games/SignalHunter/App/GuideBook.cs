using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SignalHunter
{
    /// <summary>A control a guide points at once its card is read: the screen goes dim around it and one line says what it is for.</summary>
    [Serializable]
    public sealed class GuideSpot
    {
        [Tooltip("짚을 곳의 이름. 화면이 자기 버튼에 붙이는 표시와 같아야 합니다 (SignalGuides의 Mark, UiMarks).")]
        public string mark;

        [TextArea(1, 2)]
        public string text;
    }

    /// <summary>
    /// One thing the game teaches, the first time its moment comes: a card (a title and two lines), then the
    /// controls it points at. A band is not a card: it stays on the screen a few seconds and stops nothing.
    /// A guide without a title has no card and only points.
    /// </summary>
    [Serializable]
    public sealed class Guide
    {
        [Tooltip("언제 뜨는지는 코드가 이 이름으로 정합니다 (SignalGuides의 이름들). 바꾸지 마세요.")]
        public string id;
        public string title;

        [TextArea(2, 3)]
        public string body;

        [Tooltip("켜면 사냥을 멈추지 않고 잠깐 떴다 사라지는 띠로 보여 줍니다.")]
        public bool band;
        public GuideSpot[] spots = Array.Empty<GuideSpot>();
    }

    [Serializable]
    public sealed class ManualSection
    {
        public string heading;

        [TextArea(1, 3), Tooltip("{minutes}는 AP·BP가 차는 분, {carried}는 가져갈 수 있는 아이템 종류 수로 바뀝니다.")]
        public string[] lines = Array.Empty<string>();
    }

    /// <summary>
    /// Every text of the guide, as data: the cards and what they point at, the manual that gathers the same rules
    /// by subject, and the few words of the guide's own frame. The code decides when a guide comes up (by its id)
    /// and draws it; what it says is written here and nowhere else.
    /// </summary>
    [CreateAssetMenu(menuName = "Signal Hunter/Guide Book")]
    public sealed class GuideBook : ScriptableObject
    {
        [Header("이름과 공통 문구")]
        public string guideName = "길잡이";
        public string manualName = "설명서";

        [Tooltip("카드와 짚어 주기 아래에 적는 안내.")]
        public string continueHint = "화면을 누르면 넘어가요";
        public string replay = "길잡이 다시 보기";
        public string replayed = "길잡이를 처음부터 다시 보여 드립니다";

        [Header("길잡이 (처음 한 번)")]
        public Guide[] guides = Array.Empty<Guide>();

        [Header("설명서 (주제별)")]
        public ManualSection[] manual = Array.Empty<ManualSection>();

        public Guide Find(string id) => Array.Find(guides, g => g != null && g.id == id);

        /// <summary>What is wrong with the book for the guides and marks the game knows, one line each; empty when it is sound.</summary>
        public IEnumerable<string> Errors(IEnumerable<string> ids, IEnumerable<string> marks)
        {
            var known = new HashSet<string>(marks);
            foreach (string id in ids)
            {
                var found = guides.Where(g => g != null && g.id == id).ToArray();
                if (found.Length != 1)
                {
                    yield return $"Guide '{id}' must be written once (found {found.Length})";
                    continue;
                }
                var guide = found[0];
                bool card = !string.IsNullOrWhiteSpace(guide.title);
                if (card && string.IsNullOrWhiteSpace(guide.body))
                    yield return $"Guide '{id}' has a title but no text";
                if (!card && (guide.band || guide.spots == null || guide.spots.Length == 0))
                    yield return $"Guide '{id}' has neither a card nor anything to point at";
                foreach (var spot in guide.spots ?? Array.Empty<GuideSpot>())
                    if (spot == null || string.IsNullOrWhiteSpace(spot.text) || !known.Contains(spot.mark))
                        yield return $"Guide '{id}' points at an unknown control or says nothing: '{spot?.mark}'";
            }
            foreach (var guide in guides)
                if (guide != null && !ids.Contains(guide.id))
                    yield return $"Guide '{guide.id}' is never shown: the game has no moment of that name";
            if (
                string.IsNullOrWhiteSpace(guideName)
                || string.IsNullOrWhiteSpace(manualName)
                || string.IsNullOrWhiteSpace(continueHint)
                || string.IsNullOrWhiteSpace(replay)
            )
                yield return "The guide's own words (name, manual, hint, replay) must be filled in";
            if (manual.Length == 0 || manual.Any(s => s == null || string.IsNullOrWhiteSpace(s.heading) || s.lines.Length == 0))
                yield return "The manual needs sections with a heading and lines";
        }
    }
}
