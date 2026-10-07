using UnityEngine;
using MoleHunt.Shared;

namespace MoleHunt.TrackB
{
    /// <summary>Phone vibration follows the final stereo audio envelope, including HRTF.</summary>
    [RequireComponent(typeof(DirectionalBeacon))]
    [DefaultExecutionOrder(100)]
    public sealed class DistanceHaptics : MonoBehaviour
    {
        public bool vibrationEnabled = true;
        [Range(0, 1)] public float maximumStrength = 0.85f;
        [Min(0.001f)] public float referenceRms = 0.08f;
        public const int TapMilliseconds = 35;
        public float CurrentStrength { get; private set; }
        public float OutputRms { get; private set; }
        public int RequestedPulses { get; private set; }
        public bool DeviceAvailable => output != null && output.Available;
        public bool AmplitudeControl => output != null && output.AmplitudeControl;
        public int LastPulseDurationMs { get; private set; }
        public float LastPulseStrength { get; private set; }

        DirectionalBeacon beacon;
        PhoneVibration output;
        readonly float[] leftSamples = new float[512];
        readonly float[] rightSamples = new float[512];
        bool pulseIssued;
        float previousPhase;
        double lastTapTime = double.NegativeInfinity;
        bool paused;
        bool focused = true;

        public static float StereoRms(float[] left, float[] right)
        {
            if (left == null || right == null || left.Length == 0 || left.Length != right.Length) return 0;
            double energy = 0;
            for (int i = 0; i < left.Length; i++)
                energy += (double)left[i] * left[i] + (double)right[i] * right[i];
            float rms = (float)System.Math.Sqrt(energy / (2 * left.Length));
            return float.IsNaN(rms) || float.IsInfinity(rms) ? 0 : rms;
        }

        void Awake()
        {
            beacon = GetComponent<DirectionalBeacon>();
            output = new PhoneVibration();
        }

        void Update()
        {
            if (!vibrationEnabled || paused || !focused || !beacon || !beacon.SignalPlaying || AudioListener.pause)
            {
                Stop();
                return;
            }

            // Track B has one detector source. Read the listener's final mix, after
            // Steam Audio HRTF, Unity rolloff, directional gain and volume have acted.
            AudioListener.GetOutputData(leftSamples, 0);
            if (AudioSettings.GetConfiguration().speakerMode == AudioSpeakerMode.Mono)
                System.Array.Copy(leftSamples, rightSamples, leftSamples.Length);
            else AudioListener.GetOutputData(rightSamples, 1);
            float phase = (beacon.SignalTime * DirectionalBeacon.PulsesPerSecond) % 1;
            if (phase < previousPhase || phase >= DirectionalBeacon.PulseDuty) pulseIssued = false;
            previousPhase = phase;
            OutputRms = StereoRms(leftSamples, rightSamples);
            CurrentStrength = Mathf.Clamp01(maximumStrength) * Mathf.Clamp01(OutputRms / Mathf.Max(0.001f, referenceRms));
            if (CurrentStrength < 0.005f || phase >= DirectionalBeacon.PulseDuty)
            {
                CurrentStrength = 0;
                output.Stop();
                return;
            }
            // A short constant-amplitude tap near the audible peak feels like one
            // knock. Do not divide a noisy onset sample by a tiny envelope value.
            if (pulseIssued || phase < 0.27f || phase > 0.45f) return;
            pulseIssued = true;
            if (!AmplitudeControl && AudioSettings.dspTime - lastTapTime < FallbackInterval(CurrentStrength / Mathf.Max(0.001f, maximumStrength))) return;
            lastTapTime = AudioSettings.dspTime;
            LastPulseDurationMs = TapMilliseconds;
            LastPulseStrength = CurrentStrength;
            RequestedPulses++;
            output.Tap(CurrentStrength, TapMilliseconds);
        }

        public static float FallbackInterval(float strength) => Mathf.Lerp(1.6f, 0.25f, Mathf.Clamp01(strength));

        public void Stop()
        {
            CurrentStrength = 0;
            OutputRms = 0;
            LastPulseDurationMs = 0;
            LastPulseStrength = 0;
            pulseIssued = false;
            previousPhase = 0;
            lastTapTime = double.NegativeInfinity;
            output?.Stop();
        }

        void OnApplicationPause(bool value) { paused = value; if (value) Stop(); }
        void OnApplicationFocus(bool value) { focused = value; if (!value) Stop(); }
        void OnDisable() { Stop(); }
        void OnDestroy() { output?.Dispose(); }

    }

    /// <summary>Native Android vibration; Editor and other platforms perform no hardware calls.</summary>
    sealed class PhoneVibration : System.IDisposable
    {
        public bool Available { get; private set; }
        public bool AmplitudeControl { get; private set; }
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject vibrator;
        AndroidJavaClass effects;
        int sdk;
        bool active;
#endif

        public PhoneVibration()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var version = new AndroidJavaClass("android.os.Build$VERSION")) sdk = version.GetStatic<int>("SDK_INT");
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    if (sdk >= 31)
                    {
                        using (var manager = activity.Call<AndroidJavaObject>("getSystemService", "vibrator_manager"))
                            vibrator = manager.Call<AndroidJavaObject>("getDefaultVibrator");
                    }
                    else vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                }
                Available = vibrator != null && vibrator.Call<bool>("hasVibrator");
                if (Available && sdk >= 26)
                {
                    AmplitudeControl = vibrator.Call<bool>("hasAmplitudeControl");
                    effects = new AndroidJavaClass("android.os.VibrationEffect");
                }
            }
            catch (System.Exception e) { Fail(e); }
#endif
        }

        public void Tap(float strength, int milliseconds)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Available) return;
            try
            {
                if (sdk >= 26)
                {
                    int amplitude = AmplitudeControl ? Mathf.Clamp(Mathf.RoundToInt(strength * 255), 1, 255) : -1;
                    using (var effect = effects.CallStatic<AndroidJavaObject>("createOneShot", (long)milliseconds, amplitude))
                        vibrator.Call("vibrate", effect);
                }
                else vibrator.Call("vibrate", (long)milliseconds);
                active = true;
            }
            catch (System.Exception e) { Fail(e); }
#endif
        }

        public void Stop()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!active || vibrator == null) return;
            try { vibrator.Call("cancel"); }
            catch (System.Exception e) { Fail(e); }
            active = false;
#endif
        }

        public void Dispose()
        {
            Stop();
#if UNITY_ANDROID && !UNITY_EDITOR
            vibrator?.Dispose();
            effects?.Dispose();
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        void Fail(System.Exception exception)
        {
            Available = AmplitudeControl = false;
            Debug.LogWarning("Phone vibration unavailable: " + exception.Message);
        }
#endif
    }
}
