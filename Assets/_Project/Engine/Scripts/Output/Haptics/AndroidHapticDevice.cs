using System;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    public interface IHapticDevice : IDisposable
    {
        bool Available { get; }
        bool AmplitudeControl { get; }
        string Status { get; }
        bool Play(HapticPattern pattern);
        void Stop();
    }

    public sealed class AndroidHapticDevice : IHapticDevice
    {
        public bool Available { get; private set; }
        public bool AmplitudeControl { get; private set; }
        public string Status { get; private set; } = "PC 미리보기 · 실제 진동 출력 없음";
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject vibrator;
        AndroidJavaClass effects;
#endif

        public AndroidHapticDevice()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var manager = activity.Call<AndroidJavaObject>("getSystemService", "vibrator_manager"))
                    vibrator = manager?.Call<AndroidJavaObject>("getDefaultVibrator");
                Available = vibrator != null && vibrator.Call<bool>("hasVibrator");
                AmplitudeControl = Available && vibrator.Call<bool>("hasAmplitudeControl");
                if (Available)
                    effects = new AndroidJavaClass("android.os.VibrationEffect");
                Status =
                    !Available ? "진동 장치 없음"
                    : AmplitudeControl ? "진폭 조절 지원 · 거리별 세기 적용"
                    : "진폭 조절 미지원 · 리듬만 재생 / 세기는 기기 기본값";
            }
            catch (Exception e)
            {
                Fail(e);
            }
#endif
        }

        public bool Play(HapticPattern pattern)
        {
            if (!Available || pattern.Silent)
                return false;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (
                    var effect = effects.CallStatic<AndroidJavaObject>(
                        "createWaveform",
                        pattern.Timings(),
                        pattern.Amplitudes(AmplitudeControl),
                        -1
                    )
                )
                    vibrator.Call("vibrate", effect);
                return true;
            }
            catch (Exception e)
            {
                Fail(e);
            }
#endif
            return false;
        }

        public void Stop()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (vibrator == null)
                return;
            try
            {
                vibrator.Call("cancel");
            }
            catch (Exception e)
            {
                Fail(e);
            }
#endif
        }

        public void Dispose()
        {
            Stop();
#if UNITY_ANDROID && !UNITY_EDITOR
            vibrator?.Dispose();
            effects?.Dispose();
            vibrator = null;
            effects = null;
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        void Fail(Exception e)
        {
            Available = AmplitudeControl = false;
            Status = "진동 API 오류: " + e.Message;
            Debug.LogWarning(Status);
        }
#endif
    }
}
