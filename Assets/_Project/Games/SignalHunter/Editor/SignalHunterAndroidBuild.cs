using System;
using System.Linq;
using ArHunt;
using ArHunt.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace SignalHunter.Editor
{
    public static class SignalHunterAndroidBuild
    {
        public const string Output = "Builds/Android/SignalHunter.apk";
        public const string TestOutput = "Builds/Android/SignalHunter-test.apk";
        const string TestDefine = "SIGNAL_TEST_UNLOCK";

        public static string Status { get; private set; } = "idle";
        static bool queuedTest;

        public static string Begin() => QueueBuild(false);

        public static string BeginTest() => QueueBuild(true);

        static string QueueBuild(bool test)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
                throw new InvalidOperationException("Stop Play/build first.");
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new InvalidOperationException("Switch to Android first.");
            if (Status == "queued")
                throw new InvalidOperationException("An Android build is already queued.");
            queuedTest = test;
            Status = "queued";
            EditorApplication.update += Scheduled;
            return Status;
        }

        static void Scheduled()
        {
            EditorApplication.update -= Scheduled;
            Build(queuedTest);
        }

        [MenuItem("Signal Hunter/Build Android APK")]
        public static void Build() => Build(false);

        [MenuItem("Signal Hunter/Build Android APK (테스트 해금)")]
        public static void BuildTest() => Build(true);

        static void Build(bool test)
        {
            var android = NamedBuildTarget.Android;
            PlayerSettings.GetScriptingDefineSymbols(android, out string[] defines);
            var cleanDefines = defines.Where(symbol => symbol != TestDefine).ToArray();
            if (cleanDefines.Length != defines.Length)
                PlayerSettings.SetScriptingDefineSymbols(android, cleanDefines);
            var identity = AssetDatabase.LoadAssetAtPath<GameIdentity>(SignalHunterSetup.IdentityPath);
            identity.Validate();
            Status = "building";
            try
            {
                Status = HuntAndroidBuild.Build(SignalHunterSetup.ScenePath, test ? TestOutput : Output,
                    identity.title, identity.androidIdentifier, SignalHunterSetup.Root + "/Icon/",
                    test ? new[] { TestDefine } : Array.Empty<string>());
            }
            catch (Exception error)
            {
                Status = "failed: " + error;
                Debug.LogException(error);
            }
        }
    }
}
