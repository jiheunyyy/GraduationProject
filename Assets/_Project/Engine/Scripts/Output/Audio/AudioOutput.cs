using System;
using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>Receives state; never reads input, mutates game rules or derives haptics from audio.</summary>
    public sealed class AudioOutput : MonoBehaviour
    {
        AudioSource source;

        // Sound slots: one per floor material, then one per biome definition (SetBiomes).
        readonly List<AudioSource> loops = new List<AudioSource>();
        readonly List<AudioClip> placeholders = new List<AudioClip>();
        float[] weights = new float[MovementSoundResolver.MaterialSlots];
        public FloorMaterial Material { get; private set; } = FloorMaterial.Earth;
        public int Slot { get; private set; } = (int)FloorMaterial.Earth;
        public int SlotCount => loops.Count;

        public float Weight(FloorMaterial material) => weights[(int)material];

        public float SlotWeight(int slot) => slot >= 0 && slot < weights.Length ? weights[slot] : 0;

        GameSettings settings;
        AudioSource uiSource,
            emergeSource;
        RoundPhase lastPhase;
        AudioClip[] uiPlaceholders;
        HuntRound previousRound;
        int lastScare,
            lastFlash;
        bool resultPlayed;
        public float FlashPulse { get; private set; }
        public AudioSource Source => source;
        public bool SpatializerSelected => AudioSettings.GetSpatializerPluginName() == "Steam Audio Spatializer";
        public bool SpatializerAttached =>
            SpatializerSelected && source && source.isPlaying && source.GetSpatializerFloat(0, out _);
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

        public void Initialize(GameSettings configuration)
        {
            settings = configuration;
            for (int m = 0; m < MovementSoundResolver.MaterialSlots; m++)
                AddSlot("Temporary mono " + (FloorMaterial)m, m, settings.Feedback((FloorMaterial)m)?.movementLoop);
            source = loops[(int)FloorMaterial.Earth];
            uiSource = gameObject.AddComponent<AudioSource>();
            uiSource.playOnAwake = false;
            uiSource.spatialBlend = 0;
            uiSource.spatialize = false;
            // Burrow sound: one-shot from the hole the mole comes out of (3D, same distance rule as the movement loop).
            emergeSource = new GameObject("Burrow emerge sound").AddComponent<AudioSource>();
            emergeSource.transform.SetParent(transform.parent, false);
            emergeSource.playOnAwake = false;
            emergeSource.dopplerLevel = 0;
            emergeSource.spatialBlend = 1;
            emergeSource.spatialize = true;
            emergeSource.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Linear(0, 1, 1, 1));
            emergeSource.rolloffMode = AudioRolloffMode.Custom;
            emergeSource.maxDistance = settings.audioFarDistance;
            uiPlaceholders = new[]
            {
                Tone("Scare UI", 700, .12f),
                Tone("Success UI", 880, .4f),
                Tone("Failure UI", 180, .4f),
                Tone("Flash UI", 1200, .12f),
            };
        }

        void AddSlot(string placeholderName, int toneIndex, AudioClip clip)
        {
            var loop = gameObject.AddComponent<AudioSource>();
            loops.Add(loop);
            loop.playOnAwake = false;
            loop.loop = true;
            loop.dopplerLevel = 0;
            loop.spatialBlend = 1;
            loop.spatialize = true;
            // Distance is applied once, in board space below. HRTF still uses the actual 3D direction.
            loop.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Linear(0, 1, 1, 1));
            loop.rolloffMode = AudioRolloffMode.Custom;
            loop.minDistance = settings.audioNearDistance;
            loop.maxDistance = settings.audioFarDistance;
            loop.volume = 0;
            const int rate = 24000;
            var samples = new float[rate];
            for (int i = 0; i < rate; i++)
            {
                float t = i / (float)rate;
                float envelope = .25f + .75f * Mathf.Pow(Mathf.Sin(t * Mathf.PI * (toneIndex + 2)), 2);
                samples[i] = .2f * envelope * Mathf.Sin(2 * Mathf.PI * (140 + toneIndex * 70) * t);
            }
            var placeholder = AudioClip.Create(placeholderName, rate, 1, rate, false);
            placeholder.SetData(samples, 0);
            placeholders.Add(placeholder);
            loop.clip = clip ? clip : placeholder;
            if (weights.Length < loops.Count)
                Array.Resize(ref weights, loops.Count);
        }

        /// <summary>One extra slot per biome, after the material slots. Call once after Initialize; later calls are ignored.</summary>
        public void SetBiomes(IReadOnlyList<BiomeDefinition> definitions)
        {
            if (loops.Count > MovementSoundResolver.MaterialSlots || definitions == null)
                return;
            for (int i = 0; i < definitions.Count; i++)
                AddSlot(
                    "Temporary biome " + (definitions[i] ? definitions[i].Id : i.ToString()),
                    MovementSoundResolver.MaterialSlots + i,
                    definitions[i] ? definitions[i].movementLoop : null
                );
        }

        static AudioClip Tone(string name, float frequency, float seconds)
        {
            const int rate = 24000;
            var data = new float[(int)(rate * seconds)];
            for (int i = 0; i < data.Length; i++)
                data[i] = .2f * Mathf.Sin(i * 2 * Mathf.PI * frequency / rate) * Mathf.Sin(Mathf.PI * i / data.Length);
            var clip = AudioClip.Create(name, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public void Silence()
        {
            StopMovement();
            StopSensors();
            if (uiSource)
                uiSource.Stop();
            if (emergeSource)
                emergeSource.Stop();
            foreach (var s in objectSources)
                if (s)
                    s.Stop();
            ClearSensorSources();
            previousRound = null;
            lastScare = lastFlash = lastLure = 0;
            resultPlayed = false;
            FlashPulse = 0;
            lastPhase = RoundPhase.Ready;
        }

        public void PauseOutputs()
        {
            StopMovement();
            StopSensors();
            if (uiSource)
                uiSource.Stop();
            if (emergeSource)
                emergeSource.Stop();
            foreach (var s in objectSources)
                if (s)
                    s.Stop();
            FlashPulse = 0;
            // Keep consumed cue counters so returning from diagnostics does not replay old events.
        }

        // Device log: every sound start is logged with its reason (test 2026-10-31: an unidentified repeated chime).
        static void LogPlay(string what, AudioClip clip, string why) =>
            DeviceLog.Detail($"[Audio] {what}: {(clip ? clip.name : "none")} · {why}");

        void Cue(AudioClip configured, int fallback)
        {
            var clip = configured ? configured : uiPlaceholders[fallback];
            LogPlay("cue", clip, "ui " + fallback);
            uiSource.PlayOneShot(clip, settings.uiVolume);
        }

        /// <summary>Times the burrow sound has started (verification).</summary>
        public int EmergeCount { get; private set; }

        void Emerge(BoardFrame frame, Vector2 position)
        {
            if (!settings.emergeClip || !isActiveAndEnabled)
                return;
            emergeSource.transform.position = frame.ToWorld(position, 0);
            float distance = Listener
                ? Vector2.Distance(frame.GroundPoint(Listener.position), position)
                : settings.audioFarDistance;
            emergeSource.volume =
                settings.emergeVolume
                * Mathf.Max(
                    settings.audioMinimumGain,
                    GroundGain(
                        distance,
                        settings.audioNearDistance,
                        settings.audioFarDistance,
                        settings.audioFalloffPower
                    )
                );
            emergeSource.clip = settings.emergeClip;
            emergeSource.Play();
            ConfigureSpatializer(emergeSource);
            LogPlay("emerge", settings.emergeClip, $"at ({position.x:F2}, {position.y:F2})");
            EmergeCount++;
        }

        // Positioned one-shots: a sound's position is play information, so each playing position keeps its own source
        // until it ends; a pool of four covers touch + effect + the mole's sniff with one to spare.
        readonly List<AudioSource> objectSources = new List<AudioSource>();
        readonly List<double> objectStarts = new List<double>();
        AudioClip[] objectPlaceholders;
        int lastLure;
        public const int ObjectSourceCount = 6;

        /// <summary>
        /// Which pooled source takes a new sound: a free one, else the one that started earliest (it is stopped first, so a
        /// sound never moves while playing; the oldest is the one cut short). Pure, so the saturation case is testable.
        /// </summary>
        public static int ChooseObjectSource(IReadOnlyList<bool> playing, IReadOnlyList<double> starts)
        {
            for (int i = 0; i < playing.Count; i++)
                if (!playing[i])
                    return i;
            int oldest = 0;
            for (int i = 1; i < starts.Count; i++)
                if (starts[i] < starts[oldest])
                    oldest = i;
            return oldest;
        }

        /// <summary>The source PlayAt last used (tests check its position stays put while an earlier one plays).</summary>
        public AudioSource LastObjectSource { get; private set; }

        /// <summary>3D one-shot at a board position (object touch/effect sounds, the mole's sniff when lured).</summary>
        public void PlayAt(BoardFrame frame, Vector2 position, AudioClip clip, int fallback, float volume = .6f)
        {
            if (!isActiveAndEnabled)
                return;
            if (objectSources.Count == 0)
            {
                for (int i = 0; i < ObjectSourceCount; i++)
                {
                    var s = new GameObject("Object sound " + (i + 1)).AddComponent<AudioSource>();
                    s.transform.SetParent(transform.parent, false);
                    s.playOnAwake = false;
                    s.dopplerLevel = 0;
                    s.spatialBlend = 1;
                    s.spatialize = true;
                    s.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Linear(0, 1, 1, 1));
                    s.rolloffMode = AudioRolloffMode.Custom;
                    s.maxDistance = settings.audioFarDistance;
                    objectSources.Add(s);
                    objectStarts.Add(double.NegativeInfinity);
                }
                objectPlaceholders = new[]
                {
                    Tone("Object touch", 520, .1f),
                    Tone("Object effect", 260, .25f),
                    Tone("Mole sniff", 950, .08f),
                    Tone("Sensor ping", 1400, .15f),
                };
            }
            var playing = new bool[objectSources.Count];
            for (int i = 0; i < playing.Length; i++)
                playing[i] = objectSources[i].isPlaying;
            int index = ChooseObjectSource(playing, objectStarts);
            var source = objectSources[index];
            if (source.isPlaying)
                source.Stop(); // the oldest sound is cut short rather than moved
            objectStarts[index] = Time.realtimeSinceStartupAsDouble;
            source.transform.position = frame.ToWorld(position, .05f);
            float distance = Listener
                ? Vector2.Distance(frame.GroundPoint(Listener.position), position)
                : settings.audioFarDistance;
            float gain = Mathf.Max(
                settings.audioMinimumGain,
                GroundGain(distance, settings.audioNearDistance, settings.audioFarDistance, settings.audioFalloffPower)
            );
            var played = clip ? clip : objectPlaceholders[Mathf.Clamp(fallback, 0, objectPlaceholders.Length - 1)];
            LogPlay(
                "one-shot",
                played,
                $"fallback {fallback} at ({position.x:F2}, {position.y:F2}) volume {volume * gain:F2}"
            );
            source.PlayOneShot(played, volume * gain);
            ConfigureSpatializer(source);
            LastObjectSource = source;
        }

        readonly Dictionary<int, AudioSource> sensorSources = new Dictionary<int, AudioSource>();
        readonly List<int> removedSensors = new List<int>();
        SensorField audioSensorField;
        AudioClip sensorPlaceholder;
        bool applicationPaused,
            applicationUnfocused;

        public AudioSource SensorSource(int id) => sensorSources.TryGetValue(id, out var audio) ? audio : null;

        /// <summary>Occupancy drives audio only; repeating a clip never adds detection or quest events.</summary>
        public void PresentSensors(BoardFrame frame, SensorField field, bool audible)
        {
            if (!ReferenceEquals(audioSensorField, field))
            {
                ClearSensorSources();
                audioSensorField = field;
            }
            if (field == null)
                return;
            removedSensors.Clear();
            foreach (var pair in sensorSources)
                if (field.Find(pair.Key) == null)
                    removedSensors.Add(pair.Key);
            foreach (int id in removedSensors)
            {
                var audio = sensorSources[id];
                if (audio)
                {
                    audio.Stop();
                    Destroy(audio.gameObject);
                }
                sensorSources.Remove(id);
            }
            bool enabled = audible && isActiveAndEnabled && !applicationPaused && !applicationUnfocused;
            foreach (var sensor in field.Sensors)
            {
                var audio = SensorSource(sensor.Id);
                if (!enabled || !sensor.Inside)
                {
                    if (audio && audio.isPlaying)
                        audio.Stop();
                    continue;
                }
                if (!audio)
                {
                    audio = new GameObject("Sensor sound " + sensor.DisplayNumber).AddComponent<AudioSource>();
                    audio.transform.SetParent(transform, false);
                    audio.playOnAwake = false;
                    audio.loop = true;
                    audio.dopplerLevel = 0;
                    audio.spatialBlend = 1;
                    audio.spatialize = true;
                    audio.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Linear(0, 1, 1, 1));
                    audio.rolloffMode = AudioRolloffMode.Custom;
                    audio.maxDistance = settings.audioFarDistance;
                    sensorSources.Add(sensor.Id, audio);
                }
                audio.transform.position = frame.ToWorld(sensor.Position, .05f);
                float distance = Listener
                    ? Vector2.Distance(frame.GroundPoint(Listener.position), sensor.Position)
                    : settings.audioFarDistance;
                audio.volume =
                    settings.sensorVolume
                    * Mathf.Max(
                        settings.audioMinimumGain,
                        GroundGain(
                            distance,
                            settings.audioNearDistance,
                            settings.audioFarDistance,
                            settings.audioFalloffPower
                        )
                    );
                if (!settings.sensorClip && !sensorPlaceholder)
                    sensorPlaceholder = Tone("Sensor loop", 1400, .5f);
                var clip = settings.sensorClip ? settings.sensorClip : sensorPlaceholder;
                if (audio.clip != clip)
                {
                    audio.Stop();
                    audio.clip = clip;
                }
                if (!audio.isPlaying)
                {
                    audio.Play();
                    ConfigureSpatializer(audio);
                    LogPlay("sensor loop", clip, "sensor " + sensor.DisplayNumber);
                }
            }
        }

        void StopSensors()
        {
            foreach (var audio in sensorSources.Values)
                if (audio)
                    audio.Stop();
        }

        void ClearSensorSources()
        {
            foreach (var audio in sensorSources.Values)
                if (audio)
                {
                    audio.Stop();
                    Destroy(audio.gameObject);
                }
            sensorSources.Clear();
            audioSensorField = null;
        }

        public void PresentCues(HuntRound round, BoardFrame frame)
        {
            if (round != previousRound)
            {
                previousRound = round;
                lastScare = lastFlash = lastLure = 0;
                resultPlayed = false;
                lastPhase = RoundPhase.Ready;
            }
            // Lured: the underground mole sniffs from where it is (the only hint, since it stays hidden).
            if (round.Simulation != null && round.Simulation.LureCount > lastLure)
            {
                lastLure = round.Simulation.LureCount;
                PlayAt(frame, round.Simulation.Motion.Position, settings.lureCueClip, 2, settings.lureCueVolume);
            }
            if (round.Phase == RoundPhase.Emerging && lastPhase != RoundPhase.Emerging && round.Simulation != null)
                Emerge(frame, round.Simulation.Motion.Position);
            lastPhase = round.Phase;
            FlashPulse = Mathf.Max(0, FlashPulse - Time.deltaTime);
            if (round.Simulation.ScareCount > lastScare)
            {
                lastScare = round.Simulation.ScareCount;
                Cue(settings.scareClip, 0);
            }
            if (round.LightsUsed > lastFlash)
            {
                lastFlash = round.LightsUsed;
                FlashPulse = .12f;
                Cue(settings.flashClip, 3);
            }
            if (round.Finished && !resultPlayed)
            {
                resultPlayed = true;
                bool won = round.Phase == RoundPhase.Won;
                Cue(won ? settings.successClip : settings.failureClip, won ? 1 : 2);
            }
        }

        public void Present(
            BoardFrame frame,
            Vector2 position,
            bool moving,
            bool tracking,
            FloorMaterial material = FloorMaterial.Earth
        ) => PresentSlot(frame, position, moving, tracking, (int)material);

        /// <summary>Plays the loop of one sound slot (a material's slot, or a biome's after them) at the mole's position, crossfading from the previous slot.</summary>
        /// <summary>Pitch of the movement loops (stage 5: the biome speed scale); 1 = unchanged.</summary>
        public float MovementPitch { get; set; } = 1;

        public void PresentSlot(BoardFrame frame, Vector2 position, bool moving, bool tracking, int slot)
        {
            transform.position = frame.ToWorld(position, settings.undergroundAudioHeight);
            bool audible = moving && tracking && isActiveAndEnabled;
            if (slot < 0 || slot >= loops.Count)
                slot = (int)FloorMaterial.Earth;
            Slot = slot;
            if (!MovementSoundResolver.IsBiome(slot))
                Material = (FloorMaterial)slot;
            source = loops[slot];
            if (!audible)
            {
                StopMovement();
                return;
            }
            if (!Listener)
            {
                var listener = FindAnyObjectByType<AudioListener>();
                if (listener)
                    Listener = listener.transform;
            }
            GroundDistance = Listener
                ? Vector2.Distance(frame.GroundPoint(Listener.position), position)
                : settings.audioFarDistance;
            // A quiet floor keeps a far mole audible instead of falling silent past audioFarDistance.
            DistanceGain = Mathf.Max(
                settings.audioMinimumGain,
                GroundGain(
                    GroundDistance,
                    settings.audioNearDistance,
                    settings.audioFarDistance,
                    settings.audioFalloffPower
                )
            );
            MovementPlaying = true;
            float step = Time.deltaTime / Mathf.Max(.01f, settings.audioCrossfadeSeconds);
            float sum = 0;
            for (int i = 0; i < loops.Count; i++)
            {
                weights[i] = Mathf.MoveTowards(weights[i], i == slot ? 1 : 0, step);
                sum += weights[i];
            }
            for (int i = 0; i < loops.Count; i++)
            {
                loops[i].volume = settings.movementVolume * DistanceGain * weights[i] / Mathf.Max(1, sum);
                loops[i].pitch = MovementPitch;
                if (weights[i] > 0 && !loops[i].isPlaying)
                {
                    loops[i].Play();
                    ConfigureSpatializer(loops[i]);
                    LogPlay("loop start", loops[i].clip, $"slot {i} pitch {MovementPitch:F2}");
                }
                else if (weights[i] <= 0 && loops[i].isPlaying)
                    loops[i].Stop();
            }
        }

        // Steam Audio spatializer parameters (see SteamAudio UnityAudioEngineSource): 0 = its own distance
        // attenuation, 30 = binaural HRTF. Distance is already applied once above, so Steam Audio only adds direction.
        const int SteamDistanceAttenuation = 0,
            SteamBinaural = 30;
        bool loggedSpatializer;

        void ConfigureSpatializer(AudioSource loop)
        {
            if (!loop.spatialize || !SpatializerSelected)
                return;
            loop.SetSpatializerFloat(SteamDistanceAttenuation, 0);
            loop.SetSpatializerFloat(SteamBinaural, 1);
            if (loggedSpatializer)
                return;
            loggedSpatializer = true;
            loop.GetSpatializerFloat(SteamBinaural, out float binaural);
            loop.GetSpatializerFloat(SteamDistanceAttenuation, out float attenuation);
            Debug.Log(
                $"[Audio] spatializer={AudioSettings.GetSpatializerPluginName()} hrtfLoaded={SteamAudio.SteamAudioManager.CurrentHRTF != null} binaural={binaural} steamDistanceAttenuation={attenuation} output={AudioSettings.speakerMode} sampleRate={AudioSettings.outputSampleRate}"
            );
        }

        public void StopMovement()
        {
            MovementPlaying = false;
            DistanceGain = 0;
            for (int i = 0; i < loops.Count; i++)
            {
                if (loops[i])
                    loops[i].Stop();
                weights[i] = 0;
            }
        }

        void OnApplicationPause(bool paused)
        {
            applicationPaused = paused;
            if (paused)
                PauseOutputs();
        }

        void OnApplicationFocus(bool focused)
        {
            applicationUnfocused = !focused && !Application.isEditor;
            if (applicationUnfocused)
                PauseOutputs();
        }

        void OnDisable() => PauseOutputs();

        void OnDestroy()
        {
            ClearSensorSources();
            if (sensorPlaceholder)
                Destroy(sensorPlaceholder);
            foreach (var clip in placeholders)
                if (clip)
                    Destroy(clip);
            if (uiPlaceholders != null)
                foreach (var clip in uiPlaceholders)
                    if (clip)
                        Destroy(clip);
            if (objectPlaceholders != null)
                foreach (var clip in objectPlaceholders)
                    if (clip)
                        Destroy(clip);
        }
    }
}
