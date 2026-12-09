using System.Collections.Generic;
using System.Linq;
using ArHunt;
using ArHunt.Core;
using UnityEditor;
using UnityEngine;

public static class MeasureDecorations
{
    public static object Run()
    {
        var usage = new Dictionary<GameObject, List<string>>();
        foreach (
            var guid in AssetDatabase.FindAssets(
                "t:BiomeAsset",
                new[] { "Assets/_Project/Games/SignalHunter/Settings/Biomes" }
            )
        )
        {
            var d = AssetDatabase.LoadAssetAtPath<BiomeAsset>(AssetDatabase.GUIDToAssetPath(guid));
            if (d.decorations == null)
                continue;
            foreach (var p in d.decorations)
                if (p)
                {
                    if (!usage.ContainsKey(p))
                        usage[p] = new List<string>();
                    usage[p].Add(d.displayName);
                }
        }
        var result = new List<object>();
        foreach (var pair in usage.OrderBy(p => p.Key.name))
        {
            var go = Object.Instantiate(pair.Key);
            try
            {
                var rs = go.GetComponentsInChildren<Renderer>();
                var b = rs[0].bounds;
                foreach (var r in rs)
                    b.Encapsulate(r.bounds);
                result.Add(
                    new
                    {
                        name = pair.Key.name,
                        biomes = pair.Value,
                        height = b.size.y,
                        width = b.size.x,
                        depth = b.size.z,
                    }
                );
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
        return result;
    }
}
