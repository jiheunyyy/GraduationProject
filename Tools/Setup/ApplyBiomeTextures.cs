using System.IO;
using ArHunt;
using ArHunt.Core;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Turns the downloaded CC0 ground textures (ModelSources/오브젝트/Textures, kept unchanged) into the biome tiles:
/// resampled to 256 px, colour-adjusted to the game's pastel tone, saved as PNG in Engine/Textures/Biomes, imported
/// as repeating textures and linked to the four biome
/// definitions. Run: unity command run_script --file Tools/Setup/ApplyBiomeTextures.cs --entry ApplyBiomeTextures.Apply
/// </summary>
public static class ApplyBiomeTextures
{
    const string Sources = "ModelSources/오브젝트/Textures",
        Output = "Assets/_Project/Engine/Textures/Biomes";
    const string Biomes = "Assets/_Project/Games/SignalHunter/Settings/Biomes";
    const int Size = 256;

    struct Job
    {
        public string asset,
            source;
        public float saturation,
            value,
            hue;
    } // hue: shift in turns (−0.06 = towards red)

    // One tile per 0.1 m cell. Snow stays bright (contrast rule: bright tile on dark floors), swamp and leaves stay dark.
    static readonly Job[] Jobs =
    {
        new Job
        {
            asset = "Biome Snow",
            source = "Danimal/Suelo_nieve.jpg",
            saturation = 1f,
            value = 1f,
        },
        new Job
        {
            asset = "Biome Flower",
            source = "Cethiel/Grass_03.png",
            saturation = 1.25f,
            value = 1.3f,
        },
        new Job
        {
            asset = "Biome Swamp",
            source = "Cethiel/Dirt_01.png",
            saturation = 1.1f,
            value = .8f,
        },
        new Job
        {
            asset = "Biome Leaves",
            source = "Cethiel/Dirt_04.png",
            saturation = 1.45f,
            value = 1.05f,
            hue = -.055f,
        },
    };

    public static object Apply()
    {
        Directory.CreateDirectory(Output);
        var report = new System.Collections.Generic.List<object>();
        foreach (var job in Jobs)
        {
            var definition = AssetDatabase.LoadAssetAtPath<BiomeAsset>($"{Biomes}/{job.asset}.asset");
            if (!definition)
                throw new System.InvalidOperationException("biome definition missing: " + job.asset);
            var source = new Texture2D(2, 2);
            source.LoadImage(File.ReadAllBytes($"{Sources}/{job.source}"));
            var tile = new Texture2D(Size, Size, TextureFormat.RGB24, false);
            var px = new Color[Size * Size];
            // Box filter: average the source pixels covering each output pixel (the sources are 2x and 1x the size).
            int step = Mathf.Max(1, source.width / Size);
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                Color sum = Color.black;
                int n = 0;
                for (int dy = 0; dy < step; dy++)
                for (int dx = 0; dx < step; dx++)
                {
                    sum += source.GetPixel(
                        (x * source.width / Size + dx) % source.width,
                        (y * source.height / Size + dy) % source.height
                    );
                    n++;
                }
                var c = sum / n;
                Color.RGBToHSV(c, out float h, out float s, out float v);
                px[y * Size + x] = Color.HSVToRGB(
                    Mathf.Repeat(h + job.hue, 1),
                    Mathf.Clamp01(s * job.saturation),
                    Mathf.Clamp01(v * job.value)
                );
            }
            tile.SetPixels(px);
            tile.Apply();
            string path = $"{Output}/biome_{definition.Id}.png";
            File.WriteAllBytes(path, tile.EncodeToPNG());
            Object.DestroyImmediate(source);
            Object.DestroyImmediate(tile);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.isReadable = true;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.maxTextureSize = Size;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
            definition.tileTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            EditorUtility.SetDirty(definition);
            report.Add(
                new
                {
                    biome = definition.Id,
                    texture = path,
                    source = job.source,
                }
            );
        }
        AssetDatabase.SaveAssets();
        return report;
    }
}
