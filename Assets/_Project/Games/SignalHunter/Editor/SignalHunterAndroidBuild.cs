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
        public const string BundleOutput = "Builds/Android/SignalHunter.aab";
        const string TestDefine = "SIGNAL_TEST_UNLOCK";

        public static string Status { get; private set; } = "idle";
        static string queuedOutput;

        public static string Begin() => QueueBuild(Output);

        public static string BeginTest() => QueueBuild(TestOutput);

        public static string BeginBundle() => QueueBuild(BundleOutput);

        static string QueueBuild(string output)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
                throw new InvalidOperationException("Stop Play/build first.");
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new InvalidOperationException("Switch to Android first.");
            if (Status == "queued")
                throw new InvalidOperationException("An Android build is already queued.");
            queuedOutput = output;
            Status = "queued";
            EditorApplication.update += Scheduled;
            return Status;
        }

        static void Scheduled()
        {
            EditorApplication.update -= Scheduled;
            Build(queuedOutput);
        }

        [MenuItem("Signal Hunter/Build Android APK")]
        public static void Build() => Build(Output);

        [MenuItem("Signal Hunter/Build Android APK (테스트 해금)")]
        public static void BuildTest() => Build(TestOutput);

        [MenuItem("Signal Hunter/Build Android AAB (Play 스토어)")]
        public static void BuildBundle() => Build(BundleOutput);

        /// <summary>
        /// What keeps a bundle from being signed for the Play Store, or null. Without a custom keystore Unity signs
        /// with the debug key, which the Play Store rejects only after the upload.
        /// </summary>
        static string SigningProblem()
        {
            const string where = " (Project Settings > Player > Publishing Settings)";
            if (!PlayerSettings.Android.useCustomKeystore || string.IsNullOrEmpty(PlayerSettings.Android.keystoreName)
                || string.IsNullOrEmpty(PlayerSettings.Android.keyaliasName))
                return "A Play Store bundle needs an upload keystore and key alias" + where;
            if (string.IsNullOrEmpty(PlayerSettings.Android.keystorePass)
                || string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass))
                return "Enter the keystore and key passwords first; Unity forgets them on restart" + where;
            return null;
        }

        static void Build(string output)
        {
            bool test = output == TestOutput;
            if (HuntAndroidBuild.IsBundle(output) && SigningProblem() is string problem)
            {
                Status = "failed: " + problem;
                Debug.LogError(problem);
                return;
            }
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
                Status = HuntAndroidBuild.Build(SignalHunterSetup.ScenePath, output, identity.title,
                    identity.androidIdentifier, SignalHunterSetup.Root + "/Icon/",
                    // The test build also keeps the device log's running commentary (DeviceLog).
                    test ? new[] { TestDefine, DeviceLog.Define } : Array.Empty<string>());
            }
            catch (Exception error)
            {
                Status = "failed: " + error;
                Debug.LogException(error);
            }
        }
    }
}
