using ArHunt.Core;
using UnityEngine;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace ArHunt
{
    /// <summary>
    /// Voice scare input: the player registers a phrase, and every time the Android speech recogniser hears it
    /// during the hunt a scare (Stomp) input is sent from the player's position.
    /// </summary>
    public sealed class PhoneVoiceInput : MonoBehaviour
    {
        HuntSession app;
        bool paused,
            running;
#if UNITY_ANDROID && !UNITY_EDITOR
        bool requested;
#endif

        /// <summary>Scare phrase registered by speaking it; matched loosely in Android speech-recogniser text.</summary>
        public KeywordSpotter Keyword { get; } = new KeywordSpotter();
        readonly AndroidKeywordListener speech = new AndroidKeywordListener();
        string KeywordPref => app ? app.PreferenceKey("ScarePhrase") : "MoleHunt.ScarePhrase";
        int pendingVoice;
        public double LastKeywordAt { get; private set; } = double.NegativeInfinity;
        public double RecognitionSeconds { get; private set; } = -1;
        public double GameResponseMilliseconds { get; private set; } = -1;
        public string VoiceFeedback { get; private set; }
        public double VoiceFeedbackUntil { get; private set; }
        int responseGeneration;

        void ShowVoiceFeedback(string message)
        {
            VoiceFeedback = message;
            VoiceFeedbackUntil = Time.realtimeSinceStartupAsDouble + 2;
        }

        void ReceiveResult(HuntInputResult result, HuntRound round, int generation)
        {
            if (!this || generation != responseGeneration || round != app.Round)
                return;
            GameResponseMilliseconds = (Time.realtimeSinceStartupAsDouble - result.Input.Timestamp) * 1000;
            ShowVoiceFeedback(
                result.Accepted ? app.ActiveHuntMonster.displayName + "가 놀랐어요."
                : result.Outcome == InputOutcome.Cancelled ? "단어를 인식했어요. 입력이 취소됐어요."
                : "단어를 인식했어요. " + result.Message
            );
            Debug.Log(
                $"[Voice] request #{result.RequestId} {result.Outcome} {GameResponseMilliseconds:F0}ms · {result.Message}"
            );
        }

        string lastLoggedText = "";

        /// <summary>Listening for the phrase the player wants to use (the next recognised utterance becomes the candidate).</summary>
        public bool Enrolling { get; private set; }

        /// <summary>A phrase has been registered in this session (required before the hunt).</summary>
        public bool VoiceRegistered { get; private set; }
        public bool VoiceReady => VoiceRegistered;
        public bool Practicing { get; private set; }
        public bool PracticeSucceeded { get; private set; }
        public string PracticeMessage { get; private set; }
        double practiceUntil;
        KeywordSpotter practiceMatcher;
        bool permissionDenied;
        string settingsProblem;
        public VoiceIssue Issue
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                if (permissionDenied && !Permission.HasUserAuthorizedPermission(Permission.Microphone))
                    return VoiceIssue.Permission;
#endif
                return speech.Issue;
            }
        }
        public string VoiceGuidance => settingsProblem ?? GuidanceFor(Issue);
        public bool CanOpenVoiceSettings =>
            Issue == VoiceIssue.Permission
            || Issue == VoiceIssue.LanguageMissing
            || Issue == VoiceIssue.ServiceUnavailable;

        public static string GuidanceFor(VoiceIssue issue)
        {
            switch (issue)
            {
                case VoiceIssue.Permission:
                    return "마이크 권한이 필요해요. 앱 설정에서 마이크를 허용해 주세요.";
                case VoiceIssue.UnsupportedDevice:
                    return "알림음 없는 음성 인식은 Android 13 이상에서 사용할 수 있어요.";
                case VoiceIssue.ServiceUnavailable:
                    return "기기 내 음성 인식 서비스를 사용할 수 없어요. 휴대폰의 음성 입력 설정을 확인해 주세요.";
                case VoiceIssue.LanguageMissing:
                    return "기기 내 한국어 음성 모델이 필요해요. 음성 인식 서비스에서 한국어를 준비해 주세요.";
                case VoiceIssue.StartFailed:
                    return "음성 인식을 시작하지 못했어요. 잠시 후 다시 시도해 주세요.";
                default:
                    return null;
            }
        }

        public void BeginPractice()
        {
            if (!VoiceReady || Enrolling || app.Opening || app.Round?.Phase == RoundPhase.Playing)
                return;
            CancelPractice();
            pendingVoice = 0;
            responseGeneration++;
            practiceMatcher = new KeywordSpotter { Similarity = app.settings.voiceSimilarity };
            practiceMatcher.SetKeyword(Keyword.Keyword);
            Practicing = true;
            PracticeSucceeded = false;
            PracticeMessage = "말해 보세요";
            practiceUntil = Time.realtimeSinceStartupAsDouble + 5;
            speech.Stop();
            StartSensors();
        }

        public void CancelPractice()
        {
            bool wasPracticing = Practicing;
            Practicing = false;
            PracticeSucceeded = false;
            PracticeMessage = null;
            pendingVoice = 0;
            if (wasPracticing)
                StopSensors();
        }

        void FinishPractice(bool matched)
        {
            Practicing = false;
            PracticeSucceeded = matched;
            PracticeMessage = matched ? "들렸어요!" : "다시 눌러 시험해 보세요";
            StopSensors();
        }

        void Update()
        {
            if (!Practicing)
                return;
            if (paused || !app || app.Opening || app.FlowHud.SettingsOpen || app.Round?.Phase == RoundPhase.Playing)
            {
                CancelPractice();
                return;
            }
            if (VoiceGuidance != null || Time.realtimeSinceStartupAsDouble >= practiceUntil)
                FinishPractice(false);
        }

        public void OpenVoiceSettings()
        {
            bool permission = Issue == VoiceIssue.Permission;
            CancelPractice();
            CancelEnrollment();
            StopSensors();
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (
                    var intent = new AndroidJavaObject(
                        "android.content.Intent",
                        permission
                            ? "android.settings.APPLICATION_DETAILS_SETTINGS"
                            : "android.settings.VOICE_INPUT_SETTINGS"
                    )
                )
                {
                    if (permission)
                        using (var uriClass = new AndroidJavaClass("android.net.Uri"))
                        using (
                            var uri = uriClass.CallStatic<AndroidJavaObject>(
                                "parse",
                                "package:" + Application.identifier
                            )
                        )
                            intent.Call<AndroidJavaObject>("setData", uri).Dispose();
                    activity.Call("startActivity", intent);
                }
            }
            catch (System.Exception e)
            {
                settingsProblem =
                    "설정을 열지 못했어요. 휴대폰 설정에서 마이크 권한이나 음성 입력 설정을 확인해 주세요.";
                Debug.LogWarning("[Voice] settings: " + e.Message);
            }
