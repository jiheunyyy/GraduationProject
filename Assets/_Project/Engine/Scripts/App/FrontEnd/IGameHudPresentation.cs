namespace ArHunt
{
    /// <summary>Optional product wording and display choices for the shared HUD.</summary>
    public interface IGameHudPresentation
    {
        string RetryText { get; }
        string HuntRetryHint { get; }
        string BossRetryHint { get; }
        string FieldNote { get; }
        bool DebugToggleOffered { get; }
        string HuntResultText(string roundId);
        string BattleResultText(string encounterId);
    }
}
