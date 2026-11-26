using ArHunt.Core;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ArHunt
{
    public sealed class TorchOutput : MonoBehaviour
    {
        sealed class ArTorch : ITorchDevice
        {
            public ARCameraManager Camera;
            public bool Available =>
                Camera && Camera.isActiveAndEnabled && Camera.subsystem != null && Camera.subsystem.running;
            public bool Supported => Available && Camera.DoesCurrentCameraSupportTorch();
            public bool IsOn => Camera.currentCameraTorchMode == XRCameraTorchMode.On;

            public void Request(bool on) =>
                Camera.requestedCameraTorchMode = on ? XRCameraTorchMode.On : XRCameraTorchMode.Off;
        }

        ArTorch device;
        GameSettings settings;
        TorchPulse pulse;
        HuntRound previousRound;
        int seenLights;
        double screenUntil;
        bool paused,
            lostTracking,
            focused = true;
        public bool ScreenOnly { get; set; }
        public TorchPulse Pulse => pulse;
        public bool CameraAvailable => device != null && device.Available;
        public bool TorchSupported
        {
            get
            {
                try
                {
                    return device != null && device.Supported;
                }
                catch
                {
                    return false;
                }
            }
        }
        public bool ProviderSupported =>
            CameraAvailable && device.Camera.subsystem.subsystemDescriptor.supportsCameraTorchMode;
        public string Current
        {
            get
            {
                try
                {
                    return CameraAvailable ? (device.IsOn ? "On" : "Off") : "미확인";
                }
                catch
                {
                    return "조회 오류";
                }
            }
        }
        public string Requested
        {
            get
            {
                try
                {
                    return device?.Camera ? device.Camera.requestedCameraTorchMode.ToString() : "없음";
                }
                catch
                {
                    return "조회 오류";
                }
            }
        }
        public float ScreenAlpha =>
            settings
                ? Mathf.Clamp01(
                    (float)((screenUntil - Time.realtimeSinceStartupAsDouble) / settings.screenFlashSeconds)
                ) * .35f
                : 0;

        public void Initialize(GameSettings configuration, ARCameraManager camera)
        {
            settings = configuration;
            ScreenOnly = settings.torchScreenOnly;
            foreach (
                float value in new[]
                {
                    settings.torchPulseSeconds,
                    settings.torchTestSeconds,
                    settings.torchConfirmationTimeout,
                    settings.screenFlashSeconds,
                }
            )
                if (value <= 0 || float.IsNaN(value) || float.IsInfinity(value))
                    throw new System.ArgumentException("Invalid torch settings");
            device = new ArTorch { Camera = camera };
            pulse = new TorchPulse(device, settings.torchConfirmationTimeout);
            pulse.Stop(Time.realtimeSinceStartupAsDouble, "시작 시 소등");
        }

        public void FlashScreen() => screenUntil = Time.realtimeSinceStartupAsDouble + settings.screenFlashSeconds;

        public void TestPulse(bool longPulse)
        {
            FlashScreen();
            if (!paused && focused && !ScreenOnly)
                pulse.Start(
                    Time.realtimeSinceStartupAsDouble,
                    longPulse ? settings.torchTestSeconds : settings.torchPulseSeconds
                );
        }

        public void Stop(string reason)
        {
            if (pulse != null)
                pulse.Stop(Time.realtimeSinceStartupAsDouble, reason);
        }

        public void Present(HuntRound round, bool tracking)
        {
            if (round != previousRound)
            {
                Stop("새 판 · 이전 요청 취소");
                previousRound = round;
                seenLights = 0;
                screenUntil = 0;
            }
            if (!tracking && !lostTracking)
                Stop("AR 추적 상실");
            lostTracking = !tracking;
            if (round == null)
                return;
            while (seenLights < round.LightsUsed)
            {
                seenLights++;
                FlashScreen();
                if (tracking && !paused && focused && !ScreenOnly)
                    pulse.Start(Time.realtimeSinceStartupAsDouble, settings.torchPulseSeconds);
            }
        }

        void Update()
        {
            pulse?.Tick(Time.realtimeSinceStartupAsDouble);
        }

        void OnApplicationPause(bool value)
        {
            paused = value;
            if (value)
                Stop("앱 일시정지");
            else
                Stop("앱 복귀 · 소등 우선");
        }

        void OnApplicationFocus(bool value)
        {
            focused = value;
            Stop(value ? "앱 포커스 복귀 · 소등 우선" : "앱 포커스 상실");
        }

        void OnEnable()
        {
            if (pulse != null)
                Stop("출력 복귀 · 소등 우선");
        }

        void OnDisable()
        {
            Stop("출력 비활성화");
        }

        void OnDestroy()
        {
            Stop("출력 종료");
        }
    }
}