#endif
        }

        /// <summary>Phrase waiting for 결정: the last one spoken during enrollment, else the one saved from an earlier session.</summary>
        public string Candidate { get; private set; }

        /// <summary>Confirms the candidate phrase (the 결정 button).</summary>
        public void ConfirmCandidate()
        {
            if (string.IsNullOrEmpty(Candidate))
                return;
            if (Enrolling)
                StopSensors(); // Discard later revisions of the utterance the player just confirmed.
            SetKeyword(Candidate);
        }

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
            if (KeywordSpotter.Letters(text).Length == 0)
                return;
            Keyword.SetKeyword(text);
            Keyword.Similarity = app.settings.voiceSimilarity;
            VoiceRegistered = true;
            Enrolling = false;
            Candidate = text;
            PlayerPrefs.SetString(KeywordPref, text);
            PlayerPrefs.Save();
            Debug.Log($"[Voice] phrase registered \"{text}\" similarity≥{Keyword.Similarity:F2}");
        }

        /// <summary>Starts listening; the next words the player says become the candidate phrase.</summary>
        public void BeginEnrollment()
        {
            CancelPractice();
            Enrolling = true;
            VoiceRegistered = false;
            pendingVoice = 0;
            Candidate = "";
            speech.Stop();
            StartSensors();
            Debug.Log("[Voice] enrollment started");
        }

        public void CancelEnrollment()
        {
            Enrolling = false;
            Candidate = SavedPhrase;
            Debug.Log("[Voice] enrollment cancelled");
        }

        void OnHeard(string text, bool final, int session)
        {
            if (Practicing)
            {
                if (practiceMatcher.Hear(text, session) > 0)
                    FinishPractice(true);
                else if (final)
                    PracticeMessage = "등록한 말을 다시 말해 주세요";
                return; // Never touch the game's matcher, counters or input queue during practice.
            }
            if (Enrolling)
            {
                if (string.IsNullOrWhiteSpace(text))
                    return;
                var alternatives = new System.Collections.Generic.List<string>();
                foreach (var part in text.Split('|'))
                {
                    var t = part.Trim();
                    if (t.Length <= 20 && KeywordSpotter.Letters(t).Length > 0 && !alternatives.Contains(t))
                        alternatives.Add(t);
                }
                if (alternatives.Count == 0)
                    return;
                bool first = string.IsNullOrEmpty(Candidate);
                Candidate = string.Join(", ", alternatives);
                if (final)
                    Enrolling = false;
                if (first || final)
                    Debug.Log(
                        $"[Voice] {(final ? "final" : "partial")} candidate #{session} \"{Candidate}\" (waiting for 결정)"
                    );
                return;
            }
            if (!VoiceRegistered)
                return;
            int added = Keyword.Hear(text, session);
            double latency =
                speech.SpeechStartedAt > 0 ? Time.realtimeSinceStartupAsDouble - speech.SpeechStartedAt : 0;
            if (added > 0 || final && text != lastLoggedText)
                Debug.Log(
                    $"[Voice] {(final ? "final" : "partial")} #{session} \"{text}\" phrase=\"{Keyword.Keyword}\" "
                        + (
                            added > 0
                                ? $"MATCH \"{Keyword.LastMatch}\" score={Keyword.LastScore:F2} +{added} ({latency:F2}s after speech start)"
                                : "no match"
                        )
                        + $" phase={app.Round?.Phase.ToString() ?? "scan"} onDevice={speech.OnDevice}"
                );
            if (final)
                lastLoggedText = text;
            if (added > 0)
            {
                pendingVoice += added;
                LastKeywordAt = Time.realtimeSinceStartupAsDouble;
                RecognitionSeconds = speech.SpeechStartedAt > 0 ? latency : -1;
                ShowVoiceFeedback("등록한 단어를 인식했어요.");
            }
        }

        /// <summary>Editor/test hook: behaves as if the recogniser produced this text.</summary>
        public void SimulateHeard(string text, bool final = true) => OnHeard(text, final, -++simulatedSessions);

        int simulatedSessions;
        public int Accepted { get; private set; }
        public int Delivered { get; private set; }

        // Compatibility for development controls: setting this changes only Manual.
        public bool FreezeGame
        {
            get => app.Pauses.Suspended;
            set => app.Pauses.Set(PauseReason.Manual, value);
        }
        public string Status { get; private set; } = "음성 인식 시작 전";
        public string Delivery { get; private set; } = "게임 전달 전";
        public bool Running => running;

        public void SetDemand(bool needed)
        {
            if (paused || !isActiveAndEnabled)
                return;
            if (needed && !running)
                StartSensors();
            else if (!needed && running)
                StopSensors();
        }

        public void StopSensors()
        {
            running = false;
            Practicing = false;
            speech.Stop();
            pendingVoice = 0;
            Status = "음성 인식 중지";
        }

        public void Initialize(HuntSession owner)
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
            pendingVoice = 0;
            Accepted = Delivered = 0;
            Delivery = "시험 횟수 초기화";
        }

        public void StartSensors()
        {
            if (paused || !isActiveAndEnabled)
                return;
            permissionDenied = false;
            settingsProblem = null;
            running = true;
            Debug.Log("[Voice] recogniser start");
#if UNITY_ANDROID && !UNITY_EDITOR
            // The system speech recogniser records through the app, so the app needs the microphone permission.
            if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
            {
                if (requested)
                    return;
                requested = true;
                Status = "마이크 권한을 허용해 주세요";
                var callbacks = new PermissionCallbacks();
                callbacks.PermissionGranted += _ =>
                {
                    requested = false;
                    if (this && isActiveAndEnabled && running && !paused)
                        speech.Start();
                };
                callbacks.PermissionDenied += _ =>
                {
                    requested = false;
                    if (this)
                    {
                        permissionDenied = true;
                        Status = "마이크 권한이 필요해요. 설정에서 허용해 주세요.";
                    }
                };
                Permission.RequestUserPermission(Permission.Microphone, callbacks);
                return;
            }
#endif
            speech.Start();
        }

        public void Poll()
        {
            if (!running || paused || !isActiveAndEnabled)
                return;
            double now = Time.realtimeSinceStartupAsDouble;
            // Background sessions are stopped in OnApplicationPause; delivery below checks the current pose.
            // A long frame alone must not discard a valid utterance.
            speech.Update(now);
            Status =
                Enrolling ? $"놀래킬 말을 기다리는 중 · {speech.State}"
                : VoiceRegistered ? $"“{Keyword.Keyword}” 듣는 중 · {speech.State}"
                : "몰이에 사용할 단어가 등록되지 않았어요.";
            int count = pendingVoice;
            pendingVoice = 0;
            for (int i = 0; i < count; i++)
            {
                Accepted++;
                PlayerPose pose = app.Desktop ? app.desktopInput.Pose : app.arInput.Pose;
                if (app.Round != null && app.Round.Phase == RoundPhase.Playing && pose.Tracked && !app.GameplayPaused)
                {
                    var round = app.Round;
                    int generation = responseGeneration;
                    app.Inputs.SubmitTracked(
                        new HuntInput(HuntInputKind.Stomp, HuntInputSource.Voice, pose.Ground, pose, now),
                        result => ReceiveResult(result, round, generation)
                    );
                    Delivered++;
                    Delivery = "게임에 음성 놀래키기 전달";
                }
                else
                {
                    Delivery = "인식 · 시험 정지/추적 상태/게임 상태로 전달 보류";
                    ShowVoiceFeedback(
                        app.Round?.Phase != RoundPhase.Playing
                            ? "단어를 인식했어요. 현재 몰이 시간이 아니에요."
                            : "단어를 인식했어요. 게임이 일시 정지 상태예요."
                    );
                }
                Debug.Log($"[Voice] accepted #{Accepted} → {Delivery}");
            }
        }

        void OnApplicationPause(bool value)
        {
            paused = value;
            if (value)
            {
                CancelPractice();
                speech.Stop();
                pendingVoice = 0;
            }
            else if (app && running)
            {
                pendingVoice = 0;
                StartSensors();
            }
        }

        void OnDisable()
        {
            CancelPractice();
            StopSensors();
        }

        void OnDestroy() => speech.Dispose();
    }
}
