using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class BuildTrackAWindows
{
    public static object Build()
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
}
