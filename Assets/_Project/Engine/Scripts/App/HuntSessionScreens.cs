using System.Collections.Generic;
using ArHunt.Core;

namespace ArHunt
{
    /// <summary>
    /// The session as its screens see it. A screen takes one of these interfaces in place of the session, so what
    /// it can read and ask for is what its interface names. Members the session already has under the same name
    /// need nothing here; the rest are spelt out below.
    /// </summary>
    public sealed partial class HuntSession
        : IQuestSession,
            IRecordsSession,
            IResultSession,
            ISettingsSession,
            IToolSession
    {
        string IRecordsSession.LastRoundId => Settlement.LastRecord?.roundId;
        HoleCountRule IRecordsSession.HoleRule => settings.HoleRule;
        IReadOnlyList<BiomeDefinition> IRecordsSession.BiomeDefinitions => settings.biomeDefinitions;
        QuestDatabase IRecordsSession.QuestDatabase => settings.questDatabase;

        RecordProblem IResultSession.RecordProblem => Records.Problem;

        bool IResultSession.CaptureAhead(HuntRound round) => Capture.Pending(round, Boss);

        void IResultSession.OpenRecords() => FlowHud.OpenRecords();

        bool ISettingsSession.ScansFloor => Platform.ScansFloor;

        bool IToolSession.GameFrozen => Sensors.FreezeGame;
        bool IToolSession.ViewerTracking => Viewer.Tracking;
        bool IToolSession.DebugVisible => boardView.DebugVisible;

        int IToolSession.ObstacleLimit(int holes) => settings.ObstacleLimitForHoles(holes);
    }
}
