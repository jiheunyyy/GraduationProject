using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public static class ApplyArOcclusion
{
    const string RigPath = "Assets/_Project/Engine/ARRig/Prefabs/XR Origin (AR Rig).prefab";

    public static string Apply()
    {
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Stop Play mode first.");
        var root = PrefabUtility.LoadPrefabContents(RigPath);
        try
        {
            var background = root.GetComponentInChildren<ARCameraBackground>(true);
            var manager = background.GetComponent<AROcclusionManager>();
            if (!manager)
                manager = background.gameObject.AddComponent<AROcclusionManager>();
            manager.enabled = true;
            manager.requestedEnvironmentDepthMode = EnvironmentDepthMode.Fastest;
            manager.environmentDepthTemporalSmoothingRequested = true;
            manager.requestedOcclusionPreferenceMode = OcclusionPreferenceMode.PreferEnvironmentOcclusion;
            PrefabUtility.SaveAsPrefabAsset(root, RigPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        return "AR occlusion configured; run VerifyArOcclusion.Verify to check background caching.";
    }
}
