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
        void OnDestroy() { if (placeholder) Destroy(placeholder); }
    }
}
