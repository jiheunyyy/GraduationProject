using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class ApplyAppIcon
{
    const string IconDir = "Assets/_Project/Games/MoleHunt/Icon",
        IconPath = IconDir + "/app_icon.png";
    const string ForegroundPath = IconDir + "/app_icon_foreground.png",
        BackgroundPath = IconDir + "/app_icon_background.png";

    public static object Apply()
    {
        if (Application.isPlaying)
            throw new InvalidOperationException("Exit Play before editing assets.");
        Directory.CreateDirectory(IconDir);
        File.Copy("Temp/AppIcon/app_icon.png", IconPath, true);
        AssetDatabase.ImportAsset(IconPath, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(IconPath);
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
        var target = UnityEditor.Build.NamedBuildTarget.Unknown;
        var sizes = PlayerSettings.GetIconSizes(target, IconKind.Any);
        var icons = new Texture2D[sizes.Length];
        for (int i = 0; i < icons.Length; i++)
            icons[i] = icon;
        PlayerSettings.SetIcons(target, icons, IconKind.Any);
        var android = ApplyAndroidIcons(icon);
        AssetDatabase.SaveAssets();
        return new
        {
            icon = IconPath,
            slots = sizes.Length,
            android,
        };
    }

    static object ApplyAndroidIcons(Texture2D icon)
    {
        const int size = 512;
        const float safe = 66f / 108f;
        var cream = new Color(1f, .96f, .88f);
        var foreground = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var background = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var fill = new Color[size * size];
        for (int i = 0; i < fill.Length; i++)
            fill[i] = cream;
        foreground.SetPixels(fill);
        background.SetPixels(fill);
        int inner = Mathf.RoundToInt(size * safe),
            offset = (size - inner) / 2;
        // The imported icon asset is not CPU-readable; the PNG on disk is.
        var readable = new Texture2D(2, 2);
        readable.LoadImage(File.ReadAllBytes(IconPath));
        var source = readable.GetPixels();
        int sw = readable.width,
            sh = readable.height;
        for (int y = 0; y < inner; y++)
        for (int x = 0; x < inner; x++)
        {
            int sx = Mathf.Min(sw - 1, x * sw / inner),
                sy = Mathf.Min(sh - 1, y * sh / inner);
            foreground.SetPixel(offset + x, offset + y, source[sy * sw + sx]);
        }
        Object.DestroyImmediate(readable);
        foreground.Apply();
        background.Apply();
        File.WriteAllBytes(ForegroundPath, foreground.EncodeToPNG());
        File.WriteAllBytes(BackgroundPath, background.EncodeToPNG());
        Object.DestroyImmediate(foreground);
        Object.DestroyImmediate(background);
        foreach (var path in new[] { ForegroundPath, BackgroundPath })
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
        var fg = AssetDatabase.LoadAssetAtPath<Texture2D>(ForegroundPath);
        var bg = AssetDatabase.LoadAssetAtPath<Texture2D>(BackgroundPath);
        var target = UnityEditor.Build.NamedBuildTarget.Android;
        var report = new List<string>();
        foreach (var kind in PlayerSettings.GetSupportedIconKinds(target))
        {
            var platformIcons = PlayerSettings.GetPlatformIcons(target, kind);
            foreach (var slot in platformIcons)
            {
                // Two layers = adaptive (background, foreground); one layer = round / legacy.
                if (slot.maxLayerCount >= 2)
                    slot.SetTextures(bg, fg);
                else
                    slot.SetTextures(icon);
            }
            PlayerSettings.SetPlatformIcons(target, kind, platformIcons);
            report.Add($"{kind}: {platformIcons.Length} slots");
        }
        return report;
    }
}
