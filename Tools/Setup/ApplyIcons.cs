using System.Collections.Generic;
using System.Linq;
using ArHunt;
using SignalHunter;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Sets the icon field of Signal Hunter's content assets from the pixel icons in Presentation/SignalIcons (cut by
/// ModelSources/SignalHunter/Tools/build_images.ps1): materials and items by their id, equipment slots as slot_<id>,
/// attack spells as spell_<id>, and a recipe takes the icon of what it makes. The icons are imported as sprites so
/// the fields can hold them; the screens draw the field and fall back to the file name.
/// Run: unity command run_script --file Tools/Setup/ApplyIcons.cs --entry ApplyIcons.Apply
/// </summary>
public static class ApplyIcons
{
    const string Game = "Assets/_Project/Games/SignalHunter",
        Icons = Game + "/Presentation/SignalIcons/";

    public static object Apply()
    {
        AssetDatabase.Refresh();
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Game + "/Presentation/SignalIcons" }))
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
            if (
                importer.textureType == TextureImporterType.Sprite
                && importer.spriteImportMode == SpriteImportMode.Single
                && importer.filterMode == FilterMode.Point
                && !importer.mipmapEnabled
                && importer.textureCompression == TextureImporterCompression.Uncompressed
                && importer.alphaIsTransparency
                && Mathf.Approximately(importer.spritePixelsPerUnit, 32)
            )
                continue;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }
        var report = new List<string>();
        var missing = new List<string>();
        Sprite Icon(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(Icons + name + ".png");
        void Set(Object asset, string label, Sprite icon, System.Action<Sprite> assign)
        {
            if (!icon)
            {
                missing.Add(label);
                return;
            }
            assign(icon);
            EditorUtility.SetDirty(asset);
            report.Add(label + " -> " + icon.name);
        }
        var catalog = AssetDatabase.LoadAssetAtPath<SignalHunterCatalog>(Game + "/Settings/Catalog.asset");
        var prototype = AssetDatabase.LoadAssetAtPath<GameSettings>(Game + "/Settings/GameSettings.asset");
        foreach (var material in catalog.materials.Where(m => m))
            Set(material, "material " + material.id, Icon(material.id), i => material.icon = i);
        foreach (var item in catalog.items.Where(i => i))
            Set(item, "item " + item.id, Icon(item.id), i => item.icon = i);
        foreach (var slot in catalog.equipmentSlots.Where(s => s))
            Set(slot, "slot " + slot.id, Icon("slot_" + slot.id), i => slot.icon = i);
        foreach (var spell in prototype.attackSpells.spells.Where(s => s))
            Set(spell, "spell " + spell.id + " " + spell.displayName, Icon("spell_" + spell.id), i => spell.icon = i);
        // After the items and spells: a recipe shows what it makes.
        foreach (var recipe in catalog.recipes.Where(r => r))
            Set(
                recipe,
                "recipe " + recipe.id,
                recipe.resultSpell ? recipe.resultSpell.icon
                    : recipe.resultItem ? recipe.resultItem.icon
                    : null,
                i => recipe.icon = i
            );
        AssetDatabase.SaveAssets();
        report.Add("without an icon: " + (missing.Count == 0 ? "none" : string.Join(", ", missing)));
        return report.ToArray();
    }
}
