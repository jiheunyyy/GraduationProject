using MoleHunt.Prototype.Core;
using UnityEngine;

namespace MoleHunt.Prototype
{
    /// <summary>Receives state; never reads input, mutates game rules or derives haptics from audio.</summary>
    public sealed class PrototypeAudioOutput : MonoBehaviour
    {
        AudioSource source;
        readonly AudioSource[] loops = new AudioSource[6];
        readonly AudioClip[] placeholders = new AudioClip[6];
        readonly float[] weights = new float[6];
        public FloorMaterial Material { get; private set; } = FloorMaterial.Earth;
        public float Weight(FloorMaterial material) => weights[(int)material];
        PrototypeSettings settings;
        AudioSource uiSource, emergeSource;
        RoundPhase lastPhase;
        AudioClip[] uiPlaceholders;
        HuntRound previousRound;
        int lastScare, lastFlash;
        bool resultPlayed;
        public float FlashPulse { get; private set; }
        public AudioSource Source => source;
        public bool SpatializerSelected => AudioSettings.GetSpatializerPluginName() == "Steam Audio Spatializer";
        public bool SpatializerAttached => SpatializerSelected && source && source.isPlaying && source.GetSpatializerFloat(0, out _);
        public bool MovementPlaying { get; private set; }
        public bool CuePlaying => uiSource && uiSource.isPlaying;
        public Transform Listener { get; set; }
        public float GroundDistance { get; private set; }
        public float DistanceGain { get; private set; }
        // Steeper powers make near vs far easier to tell apart by ear (2 = the original quadratic curve).
        public static float GroundGain(float distance, float near, float far, float power = 2)
        {
            float linear = 1 - Mathf.InverseLerp(near, far, distance);
            return Mathf.Pow(linear, power);
        }

