using System;
using MoleHunt.Editor;
using UnityEditor;
using UnityEngine;

namespace ArHunt.Editor
{
    /// <summary>
    /// Explicit asset writes that used to live beside verifications. Verification entry points never save
    /// assets; these are run on purpose from the editor and persist the current in-memory GameSettings.
    /// </summary>
    public static class VerificationSettingsTools
    {
        static GameSettings Settings =>
            AssetDatabase.LoadAssetAtPath<GameSettings>(MoleHuntSceneSetup.SettingsPath)
            ?? throw new InvalidOperationException("GameSettings missing: " + MoleHuntSceneSetup.SettingsPath);

        /// <summary>Formerly OpeningVerification.SetSkip.</summary>
        public static string SetSkipOpening(bool value)
        {
            if (Application.isPlaying)
                throw new InvalidOperationException("Stop Play first");
            var settings = Settings;
            settings.skipOpening = value;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
            return "skipOpening=" + value;
        }

        /// <summary>Formerly FloorScanVerification.SaveSettings and TorchVerification.SaveSettings.</summary>
        public static string SaveSettings()
        {
            if (Application.isPlaying)
                throw new InvalidOperationException(
                    "Stop Play first: the Play-mode settings object is a runtime copy."
                );
            var settings = Settings;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
            return "saved GameSettings.asset";
        }
    }
}
