using System;
using System.IO;
using MoleHunt.Shared;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SignalHunter.Editor
{
    public static class SignalHunterAndroidBuild
    {
        public const string Output="Builds/Android/SignalHunter.apk";
        public static string Status {get;private set;}="idle";
        public static string Begin()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)throw new InvalidOperationException("Stop Play/build first.");
            if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android)throw new InvalidOperationException("Switch to Android first.");
            Status="queued"; EditorApplication.update-=Scheduled; EditorApplication.update+=Scheduled; return Status;
        }
        static void Scheduled(){EditorApplication.update-=Scheduled;Build();}
        [MenuItem("Signal Hunter/Build Android APK")]
        public static void Build()
        {
            var identity=AssetDatabase.LoadAssetAtPath<GameIdentity>(SignalHunterSetup.IdentityPath);
            if(!identity)throw new InvalidOperationException("Run Signal Hunter setup first.");
            identity.Validate();
            string product=PlayerSettings.productName, id=PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            // A build that crashed mid-way leaves our identity in ProjectSettings; the mole game's build reads the
            // project values as they are, so restore the mole identity before remembering what to put back.
            if(product==identity.title || id==identity.androidIdentifier)
            {
                Debug.LogWarning($"[Signal Hunter build] ProjectSettings still carried the Signal Hunter identity ({product} / {id}); restoring the mole game identity first.");
                product=MoleHunt.Prototype.Editor.PrototypeAndroidBuild.ProductName; id=MoleHunt.Prototype.Editor.PrototypeAndroidBuild.ApplicationIdentifier;
                PlayerSettings.productName=product; PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,id);
            }
            bool bundle=EditorUserBuildSettings.buildAppBundle;
            var preloads=PlayerSettings.GetPreloadedAssets();
            Status="building";
            try
            {
                PlayerSettings.productName=identity.title;
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,identity.androidIdentifier);
                EditorUserBuildSettings.buildAppBundle=false;
                Directory.CreateDirectory("Builds/Android");
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{SignalHunterSetup.ScenePath},locationPathName=Output,target=BuildTarget.Android,options=BuildOptions.None});
                Status=$"{report.summary.result}: errors={report.summary.totalErrors}, path={Output}";
                File.WriteAllText("Builds/Android/SignalHunter-build.txt",Status);
                if(report.summary.result!=BuildResult.Succeeded)Debug.LogError(Status);
            }
            catch(Exception error){Status="failed: "+error; Debug.LogException(error);}
            finally
            {
                PlayerSettings.productName=product; PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,id);
                EditorUserBuildSettings.buildAppBundle=bundle; PlayerSettings.SetPreloadedAssets(preloads); AssetDatabase.SaveAssets();
            }
        }
    }
}
