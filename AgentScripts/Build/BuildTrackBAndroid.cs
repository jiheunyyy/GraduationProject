using System.IO;

public static class BuildTrackBAndroid
{
    public static object Build()
    {
        MoleHunt.Editor.DemoBuildMenu.BuildAndroid();
        return new { apk = "Builds/Android/TrackB_ARSound.apk", result = File.ReadAllText("Builds/Android/build-result.txt") };
    }
}
