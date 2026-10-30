using System;
using System.Collections.Concurrent;
using UnityEngine;

namespace MoleHunt.Prototype
{
    /// <summary>
    /// Continuous Android SpeechRecognizer session (on-device when available). Every partial and final
    /// text is handed to the main thread; the recogniser is restarted whenever a session ends.
    /// Audio is handled by the system recogniser and never stored by the game.
    /// </summary>
    public sealed class AndroidKeywordListener : IDisposable
    {
        readonly ConcurrentQueue<Action> main = new ConcurrentQueue<Action>();
        public event Action<string, bool, int> Heard; // text, final, session
        public event Action<string> Logged;
        public bool Running { get; private set; }
        public bool OnDevice { get; private set; }
        public bool SpeechActive { get; private set; }
        public int Session { get; private set; }
        public string State { get; private set; } = "음성 인식 꺼짐";
        public double SpeechStartedAt { get; private set; }
        /// <summary>Last time sound was heard but not understood (no match).</summary>
        public double LastMissAt { get; private set; } = double.NegativeInfinity;
        double restartAt = double.PositiveInfinity;
        int failuresWithoutResult;
        // Every Stop() opens a new generation: callbacks queued by the recogniser being destroyed carry the old one and are dropped.
        int generation;
        // Network (system) recogniser only: consecutive network/server/busy errors back off exponentially and give up.
        int networkFailures;
        public const int NetworkFailureLimit = 5;
        public bool GaveUp { get; private set; }
        // Read only by the Android recogniser code, so the editor build reports it as unused.
#pragma warning disable CS0414
        bool onDeviceRejected;
#pragma warning restore CS0414
        bool created;
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject activity, recognizer, intent;
        Listener listener;
#endif
        public string Language = "ko-KR";
        /// <summary>
        /// Android's recogniser plays its own start/stop chime on every session, and this listener restarts a session
        /// after each result or silence, so the chime repeats through the whole round (device test 2026-10-31: the
        /// "띵동" the player could not place). There is no API flag for it; the usual workaround is to mute the
        /// system/notification/music streams for the moment the session starts. Settings card: "음성 인식 알림음".
        /// </summary>
        public static bool MuteStartChime = true;
        const int StreamSystem = 1, StreamMusic = 3, StreamNotification = 5, AdjustMute = -100, AdjustUnmute = 100;
        static readonly int[] ChimeStreams = { StreamSystem, StreamNotification, StreamMusic };
        const double ChimeMuteSeconds = .7;
        double unmuteAt = double.PositiveInfinity; bool streamsMuted;
#if UNITY_ANDROID && !UNITY_EDITOR
        // UI thread only (the activity handle lives there).
        void SetStreamsMuted(bool muted)
        {
            if (streamsMuted == muted || activity == null) return;
            streamsMuted = muted;
            try
            {
                using (var manager = activity.Call<AndroidJavaObject>("getSystemService", "audio"))
                    foreach (int stream in ChimeStreams) manager.Call("adjustStreamVolume", stream, muted ? AdjustMute : AdjustUnmute, 0);
            }
            catch (Exception e) { Post(() => Log("stream mute failed: " + e.Message)); }
        }
#endif

        public void Start()
        {
            if (Running) return;
            Running = true; failuresWithoutResult = 0; networkFailures = 0; GaveUp = false;
#if UNITY_ANDROID && !UNITY_EDITOR
            State = "음성 인식 준비 중";
            UiThread(() => { Create(); Listen(); });
#else
            State = "PC에서는 음성 인식이 없습니다 · 시험 화면에서 키워드 입력을 재현하십시오";
#endif
        }
        public void Stop()
        {
            if (!Running && !created) return;
            Running = false; SpeechActive = false; restartAt = double.PositiveInfinity; State = "음성 인식 꺼짐";
            unmuteAt = double.PositiveInfinity;
            generation++;
            while (main.TryDequeue(out _)) { }
#if UNITY_ANDROID && !UNITY_EDITOR
            UiThread(Destroy);
#endif
        }
        /// <summary>
        /// Queues a main-thread action tagged with the generation it belongs to: the recogniser's own generation for
        /// its callbacks (fixed when the recogniser was created, so a late result from a destroyed recogniser is
        /// dropped even if it arrives after Stop() moved on), the current one for everything else.
        /// </summary>
        void Post(int g, Action action) => main.Enqueue(() => { if (g == generation) action(); });
        void Post(Action action) => Post(generation, action);
        /// <summary>Main thread: delivers recogniser callbacks and performs scheduled restarts.</summary>
        public void Update(double now)
        {
            while (main.TryDequeue(out var action)) action();
            if (Running && now >= restartAt) { restartAt = double.PositiveInfinity; Restart(); }
#if UNITY_ANDROID && !UNITY_EDITOR
            if (now >= unmuteAt) { unmuteAt = double.PositiveInfinity; UiThread(() => SetStreamsMuted(false)); }
#endif
        }
        void Restart()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            UiThread(() => { if (!created) Create(); Listen(); });
#endif
        }
        void Log(string line) => Logged?.Invoke(line);
        void Schedule(double delay) => restartAt = Time.realtimeSinceStartupAsDouble + delay;

