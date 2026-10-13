using System;
using MoleHunt.Prototype.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace MoleHunt.Prototype
{
    public sealed class PhoneImpactInput : MonoBehaviour
    {
        PrototypeBootstrap app;
        AudioClip recording;
        string device;
        float[] samples;
        int cursor, block, channels, lastMic, lastBack;
        double lastPoll, micStarted, lastMotionSample;
        Vector3 gravity;
        bool gravityReady, paused, requested, running, wasTracked;
        public ImpactDetector Detector { get; private set; }
        public StompInputMode Mode { get; private set; }
        public float Sensitivity { get; private set; }
        public int RequiredImpacts { get; private set; }
        public int Accepted { get; private set; }
        public int Delivered { get; private set; }
        public bool FreezeGame { get; set; } = true;
        public string Status { get; private set; } = "센서 시작 전";
        public string Delivery { get; private set; } = "게임 전달 전";
        public bool MicrophoneRunning => recording && Microphone.IsRecording(device);
        public bool Running => running;
        public void StopSensors()
        { running = false; StopMicrophone(); ResetDetector(); Status = "센서 중지"; }
        public void Initialize(PrototypeBootstrap owner)
        {
            app = owner; Mode = app.settings.inputMode; Sensitivity = app.settings.stompSensitivity;
            RequiredImpacts = app.settings.stompRequiredImpacts;
            ResetTrial(); EnableMotion();
        }
        void EnableMotion()
        {
            if (Accelerometer.current != null)
            { InputSystem.EnableDevice(Accelerometer.current); Accelerometer.current.samplingFrequency = 100; }
        }
        void OnEnable() { InputSystem.onEvent += OnSensorEvent; }
        void OnSensorEvent(InputEventPtr inputEvent, InputDevice deviceInput)
        {
            if (!running || paused || Detector == null || deviceInput != Accelerometer.current) return;
            if (!inputEvent.IsA<StateEvent>() && !inputEvent.IsA<DeltaStateEvent>()) return;
            if (!Accelerometer.current.acceleration.ReadValueFromEvent(inputEvent, out Vector3 raw)) return;
            double time = inputEvent.time;
            if (Math.Abs(Time.realtimeSinceStartupAsDouble - time) > .25) return;
            float dt = Mathf.Clamp((float)(time - lastMotionSample), .001f, .1f);
            lastMotionSample = time;
            if (!gravityReady) { gravity = raw; gravityReady = true; }
            Vector3 impulse = raw - gravity;
            gravity = Vector3.Lerp(gravity, raw, 1 - Mathf.Exp(-dt / .3f));
            Detector.MotionSample(impulse, time, dt);
        }
        public void Configure(StompInputMode mode, float sensitivity, int impacts)
        {
            StopMicrophone(); Mode = mode; Sensitivity = Mathf.Clamp(sensitivity, .25f, 3);
            RequiredImpacts = Mathf.Clamp(impacts, 1, 2); ResetTrial();
            if (running) StartSensors();
        }
        public void ResetTrial()
        {
            ResetDetector(); Accepted = Delivered = 0;
            Delivery = "시험 횟수 초기화";
        }
        void ResetDetector()
        {
            Detector = new ImpactDetector(app.settings.CreateImpactRules(Sensitivity, RequiredImpacts));
            lastMic = lastBack = 0; gravityReady = false;
            lastPoll = Time.realtimeSinceStartupAsDouble;
            if (recording) cursor = Microphone.GetPosition(device);
        }
        public void StartSensors()
        {
            running = true; EnableMotion();
            if (Mode == StompInputMode.BackDoubleTap)
            { Status = Accelerometer.current == null ? "가속도 센서 없음" : "뒷면 톡톡 측정 중 · 마이크 꺼짐"; return; }
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
            {
                if (requested) return;
                requested = true; Status = "마이크 권한을 허용해주세요";
                var callbacks = new PermissionCallbacks();
                callbacks.PermissionGranted += _ => { requested = false; if (this && running && !paused && Mode == StompInputMode.MicrophoneWithMotion) OpenMicrophone(); };
                callbacks.PermissionDenied += _ => { requested = false; if (this) Status = "마이크 권한 거부 · 설정에서 허용하거나 뒷면 톡톡 선택"; };
                Permission.RequestUserPermission(Permission.Microphone, callbacks); return;
            }
#endif
            OpenMicrophone();
        }
        void OpenMicrophone()
        {
            if (recording) return;
            if (Microphone.devices.Length == 0) { Status = "마이크 없음 · 뒷면 톡톡 사용 가능"; return; }
            try
            {
                device = Microphone.devices[0]; recording = Microphone.Start(device, true, 2, 16000);
                if (!recording) { Status = "마이크 시작 실패 · 다시 시작"; return; }
                block = Math.Max(1, recording.frequency / 100); channels = recording.channels;
                samples = new float[block * channels]; cursor = 0; micStarted = Time.realtimeSinceStartupAsDouble;
                Detector = new ImpactDetector(app.settings.CreateImpactRules(Sensitivity, RequiredImpacts));
                lastMic = lastBack = 0; Status = "주변 소음 측정 중 · 1초간 조용히";
            }
            catch (Exception e) { StopMicrophone(); Status = "마이크 오류: " + e.Message; }
        }
        public void Poll()
        {
            if (!running || paused || Detector == null) return;
            double now = Time.realtimeSinceStartupAsDouble;
            bool tracked = app.Desktop || app.arInput.Tracking;
            if (now - lastPoll > .25 || tracked != wasTracked) ResetDetector(); // Drop stale pairs after stalls/tracking changes.
            wasTracked = tracked;
            lastPoll = now;
            if (recording)
            {
                int end = Microphone.GetPosition(device);
                if (end < 0 || !Microphone.IsRecording(device))
                { StopMicrophone(); Status = "마이크 중단 · 센서 시작 버튼으로 재시도"; return; }
                int available = (end - cursor + recording.samples) % recording.samples;
                if (available > recording.frequency / 4) { cursor = end; return; }
                while (available >= block)
                {
                    if (!recording.GetData(samples, cursor)) break;
                    double sum = 0; foreach (float sample in samples) sum += sample * sample;
                    double sampleTime = now - (double)available / recording.frequency;
                    Detector.MicrophoneSample((float)Math.Sqrt(sum / samples.Length), sampleTime, (float)block / recording.frequency);
                    cursor = (cursor + block) % recording.samples; available -= block;
                }
                Status = now - micStarted < 1.1 ? "주변 소음 측정 중 · 잠시 조용히" : "마이크 측정 중";
            }
            int count = Mode == StompInputMode.MicrophoneWithMotion ? Detector.MicrophoneEvents - lastMic : Detector.BackEvents - lastBack;
            lastMic = Detector.MicrophoneEvents; lastBack = Detector.BackEvents;
            for (int i = 0; i < count; i++)
            {
                Accepted++;
                PlayerPose pose = app.Desktop ? app.desktopInput.Pose : app.arInput.Pose;
                if (app.Round != null && app.Round.Phase == RoundPhase.Playing && pose.Tracked && !FreezeGame)
                {
                    app.Inputs.Submit(new PrototypeInput(PrototypeInputKind.Stomp,
                        Mode == StompInputMode.MicrophoneWithMotion ? PrototypeInputSource.Microphone : PrototypeInputSource.BackTap,
                        pose.Ground, pose, now));
                    Delivered++; Delivery = "게임에 발 구르기 전달";
                }
                else Delivery = "센서 인정 · 시험 정지/추적 상태/게임 상태로 전달 보류";
            }
        }
        void StopMicrophone()
        {
            if (!recording) return;
            Microphone.End(device); Destroy(recording); recording = null;
        }
        void OnApplicationPause(bool value)
        {
            paused = value;
            if (value) StopMicrophone();
            else if (app && running) { ResetDetector(); StartSensors(); }
        }
        void OnDisable() { InputSystem.onEvent -= OnSensorEvent; StopMicrophone(); }
    }
}
