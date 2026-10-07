using UnityEngine;

namespace MoleHunt.Shared
{
    public enum DetectionAudioMode { SpatialAndDirectional, SpatialOnly, DirectionalOnly }

    /// <summary>Both tracks supply a listener pose and a world-space target. One unit is one metre.</summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class DirectionalBeacon : MonoBehaviour
    {
        public const float PulsesPerSecond = 3;
        public const float PulseDuty = 0.6f;
        public Transform listener;
        public DetectionAudioMode mode;
        [Range(0, 1)] public float masterVolume = 0.45f;
        [Range(1, 8)] public float focusPower = 4;
        public float nearDistance = 0.5f;
        public float farDistance = 12;
        public bool signalEnabled = true;
        public bool useHrtf = true;
        // Floor targets are reached horizontally; the phone remains above the floor.
        public bool groundProximity;
        public float nearFieldRadius = 1.5f;
        public bool HrtfActive => source && source.spatialize && AudioSettings.GetSpatializerPluginName() == "Steam Audio Spatializer";
        public float Angle { get; private set; }
        public float Distance { get; private set; }
        public float EstimatedGain { get; private set; }
        public bool SignalPlaying => isActiveAndEnabled && source && source.isPlaying && !source.mute && listener && signalEnabled && masterVolume > 0;
        public float SignalTime => source && clip ? source.timeSamples / (float)clip.frequency : 0;
        AudioSource source;
        AudioClip clip;
        readonly AnimationCurve flatRolloff = AnimationCurve.Linear(0, 1, 1, 1);

        public static float DirectionGain(Vector3 forward, Vector3 offset, float power)
        {
            // Horizontal bearing: looking down at the floor should not silence the detector.
            forward.y = offset.y = 0;
            if (offset.sqrMagnitude < 0.0001f) return 1;
            if (forward.sqrMagnitude < 0.0001f) return 0.12f;
            float alignment = (Vector3.Dot(forward.normalized, offset.normalized) + 1) * 0.5f;
            return Mathf.Lerp(0.12f, 1, Mathf.Pow(Mathf.Clamp01(alignment), power));
        }

        void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.dopplerLevel = 0;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = nearDistance;
            source.maxDistance = farDistance;
            source.volume = 0;
            source.spatialBlend = mode == DetectionAudioMode.DirectionalOnly ? 0 : 1;
            source.spatialize = useHrtf && mode != DetectionAudioMode.DirectionalOnly;
            // Original mono signal, periodic with zero-valued endpoints: no external audio dependency.
            const int sampleRate = 24000;
            var samples = new float[sampleRate];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)sampleRate;
                float pulse = (t * PulsesPerSecond) % 1;
                float envelope = pulse < PulseDuty ? Mathf.Pow(Mathf.Sin(Mathf.PI * pulse / PulseDuty), 2) : 0;
                samples[i] = envelope * (0.32f * Mathf.Sin(2 * Mathf.PI * 440 * t)
                    + 0.12f * Mathf.Sin(2 * Mathf.PI * 880 * t));
            }
            clip = AudioClip.Create("Detector - mono pulses", samples.Length, 1, sampleRate, false);
            clip.SetData(samples, 0);
            source.clip = clip;
            source.Play();
        }

        void Update()
        {
            if (!listener || !signalEnabled) { source.volume = 0; EstimatedGain = 0; return; }
            Vector3 offset = transform.position - listener.position;
            Vector3 flatOffset = Vector3.ProjectOnPlane(offset, Vector3.up);
            Distance = groundProximity ? flatOffset.magnitude : offset.magnitude;
            float spatialWeight = groundProximity
                ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(nearFieldRadius, nearFieldRadius * 2, Distance)) : 1;
            Vector3 flatForward = Vector3.ProjectOnPlane(listener.forward, Vector3.up);
            Angle = flatOffset.sqrMagnitude < 0.0001f ? 0 : Vector3.Angle(flatForward, flatOffset);
            float direction = mode == DetectionAudioMode.SpatialOnly ? 1 : DirectionGain(listener.forward, offset, focusPower);
            direction = Mathf.Lerp(1, direction, spatialWeight);
            float distance = 1 - Mathf.InverseLerp(nearDistance, farDistance, Distance);
            if (groundProximity) distance *= distance;
            source.spatialBlend = mode == DetectionAudioMode.DirectionalOnly ? 0 : spatialWeight;
            source.spatialize = useHrtf && mode != DetectionAudioMode.DirectionalOnly && spatialWeight > 0.001f;
            if (groundProximity && source.rolloffMode != AudioRolloffMode.Custom)
                source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, flatRolloff);
            source.rolloffMode = groundProximity ? AudioRolloffMode.Custom : AudioRolloffMode.Linear;
            // Unity applies distance attenuation in 3D; apply it ourselves only in mono mode.
            source.volume = masterVolume * direction * (groundProximity || mode == DetectionAudioMode.DirectionalOnly ? distance : 1);
            EstimatedGain = masterVolume * direction * distance;
        }

        void OnDisable() { if (source) source.volume = 0; }
        void OnDestroy() { if (clip) Destroy(clip); }
    }
}
