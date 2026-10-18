using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MoleHunt.Prototype.Editor
{
    public static class PrototypeAndroidBuild
    {
        public const string Output = "Builds/Android/Prototype_Integrated.apk";
        public static string Status { get; private set; } = "idle";
        public static string Begin()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) throw new Exception("Stop Play/build first");
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android) throw new Exception("Switch target to Android first");
            Status = "queued"; EditorApplication.update -= BuildScheduled; EditorApplication.update += BuildScheduled; return Status;
        }
        static void BuildScheduled()
        { EditorApplication.update -= BuildScheduled; Build(); }
        [MenuItem("Mole Hunt/Prototype/Build Integrated Android APK")]
        public static void Build()
        {
            EditorApplication.delayCall -= Build;
            Status = "building";
            var entry = PlayerSettings.Android.applicationEntry;
            var identifier = PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android);
            var productName = PlayerSettings.productName;
            var bundle = EditorUserBuildSettings.buildAppBundle;
            var preloads = PlayerSettings.GetPreloadedAssets();
            try
            {
                Directory.CreateDirectory("Builds/Android");
                PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
                // Existing project toolchain uses Activity to avoid the GameActivity CMake failure.
                PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
                PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.graduationproject.molehunt.prototype");
                PlayerSettings.productName = "두더지 몰이";
                EditorUserBuildSettings.buildAppBundle = false;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = new[] { PrototypeSceneSetup.ScenePath }, locationPathName = Output,
                    target = BuildTarget.Android, options = BuildOptions.None });
                Status = $"{report.summary.result}: errors={report.summary.totalErrors}, bytes={report.summary.totalSize}, path={Output}";
                File.WriteAllText("Builds/Android/Prototype_Integrated-build.txt", Status);
                if (report.summary.result != BuildResult.Succeeded) Debug.LogError(Status);
            }
            catch (Exception e) { Status = "failed: " + e; Debug.LogException(e); }
            finally
            {
                PlayerSettings.Android.applicationEntry = entry;
                PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, identifier);
                PlayerSettings.productName = productName;
                PlayerSettings.SetPreloadedAssets(preloads); EditorUserBuildSettings.buildAppBundle = bundle;
                AssetDatabase.SaveAssets();
            }
        }
    }
}