        // Called on the main thread from recogniser callbacks.
        void OnText(string text, bool final)
        {
            if (!string.IsNullOrEmpty(text)) { failuresWithoutResult = 0; networkFailures = 0; Heard?.Invoke(text, final, Session); }
            if (final) { SpeechActive = false; Schedule(.05); }
        }
        void OnError(int code)
        {
            SpeechActive = false;
            string name = ErrorName(code);
            bool quiet = code == 6 || code == 7; // no speech / no match: normal while listening continuously
            if (code == 7) LastMissAt = Time.realtimeSinceStartupAsDouble;
            if (!quiet) { failuresWithoutResult++; Log($"recogniser error {code} {name} (onDevice={OnDevice})"); }
            if (code == 9) { Running = false; State = "마이크 권한이 필요합니다"; return; }
            // On-device Korean may be missing (language pack): fall back to the system recogniser.
            if (OnDevice && (code == 12 || code == 13 || code == 5 && failuresWithoutResult >= 3))
            {
                onDeviceRejected = true; Log("on-device recogniser unavailable for " + Language + " → system recogniser");
#if UNITY_ANDROID && !UNITY_EDITOR
                UiThread(Destroy);
#endif
            }
            // The system (network) recogniser: every session is a request. Network, server, busy and disconnect
            // errors wait 2, 4, 8, 16 s and the fifth in a row (NetworkFailureLimit) stops it (traffic and battery).
            bool network = !OnDevice && (code == 1 || code == 2 || code == 4 || code == 10 || code == 11);
            if (network)
            {
                networkFailures++;
                if (networkFailures >= NetworkFailureLimit)
                {
                    Running = false; GaveUp = true; State = "음성 인식 불가 · 네트워크 인식 반복 실패 · 터치 전용을 권장";
                    Log($"network recogniser gave up after {networkFailures} errors ({name})");
                    return;
                }
                State = $"음성 인식 재시작 대기 ({name} {networkFailures}/{NetworkFailureLimit})";
                Schedule(Math.Min(30, 2 * Math.Pow(2, networkFailures - 1)));
                return;
            }
            State = quiet ? "듣는 중" : $"음성 인식 재시작 중 ({name})";
            Schedule(code == 8 ? .4 : quiet ? .05 : Math.Min(3, .3 * failuresWithoutResult));
        }
        static string ErrorName(int code)
        {
            switch (code)
            {
                case 1: return "네트워크 시간 초과"; case 2: return "네트워크"; case 3: return "오디오";
                case 4: return "서버"; case 5: return "클라이언트"; case 6: return "말소리 없음";
                case 7: return "일치 없음"; case 8: return "인식기 사용 중"; case 9: return "권한 없음";
                case 10: return "요청 과다"; case 11: return "서버 끊김"; case 12: return "언어 미지원";
                case 13: return "언어 팩 없음"; default: return "오류";
            }
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        void UiThread(Action action)
        {
            if (activity == null)
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            // Destroy (posted by Stop) must run whatever the generation; a Create/Listen scheduled before a Stop must not.
            int g = generation; bool always = action == (Action)Destroy;
            activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
            {
                if (!always && g != generation) return;
                try { action(); }
                catch (Exception e) { Post(g, () => { Log("recogniser call failed: " + e.Message); State = "음성 인식 오류 · 재시도"; Schedule(1); }); }
            }));
        }
        // UI thread only.
        void Create()
        {
            if (!Running) return;
            using (var speech = new AndroidJavaClass("android.speech.SpeechRecognizer"))
            using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
            {
                if (!speech.CallStatic<bool>("isRecognitionAvailable", activity))
                { Post(() => { State = "이 기기에 음성 인식 서비스가 없습니다"; Log("no recognition service"); }); return; }
                bool onDevice = !onDeviceRejected && version.GetStatic<int>("SDK_INT") >= 31
                    && speech.CallStatic<bool>("isOnDeviceRecognitionAvailable", activity);
                recognizer = speech.CallStatic<AndroidJavaObject>(onDevice ? "createOnDeviceSpeechRecognizer" : "createSpeechRecognizer", activity);
                listener = new Listener(this, generation);
                recognizer.Call("setRecognitionListener", listener);
                OnDevice = onDevice; created = true;
            }
            intent = new AndroidJavaObject("android.content.Intent", "android.speech.action.RECOGNIZE_SPEECH");
            intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.LANGUAGE_MODEL", "free_form");
            intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.LANGUAGE", Language);
            intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.PARTIAL_RESULTS", true);
            intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.PREFER_OFFLINE", true);
            intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.MAX_RESULTS", 3);
            // Longer silence windows: fewer session restarts (each one chimes and costs a recogniser warm-up); the
            // keyword is matched on partial results, so a late final result changes nothing.
            intent.Call<AndroidJavaObject>("putExtra", "android.speech.extras.SPEECH_INPUT_COMPLETE_SILENCE_LENGTH_MILLIS", 4000L);
            intent.Call<AndroidJavaObject>("putExtra", "android.speech.extras.SPEECH_INPUT_POSSIBLY_COMPLETE_SILENCE_LENGTH_MILLIS", 4000L);
            intent.Call<AndroidJavaObject>("putExtra", "android.speech.extras.SPEECH_INPUT_MINIMUM_LENGTH_MILLIS", 10000L);
            bool device = OnDevice;
            Post(() => Log($"recogniser created onDevice={device} language={Language}"));
        }
        void Listen()
        {
            if (!Running || recognizer == null) return;
            if (MuteStartChime) { SetStreamsMuted(true); unmuteAt = Time.realtimeSinceStartupAsDouble + ChimeMuteSeconds; }
            recognizer.Call("startListening", intent);
            Post(() => { Session++; State = "듣는 중"; });
        }
        void Destroy()
        {
            if (recognizer != null) { try { recognizer.Call("cancel"); recognizer.Call("destroy"); } catch (Exception) { } recognizer.Dispose(); }
            recognizer = null; created = false;
            SetStreamsMuted(false);
        }
        static string Texts(AndroidJavaObject bundle)
        {
            if (bundle == null) return "";
            using (var list = bundle.Call<AndroidJavaObject>("getStringArrayList", "results_recognition"))
            {
                if (list == null) return "";
                var text = new System.Text.StringBuilder();
                int count = list.Call<int>("size");
                // Alternatives are joined so a keyword in the second hypothesis still counts.
                for (int i = 0; i < count; i++)
                    using (var item = list.Call<AndroidJavaObject>("get", i))
                        if (item != null) { if (text.Length > 0) text.Append(" | "); text.Append(item.Call<string>("toString")); }
                return text.ToString();
            }
        }
        sealed class Listener : AndroidJavaProxy
        {
            readonly AndroidKeywordListener owner; readonly int generation;   // the generation this recogniser was created in
            public Listener(AndroidKeywordListener owner, int generation) : base("android.speech.RecognitionListener") { this.owner = owner; this.generation = generation; }
            void Post(Action action) => owner.Post(generation, action);
            public override AndroidJavaObject Invoke(string methodName, object[] args)
            {
                switch (methodName)
                {
                    case "onReadyForSpeech": Post(() => owner.State = "듣는 중"); return null;
                    case "onBeginningOfSpeech": Post(() => { owner.SpeechActive = true; owner.SpeechStartedAt = Time.realtimeSinceStartupAsDouble; owner.State = "말소리 감지"; }); return null;
                    case "onEndOfSpeech": Post(() => owner.State = "인식 중"); return null;
                    case "onPartialResults": { string t = Texts(args[0] as AndroidJavaObject); Post(() => owner.OnText(t, false)); return null; }
                    case "onResults": { string t = Texts(args[0] as AndroidJavaObject); Post(() => owner.OnText(t, true)); return null; }
                    case "onError": { int code = Convert.ToInt32(args[0]); Post(() => owner.OnError(code)); return null; }
                    case "onRmsChanged": case "onBufferReceived": case "onEvent":
                    case "onSegmentResults": case "onEndOfSegmentedSession": case "onLanguageDetection": return null;
                    default: return base.Invoke(methodName, args);
                }
            }
        }
#endif
        public void Dispose() => Stop();
    }
}
