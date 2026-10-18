using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;

/// <summary>Builds of the two finished tracks. The integrated prototype builds from Prototype/Editor/PrototypeAndroidBuild.</summary>
public static class BuildDemos
{
    /// <summary>Track A for Windows (switch the build target to Windows first): Builds/Windows/TrackA.exe.</summary>
    public static object TrackAWindows()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play mode before building.");
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
            throw new InvalidOperationException("Switch to Windows before building.");
        Directory.CreateDirectory("Builds/Windows");
        var previousPreloads = PlayerSettings.GetPreloadedAssets();
        try
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { MoleHunt.Editor.DemoBuildMenu.TrackA },
                locationPathName = "Builds/Windows/TrackA.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            string summary = $"Track A build: {report.summary.result}; errors={report.summary.totalErrors}; size={report.summary.totalSize}";
            File.WriteAllText("Builds/Windows/build-result.txt", summary);
            if (report.summary.result != BuildResult.Succeeded) throw new Exception(summary);
            return new { executable = "Builds/Windows/TrackA.exe", result = summary };
        }
        finally
        {
            PlayerSettings.SetPreloadedAssets(previousPreloads);
            AssetDatabase.SaveAssets();
        }
    }

    /// <summary>Track B for Android (same as the Mole Hunt build menu): Builds/Android/TrackB_ARSound.apk.</summary>
    public static object TrackBAndroid()
    {
        MoleHunt.Editor.DemoBuildMenu.BuildAndroid();
        return new { apk = "Builds/Android/TrackB_ARSound.apk", result = File.ReadAllText("Builds/Android/build-result.txt") };
    }
}
