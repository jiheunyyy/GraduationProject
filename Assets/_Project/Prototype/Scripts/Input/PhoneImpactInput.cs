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
        /// <summary>Scare phrase registered by speaking it; matched loosely in Android speech-recogniser text.</summary>
        public KeywordSpotter Keyword { get; } = new KeywordSpotter();
        readonly AndroidKeywordListener speech = new AndroidKeywordListener();
        const string KeywordPref = "MoleHunt.ScarePhrase";
        int pendingVoice;
        public double LastKeywordAt { get; private set; } = double.NegativeInfinity;
        public double RecognitionSeconds { get; private set; } = -1;
        public double GameResponseMilliseconds { get; private set; } = -1;
        public string VoiceFeedback { get; private set; }
        public double VoiceFeedbackUntil { get; private set; }
        HuntRound voiceRound;
        int scaresBeforeVoice;
        double voiceSubmittedAt;
        void ShowVoiceFeedback(string message)
        { VoiceFeedback = message; VoiceFeedbackUntil = Time.realtimeSinceStartupAsDouble + 2; }
        public void PresentVoiceResult()
        {
            if (voiceRound == null) return;
            if (voiceRound != app.Round) { voiceRound = null; return; }
            GameResponseMilliseconds = (Time.realtimeSinceStartupAsDouble - voiceSubmittedAt) * 1000;
            var sim = voiceRound.Simulation;
            ShowVoiceFeedback(sim.ScareCount > scaresBeforeVoice ? "두더지가 놀랐습니다."
                : sim.State == MoleState.Startled ? "단어를 인식했습니다. 이미 놀란 상태입니다."
                : "단어를 인식했습니다. 두더지에게 접근하십시오.");
            Debug.Log($"[Voice] game response {GameResponseMilliseconds:F0}ms · {sim.LastSoundResult}");
            voiceRound = null;
        }
        string lastLoggedText = "";
        /// <summary>Listening for the phrase the player wants to use (the next recognised utterance becomes the candidate).</summary>
        public bool Enrolling { get; private set; }
        /// <summary>A phrase has been registered in this session (required before the hunt).</summary>
        public bool VoiceRegistered { get; private set; }
        public bool VoiceReady => Mode != StompInputMode.VoiceCall || VoiceRegistered;
        /// <summary>Phrase waiting for 결정: the last one spoken during enrollment, else the one saved from an earlier session.</summary>
        public string Candidate { get; private set; }
        /// <summary>Confirms the candidate phrase (the 결정 button).</summary>
        public void ConfirmCandidate() { if (!string.IsNullOrEmpty(Candidate)) SetKeyword(Candidate); }
        /// <summary>Phrase saved from an earlier session, offered for reuse.</summary>
        public string SavedPhrase => PlayerPrefs.GetString(KeywordPref, "");
        public string SpeechState => speech.State;
        public bool SpeechOnDevice => speech.OnDevice;
        public bool SpeechActive => speech.SpeechActive;
        /// <summary>The recogniser recently heard sound it could not turn into words.</summary>
        public bool RecentlyMissed => Time.realtimeSinceStartupAsDouble - speech.LastMissAt < 2.5;
        /// <summary>Registers a phrase directly (reuse of the saved phrase, tests).</summary>
        public void SetKeyword(string text)
        {
            text = (text ?? "").Trim();
            if (KeywordSpotter.Letters(text).Length == 0) return;
            Keyword.SetKeyword(text); Keyword.Similarity = app.settings.voiceSimilarity;
            VoiceRegistered = true; Enrolling = false;
            PlayerPrefs.SetString(KeywordPref, text); PlayerPrefs.Save();
            Debug.Log($"[Voice] phrase registered \"{text}\" similarity≥{Keyword.Similarity:F2}");
        }
        /// <summary>Starts listening; the next words the player says become the candidate phrase.</summary>
        public void BeginEnrollment()
        {
            if (Mode != StompInputMode.VoiceCall) Configure(StompInputMode.VoiceCall, Sensitivity, RequiredImpacts);
            Enrolling = true; VoiceRegistered = false; pendingVoice = 0;
            StartSensors();
            Debug.Log("[Voice] enrollment started");
        }
        public void CancelEnrollment() { Enrolling = false; Debug.Log("[Voice] enrollment cancelled"); }
        void OnHeard(string text, bool final, int session)
        {
            if (Enrolling)
            {
                // Wait for the final text so the whole phrase is captured; all alternatives are kept for looser matching.
                if (!final || KeywordSpotter.Letters(text).Length == 0) return;
                var alternatives = new System.Collections.Generic.List<string>();
                foreach (var part in text.Split('|'))
                {
                    var t = part.Trim();
                    if (t.Length > 0 && t.Length <= 20 && !alternatives.Contains(t)) alternatives.Add(t);
                }
                if (alternatives.Count == 0) return;
                Candidate = string.Join(", ", alternatives); Enrolling = false;
                Debug.Log($"[Voice] candidate phrase \"{Candidate}\" (waiting for 결정)");
                return;
            }
            int added = Keyword.Hear(text, session);
            double latency = speech.SpeechStartedAt > 0 ? Time.realtimeSinceStartupAsDouble - speech.SpeechStartedAt : 0;
            if (added > 0 || final && text != lastLoggedText)
                Debug.Log($"[Voice] {(final ? "final" : "partial")} #{session} \"{text}\" phrase=\"{Keyword.Keyword}\" " +
                    (added > 0 ? $"MATCH \"{Keyword.LastMatch}\" score={Keyword.LastScore:F2} +{added} ({latency:F2}s after speech start)" : "no match") +
                    $" phase={app.Round?.Phase.ToString() ?? "scan"} onDevice={speech.OnDevice}");
            if (final) lastLoggedText = text;
            if (added > 0)
            {
                pendingVoice += added; LastKeywordAt = Time.realtimeSinceStartupAsDouble;
                RecognitionSeconds = speech.SpeechStartedAt > 0 ? latency : -1;
                ShowVoiceFeedback("등록한 단어를 인식했습니다.");
            }
        }
        /// <summary>Editor/test hook: behaves as if the recogniser produced this text.</summary>
        public void SimulateHeard(string text, bool final = true) => OnHeard(text, final, -++simulatedSessions);
        int simulatedSessions;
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
        public void SetDemand(bool needed)
        {
            if (paused) return;
            if (needed && !running) StartSensors();
            else if (!needed && running) StopSensors();
        }
        public void StopSensors()
        {
            running = false; StopMicrophone(); ResetDetector(); Status = "센서 중지";
            if (Accelerometer.current != null) InputSystem.DisableDevice(Accelerometer.current);
        }
        public void Initialize(PrototypeBootstrap owner)
        {
            app = owner; Mode = app.settings.inputMode; Sensitivity = app.settings.stompSensitivity;
            Keyword.Similarity = app.settings.voiceSimilarity;
            Candidate = SavedPhrase;
            speech.Heard += OnHeard;
            speech.Logged += line => Debug.Log("[Voice] " + line);
            RequiredImpacts = app.settings.stompRequiredImpacts;
            ResetTrial();
        }
        void EnableMotion()
        {
            if (Mode == StompInputMode.VoiceCall) return;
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
        readonly System.Collections.Generic.List<string> records = new System.Collections.Generic.List<string>();
        /// <summary>Latest stomp judgements with the sound and motion values they were based on.</summary>
        public System.Collections.Generic.IReadOnlyList<string> Records => records;
        ImpactDetector CreateDetector()
        {
            var detector = new ImpactDetector(app.settings.CreateImpactRules(Sensitivity, RequiredImpacts));
            detector.Recorded += OnRecorded; return detector;
        }
        void OnRecorded(ImpactRecord record)
        {
            bool vibrating = app.Haptics && app.Haptics.Playing;
            string line = $"{record} · 진동 출력 {(vibrating ? "중" : "없음")} · 단계 {app.Round?.Phase.ToString() ?? "없음"}";
            Debug.Log("[Stomp] " + line);
            records.Add(line); if (records.Count > 4) records.RemoveAt(0);
        }
        void ResetDetector()
        {
            pendingVoice = 0;
            Detector = CreateDetector();
            lastMic = lastBack = 0; gravityReady = false;
            lastPoll = Time.realtimeSinceStartupAsDouble;
            if (recording) cursor = Microphone.GetPosition(device);
        }
        public void StartSensors()
        {
            running = true; EnableMotion();
            var rules = app.settings;
            Debug.Log($"[Stomp] sensors start mode={Mode} accelerometer={(Accelerometer.current != null ? Accelerometer.current.samplingFrequency + "Hz" : "none")} sensitivity={Sensitivity:F2} impacts={RequiredImpacts} motionThreshold={rules.motionThresholdG:F3}g motionConfirmed={rules.stompMotionConfirmedImpacts} evidence={rules.motionEvidenceSeconds:F2}s");
            if (Mode == StompInputMode.BackDoubleTap)
            { Status = Accelerometer.current == null ? "가속도 센서 없음" : "뒷면 톡톡 측정 중 · 마이크 꺼짐"; return; }
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
            {
                if (requested) return;
                requested = true; Status = "마이크 권한을 허용해주십시오";
                var callbacks = new PermissionCallbacks();
                callbacks.PermissionGranted += _ => { requested = false; if (this && running && !paused && Mode != StompInputMode.BackDoubleTap) OpenMicrophone(); };
                callbacks.PermissionDenied += _ => { requested = false; if (this) Status = "마이크 권한 거부 · 설정에서 허용하거나 뒷면 톡톡 선택"; };
                Permission.RequestUserPermission(Permission.Microphone, callbacks); return;
            }
#endif
            OpenMicrophone();
        }
        void OpenMicrophone()
        {
            // The system speech recogniser owns the microphone in keyword mode; Unity must not open it as well.
            if (Mode == StompInputMode.VoiceCall) { speech.Start(); return; }
            if (recording) return;
            if (Microphone.devices.Length == 0) { Status = "마이크 없음 · 뒷면 톡톡 사용 가능"; return; }
            try
            {
                device = Microphone.devices[0]; recording = Microphone.Start(device, true, 2, 16000);
                if (!recording) { Status = "마이크 시작 실패 · 다시 시작"; return; }
                block = Math.Max(1, recording.frequency / 100); channels = recording.channels;
                samples = new float[block * channels]; cursor = 0; micStarted = Time.realtimeSinceStartupAsDouble;
                Detector = CreateDetector();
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
            if (Mode == StompInputMode.VoiceCall)
            {
                speech.Update(now);
                Status = Enrolling ? $"놀래킬 말을 기다리는 중 · {speech.State}"
                    : VoiceRegistered ? $"“{Keyword.Keyword}” 듣는 중 · {speech.State}"
                    : "몰이에 사용할 단어가 등록되지 않았습니다.";
            }
            int count = Mode == StompInputMode.VoiceCall ? pendingVoice : Mode == StompInputMode.MicrophoneWithMotion ? Detector.MicrophoneEvents - lastMic : Detector.BackEvents - lastBack;
            pendingVoice = 0;
            lastMic = Detector.MicrophoneEvents; lastBack = Detector.BackEvents;
            for (int i = 0; i < count; i++)
            {
                Accepted++;
                PlayerPose pose = app.Desktop ? app.desktopInput.Pose : app.arInput.Pose;
                if (app.Round != null && app.Round.Phase == RoundPhase.Playing && pose.Tracked && !app.GameplayPaused)
                {
                    if (Mode == StompInputMode.VoiceCall)
                    {
                        voiceRound = app.Round; scaresBeforeVoice = app.Simulation.ScareCount; voiceSubmittedAt = now;
                    }
                    app.Inputs.Submit(new PrototypeInput(PrototypeInputKind.Stomp,
                        Mode == StompInputMode.BackDoubleTap ? PrototypeInputSource.BackTap : PrototypeInputSource.Microphone,
                        pose.Ground, pose, now));
                    Delivered++; Delivery = Mode == StompInputMode.VoiceCall ? "게임에 음성 놀래키기 전달" : "게임에 발 구르기 전달";
                }
                else
                {
                    Delivery = "센서 인정 · 시험 정지/추적 상태/게임 상태로 전달 보류";
                    if (Mode == StompInputMode.VoiceCall) ShowVoiceFeedback(app.Round?.Phase != RoundPhase.Playing
                        ? "단어를 인식했습니다. 현재 몰이 시간이 아닙니다." : "단어를 인식했습니다. 게임이 일시 정지 상태입니다.");
                }
                Debug.Log($"[Stomp] accepted #{Accepted} → {Delivery}");
            }
        }
        void StopMicrophone()
        {
            speech.Stop();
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
