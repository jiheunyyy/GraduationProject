using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Core;
using ArHunt.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class RefreshPresentationAssets
{
    public static object MigrateHuntShadow()
    {
        if (Application.isPlaying)
            throw new InvalidOperationException("Exit Play before editing assets.");
        int migrated = 0;
        var paths = AssetDatabase.FindAssets("t:MonsterHuntProfile").Select(AssetDatabase.GUIDToAssetPath).ToList();
        foreach (var path in paths)
        {
            var legacy = Regex.Match(File.ReadAllText(path), @"(?m)^\s*moleVisualDiameter:\s*([0-9.eE+-]+)");
            if (!legacy.Success)
                continue;
            var profile = AssetDatabase.LoadAssetAtPath<MonsterHuntProfile>(path);
            profile.settings.contactShadowDiameter =
                float.Parse(legacy.Groups[1].Value, CultureInfo.InvariantCulture) * 1.2f;
            EditorUtility.SetDirty(profile);
            migrated++;
        }
        AssetDatabase.SaveAssets();
        paths.Add("Assets/_Project/Games/MoleHunt/Settings/GameSettings.asset");
        AssetDatabase.ForceReserializeAssets(paths);
        return new { migrated };
    }

    public static object SerializeBiomes()
    {
        if (Application.isPlaying)
            throw new InvalidOperationException("Exit Play before editing assets.");
        var paths = AssetDatabase.FindAssets("t:BiomeDefinition").Select(AssetDatabase.GUIDToAssetPath).ToList();
        paths.Add("Assets/_Project/Games/MoleHunt/Settings/GameSettings.asset");
        AssetDatabase.ForceReserializeAssets(paths);
        return new { assets = paths.Count };
    }

    public static object SerializeMonsters()
    {
        if (Application.isPlaying)
            throw new InvalidOperationException("Exit Play before editing assets.");
        var paths = AssetDatabase.FindAssets("t:MonsterDefinition").Select(AssetDatabase.GUIDToAssetPath).ToArray();
        AssetDatabase.ForceReserializeAssets(paths);
        return new { serialized = paths.Length };
    }
}
