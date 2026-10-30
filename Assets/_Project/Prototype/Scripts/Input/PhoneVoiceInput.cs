using System.IO;
using MoleHunt.Prototype.Core;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace MoleHunt.Prototype
{
    /// <summary>
    /// Voice scare input (2026-10-31: shout templates instead of speech recognition). The player registers a shout
    /// by making it a few times; during the hunt every utterance from the microphone is compared to those templates
    /// (ShoutSpotter) and a match sends a scare (Stomp) input from the player's position. No recogniser service, no
    /// chime, no vocabulary, nothing leaves the device.
    /// </summary>
    public sealed class PhoneVoiceInput : MonoBehaviour
    {
        PrototypeBootstrap app;
        double lastPoll;
        bool paused, running, wasTracked;
#if UNITY_ANDROID && !UNITY_EDITOR
        bool requested;
#endif
        /// <summary>Kept for the HUD texts and the diagnostics: its "keyword" is only a label now.</summary>
        public KeywordSpotter Keyword { get; } = new KeywordSpotter();
        public const string ShoutLabel = "등록한 외침";
        readonly ShoutSpotter spotter = new ShoutSpotter();
        readonly MicrophoneShoutInput microphone = new MicrophoneShoutInput();
        const string ShoutFile = "shout.json";
        string ShoutPath => Path.Combine(Application.persistentDataPath, ShoutFile);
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
                : sim.State == MoleState.Startled ? "외침을 인식했습니다. 이미 놀란 상태입니다."
                : "외침을 인식했습니다. 두더지에게 접근하십시오.");
            Debug.Log($"[Voice] game response {GameResponseMilliseconds:F0}ms · {sim.LastSoundResult}");
            voiceRound = null;
        }
        /// <summary>Collecting the player's shout (EnrollmentTarget repetitions).</summary>
        public bool Enrolling { get; private set; }
        /// <summary>A shout has been confirmed in this session (required before the hunt).</summary>
        public bool VoiceRegistered { get; private set; }
        public bool VoiceReady => VoiceRegistered;
        /// <summary>What 결정 would register: the shout being collected, or the one saved from an earlier session.</summary>
        public string Candidate { get; private set; } = "";
        ShoutTemplate saved;
        /// <summary>The number of repetitions asked for during enrollment.</summary>
        public int EnrollmentTarget => spotter.EnrollmentTarget;
        public int EnrolledCount => spotter.EnrolledCount;
        /// <summary>Confirms the candidate (the 결정 button): the collected shout, else the saved one.</summary>
        public void ConfirmCandidate()
        {
            if (spotter.Enrolling || spotter.EnrolledCount > 0)
            {
                if (!spotter.ConfirmEnrollment(ShoutLabel)) return;
                Save(spotter.Shout);
            }
            else if (saved != null && saved.Count > 0) spotter.Load(saved);
            else return;
            Register();
        }
        void Register()
        {
            Keyword.SetKeyword(ShoutLabel);
            VoiceRegistered = true; Enrolling = false; saved = spotter.Shout;
            Candidate = Describe(spotter.Shout);
            Debug.Log($"[Voice] shout registered · {spotter.Shout.Count} templates · threshold {spotter.Shout.threshold:F2}");
        }
        static string Describe(ShoutTemplate shout) => shout == null || shout.Count == 0 ? "" : $"외침 {shout.Count}회 등록";
        public string SavedPhrase => Describe(saved);
        public string SpeechState => microphone.State;
        public bool SpeechOnDevice => true;
        /// <summary>Sound is being captured as an utterance right now.</summary>
        public bool SpeechActive => spotter.Detector.InUtterance;
        /// <summary>An utterance was heard a moment ago that did not match the shout.</summary>
        public bool RecentlyMissed => Time.realtimeSinceStartupAsDouble - spotter.LastUtteranceAt < 2.5 && spotter.LastMatchAt < spotter.LastUtteranceAt;
        /// <summary>Legacy entry (tests, the saved-phrase path): registers the saved shout under a label.</summary>
        public void SetKeyword(string text)
        {
            if (saved == null || saved.Count == 0) return;
            spotter.Load(saved); Register();
        }
        /// <summary>Starts collecting: the next shouts (EnrollmentTarget of them) become the templates.</summary>
        public void BeginEnrollment()
        {
            Enrolling = true; VoiceRegistered = false; pendingVoice = 0;
            spotter.BeginEnrollment(); Candidate = "";
            StartSensors();
            Debug.Log("[Voice] enrollment started");
        }
        public void CancelEnrollment() { Enrolling = false; spotter.CancelEnrollment(); Candidate = Describe(saved); Debug.Log("[Voice] enrollment cancelled"); }
        void OnSpotted(float score, bool matched)
        {
            if (Enrolling || spotter.Enrolling)
            {
                Candidate = $"외침 {spotter.EnrolledCount}/{spotter.EnrollmentTarget}";
                ShowVoiceFeedback(spotter.EnrolledCount < spotter.EnrollmentTarget ? "한 번 더 외쳐 주세요." : "결정을 누르면 등록됩니다.");
                if (spotter.EnrolledCount >= spotter.EnrollmentTarget) Enrolling = false;
                return;
            }
            if (!matched) return;
            pendingVoice++; LastKeywordAt = Time.realtimeSinceStartupAsDouble;
            RecognitionSeconds = score;
            ShowVoiceFeedback("등록한 외침을 인식했습니다.");
        }
        /// <summary>Diagnostics/test hook: behaves as if the registered shout was heard (the text is ignored).</summary>
        public void SimulateHeard(string text, bool final = true) { if (final) OnSpotted(0, true); }
        /// <summary>Test hook: an utterance's samples without the microphone (enrollment or matching).</summary>
        public void SimulateShout(float[] samples) => spotter.Hear(samples, Time.realtimeSinceStartupAsDouble);
        public int Accepted { get; private set; }
        public int Delivered { get; private set; }
        public bool FreezeGame { get; set; } = true;
        public string Status { get; private set; } = "음성 인식 시작 전";
        public string Delivery { get; private set; } = "게임 전달 전";
        public bool Running => running;
        public void SetDemand(bool needed)
        {
            if (paused) return;
            if (needed && !running) StartSensors();
            else if (!needed && running) StopSensors();
        }
        public void StopSensors() { running = false; microphone.Stop(); spotter.Detector.Reset(); pendingVoice = 0; Status = "음성 인식 중지"; }
        public void Initialize(PrototypeBootstrap owner)
        {
            app = owner;
            spotter.Heard += OnSpotted;
            spotter.Logged += line => Debug.Log("[Voice] " + line);
            microphone.Logged += line => Debug.Log("[Voice] " + line);
            saved = LoadSaved(); Candidate = Describe(saved);
            ResetTrial();
        }
        ShoutTemplate LoadSaved()
        {
            try
            {
                if (!File.Exists(ShoutPath)) return null;
                var shout = JsonUtility.FromJson<ShoutTemplate>(File.ReadAllText(ShoutPath));
                if (shout == null || shout.Count == 0) return null;
                Debug.Log($"[Voice] saved shout loaded · {shout.Count} templates · threshold {shout.threshold:F2}");
                return shout;
            }
            catch (System.Exception e) { Debug.LogWarning("[Voice] saved shout unreadable: " + e.Message); return null; }
        }
        void Save(ShoutTemplate shout)
        {
            try { File.WriteAllText(ShoutPath, JsonUtility.ToJson(shout)); }
            catch (System.Exception e) { Debug.LogWarning("[Voice] shout not saved: " + e.Message); }
        }
        public void ResetTrial()
        {
            pendingVoice = 0; Accepted = Delivered = 0; lastPoll = Time.realtimeSinceStartupAsDouble;
            Delivery = "시험 횟수 초기화";
        }
        public void StartSensors()
        {
            running = true;
            Debug.Log("[Voice] microphone start");
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
            {
                if (requested) return;
                requested = true; Status = "마이크 권한을 허용해주십시오";
                var callbacks = new PermissionCallbacks();
                callbacks.PermissionGranted += _ => { requested = false; if (this && running && !paused) microphone.Start(); };
                callbacks.PermissionDenied += _ => { requested = false; if (this) Status = "마이크 권한 거부 · 설정에서 허용하십시오"; };
                Permission.RequestUserPermission(Permission.Microphone, callbacks); return;
            }
#endif
            microphone.Start();
        }
        public void Poll()
        {
            if (!running || paused) return;
            double now = Time.realtimeSinceStartupAsDouble;
            bool tracked = app.Desktop || app.arInput.Tracking;
            // Drop shouts heard before a stall or a tracking change.
            if (now - lastPoll > .25 || tracked != wasTracked) pendingVoice = 0;
            wasTracked = tracked;
            lastPoll = now;
            microphone.Pump(spotter, now);
            Status = Enrolling ? $"외침을 기다리는 중 ({spotter.EnrolledCount}/{spotter.EnrollmentTarget}) · {microphone.State}"
                : VoiceRegistered ? $"{ShoutLabel} 듣는 중 · {microphone.State}"
                : "몰이에 사용할 외침이 등록되지 않았습니다.";
            int count = pendingVoice; pendingVoice = 0;
            for (int i = 0; i < count; i++)
            {
                Accepted++;
                PlayerPose pose = app.Desktop ? app.desktopInput.Pose : app.arInput.Pose;
                if (app.Round != null && app.Round.Phase == RoundPhase.Playing && pose.Tracked && !app.GameplayPaused)
                {
                    voiceRound = app.Round; scaresBeforeVoice = app.Simulation.ScareCount; voiceSubmittedAt = now;
                    app.Inputs.Submit(new PrototypeInput(PrototypeInputKind.Stomp, PrototypeInputSource.Voice, pose.Ground, pose, now));
                    Delivered++; Delivery = "게임에 음성 놀래키기 전달";
                }
                else
                {
                    Delivery = "인식 · 시험 정지/추적 상태/게임 상태로 전달 보류";
                    ShowVoiceFeedback(app.Round?.Phase != RoundPhase.Playing
                        ? "외침을 인식했습니다. 현재 몰이 시간이 아닙니다." : "외침을 인식했습니다. 게임이 일시 정지 상태입니다.");
                }
                Debug.Log($"[Voice] accepted #{Accepted} → {Delivery}");
            }
        }
        void OnApplicationPause(bool value)
        {
            paused = value;
            if (value) { microphone.Stop(); spotter.Detector.Reset(); pendingVoice = 0; }
            else if (app && running) { pendingVoice = 0; StartSensors(); }
        }
        void OnDisable() { microphone.Stop(); spotter.Detector.Reset(); pendingVoice = 0; }
    }
}
