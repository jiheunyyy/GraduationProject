using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public static class VerifyArOcclusion
{
    const string RigPath = "Assets/_Project/Prototype/ARRig/Prefabs/XR Origin (AR Rig).prefab";

    public static string Apply()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
        var root = PrefabUtility.LoadPrefabContents(RigPath);
        try
        {
            var background = root.GetComponentInChildren<ARCameraBackground>(true);
            var manager = background.GetComponent<AROcclusionManager>();
            if (!manager) manager = background.gameObject.AddComponent<AROcclusionManager>();
            manager.enabled = true;
            manager.requestedEnvironmentDepthMode = EnvironmentDepthMode.Fastest;
            manager.environmentDepthTemporalSmoothingRequested = true;
            manager.requestedOcclusionPreferenceMode = OcclusionPreferenceMode.PreferEnvironmentOcclusion;
            PrefabUtility.SaveAsPrefabAsset(root, RigPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        return Verify();
    }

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
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
}
