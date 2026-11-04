using System;
using MoleHunt.Prototype;
using UnityEditor;
using UnityEngine;

public static class SetSensorNotification
{
    public static object Apply()
    {
        const string path = "Assets/_Project/Prototype/Audio/Objects/cue_sensor_notification.mp3";
        var importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (!importer) throw new Exception("Sensor audio importer missing");
        importer.forceToMono = true;
        importer.SaveAndReimport();
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        if (!clip || clip.length <= 0) throw new Exception("Sensor audio failed to import");
        var settings = AssetDatabase.LoadAssetAtPath<PrototypeSettings>("Assets/_Project/Prototype/Settings/PrototypeSettings.asset");
        settings.sensorClip = clip;
        EditorUtility.SetDirty(settings); AssetDatabase.SaveAssetIfDirty(settings);
        return new { clip.name, clip.length, clip.channels, settings.sensorVolume };
    }
}
