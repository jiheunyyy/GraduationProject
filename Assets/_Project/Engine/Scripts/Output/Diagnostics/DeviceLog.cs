using System.Diagnostics;

namespace ArHunt
{
    /// <summary>
    /// The device log's running commentary: lines that repeat while the game runs (heartbeats, a line per camera
    /// probe, per sound, per floor correction). They are for watching a test device, so the calls - and the text
    /// they build - are compiled only into the editor, a development build, or a build made with the define below
    /// (a product's test build passes it). The build players get keeps the once-per-event lines of Debug.Log only.
    /// </summary>
    public static class DeviceLog
    {
        public const string Define = "HUNT_DETAIL_LOG";

        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional(Define)]
        public static void Detail(string message) => UnityEngine.Debug.Log(message);
    }
}
