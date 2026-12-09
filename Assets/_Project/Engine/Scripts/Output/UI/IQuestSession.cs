using ArHunt.Core;

namespace ArHunt
{
    /// <summary>What the quest panel sees of the session: the hunt's quests as they stand, and the words for them.</summary>
    public interface IQuestSession
    {
        UiText Text { get; }
        QuestProgress[] QuestProgress { get; }
    }
}
