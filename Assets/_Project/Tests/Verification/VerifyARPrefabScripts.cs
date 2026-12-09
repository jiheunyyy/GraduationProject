using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class VerifyARPrefabScripts
{
    public static object Run()
    {
        var missing = new List<string>();
        int prefabs = 0;
        var scenes = AssetDatabase.FindAssets("t:Scene", new[] { "Assets/_Project/Games" })
            .Select(AssetDatabase.GUIDToAssetPath).ToArray();
        if (scenes.Length == 0)
            throw new Exception("No game scenes found");
        foreach (var path in AssetDatabase.GetDependencies(scenes, true))
        {
            if (!path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                continue;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            prefabs++;
            foreach (var node in prefab.GetComponentsInChildren<Transform>(true))
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject) > 0)
                    missing.Add(path + " :: " + node.name);
        }
        if (missing.Count > 0)
            throw new Exception(string.Join("\n", missing));
        var plane = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/_Project/Engine/ARRig/Prefabs/AR Feathered Plane.prefab"
        );
        var warnings = new List<string>();
        Application.LogCallback capture = (message, stack, type) =>
        {
            if (message.Contains("referenced script"))
                warnings.Add(message);
        };
        GameObject clone = null;
        Application.logMessageReceived += capture;
        try
        {
            clone = UnityEngine.Object.Instantiate(plane);
            if (
                clone.GetComponents<Component>().Length != 7
                || GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(clone) != 0
            )
                throw new Exception("AR plane components are incomplete");
        }
        finally
        {
            if (clone)
                UnityEngine.Object.DestroyImmediate(clone);
            Application.logMessageReceived -= capture;
        }
        if (warnings.Count > 0)
            throw new Exception(string.Join("\n", warnings));
        return new
        {
            prefabs,
            missingScripts = missing.Count,
            planeInstantiationWarnings = warnings.Count,
        };
    }
}
