using System.Collections.Generic;
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// Where the controls a guide may point at are on the screen now. A screen marks a control when it draws it;
    /// a guide looks the mark up by its key. A mark is gone a moment after its screen stops drawing it, so a guide
    /// never points at a control that is no longer there.
    /// </summary>
    public sealed class UiMarks
    {
        // The hunt screen's own controls.
        public const string HuntBreath = "hunt.breath",
            HuntLights = "hunt.lights",
            HuntBag = "hunt.bag",
            HuntInstall = "hunt.install";

        readonly Dictionary<string, (Rect rect, int frame)> marks = new Dictionary<string, (Rect, int)>();

        public void Set(string key, Rect rect) => marks[key] = (rect, Time.frameCount);

        public bool TryGet(string key, out Rect rect)
        {
            if (marks.TryGetValue(key, out var mark) && Time.frameCount - mark.frame <= 2)
            {
                rect = mark.rect;
                return true;
            }
            rect = default;
            return false;
        }
    }
}
