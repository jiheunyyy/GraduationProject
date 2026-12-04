using System.Collections.Generic;
using ArHunt.Core;

namespace ArHunt
{
    /// <summary>
    /// What the records screen sees of the session: the saved records, the round that has just ended, and the
    /// definitions a record's ids are read with.
    /// </summary>
    public interface IRecordsSession
    {
        UiText Text { get; }
        RecordStore Records { get; }

        /// <summary>The id of the round whose record was written last, which the list marks; null before any.</summary>
        string LastRoundId { get; }

        /// <summary>How many burrows a field gets, for the tabs.</summary>
        HoleCountRule HoleRule { get; }
        IReadOnlyList<BiomeDefinition> BiomeDefinitions { get; }
        QuestDatabase QuestDatabase { get; }
    }
}
