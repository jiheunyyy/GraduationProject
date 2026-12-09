using ArHunt.Core;

namespace ArHunt
{
    /// <summary>
    /// What the hunt's result screen sees of the session: the outcome it reads out, and the three ways on from it.
    /// </summary>
    public interface IResultSession
    {
        UiText Text { get; }
        IGameFrontEnd FrontEnd { get; }
        IGameHudPresentation Presentation { get; }
        IGameRules Rules { get; }
        HuntRound Round { get; }
        MonsterPortrait Portrait { get; }
        RoundSettlement Settlement { get; }

        /// <summary>Why the record could not be saved, if it could not.</summary>
        RecordProblem RecordProblem { get; }

        /// <summary>The round's catch is still to be fought, so its result is not shown yet.</summary>
        bool CaptureAhead(HuntRound round);

        /// <summary>The same field again.</summary>
        void Restart();
        void OpenRecords();
        void ReturnToOpening();
    }
}
