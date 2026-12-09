namespace ArHunt
{
    /// <summary>
    /// What the tool panels see of the session: the tools themselves, and whether the hunt is in a state to use them.
    /// </summary>
    public interface IToolSession
    {
        UiText Text { get; }
        ToolController Tools { get; }
        UiMarks Marks { get; }

        /// <summary>A hunt is running and the player's position is known.</summary>
        bool Ready { get; }

        /// <summary>The game stands still while the voice input listens.</summary>
        bool GameFrozen { get; }
        bool ViewerTracking { get; }

        /// <summary>The board's debug drawing is on, which takes room at the foot of the screen.</summary>
        bool DebugVisible { get; }

        /// <summary>How many obstacles a field with this many burrows may hold.</summary>
        int ObstacleLimit(int holes);
    }
}
