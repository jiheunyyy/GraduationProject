using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SignalHunter
{
    [Serializable]
    public sealed class SignalPresentation
    {
        public Font typeface;
        public TextAsset fontLicense;
        public Texture2D[] panels = Array.Empty<Texture2D>();
        public Texture2D[] icons = Array.Empty<Texture2D>();
        public AudioClip[] clips = Array.Empty<AudioClip>();

        Dictionary<string, Texture2D> panelIndex, iconIndex;
        Dictionary<string, AudioClip> clipIndex;

        public Texture2D Panel(string name) => Lookup(panels, ref panelIndex, name);
        public Texture2D Icon(string id) => Lookup(icons, ref iconIndex, id);
        public AudioClip Clip(string name) => Lookup(clips, ref clipIndex, name);

        static T Lookup<T>(T[] assets, ref Dictionary<string, T> index, string name) where T : UnityEngine.Object
        {
            if (string.IsNullOrEmpty(name))
                return null;
            index ??= assets.ToDictionary(asset => asset.name, StringComparer.Ordinal);
            return index.TryGetValue(name, out var value) ? value : null;
        }
    }
}
