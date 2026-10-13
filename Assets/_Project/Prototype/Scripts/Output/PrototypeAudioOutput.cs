using MoleHunt.Prototype.Core;
using UnityEngine;

namespace MoleHunt.Prototype
{
    /// <summary>Receives state; never reads input, mutates game rules or derives haptics from audio.</summary>
    public sealed class PrototypeAudioOutput : MonoBehaviour
    {
        AudioSource source;
        AudioClip placeholder;
        PrototypeSettings settings;
        AudioSource uiSource;
        AudioClip[] uiPlaceholders;
        HuntRound previousRound;
        int lastScare, lastFlash;
        bool resultPlayed;
        public float FlashPulse { get; private set; }
        public AudioSource Source => source;
        public bool SpatializerSelected => AudioSettings.GetSpatializerPluginName() == "Steam Audio Spatializer";

        public void Initialize(PrototypeSettings configuration)
        {
            settings = configuration;
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.dopplerLevel = 0;
            source.spatialBlend = 1;
            source.spatialize = true;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = settings.audioNearDistance;
            source.maxDistance = settings.audioFarDistance;
            source.volume = settings.movementVolume;
            // Temporary mono clip; Earth movementLoop in the one settings asset replaces it.
            const int rate = 24000;
            var samples = new float[rate];
            for (int i = 0; i < rate; i++)
            {
                float t = i / (float)rate;
                float envelope = Mathf.Pow(Mathf.Sin(t * Mathf.PI * 3), 2);
                samples[i] = envelope * (.23f * Mathf.Sin(2 * Mathf.PI * 220 * t) + .08f * Mathf.Sin(2 * Mathf.PI * 440 * t));
            }
            placeholder = AudioClip.Create("Prototype temporary earth loop (mono)", rate, 1, rate, false);
            placeholder.SetData(samples, 0);
            var configuredClip = settings.Feedback(FloorMaterial.Earth)?.movementLoop;
            source.clip = configuredClip ? configuredClip : placeholder;
            uiSource = gameObject.AddComponent<AudioSource>();
            uiSource.playOnAwake = false; uiSource.spatialBlend = 0; uiSource.spatialize = false;
            uiPlaceholders = new[] { Tone("Scare UI", 700, .12f), Tone("Success UI", 880, .4f),
                Tone("Failure UI", 180, .4f), Tone("Flash UI", 1200, .12f) };
        }

        static AudioClip Tone(string name, float frequency, float seconds)
        {
            const int rate = 24000; var data = new float[(int)(rate * seconds)];
            for (int i = 0; i < data.Length; i++) data[i] = .2f * Mathf.Sin(i * 2 * Mathf.PI * frequency / rate)
                * Mathf.Sin(Mathf.PI * i / data.Length);
            var clip = AudioClip.Create(name, data.Length, 1, rate, false); clip.SetData(data, 0); return clip;
        }
        public void Silence()
        {
            if (source) source.Stop(); if (uiSource) uiSource.Stop();
            previousRound = null; lastScare = lastFlash = 0; resultPlayed = false; FlashPulse = 0;
        }
        void Cue(AudioClip configured, int fallback) => uiSource.PlayOneShot(configured ? configured : uiPlaceholders[fallback], settings.uiVolume);
        public void PresentCues(HuntRound round)
        {
            if (round != previousRound) { previousRound = round; lastScare = lastFlash = 0; resultPlayed = false; }
            FlashPulse = Mathf.Max(0, FlashPulse - Time.deltaTime);
            if (round.Simulation.ScareCount > lastScare) { lastScare = round.Simulation.ScareCount; Cue(settings.scareClip, 0); }
            if (round.LightsUsed > lastFlash) { lastFlash = round.LightsUsed; FlashPulse = .12f; Cue(settings.flashClip, 3); }
            if (round.Finished && !resultPlayed)
            { resultPlayed = true; bool won = round.Phase == RoundPhase.Won; Cue(won ? settings.successClip : settings.failureClip, won ? 1 : 2); }
        }

        public void Present(BoardFrame frame, Vector2 position, bool moving, bool tracking)
        {
            transform.position = frame.ToWorld(position, settings.undergroundAudioHeight);
            bool audible = moving && tracking && isActiveAndEnabled;
            if (audible && !source.isPlaying) source.Play();
            else if (!audible && source.isPlaying) source.Stop();
            source.volume = settings.movementVolume;
        }
        void OnDisable() { if (source) source.Stop(); }
        void OnDestroy() { if (placeholder) Destroy(placeholder); if (uiPlaceholders != null) foreach (var clip in uiPlaceholders) if (clip) Destroy(clip); }
    }
}
