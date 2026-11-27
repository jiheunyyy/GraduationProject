using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ArHunt.Editor
{
    public static class HuntAndroidBuild
    {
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
        public static void ApplyIcons(string folder)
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

        public static bool IsBundle(string output) =>
            string.Equals(Path.GetExtension(output), ".aab", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Builds one scene for Android. The extension of the output picks the format: ".aab" gives an app bundle
        /// for the Play Store, anything else an APK.
        /// </summary>
        public static string Build(string scene, string output, string title, string package, string icons,
            string[] extraDefines = null)
        {
            var android = NamedBuildTarget.Android;
            var name = PlayerSettings.productName;
            var identifier = PlayerSettings.GetApplicationIdentifier(android);
            var plain = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any);
            var slots = PlayerSettings.GetSupportedIconKinds(android)
                .ToDictionary(kind => kind, kind => PlayerSettings.GetPlatformIcons(android, kind));
            bool bundle = EditorUserBuildSettings.buildAppBundle;
            var preloads = PlayerSettings.GetPreloadedAssets();
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            string status = "failed";
            try
            {
                PlayerSettings.productName = title;
                PlayerSettings.SetApplicationIdentifier(android, package);
                ApplyIcons(icons);
                EditorUserBuildSettings.buildAppBundle = IsBundle(output);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { scene },
                    locationPathName = output,
                    target = BuildTarget.Android,
                    options = BuildOptions.DetailedBuildReport,
                    extraScriptingDefines = extraDefines ?? Array.Empty<string>(),
                });
                status = $"{report.summary.result}: errors={report.summary.totalErrors}, path={output}";
                if (report.summary.result != BuildResult.Succeeded)
                    Debug.LogError(status);
                return status;
            }
            catch (Exception error)
            {
                status = "failed: " + error;
                throw;
            }
            finally
            {
                PlayerSettings.productName = name;
                PlayerSettings.SetApplicationIdentifier(android, identifier);
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, plain, IconKind.Any);
                foreach (var pair in slots)
                    PlayerSettings.SetPlatformIcons(android, pair.Key, pair.Value);
                EditorUserBuildSettings.buildAppBundle = bundle;
                PlayerSettings.SetPreloadedAssets(preloads);
                AssetDatabase.SaveAssets();
                File.WriteAllText(Path.ChangeExtension(output, null) + "-build.txt", status);
            }
        }
    }
}
