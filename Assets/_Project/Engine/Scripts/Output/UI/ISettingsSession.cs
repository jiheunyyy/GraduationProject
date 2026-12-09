using ArHunt.Core;

namespace ArHunt
{
    /// <summary>
    /// What the settings card sees of the session: where the player is (opening, hunt or battle), and the ways out
    /// its buttons offer.
    /// </summary>
    public interface ISettingsSession
    {
        UiText Text { get; }
        IGameFrontEnd FrontEnd { get; }
        bool Opening { get; }
        bool BossActive { get; }
        BossBattleController Boss { get; }
        HuntRound Round { get; }

        /// <summary>This device scans a floor before a hunt, so a new scan can be asked for.</summary>
        bool ScansFloor { get; }
        void SetDiagnostics(bool open);
        void Restart();
        void NewScan();
        void ReturnToOpening();
    }
}
