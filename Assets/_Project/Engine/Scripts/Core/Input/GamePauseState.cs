using System;
using System.Collections.Generic;

namespace ArHunt.Core
{
    public enum PauseReason
    {
        Manual,
        Settings,
        Diagnostics,
        Battle,
        MaterialTrial,
        HapticTest,
        Focus,

        /// <summary>A product's guide card is being read.</summary>
        Guide,
    }

    /// <summary>Each owner releases only its own reason. Tool placement may still drain placement inputs.</summary>
    public sealed class GamePauseState
    {
        readonly HashSet<PauseReason> reasons = new HashSet<PauseReason>();
        readonly Func<bool> toolsBlocked;

        public GamePauseState(Func<bool> toolsBlocked = null)
        {
            this.toolsBlocked = toolsBlocked;
        }

        public bool Suspended => reasons.Count != 0;
        public bool Paused => Suspended || (toolsBlocked?.Invoke() ?? false);

        public bool SuspendedExcept(PauseReason allowed)
        {
            foreach (var reason in reasons)
                if (reason != allowed)
                    return true;
            return false;
        }

        public bool Contains(PauseReason reason) => reasons.Contains(reason);

        public void Set(PauseReason reason, bool active)
        {
            if (active)
                reasons.Add(reason);
            else
                reasons.Remove(reason);
        }

        public void Toggle(PauseReason reason) => Set(reason, !Contains(reason));

        public void ToggleManual() => Set(PauseReason.Manual, !Contains(PauseReason.Manual));
    }
}
