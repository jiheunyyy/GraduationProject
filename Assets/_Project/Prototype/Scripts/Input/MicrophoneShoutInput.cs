using System;
using MoleHunt.Prototype.Core;
using UnityEngine;

namespace MoleHunt.Prototype
{
    /// <summary>
    /// Pulls 16 kHz mono samples from Unity's Microphone (a 10 s looping clip) and feeds them to a ShoutSpotter.
    /// Nothing is transcribed and nothing is stored but the registered shout's MFCC templates. Works on the phone
    /// and in the editor alike; the microphone permission is requested by PhoneVoiceInput before Start().
    /// </summary>
    public sealed class MicrophoneShoutInput
    {
        const int ClipSeconds = 10;
        AudioClip clip; int readPosition; float[] chunk = new float[ShoutFeatures.SampleRate / 2];
        public bool Running { get; private set; }
        public string State { get; private set; } = "마이크 꺼짐";
        public string Device { get; private set; }
        public event Action<string> Logged;

        public void Start()
        {
            if (Running) return;
            if (Microphone.devices.Length == 0) { State = "마이크가 없습니다"; Logged?.Invoke("no microphone device"); return; }
            Device = null;   // default device
            clip = Microphone.Start(Device, true, ClipSeconds, ShoutFeatures.SampleRate);
            if (!clip) { State = "마이크를 열 수 없습니다"; Logged?.Invoke("Microphone.Start returned null"); return; }
            readPosition = 0; Running = true; State = "듣는 중";
            Logged?.Invoke($"microphone started · {clip.frequency} Hz · device \"{Microphone.devices[0]}\"");
        }

        public void Stop()
        {
            if (!Running) return;
            Microphone.End(Device); clip = null; Running = false; State = "마이크 꺼짐";
        }

        /// <summary>Main thread, every frame: hands the samples recorded since the last call to the spotter.</summary>
        public void Pump(ShoutSpotter spotter, double now)
        {
            if (!Running || !clip) return;
            int position = Microphone.GetPosition(Device);
            if (position < 0 || position == readPosition) return;
            int total = clip.samples;
            int available = position - readPosition; if (available < 0) available += total;
            while (available > 0)
            {
                int n = Mathf.Min(available, chunk.Length, total - readPosition);
                if (n != chunk.Length) { var exact = new float[n]; clip.GetData(exact, readPosition); spotter.Feed(exact, n, now); }
                else { clip.GetData(chunk, readPosition); spotter.Feed(chunk, n, now); }
                readPosition = (readPosition + n) % total; available -= n;
            }
        }
    }
}
