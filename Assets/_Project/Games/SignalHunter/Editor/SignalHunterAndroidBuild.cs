using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ArHunt;
using MoleHunt.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SignalHunter.Editor
{
    public static class SignalHunterAndroidBuild
    {
        public const string Output = "Builds/Android/SignalHunter.apk";
        public const string TestOutput = "Builds/Android/SignalHunter-test.apk";
        const string TestDefine = "SIGNAL_TEST_UNLOCK";

        // The game's own icon (its menu backdrop; made by ModelSources/SignalHunter/Tools/build_app_icon.ps1) and
        // the mole game's, which the project settings carry between builds.
        const string IconFolder = "Assets/_Project/Games/SignalHunter/Icon/",
            MoleIconFolder = "Assets/_Project/Games/MoleHunt/Icon/";

        static Texture2D Icon(string folder, string name)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + name + ".png");
            if (!texture)
                throw new InvalidOperationException("App icon missing: " + folder + name + ".png");
            return texture;
        }

        /// <summary>
        /// Puts the icons of the given folder into the project settings: the plain icon, and both layers of every
        /// adaptive Android icon. One-layer Android slots (round, legacy) are left as they are; the project keeps
        /// them empty.
        /// </summary>
        static void ApplyIcons(string folder)
        {
            Texture2D plain = Icon(folder, "app_icon"),
                background = Icon(folder, "app_icon_background"),
                foreground = Icon(folder, "app_icon_foreground");
            var sizes = PlayerSettings.GetIconSizes(NamedBuildTarget.Unknown, IconKind.Any);
            var icons = new Texture2D[Mathf.Max(1, sizes.Length)];
            for (int i = 0; i < icons.Length; i++)
                icons[i] = plain;
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, icons, IconKind.Any);
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android))
            {
                var slots = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                bool changed = false;
                foreach (var slot in slots)
                    if (slot.maxLayerCount >= 2)
                    {
                        slot.SetTextures(background, foreground);
                        changed = true;
                    }
                if (changed)
                    PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, slots);
            }
        }

        /// <summary>Whether the project settings carry this folder's plain icon now.</summary>
        static bool IconsAre(string folder)
        {
            var icons = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any);
            return icons.Length > 0 && icons[0] && AssetDatabase.GetAssetPath(icons[0]) == folder + "app_icon.png";
        }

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
            string output = test ? TestOutput : Output;
            string statusPath = Path.ChangeExtension(output, null) + "-build.txt";
            var identity = AssetDatabase.LoadAssetAtPath<GameIdentity>(SignalHunterSetup.IdentityPath);
            if (!identity)
                throw new InvalidOperationException("Run Signal Hunter setup first.");
            identity.Validate();
            string product = PlayerSettings.productName,
                id = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            // A build that crashed mid-way leaves our identity in ProjectSettings; the mole game's build reads the
            // project values as they are, so restore the mole identity before remembering what to put back.
            if (product == identity.title || id == identity.androidIdentifier)
            {
                Debug.LogWarning(
                    $"[Signal Hunter build] ProjectSettings still carried the Signal Hunter identity ({product} / {id}); restoring the mole game identity first."
                );
                product = MoleHunt.Editor.MoleHuntAndroidBuild.ProductName;
                id = MoleHunt.Editor.MoleHuntAndroidBuild.ApplicationIdentifier;
                PlayerSettings.productName = product;
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, id);
            }
            // The same for the icon: one left behind by a build that did not finish goes back to the mole game's first.
            if (IconsAre(IconFolder))
            {
                Debug.LogWarning(
                    "[Signal Hunter build] ProjectSettings still carried the Signal Hunter icon; restoring the mole game icon first."
                );
                ApplyIcons(MoleIconFolder);
            }
            bool moleIcons = IconsAre(MoleIconFolder);
            bool bundle = EditorUserBuildSettings.buildAppBundle;
            var preloads = PlayerSettings.GetPreloadedAssets();
            Status = "building";
            try
            {
                PlayerSettings.productName = identity.title;
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, identity.androidIdentifier);
                ApplyIcons(IconFolder);
                EditorUserBuildSettings.buildAppBundle = false;
                Directory.CreateDirectory("Builds/Android");
                // Unity adds these symbols to this player's compilation only, even if the build is interrupted.
                var report = BuildPipeline.BuildPlayer(
                    new BuildPlayerOptions
                    {
                        scenes = new[] { SignalHunterSetup.ScenePath },
                        locationPathName = output,
                        target = BuildTarget.Android,
                        options = BuildOptions.None,
                        extraScriptingDefines = test ? new[] { TestDefine } : Array.Empty<string>(),
                    }
                );
                Status = $"{report.summary.result}: errors={report.summary.totalErrors}, path={output}";
                if (report.summary.result != BuildResult.Succeeded)
                    Debug.LogError(Status);
            }
            catch (Exception error)
            {
                Status = "failed: " + error;
                Debug.LogException(error);
            }
            finally
            {
                PlayerSettings.GetScriptingDefineSymbols(android, out string[] current);
                if (!current.SequenceEqual(cleanDefines))
                    PlayerSettings.SetScriptingDefineSymbols(android, cleanDefines);
                PlayerSettings.productName = product;
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, id);
                // Back to the mole game's icon when that is what the project carried (it is, unless someone changed the icons by hand).
                try
                {
                    if (moleIcons)
                        ApplyIcons(MoleIconFolder);
                }
                catch (Exception error)
                {
                    Debug.LogException(error);
                }
                EditorUserBuildSettings.buildAppBundle = bundle;
                PlayerSettings.SetPreloadedAssets(preloads);
                AssetDatabase.SaveAssets();
                File.WriteAllText(statusPath, Status);
            }
        }
    }
}
