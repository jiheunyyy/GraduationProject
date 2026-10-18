using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MoleHunt.Editor
{
    public static class DemoBuildMenu
    {
        public const string TrackA = "Assets/_Project/TrackA_Game/TrackA_Main.unity";
        public const string TrackB = "Assets/_Project/TrackB_ARSound/TrackB_Main.unity";

        [MenuItem("Mole Hunt/Build Track B Android APK")]
        public static void BuildAndroid()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play mode before building.");
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new InvalidOperationException("Switch to Android in File > Build Profiles, then run this menu again.");
            Directory.CreateDirectory("Builds/Android");
            var previousEntry = PlayerSettings.Android.applicationEntry;
            var previousPreloads = PlayerSettings.GetPreloadedAssets();
            var previousAppBundle = EditorUserBuildSettings.buildAppBundle;
            var previousIdentifier = PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android);
            var previousProductName = PlayerSettings.productName;
            try
            {
                // Avoid the GameActivity prefab/CMake batch-file failure observed on this Windows toolchain.
                // The change is scoped to this APK; restore the user's settings even on failure.
                PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
                PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.graduationproject.molehunt.arsound");
                PlayerSettings.productName = "AR 사운드 시연";
                EditorUserBuildSettings.buildAppBundle = false;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { TrackB },
                    locationPathName = "Builds/Android/TrackB_ARSound.apk",
                    target = BuildTarget.Android,
                    options = BuildOptions.None
                });
                string summary = $"Track B build: {report.summary.result}; errors={report.summary.totalErrors}; size={report.summary.totalSize}";
                File.WriteAllText("Builds/Android/build-result.txt", summary);
                if (report.summary.result != BuildResult.Succeeded) throw new Exception(summary);
                Debug.Log(summary);
            }
            finally
            {
                PlayerSettings.Android.applicationEntry = previousEntry;
                PlayerSettings.SetPreloadedAssets(previousPreloads);
                PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, previousIdentifier);
                PlayerSettings.productName = previousProductName;
                EditorUserBuildSettings.buildAppBundle = previousAppBundle;
                AssetDatabase.SaveAssets();
            }
        }
    }
}
