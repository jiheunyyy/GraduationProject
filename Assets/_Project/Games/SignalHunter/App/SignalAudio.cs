using System.Collections.Generic;
using UnityEngine;

namespace SignalHunter
{
    /// <summary>
    /// Signal Hunter's menu sounds and music (CC BY packs listed in ModelSources/SignalHunter/README.md, RandomMind CC0 loop). Clips are loaded by name from
    /// Resources/SignalAudio. The hunt itself stays music-free: the player listens for the monster there.
    /// The global sound switch (AudioListener.volume) mutes all of it.
    /// </summary>
    public sealed class SignalAudio : MonoBehaviour
    {
        static SignalAudio instance;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        AudioSource effects, music;
        public static bool Muted { get; set; }
        /// <summary>Catalog-driven levels. Effects sit at the hunt's own UI level; music stays well under them.</summary>
        public static float EffectVolume { get; set; } = .12f;
        static float musicVolume = .08f;
        public static float MusicVolume { get => musicVolume; set { musicVolume = Mathf.Clamp01(value); if (instance && instance.music) instance.music.volume = musicVolume; } }
        public static string LastPlayed { get; private set; }
        public static bool MusicPlaying => instance && instance.music && instance.music.isPlaying;

        void Awake()
        {
            instance = this;
            effects = gameObject.AddComponent<AudioSource>(); effects.playOnAwake = false; effects.spatialBlend = 0;
            music = gameObject.AddComponent<AudioSource>(); music.playOnAwake = false; music.spatialBlend = 0; music.loop = true; music.volume = musicVolume;
        }
        void OnDestroy() { if (instance == this) instance = null; }
        static AudioClip Clip(string name)
        {
            if (!clips.TryGetValue(name, out var clip) || !clip) { clip = Resources.Load<AudioClip>("SignalAudio/" + name); clips[name] = clip; }
            return clip;
        }
        public static void Play(string name, float volume = 1)
        {
            if (Muted || !instance) return;
            var clip = Clip(name); if (!clip) return;
            LastPlayed = name; instance.effects.PlayOneShot(clip, Mathf.Clamp01(volume * EffectVolume));
        }
        /// <summary>Menu music runs while the menus are shown and stops for scanning, hunting and battles.</summary>
        public static void Music(bool on)
        {
            if (!instance) return;
            var source = instance.music;
            if (on && !Muted)
            {
                if (source.isPlaying) return;
                if (!source.clip) source.clip = Clip("music_menu");
                if (source.clip) source.Play();
            }
            else if (source.isPlaying) source.Pause();
        }
    }
}
