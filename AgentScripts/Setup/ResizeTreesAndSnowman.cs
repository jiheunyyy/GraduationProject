using System;
using System.Collections.Generic;
using MoleHunt.Prototype.Core;
using UnityEditor;
using UnityEngine;

public static class ResizeTreesAndSnowman
{
    public static object Apply()
        => Resize(new[]{"Pine","Apple Tree","Oak","Snowman"});
    public static object HiveAndCrate() => Resize(new[]{"Beehive","Basket"});
    public static object Frog() => Resize(new[]{"Frog"});
    static object Resize(string[] names)
    {
        var report = new List<object>();
        foreach(var name in names)
        {
            float height = name == "Frog" ? .119f : name == "Basket" ? .144f : name == "Snowman" || name == "Beehive" ? .35f : .65f;
            var d = AssetDatabase.LoadAssetAtPath<InteractiveObjectDefinition>("Assets/_Project/Prototype/Settings/Objects/Object " + name + ".asset");
            string path = AssetDatabase.GetAssetPath(d.prefab);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var renderers = root.GetComponentsInChildren<Renderer>(true);
                var bounds = renderers[0].bounds; foreach(var r in renderers) bounds.Encapsulate(r.bounds);
                if (bounds.size.y <= 0) throw new Exception("Invalid model height: " + name);
                float factor = height / bounds.size.y;
                foreach(Transform child in root.transform) { child.localScale *= factor; child.localPosition *= factor; }
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            if(name == "Basket")
            {
                float ratio = height / d.height;
                d.foodScale *= ratio; d.containerFillHeight *= ratio; d.containerInteriorSize *= ratio;
                d.stockBaseHeight *= ratio; d.stockSpacing *= ratio;
                for(int i=0;i<d.stockPositions.Length;i++) d.stockPositions[i] *= ratio;
            }
            d.height = height; EditorUtility.SetDirty(d); AssetDatabase.SaveAssetIfDirty(d);
            report.Add(new { name, height, reservedRadius = VisualFootprint.ObjectRadius(d), foodLanding = VisualFootprint.FoodLandingDistance(d) });
        }
        return report;
    }
}
