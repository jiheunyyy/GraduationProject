using System;
using System.Collections.Generic;
using System.Linq;
using MoleHunt.Prototype.Core;
using UnityEditor;
using UnityEngine;

public static class ResizeDecorations
{
    public static object Apply()
    {
        var targets = new Dictionary<string,float> { {"stone_smallA",.12f}, {"stone_smallB",.108f}, {"log",.084f}, {"lily_small",.0405f} };
        var prefabs = AssetDatabase.FindAssets("t:BiomeDefinition",new[]{"Assets/_Project/Prototype/Settings/Biomes"})
            .Select(g=>AssetDatabase.LoadAssetAtPath<BiomeDefinition>(AssetDatabase.GUIDToAssetPath(g)))
            .SelectMany(d=>d.decorations).Where(p=>p && targets.ContainsKey(p.name)).Distinct().ToArray();
        if(prefabs.Length != targets.Count) throw new Exception("Expected four decoration prefabs");
        var report = new List<object>();
        foreach(var prefab in prefabs)
        {
            var path = AssetDatabase.GetAssetPath(prefab);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var rs = root.GetComponentsInChildren<Renderer>(true);
                var bounds = rs[0].bounds; foreach(var r in rs) bounds.Encapsulate(r.bounds);
                if(bounds.size.y <= 0) throw new Exception("Invalid height: " + prefab.name);
                float factor = targets[prefab.name] / bounds.size.y;
                foreach(Transform child in root.transform) { child.localScale *= factor; child.localPosition *= factor; }
                PrefabUtility.SaveAsPrefabAsset(root,path);
                report.Add(new { name=prefab.name, height=targets[prefab.name], factor });
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        return report;
    }
}
