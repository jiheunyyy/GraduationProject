using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ArHunt;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Links the spell effect sheets to Signal Hunter's attack spells. The sheets and the table
/// (ModelSources/SignalHunter/Tools/spell_fx.tsv) are written by ModelSources/SignalHunter/Tools/build_fx.py.
/// Imports the sheets as crisp pixel art, makes the one unlit transparent material they are drawn with, and fills
/// each spell's flipbook settings from the table.
/// Run: unity command run_script --file Tools/Setup/ApplySpellEffects.cs --entry ApplySpellEffects.Apply
/// </summary>
public static class ApplySpellEffects
{
    const string Game = "Assets/_Project/Games/SignalHunter",
        Sheets = Game + "/Effects/Spells/",
        Table = "ModelSources/SignalHunter/Tools/spell_fx.tsv";

    public static object Apply()
    {
        AssetDatabase.Refresh();
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Game + "/Effects/Spells" }))
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
            if (
                importer.filterMode == FilterMode.Point
                && !importer.mipmapEnabled
                && importer.textureCompression == TextureImporterCompression.Uncompressed
                && importer.alphaIsTransparency
                && importer.npotScale == TextureImporterNPOTScale.None
                && importer.wrapMode == TextureWrapMode.Clamp
                && importer.textureType == TextureImporterType.Default
                && importer.maxTextureSize >= 2048
            )
                continue;
            importer.textureType = TextureImporterType.Default;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
        }

        const string materialPath = Sheets + "SpellFlipbook.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (!material)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(material, materialPath);
        }
        // Unlit, alpha-blended, seen from both sides, drawn after the opaque scene without writing depth.
        material.shader = Shader.Find("Universal Render Pipeline/Unlit");
        material.SetFloat("_Surface", 1);
        material.SetFloat("_Blend", 0);
        material.SetFloat("_AlphaClip", 0);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0);
        material.SetFloat("_Cull", (float)CullMode.Off);
        material.SetColor("_BaseColor", Color.white);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.DisableKeyword("_ALPHATEST_ON");
        material.SetOverrideTag("RenderType", "Transparent");
        material.renderQueue = (int)RenderQueue.Transparent + 100;
        material.SetShaderPassEnabled("DepthOnly", false);
        material.SetShaderPassEnabled("ShadowCaster", false);
        EditorUtility.SetDirty(material);

        var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(Game + "/Settings/GameSettings.asset");
        var spells = settings.attackSpells.spells.Where(s => s).ToDictionary(s => s.id);
        var report = new List<string>();
        var linked = new HashSet<string>();
        float Number(string text) => float.Parse(text, CultureInfo.InvariantCulture);
        foreach (var line in File.ReadAllLines(Table).Skip(1).Where(l => l.Trim().Length > 0))
        {
            var cell = line.Split('\t');
            if (!spells.TryGetValue(cell[0], out var spell))
                throw new System.InvalidOperationException("Unknown spell " + cell[0]);
            var sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(Sheets + cell[1] + ".png");
            if (!sheet)
                throw new System.InvalidOperationException("Missing sheet " + cell[1]);
            var p = spell.presentation;
            p.effectSheet = sheet;
            p.effectMaterial = material;
            p.effectColumns = int.Parse(cell[2]);
            p.effectRows = int.Parse(cell[3]);
            p.effectFrames = int.Parse(cell[4]);
            p.effectSeconds = Number(cell[5]);
            p.effectSize = Number(cell[6]);
            p.effectPivot = new Vector2(Number(cell[7]), Number(cell[8]));
            p.effectOnGround = cell[9] == "1";
            if (
                sheet.width % p.effectColumns != 0
                || sheet.height % p.effectRows != 0
                || p.effectFrames > p.effectColumns * p.effectRows
            )
                throw new System.InvalidOperationException("Grid does not fit " + cell[1]);
            EditorUtility.SetDirty(spell);
            linked.Add(spell.id);
            report.Add(
                $"{spell.id} {spell.displayName} -> {cell[1]} {sheet.width / p.effectColumns}x{sheet.height / p.effectRows} x{p.effectFrames} {p.effectSeconds:F2}s size {p.effectSize:F2}{(p.effectOnGround ? " ground" : "")}"
            );
        }
        var without = spells.Keys.Where(id => !linked.Contains(id)).ToArray();
        AssetDatabase.SaveAssets();
        report.Add("spells without an effect: " + (without.Length == 0 ? "none" : string.Join(", ", without)));
        return report.ToArray();
    }
}
