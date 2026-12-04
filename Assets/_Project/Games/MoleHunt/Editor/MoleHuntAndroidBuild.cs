using System;
using ArHunt;
using ArHunt.Editor;
using UnityEditor;
using UnityEngine;

namespace MoleHunt.Editor
{
    public static class MoleHuntAndroidBuild
    {
        public const string Output = "Builds/Android/MoleHunt.apk";

        public static string Status { get; private set; } = "idle";

        public static string Begin()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
                throw new Exception("Stop Play/build first");
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new Exception("Switch target to Android first");
            Status = "queued";
            EditorApplication.update -= BuildScheduled;
            EditorApplication.update += BuildScheduled;
            return Status;
        }

        static void BuildScheduled()
        {
            EditorApplication.update -= BuildScheduled;
            Build();
        }

        [MenuItem("Mole Hunt/Build Android APK")]
        public static void Build()
        {
            EditorApplication.delayCall -= Build;
            Status = "building";
            try
            {
                // The name and the package come from the game's identity asset and are set for every build, so a
                // crashed Signal Hunter build (which swaps these values for a while) cannot leak into this APK.
                var identity = AssetDatabase.LoadAssetAtPath<GameIdentity>(MoleHuntSceneSetup.IdentityPath);
                identity.Validate();
                Status = HuntAndroidBuild.Build(MoleHuntSceneSetup.ScenePath, Output, identity.title,
                    identity.androidIdentifier, MoleHuntSceneSetup.Root + "/Icon/");
            }
            catch (Exception e)
            {
                Status = "failed: " + e;
                Debug.LogException(e);
            }
        }
    }
}
