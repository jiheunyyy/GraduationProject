using System;
using SignalHunter;
using SignalHunter.Editor;
using UnityEditor;

public static class ApplySignalPresentation
{
    public static object Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play before updating the presentation catalog.");
        var catalog = AssetDatabase.LoadAssetAtPath<SignalHunterCatalog>(SignalHunterSetup.CatalogPath);
        catalog.presentation = SignalHunterContentSetup.ReadPresentation();
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssetIfDirty(catalog);
        return new { panels = catalog.presentation.panels.Length, icons = catalog.presentation.icons.Length, clips = catalog.presentation.clips.Length };
    }

}
