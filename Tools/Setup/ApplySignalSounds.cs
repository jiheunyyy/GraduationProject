using System.Collections.Generic;
using System.Linq;
using ArHunt;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Links Signal Hunter's 8-bit style sounds (written by ModelSources/SignalHunter/Tools/build_audio.py) to the game:
/// the hunt's cues in Signal Hunter's own settings and a cast sound on every attack spell, chosen by element
/// (spells without an element by the kind of blow). The shared Engine sounds are left alone.
/// Run: unity command run_script --file Tools/Setup/ApplySignalSounds.cs --entry ApplySignalSounds.Apply
/// </summary>
public static class ApplySignalSounds
{
    const string Game = "Assets/_Project/Games/SignalHunter",
        Hunt = Game + "/Audio/Hunt/",
        Spells = Game + "/Audio/Spells/";

    /// <summary>Cast sounds play on their own source at this level; the menu sounds play at the catalog's effectVolume.</summary>
    const float SpellVolume = .35f;
    static readonly string[] CutWords = { "자르기", "베기", "참격", "휩쓸기" };

    public static object Apply()
    {
        AssetDatabase.Refresh();
        foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Game + "/Audio" }))
        {
            var importer = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
            var sample = importer.defaultSampleSettings;
            if (
                importer.forceToMono
                && sample.loadType == AudioClipLoadType.DecompressOnLoad
                && sample.compressionFormat == AudioCompressionFormat.ADPCM
            )
                continue;
            importer.forceToMono = true;
            sample.loadType = AudioClipLoadType.DecompressOnLoad;
            sample.compressionFormat = AudioCompressionFormat.ADPCM;
            importer.defaultSampleSettings = sample;
            importer.SaveAndReimport();
        }
        AudioClip Clip(string path) =>
            AssetDatabase.LoadAssetAtPath<AudioClip>(path + ".wav")
            ?? throw new System.InvalidOperationException("Missing " + path);

        var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(Game + "/Settings/GameSettings.asset");
        settings.scareClip = Clip(Hunt + "hunt_startle");
        settings.successClip = Clip(Hunt + "hunt_success");
        settings.failureClip = Clip(Hunt + "hunt_failure");
        settings.flashClip = Clip(Hunt + "hunt_flash");
        EditorUtility.SetDirty(settings);

        var report = new List<string>();
        foreach (var spell in settings.attackSpells.spells.Where(s => s))
        {
            string sound =
                !string.IsNullOrEmpty(spell.elementId) ? "spell_" + spell.elementId
                : CutWords.Any(spell.displayName.Contains) ? "spell_cut"
                : spell.displayName.Contains("장풍") ? "spell_wind"
                : "spell_punch";
            spell.presentation.castSound = Clip(Spells + sound);
            spell.presentation.volume = SpellVolume;
            EditorUtility.SetDirty(spell);
            report.Add(spell.id + " " + spell.displayName + " -> " + sound);
        }
        AssetDatabase.SaveAssets();
        report.Add(
            $"hunt cues: {settings.scareClip.name}, {settings.successClip.name}, {settings.failureClip.name}, {settings.flashClip.name} at uiVolume {settings.uiVolume}"
        );
        return report.ToArray();
    }
}