        public void Initialize(PrototypeSettings configuration)
        {
            settings = configuration;
            for (int m = 0; m < 6; m++)
            {
                var loop = gameObject.AddComponent<AudioSource>(); loops[m] = loop;
                loop.playOnAwake = false; loop.loop = true; loop.dopplerLevel = 0;
                loop.spatialBlend = 1; loop.spatialize = true;
                // Distance is applied once, in board space below. HRTF still uses the actual 3D direction.
                loop.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Linear(0, 1, 1, 1));
                loop.rolloffMode = AudioRolloffMode.Custom;
                loop.minDistance = settings.audioNearDistance; loop.maxDistance = settings.audioFarDistance; loop.volume = 0;
                const int rate = 24000; var samples = new float[rate];
                for (int i = 0; i < rate; i++)
                {
                    float t = i / (float)rate;
                    float envelope = .25f + .75f * Mathf.Pow(Mathf.Sin(t * Mathf.PI * (m + 2)), 2);
                    samples[i] = .2f * envelope * Mathf.Sin(2 * Mathf.PI * (140 + m * 70) * t);
                }
                placeholders[m] = AudioClip.Create("Temporary mono " + (FloorMaterial)m, rate, 1, rate, false);
                placeholders[m].SetData(samples, 0);
                loop.clip = settings.Feedback((FloorMaterial)m)?.movementLoop;
                if (!loop.clip) loop.clip = placeholders[m];
            }
            source = loops[(int)FloorMaterial.Earth];
            uiSource = gameObject.AddComponent<AudioSource>();
            uiSource.playOnAwake = false; uiSource.spatialBlend = 0; uiSource.spatialize = false;
            // Burrow sound: one-shot from the hole the mole comes out of (3D, same distance rule as the movement loop).
            emergeSource = new GameObject("Burrow emerge sound").AddComponent<AudioSource>();
            emergeSource.transform.SetParent(transform.parent, false);
            emergeSource.playOnAwake = false; emergeSource.dopplerLevel = 0; emergeSource.spatialBlend = 1; emergeSource.spatialize = true;
            emergeSource.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Linear(0, 1, 1, 1));
            emergeSource.rolloffMode = AudioRolloffMode.Custom; emergeSource.maxDistance = settings.audioFarDistance;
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
            StopMovement(); if (uiSource) uiSource.Stop(); if (emergeSource) emergeSource.Stop();
            previousRound = null; lastScare = lastFlash = 0; resultPlayed = false; FlashPulse = 0; lastPhase = RoundPhase.Ready;
        }
        public void PauseOutputs()
        {
            StopMovement(); if (uiSource) uiSource.Stop(); FlashPulse = 0;
            // Keep consumed cue counters so returning from diagnostics does not replay old events.
        }
        void Cue(AudioClip configured, int fallback) => uiSource.PlayOneShot(configured ? configured : uiPlaceholders[fallback], settings.uiVolume);
        /// <summary>Times the burrow sound has started (verification).</summary>
        public int EmergeCount { get; private set; }
        void Emerge(BoardFrame frame, Vector2 position)
        {
            if (!settings.emergeClip || !isActiveAndEnabled) return;
            emergeSource.transform.position = frame.ToWorld(position, 0);
            float distance = Listener ? Vector2.Distance(frame.GroundPoint(Listener.position), position) : settings.audioFarDistance;
            emergeSource.volume = settings.emergeVolume * Mathf.Max(settings.audioMinimumGain, GroundGain(distance, settings.audioNearDistance, settings.audioFarDistance, settings.audioFalloffPower));
            emergeSource.clip = settings.emergeClip; emergeSource.Play(); ConfigureSpatializer(emergeSource);
            EmergeCount++;
        }
        public void PresentCues(HuntRound round, BoardFrame frame)
        {
            if (round != previousRound) { previousRound = round; lastScare = lastFlash = 0; resultPlayed = false; lastPhase = RoundPhase.Ready; }
            if (round.Phase == RoundPhase.Emerging && lastPhase != RoundPhase.Emerging && round.Simulation != null) Emerge(frame, round.Simulation.Motion.Position);
            lastPhase = round.Phase;
            FlashPulse = Mathf.Max(0, FlashPulse - Time.deltaTime);
            if (round.Simulation.ScareCount > lastScare) { lastScare = round.Simulation.ScareCount; Cue(settings.scareClip, 0); }
            if (round.LightsUsed > lastFlash) { lastFlash = round.LightsUsed; FlashPulse = .12f; Cue(settings.flashClip, 3); }
            if (round.Finished && !resultPlayed)
            { resultPlayed = true; bool won = round.Phase == RoundPhase.Won; Cue(won ? settings.successClip : settings.failureClip, won ? 1 : 2); }
        }

        public void Present(BoardFrame frame, Vector2 position, bool moving, bool tracking, FloorMaterial material = FloorMaterial.Earth)
        {
            transform.position = frame.ToWorld(position, settings.undergroundAudioHeight);
            bool audible = moving && tracking && isActiveAndEnabled;
            Material = material; source = loops[(int)material];
            if (!audible) { StopMovement(); return; }
            if (!Listener)
            {
                var listener = FindFirstObjectByType<AudioListener>();
                if (listener) Listener = listener.transform;
            }
            GroundDistance = Listener ? Vector2.Distance(frame.GroundPoint(Listener.position), position) : settings.audioFarDistance;
            // A quiet floor keeps a far mole audible instead of falling silent past audioFarDistance.
            DistanceGain = Mathf.Max(settings.audioMinimumGain, GroundGain(GroundDistance, settings.audioNearDistance, settings.audioFarDistance, settings.audioFalloffPower));
            MovementPlaying = true;
            float step = Time.deltaTime / Mathf.Max(.01f, settings.audioCrossfadeSeconds);
            float sum = 0;
            for (int i = 0; i < 6; i++) { weights[i] = Mathf.MoveTowards(weights[i], i == (int)material ? 1 : 0, step); sum += weights[i]; }
            for (int i = 0; i < 6; i++)
            {
                loops[i].volume = settings.movementVolume * DistanceGain * weights[i] / Mathf.Max(1, sum);
                if (weights[i] > 0 && !loops[i].isPlaying) { loops[i].Play(); ConfigureSpatializer(loops[i]); }
                else if (weights[i] <= 0 && loops[i].isPlaying) loops[i].Stop();
            }
        }
        // Steam Audio spatializer parameters (see SteamAudio UnityAudioEngineSource): 0 = its own distance
        // attenuation, 30 = binaural HRTF. Distance is already applied once above, so Steam Audio only adds direction.
        const int SteamDistanceAttenuation = 0, SteamBinaural = 30;
        bool loggedSpatializer;
        void ConfigureSpatializer(AudioSource loop)
        {
            if (!loop.spatialize || !SpatializerSelected) return;
            loop.SetSpatializerFloat(SteamDistanceAttenuation, 0);
            loop.SetSpatializerFloat(SteamBinaural, 1);
            if (loggedSpatializer) return;
            loggedSpatializer = true;
            loop.GetSpatializerFloat(SteamBinaural, out float binaural);
            loop.GetSpatializerFloat(SteamDistanceAttenuation, out float attenuation);
            Debug.Log($"[Audio] spatializer={AudioSettings.GetSpatializerPluginName()} hrtfLoaded={SteamAudio.SteamAudioManager.CurrentHRTF != null} binaural={binaural} steamDistanceAttenuation={attenuation} output={AudioSettings.speakerMode} sampleRate={AudioSettings.outputSampleRate}");
        }
        public void StopMovement()
        { MovementPlaying = false; DistanceGain = 0; for (int i = 0; i < loops.Length; i++) { if (loops[i]) loops[i].Stop(); weights[i] = 0; } }
        void OnApplicationPause(bool paused) { if (paused) StopMovement(); }
        void OnApplicationFocus(bool focused) { if (!focused && !Application.isEditor) StopMovement(); }
        void OnDisable() => StopMovement();
        void OnDestroy()
        {
            foreach (var clip in placeholders) if (clip) Destroy(clip);
            if (uiPlaceholders != null) foreach (var clip in uiPlaceholders) if (clip) Destroy(clip);
        }
    }
}
