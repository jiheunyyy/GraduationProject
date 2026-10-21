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
            // App name, package ID, portrait orientation and the Activity entry (GameActivity fails in CMake on
            // this toolchain) are fixed in the project settings; the build only forces an APK instead of a bundle.
            var bundle = EditorUserBuildSettings.buildAppBundle;
            var preloads = PlayerSettings.GetPreloadedAssets();
            try
            {
                Directory.CreateDirectory("Builds/Android");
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
                PlayerSettings.SetPreloadedAssets(preloads); EditorUserBuildSettings.buildAppBundle = bundle;
                AssetDatabase.SaveAssets();
            }
        }
    }
}
