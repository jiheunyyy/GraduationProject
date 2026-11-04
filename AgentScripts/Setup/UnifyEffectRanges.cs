using System;
using MoleHunt.Prototype;
using MoleHunt.Prototype.Core;
using UnityEditor;

public static class UnifyEffectRanges
{
    public static object Apply()
    {
        var settings = AssetDatabase.LoadAssetAtPath<PrototypeSettings>("Assets/_Project/Prototype/Settings/PrototypeSettings.asset");
        settings.sensorEnterRadius = 1f;
        EditorUtility.SetDirty(settings); AssetDatabase.SaveAssetIfDirty(settings);
        int count = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:InteractiveObjectDefinition", new[] { "Assets/_Project/Prototype/Settings/Objects" }))
        {
            var d = AssetDatabase.LoadAssetAtPath<InteractiveObjectDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            d.radius = 1f;
            EditorUtility.SetDirty(d); AssetDatabase.SaveAssetIfDirty(d); count++;
        }
        if (count != 10) throw new Exception("Expected ten object definitions");
        return new { objects = count, objectRadius = 1f, sensorRadius = settings.sensorEnterRadius, sensorExitRadius = settings.CreateRoundRules().Sensors.ExitRadius };
    }
}
