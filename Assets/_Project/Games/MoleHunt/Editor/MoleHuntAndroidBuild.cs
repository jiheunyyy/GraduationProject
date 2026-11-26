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

        /// <summary>The mole game's identity. Set explicitly before every build so a crashed Signal Hunter build
        /// (which swaps these values temporarily) can never leak its name or package into this APK.</summary>
        public const string ProductName = "두더지 몰이",
            ApplicationIdentifier = "com.graduationproject.molehunt.prototype";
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
                Status = HuntAndroidBuild.Build(MoleHuntSceneSetup.ScenePath, Output, ProductName,
                    ApplicationIdentifier, MoleHuntSceneSetup.Root + "/Icon/");
            }
            catch (Exception e)
            {
                Status = "failed: " + e;
                Debug.LogException(e);
            }
        }
    }
}
