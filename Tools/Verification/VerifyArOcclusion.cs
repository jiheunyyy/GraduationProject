using System;
using System.Reflection;
using ArHunt;
using ArHunt.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public static class VerifyArOcclusion
{
    const string RigPath = "Assets/_Project/Engine/ARRig/Prefabs/XR Origin (AR Rig).prefab";

    public static object CapturedBattle() =>
        VerificationScope.Run(scope =>
        {
            var app = scope.App;
            app.BeginScanning();
            var camera = app.arInput.playerCamera;
            var manager = camera.GetComponent<AROcclusionManager>();
            var planes = app.arRig.GetComponent<ARPlaneManager>();
            var platform = typeof(HuntSession).GetProperty(nameof(app.Platform));
            var wasPlatform = app.Platform;
            bool wasEnabled = manager.enabled,
                wasTracking = planes.enabled;
            try
            {
                // Use the scene's inactive phone rig synchronously, without starting an XR session in the editor.
                platform.SetValue(app, new PhonePlatform(app));
                int checks = 0;
                bool fieldWasActive = app.boardRoot.gameObject.activeSelf;
                bool cameraWasEnabled = camera.enabled;
                foreach (bool fieldDepth in new[] { true, false })
                foreach (bool detectPlanes in new[] { true, false })
                {
                    manager.enabled = fieldDepth;
                    planes.enabled = detectPlanes;
                    using (new BattleEnvironmentScope(app, camera))
                    {
                        if (
                            manager.enabled
                            || planes.enabled
                            || app.boardRoot.gameObject.activeSelf
                            || camera.enabled != cameraWasEnabled
                        )
                            throw new Exception("Captured fight did not isolate the field from the hand mask.");
                        checks++;
                    }
                    if (
                        manager.enabled != fieldDepth
                        || planes.enabled != detectPlanes
                        || app.boardRoot.gameObject.activeSelf != fieldWasActive
                    )
                        throw new Exception("Leaving the captured fight changed the field's AR settings.");
                    checks++;
                }
                return new { passed = checks };
            }
            finally
            {
                platform.SetValue(app, wasPlatform);
                manager.enabled = wasEnabled;
                planes.enabled = wasTracking;
            }
        });

    public static string Verify()
    {
        var root = PrefabUtility.LoadPrefabContents(RigPath);
        try
        {
            var background = root.GetComponentInChildren<ARCameraBackground>(true);
            var manager = background.GetComponent<AROcclusionManager>();
            if (!manager || !manager.enabled)
                throw new Exception("AR camera must contain an enabled occlusion manager BEFORE background Awake.");
            // Exercise the installed AR Foundation implementation, not a copy of its caching logic.
            // Prefab contents are in edit mode, so explicitly invoke the initialization callback.
            var type = typeof(ARCameraBackground);
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            type.GetMethod("Awake", flags).Invoke(background, null);
            var cached = type.GetField("m_OcclusionManager", flags).GetValue(background);
            if (!ReferenceEquals(cached, manager))
                throw new Exception("AR background failed to cache the camera's occlusion manager.");
            return "PASS: serialized occlusion manager enabled; ARCameraBackground.Awake caches the same manager. GPU depth/device occlusion still requires a phone test.";
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
