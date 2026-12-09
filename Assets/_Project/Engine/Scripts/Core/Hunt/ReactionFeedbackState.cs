namespace ArHunt.Core
{
    /// <summary>Presentation follows accepted reactions, never a tap or a rejected stimulus.</summary>
    public sealed class ReactionFeedbackState
    {
        RoundEventLog log;
        int cursor;
        public RoundEventKind? Kind { get; private set; }
        public float At { get; private set; }
        public const float Duration = 1.2f;

        public bool Visible(float now) => Kind.HasValue && now >= At && now - At < Duration;

        public void Observe(RoundEventLog events)
        {
            if (!ReferenceEquals(log, events))
            {
                log = events;
                cursor = 0;
                Kind = null;
                At = 0;
            }
            if (log == null)
                return;
            while (cursor < log.Count)
            {
                var e = log.Events[cursor++];
                if (e.Kind != RoundEventKind.ScareAccepted && e.Kind != RoundEventKind.LureAccepted)
                    continue;
                Kind = e.Kind;
                At = e.Time;
            }
        }
    }
}
