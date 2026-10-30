using MoleHunt.Prototype.Core;
using UnityEngine;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace MoleHunt.Prototype
{
    /// <summary>
    /// Voice scare input: the player registers a phrase, and every time the offline recogniser (Vosk, see
    /// AndroidKeywordListener) hears it during the hunt a scare (Stomp) input is sent from the player's position.
    /// </summary>
    public sealed class PhoneVoiceInput : MonoBehaviour
    {
        PrototypeBootstrap app;
        double lastPoll;
        bool paused, running, wasTracked;
#if UNITY_ANDROID && !UNITY_EDITOR
        bool requested;
#endif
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
        public bool VoiceReady => VoiceRegistered;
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
            // Game mode: the recogniser is restricted to the phrase and its alternatives (plus [unk]) for accuracy.
            speech.SetGrammar(text.Split(',', '，', '/', '|'));
            VoiceRegistered = true; Enrolling = false;
            PlayerPrefs.SetString(KeywordPref, text); PlayerPrefs.Save();
            Debug.Log($"[Voice] phrase registered \"{text}\" similarity≥{Keyword.Similarity:F2}");
        }
        /// <summary>Starts listening; the next words the player says become the candidate phrase.</summary>
        public void BeginEnrollment()
        {
            Enrolling = true; VoiceRegistered = false; pendingVoice = 0;
            speech.ClearGrammar(); // free recognition: whatever the player says becomes the candidate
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
        public void StopSensors() { running = false; speech.Stop(); pendingVoice = 0; Status = "음성 인식 중지"; }
        public void Initialize(PrototypeBootstrap owner)
        {
            app = owner;
            Keyword.Similarity = app.settings.voiceSimilarity;
            Candidate = SavedPhrase;
            speech.Heard += OnHeard;
            speech.Logged += line => Debug.Log("[Voice] " + line);
            ResetTrial();
        }
        public void ResetTrial()
        {
            pendingVoice = 0; Accepted = Delivered = 0; lastPoll = Time.realtimeSinceStartupAsDouble;
            Delivery = "시험 횟수 초기화";
        }
        public void StartSensors()
        {
            running = true;
            Debug.Log("[Voice] recogniser start");
#if UNITY_ANDROID && !UNITY_EDITOR
            // Vosk records through the app's own AudioRecord, so the app needs the microphone permission.
            if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
            {
                if (requested) return;
                requested = true; Status = "마이크 권한을 허용해주십시오";
                var callbacks = new PermissionCallbacks();
                callbacks.PermissionGranted += _ => { requested = false; if (this && running && !paused) speech.Start(); };
                callbacks.PermissionDenied += _ => { requested = false; if (this) Status = "마이크 권한 거부 · 설정에서 허용하십시오"; };
                Permission.RequestUserPermission(Permission.Microphone, callbacks); return;
            }
#endif
            speech.Start();
        }
        public void Poll()
        {
            if (!running || paused) return;
            double now = Time.realtimeSinceStartupAsDouble;
            bool tracked = app.Desktop || app.arInput.Tracking;
            // Drop phrases heard before a stall or a tracking change.
            if (now - lastPoll > .25 || tracked != wasTracked) pendingVoice = 0;
            wasTracked = tracked;
            lastPoll = now;
            speech.Update(now);
            Status = Enrolling ? $"놀래킬 말을 기다리는 중 · {speech.State}"
                : VoiceRegistered ? $"“{Keyword.Keyword}” 듣는 중 · {speech.State}"
                : "몰이에 사용할 단어가 등록되지 않았습니다.";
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
                        ? "단어를 인식했습니다. 현재 몰이 시간이 아닙니다." : "단어를 인식했습니다. 게임이 일시 정지 상태입니다.");
                }
                Debug.Log($"[Voice] accepted #{Accepted} → {Delivery}");
            }
        }
        void OnApplicationPause(bool value)
        {
            paused = value;
            if (value) speech.Stop();
            else if (app && running) { pendingVoice = 0; StartSensors(); }
        }
        void OnDisable() => speech.Stop();
    }
}
