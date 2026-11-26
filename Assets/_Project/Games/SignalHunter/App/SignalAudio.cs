using System.Collections.Generic;
using UnityEngine;

namespace SignalHunter
{
    /// <summary>
    /// Signal Hunter's menu sounds and music (sources are listed in ModelSources/SignalHunter/README.md). Clips are loaded by name from
    /// Resources/SignalAudio. The hunt itself stays music-free: the player listens for the monster there.
    /// The global sound switch (AudioListener.volume) mutes all of it.
    /// </summary>
    public sealed class SignalAudio : MonoBehaviour
    {
        static SignalAudio instance;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        AudioSource effects,
            music;
        public static bool Muted { get; set; }

        /// <summary>Catalog-driven levels. Effects sit at the hunt's own UI level; music stays well under them.</summary>
        public static float EffectVolume { get; set; } = .12f;
        static float musicVolume = .08f;
        public static float MusicVolume
        {
            get => musicVolume;
            set
            {
                musicVolume = Mathf.Clamp01(value);
                if (instance && instance.music)
                    instance.music.volume = musicVolume;
            }
        }
        public static string LastPlayed { get; private set; }
        public static bool MusicPlaying => instance && instance.music && instance.music.isPlaying;

        void Awake()
        {
            instance = this;
            musicSets.Clear();
            soundingSet = null;
            effects = gameObject.AddComponent<AudioSource>();
            effects.playOnAwake = false;
            effects.spatialBlend = 0;
            music = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.spatialBlend = 0;
            music.loop = true;
            music.volume = musicVolume;
        }

        void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }

        static AudioClip Clip(string name)
        {
            if (!clips.TryGetValue(name, out var clip) || !clip)
            {
                clip = Resources.Load<AudioClip>("SignalAudio/" + name);
                clips[name] = clip;
            }
            return clip;
        }

        public static void Play(string name, float volume = 1)
        {
            if (Muted || !instance)
                return;
            var clip = Clip(name);
            if (!clip)
                return;
            LastPlayed = name;
            instance.effects.PlayOneShot(clip, Mathf.Clamp01(volume * EffectVolume));
        }

        /// <summary>Music sets. A set is one file (music_menu) or numbered files (music_battle_1, music_battle_2, ...).</summary>
        public const string MenuMusic = "music_menu",
            BattleMusic = "music_battle",
            BossMusic = "music_boss";
        static readonly Dictionary<string, AudioClip[]> musicSets = new Dictionary<string, AudioClip[]>();
        static readonly AudioClip[] noTracks = new AudioClip[0];
        static string soundingSet;

        public static AudioClip[] MusicSet(string name)
        {
            if (musicSets.TryGetValue(name, out var tracks))
                return tracks;
            var found = new List<AudioClip>();
            var single = Clip(name);
            if (single)
                found.Add(single);
            else
                for (int number = 1; ; number++)
                {
                    var clip = Clip(name + "_" + number);
                    if (!clip)
                        break;
                    found.Add(clip);
                }
            return musicSets[name] = found.ToArray();
        }

        /// <summary>The track that is sounding now, or null.</summary>
        public static string MusicTrack => MusicPlaying ? instance.music.clip.name : null;

        /// <summary>
        /// One looping track at a time; null (or a set with no file) is silence. A set with several tracks plays a
        /// random one from its beginning each time it starts. A one-track set resumes where it was paused.
        /// </summary>
        public static void Music(string set)
        {
            if (!instance)
                return;
            var source = instance.music;
            var tracks = Muted || set == null ? noTracks : MusicSet(set);
            if (tracks.Length == 0)
            {
                if (source.isPlaying)
                    source.Pause();
                soundingSet = null;
                return;
            }
            if (soundingSet == set)
            {
                if (!source.isPlaying)
                    source.Play();
                return;
            }
            soundingSet = set;
            var clip = tracks[Random.Range(0, tracks.Length)];
            if (source.clip != clip || tracks.Length > 1)
            {
                source.Stop();
                source.clip = clip;
            }
            source.Play();
        }
    }
}
