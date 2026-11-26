using System;
using UnityEngine;

namespace ArHunt
{
    /// <summary>Android on-device dictation over an app-owned PCM pipe. No volume changes or network fallback.</summary>
    public enum VoiceIssue
    {
        None,
        Permission,
        UnsupportedDevice,
        ServiceUnavailable,
        LanguageMissing,
        StartFailed,
    }

    public sealed class AndroidKeywordListener : IDisposable
    {
        public event Action<string, bool, int> Heard;
        public event Action<string> Logged;
        public bool Running { get; private set; }
        public VoiceIssue Issue { get; private set; }
        public bool OnDevice { get; private set; }
        public bool SpeechActive { get; private set; }
        public string State { get; private set; } = "음성 인식 꺼짐";
        public double SpeechStartedAt { get; private set; }
        public double LastMissAt { get; private set; } = double.NegativeInfinity;
        public string Language = "ko-KR";

        [Serializable]
        sealed class Message
        {
            public string type,
                text,
                issue;
            public int segment;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject bridge;
#endif

        public void Start()
        {
            if (Running)
                return;
            Issue = VoiceIssue.None;
            Running = true;
            State = "기기 내 한국어 인식 준비 중";
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (bridge == null)
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                        bridge = new AndroidJavaObject("com.molehunt.voice.SilentSpeechRecognizer", activity);
                bridge.Call("start", Language);
            }
            catch (Exception e)
            {
                Issue = VoiceIssue.StartFailed;
                Running = false;
                State = "음성 인식 시작 실패";
                Logged?.Invoke(e.ToString());
            }
#else
            State = "에디터에서는 음성 입력 시뮬레이션을 사용해요";
#endif
        }

        public void Stop()
        {
            Running = SpeechActive = false;
            State = "음성 인식 꺼짐";
            SpeechStartedAt = 0;
#if UNITY_ANDROID && !UNITY_EDITOR
            bridge?.Call("stop");
#endif
        }

        public void Update(double now)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (bridge == null || !Running)
                return;
            // Native events are generation-filtered before polling; segment IDs deduplicate partial/final results.
            for (int i = 0; i < 128; i++)
            {
                string json = bridge.Call<string>("poll");
                if (string.IsNullOrEmpty(json))
                    break;
                var message = JsonUtility.FromJson<Message>(json);
                switch (message.type)
                {
                    case "ready":
                        OnDevice = true;
                        State = "듣는 중";
                        break;
                    case "begin":
                        SpeechActive = true;
                        SpeechStartedAt = now;
                        State = "말소리 감지";
                        break;
                    case "end":
                        SpeechActive = false;
                        State = "인식 중";
                        break;
                    case "partial":
                        Heard?.Invoke(message.text, false, message.segment);
                        break;
                    case "final":
                        Heard?.Invoke(message.text, true, message.segment);
                        SpeechActive = false;
                        SpeechStartedAt = 0;
                        State = "듣는 중";
                        break;
                    case "miss":
                        LastMissAt = now;
                        SpeechActive = false;
                        State = "듣는 중";
                        break;
                    case "fatal":
                        Issue =
                            Enum.TryParse<VoiceIssue>(message.issue, out var issue) && issue != VoiceIssue.None
                                ? issue
                                : VoiceIssue.StartFailed;
                        Running = SpeechActive = false;
                        State = message.text;
                        Logged?.Invoke(message.text);
                        return;
                    default:
                        Logged?.Invoke(message.text);
                        break;
                }
                if (!Running)
                    return; // A practice match may stop the listener inside Heard.
            }
#endif
        }

        public void Dispose()
        {
            Stop();
#if UNITY_ANDROID && !UNITY_EDITOR
            bridge?.Dispose();
            bridge = null;
#endif
        }
    }
}
