using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace MoleHunt.Prototype
{
    /// <summary>
    /// Continuous offline speech recognition through Vosk (Apache 2.0). The Korean small model shipped in
    /// StreamingAssets/vosk-model-ko is unpacked once into the app's files directory; after that one
    /// SpeechService keeps the microphone open for the whole round. No system recogniser means no start/stop
    /// chime and no per-session restarts (device test 2026-10-31: the repeating "띵동"). Every partial and final
    /// text is handed to the main thread (Update); one utterance (partial… → final) is one session for
    /// <see cref="Heard"/>. During enrollment the recogniser runs free (any words); once the phrase is registered
    /// <see cref="SetGrammar"/> restricts it to the phrase plus [unk], which raises keyword accuracy. Audio never
    /// leaves the device and is never stored by the game.
    /// </summary>
    public sealed class AndroidKeywordListener : IDisposable
    {
        readonly ConcurrentQueue<Action> main = new ConcurrentQueue<Action>();
        public event Action<string, bool, int> Heard; // text, final, session
        public event Action<string> Logged;
        public bool Running { get; private set; }
        /// <summary>Vosk always decodes on the device; true once the model is loaded (kept for the HUD).</summary>
        public bool OnDevice { get; private set; }
        public bool SpeechActive { get; private set; }
        public int Session { get; private set; }
        public string State { get; private set; } = "음성 인식 꺼짐";
        public double SpeechStartedAt { get; private set; }
        /// <summary>Last time sound was heard but not understood (empty or [unk]-only result).</summary>
        public double LastMissAt { get; private set; } = double.NegativeInfinity;
        /// <summary>The model could not be opened or the microphone failed repeatedly: voice is off for this session.</summary>
        public bool GaveUp { get; private set; }
        /// <summary>
        /// The model ships as one zip in StreamingAssets (83 MB; the unpacked folder is 252 MB and Unity stores
        /// StreamingAssets uncompressed in the APK). First run: the zip is copied out of the APK and extracted into
        /// persistentDataPath/ModelFolder/ModelName; later runs find the marker file and only load the model.
        /// </summary>
        public const string ModelName = "vosk-model-small-ko-0.22", ModelZip = ModelName + ".zip", ModelFolder = "vosk-model", ModelMarker = "extracted.ok";
        public const float SampleRate = 16000f;
        /// <summary>Consecutive microphone/service failures before voice gives up for the session.</summary>
        public const int FailureLimit = 3;
        const string Unknown = "[unk]";
        double restartAt = double.PositiveInfinity;
        int failures;
        // Bumped by Stop() and by every service (re)start: callbacks tagged with an older generation are dropped.
        int generation;
        // Phrases the recogniser is restricted to (plus [unk]); null = free recognition (enrollment).
        string[] grammar;
        string lastPartial = "";
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject activity, model, recognizer, service;
        Listener listener;
        bool unpacking;
        UnityWebRequest copy;   // the zip on its way out of the APK (StreamingAssets is not a plain file on Android)
        Task<string> extract;   // extraction + model load off the main thread; result = error message or null
        string[] serviceGrammar;   // grammar the running service was built with
#endif

        public void Start()
        {
            if (Running) return;
            Running = true; failures = 0; GaveUp = false;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (model != null) StartService();
            else { State = unpacking ? "음성 모델 준비 중" : "음성 인식 준비 중"; Unpack(); }
#else
            State = "PC에서는 음성 인식이 없습니다 · 시험 화면에서 키워드 입력을 재현하십시오";
#endif
        }
        public void Stop()
        {
            if (!Running) return;
            Running = false; SpeechActive = false; restartAt = double.PositiveInfinity; State = "음성 인식 꺼짐";
            generation++;
#if UNITY_ANDROID && !UNITY_EDITOR
            StopService();
#endif
        }
        /// <summary>
        /// Restricts recognition to these phrases (plus [unk]) — the registered scare phrase and its alternatives.
        /// Applied immediately when the service is running (restart without a chime), otherwise at the next start.
        /// </summary>
        public void SetGrammar(IEnumerable<string> phrases)
        {
            var list = new List<string>();
            if (phrases != null)
                foreach (var phrase in phrases)
                {
                    var t = (phrase ?? "").Trim();
                    if (t.Length > 0 && !list.Contains(t)) list.Add(t);
                }
            grammar = list.Count > 0 ? list.ToArray() : null;
            ApplyGrammar();
        }
        /// <summary>Free recognition again (enrollment: any words the player says become the candidate).</summary>
        public void ClearGrammar() { grammar = null; ApplyGrammar(); }
        /// <summary>Phrases recognition is currently restricted to; null while free (enrollment, PC).</summary>
        public string[] Grammar => grammar;
        void ApplyGrammar()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (service == null || SameGrammar(serviceGrammar, grammar)) return;
            Log("grammar changed → restarting service");
            StartService();
#endif
        }
        static bool SameGrammar(string[] a, string[] b)
        {
            if (a == null || b == null) return a == b;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }
        /// <summary>
        /// Queues a main-thread action tagged with the generation it belongs to: the service's own generation for
        /// its callbacks (fixed when the service was started, so a late result from a stopped service is dropped),
        /// the current one for everything else.
        /// </summary>
        void Post(int g, Action action) => main.Enqueue(() => { if (g == generation) action(); });
        void Post(Action action) => Post(generation, action);
        /// <summary>Main thread: delivers recogniser callbacks and performs scheduled restarts.</summary>
        public void Update(double now)
        {
            while (main.TryDequeue(out var action)) action();
            if (Running && now >= restartAt) { restartAt = double.PositiveInfinity; Restart(); }
#if UNITY_ANDROID && !UNITY_EDITOR
            PollUnpack();
#endif
        }
        void Restart()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (model != null) StartService();
#endif
        }
        void Log(string line) => Logged?.Invoke(line);
        void Schedule(double delay) => restartAt = Time.realtimeSinceStartupAsDouble + delay;

        // Called on the main thread from recogniser callbacks. Vosk posts a partial every audio chunk (~0.2 s) even
        // when nothing changed, so only changed text is passed on.
        void OnPartial(string raw)
        {
            string text = Clean(raw);
            if (raw.Length > 0 && text.Length == 0) LastMissAt = Time.realtimeSinceStartupAsDouble; // sound, but only [unk]
            if (text == lastPartial) return;
            lastPartial = text;
            if (text.Length == 0) return;
            failures = 0;
            if (!SpeechActive) { SpeechActive = true; SpeechStartedAt = Time.realtimeSinceStartupAsDouble; State = "말소리 감지"; }
            Heard?.Invoke(text, false, Session);
        }
        void OnResult(string raw)
        {
            string text = Clean(raw);
            if (text.Length > 0) { failures = 0; Heard?.Invoke(text, true, Session); }
            else if (raw.Length > 0 || SpeechActive) LastMissAt = Time.realtimeSinceStartupAsDouble;
            SpeechActive = false; lastPartial = ""; Session++;
            if (Running) State = "듣는 중";
        }
        void OnError(string message)
        {
            SpeechActive = false; failures++;
            Log($"recogniser error: {message} ({failures}/{FailureLimit})");
#if UNITY_ANDROID && !UNITY_EDITOR
            StopService();
#endif
            if (failures >= FailureLimit)
            {
                Running = false; GaveUp = true; State = "음성 인식 불가 · 마이크 오류 반복 · 터치 전용을 권장";
                Log("gave up after repeated recogniser errors");
                return;
            }
            State = "음성 인식 오류 · 재시도";
            Schedule(1);
        }
        /// <summary>Drops [unk] tokens (grammar mode marks speech outside the phrase with them) and collapses spaces.</summary>
        static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            if (text.IndexOf(Unknown, StringComparison.Ordinal) >= 0) text = text.Replace(Unknown, " ");
            var result = new StringBuilder(text.Length); bool space = true;
            foreach (char c in text)
            {
                if (char.IsWhiteSpace(c)) { if (!space) { result.Append(' '); space = true; } }
                else { result.Append(c); space = false; }
            }
            return result.ToString().TrimEnd();
        }
        /// <summary>Value of a top-level string key in Vosk's result JSON ({"partial" : "…"} / {"text" : "…"}).</summary>
        public static string JsonString(string json, string key)
        {
            if (string.IsNullOrEmpty(json)) return "";
            int k = json.IndexOf("\"" + key + "\"", StringComparison.Ordinal);
            if (k < 0) return "";
            int q = json.IndexOf('"', k + key.Length + 2);
            if (q < 0) return "";
            var result = new StringBuilder();
            for (int i = q + 1; i < json.Length; i++)
            {
                char c = json[i];
                if (c == '"') break;
                if (c == '\\' && i + 1 < json.Length)
                {
                    char n = json[++i];
                    switch (n)
                    {
                        case 'n': result.Append('\n'); break;
                        case 't': result.Append('\t'); break;
                        case 'u':
                            if (i + 4 < json.Length) { result.Append((char)Convert.ToInt32(json.Substring(i + 1, 4), 16)); i += 4; }
                            break;
                        default: result.Append(n); break;
                    }
                }
                else result.Append(c);
            }
            return result.ToString();
        }
        /// <summary>Vosk grammar: a JSON array of the phrases plus [unk] for everything else.</summary>
        public static string GrammarJson(string[] phrases)
        {
            var json = new StringBuilder("[");
            foreach (var phrase in phrases)
                json.Append('"').Append(phrase.Replace("\\", "\\\\").Replace("\"", "\\\"")).Append("\",");
            return json.Append('"').Append(Unknown).Append("\"]").ToString();
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject Activity
        {
            get
            {
                if (activity == null)
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                        activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                return activity;
            }
        }
        string ModelRoot => Path.Combine(Application.persistentDataPath, ModelFolder);
        string ModelPath => Path.Combine(ModelRoot, ModelName);
        string ZipPath => Path.Combine(ModelRoot, ModelZip);
        /// <summary>
        /// First run: copies the zip out of the APK (UnityWebRequest, since assets are not files), extracts it and loads
        /// the model, the last two on a worker thread. Later runs find the marker and only load.
        /// </summary>
        void Unpack()
        {
            if (unpacking) return;
            unpacking = true;
            try
            {
                using (var lib = new AndroidJavaClass("org.vosk.LibVosk")) lib.CallStatic("vosk_set_log_level", -1); // warnings only
            }
            catch (Exception e) { Log("vosk log level: " + e.Message); }
            try
            {
                Directory.CreateDirectory(ModelRoot);
                if (File.Exists(Path.Combine(ModelPath, ModelMarker))) { Log("model already extracted · loading"); BeginLoad(); return; }
                string source = Path.Combine(Application.streamingAssetsPath, ModelZip);
                Log($"copying {ModelZip} out of the APK (first run; about 83 MB)");
                State = "음성 모델 준비 중 (처음 한 번, 잠시 걸립니다)";
                copy = new UnityWebRequest(source) { downloadHandler = new DownloadHandlerFile(ZipPath) };
                copy.SendWebRequest();
            }
            catch (Exception e) { unpacking = false; OnModelError(e.Message); }
        }
        void PollUnpack()
        {
            if (copy != null && copy.isDone)
            {
                var request = copy; copy = null;
                if (request.result != UnityWebRequest.Result.Success) { request.Dispose(); unpacking = false; OnModelError("zip copy failed: " + request.error); return; }
                request.Dispose();
                Log("zip copied · extracting");
                BeginLoad();
            }
            if (extract != null && extract.IsCompleted)
            {
                var task = extract; extract = null;
                string error = task.IsFaulted ? task.Exception?.GetBaseException().Message : task.Result;
                if (error != null) { unpacking = false; OnModelError(error); return; }
                var loaded = pendingModel; pendingModel = null;
                if (loaded == null) { unpacking = false; OnModelError("model object missing"); return; }
                OnModelReady(loaded);
            }
        }
        AndroidJavaObject pendingModel;
        /// <summary>Worker thread: extract if needed, then construct org.vosk.Model (seconds; the graph is 180 MB).</summary>
        void BeginLoad()
        {
            string root = ModelRoot, path = ModelPath, zip = ZipPath, marker = Path.Combine(ModelPath, ModelMarker);
            extract = Task.Run(() =>
            {
                try
                {
                    if (!File.Exists(marker))
                    {
                        if (Directory.Exists(path)) Directory.Delete(path, true);
                        System.IO.Compression.ZipFile.ExtractToDirectory(zip, root);
                        if (!Directory.Exists(path)) return $"zip did not contain {ModelName}/";
                        File.WriteAllText(marker, ModelZip);
                        try { File.Delete(zip); } catch (Exception) { }
                    }
                    AndroidJNI.AttachCurrentThread();
                    try { pendingModel = new AndroidJavaObject("org.vosk.Model", path); }
                    finally { AndroidJNI.DetachCurrentThread(); }
                    return null;
                }
                catch (Exception e) { return e.Message; }
            });
        }
        // Main thread. The model outlives Stop()/Start() (pause/resume): loading it again would cost seconds.
        void OnModelReady(AndroidJavaObject loaded)
        {
            unpacking = false;
            if (model != null) { try { loaded.Call("close"); } catch (Exception) { } loaded.Dispose(); return; }
            model = loaded; OnDevice = true;
            Log("model ready");
            if (Running) StartService(); else State = "음성 인식 꺼짐";
        }
        void OnModelError(string message)
        {
            unpacking = false; Running = false; GaveUp = true;
            State = "음성 모델을 열 수 없습니다 · 터치 전용을 권장";
            Log("model unpack/load failed: " + message);
        }
        /// <summary>Main thread: (re)creates the recogniser with the current grammar and opens the microphone.</summary>
        void StartService()
        {
            StopService();
            if (!Running || model == null) return;
            int g = ++generation;
            string json = null;
            try
            {
                string[] usable = grammar == null ? null : InVocabulary(grammar);
                json = usable == null ? null : GrammarJson(usable);
                recognizer = json == null
                    ? new AndroidJavaObject("org.vosk.Recognizer", model, SampleRate)
                    : new AndroidJavaObject("org.vosk.Recognizer", model, SampleRate, json);
                service = new AndroidJavaObject("org.vosk.android.SpeechService", recognizer, SampleRate);
                listener = new Listener(this, g);
                if (!service.Call<bool>("startListening", listener)) throw new Exception("startListening returned false (already listening?)");
                serviceGrammar = grammar; failures = 0; Session++; lastPartial = ""; SpeechActive = false;
                State = "듣는 중";
                Log(json == null ? "service started · free recognition" : "service started · grammar " + json);
            }
            catch (Exception e)
            {
                StopService();
                failures++;
                if (failures >= FailureLimit)
                {
                    Running = false; GaveUp = true; State = "음성 인식 불가 · 마이크를 열 수 없음 · 터치 전용을 권장";
                    Log($"service start failed {failures} times: {e.Message}");
                    return;
                }
                State = "음성 인식 오류 · 재시도";
                Log($"service start failed: {e.Message} ({failures}/{FailureLimit})");
                Schedule(1);
            }
        }
        /// <summary>
        /// Phrases whose every word the model knows. Vosk silently drops grammar words outside its vocabulary, so a
        /// phrase of unknown words would leave only [unk] and the player could never be heard; then (or when the
        /// lookup itself fails) recognition stays free and the loose matcher does the work.
        /// </summary>
        string[] InVocabulary(string[] phrases)
        {
            var usable = new List<string>();
            try
            {
                using (var lib = new AndroidJavaClass("org.vosk.LibVosk"))
                using (var pointer = model.Call<AndroidJavaObject>("getPointer"))
                    foreach (var phrase in phrases)
                    {
                        bool known = true;
                        foreach (var word in phrase.Split(' '))
                            if (lib.CallStatic<int>("vosk_model_find_word", pointer, word) < 0) { known = false; break; }
                        if (known) usable.Add(phrase); else Log($"phrase \"{phrase}\" has words outside the model vocabulary → not in grammar");
                    }
            }
            catch (Exception e) { Log("vocabulary lookup failed, free recognition: " + e.Message); return null; }
            if (usable.Count == 0) { Log("no registered phrase is in the model vocabulary → free recognition"); return null; }
            return usable.ToArray();
        }
        void StopService()
        {
            if (service != null)
            {
                try { service.Call("stop"); service.Call("shutdown"); } catch (Exception) { }
                service.Dispose(); service = null;
            }
            if (recognizer != null)
            {
                try { recognizer.Call("close"); } catch (Exception) { }
                recognizer.Dispose(); recognizer = null;
            }
            listener = null; serviceGrammar = null;
        }
        static string Text(object arg) => arg as string ?? (arg as AndroidJavaObject)?.Call<string>("toString") ?? "";
        static string Describe(object arg)
        {
            if (arg is AndroidJavaObject o)
            {
                try { return o.Call<string>("getMessage") ?? o.Call<string>("toString"); }
                catch (Exception) { }
            }
            return Text(arg);
        }
        /// <summary>org.vosk.android.RecognitionListener: called on the Android UI thread.</summary>
        sealed class Listener : AndroidJavaProxy
        {
            readonly AndroidKeywordListener owner; readonly int generation;   // the generation this service was started in
            public Listener(AndroidKeywordListener owner, int generation) : base("org.vosk.android.RecognitionListener") { this.owner = owner; this.generation = generation; }
            void Post(Action action) => owner.Post(generation, action);
            public override AndroidJavaObject Invoke(string methodName, object[] args)
            {
                switch (methodName)
                {
                    case "onPartialResult": { string t = JsonString(Text(args[0]), "partial"); Post(() => owner.OnPartial(t)); return null; }
                    case "onResult": case "onFinalResult": { string t = JsonString(Text(args[0]), "text"); Post(() => owner.OnResult(t)); return null; }
                    case "onError": { string m = Describe(args[0]); Post(() => owner.OnError(m)); return null; }
                    case "onTimeout": return null;
                    default: return base.Invoke(methodName, args);
                }
            }
        }
#endif
        public void Dispose()
        {
            Stop();
#if UNITY_ANDROID && !UNITY_EDITOR
            if (model != null) { try { model.Call("close"); } catch (Exception) { } model.Dispose(); model = null; }
            OnDevice = false;
#endif
        }
    }
}
