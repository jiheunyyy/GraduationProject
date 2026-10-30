using System;
using System.Collections.Generic;
using MoleHunt.Prototype.Core;
using UnityEngine;

namespace MoleHunt.Prototype.Editor
{
    /// <summary>
    /// Shout templates: MFCC + DTW matching rules on synthetic shouts (Run) and the enrollment → 결정 → in-game scare
    /// flow with simulated utterances (Live, Play mode).
    /// </summary>
    public static class VoiceVerification
    {
        static List<string> checks;
        static void Check(bool value, string name) { if (!value) throw new Exception("FAILED: " + name); checks.Add(name); }

        /// <summary>A synthetic "shout": a harmonic tone whose pitch glides from <paramref name="from"/> to <paramref name="to"/> Hz.</summary>
        public static float[] Shout(float from, float to, float seconds, float amplitude = .5f, int seed = 1)
        {
            int n = (int)(seconds * ShoutFeatures.SampleRate); var s = new float[n]; var random = new System.Random(seed);
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n; float hz = Mathf.Lerp(from, to, t);
                phase += 2 * Math.PI * hz / ShoutFeatures.SampleRate;
                float env = Mathf.Sin(Mathf.PI * t);   // fade in and out
                float v = (float)(Math.Sin(phase) + .5 * Math.Sin(2 * phase) + .25 * Math.Sin(3 * phase));
                s[i] = amplitude * env * (v / 1.75f) + (float)(random.NextDouble() - .5) * .002f;
            }
            return s;
        }
        static float[] Silence(float seconds, float noise = .001f, int seed = 2)
        {
            int n = (int)(seconds * ShoutFeatures.SampleRate); var s = new float[n]; var random = new System.Random(seed);
            for (int i = 0; i < n; i++) s[i] = (float)(random.NextDouble() - .5) * 2 * noise;
            return s;
        }
        static float[] Concat(params float[][] parts)
        {
            int n = 0; foreach (var p in parts) n += p.Length;
            var s = new float[n]; int at = 0; foreach (var p in parts) { Array.Copy(p, 0, s, at, p.Length); at += p.Length; }
            return s;
        }

        public static object Run()
        {
            checks = new List<string>();
            float[] rising = Shout(220, 440, .35f), risingAgain = Shout(230, 430, .40f, .35f, 7), risingShort = Shout(220, 440, .28f, .7f, 9);
            float[] falling = Shout(500, 200, .35f), flat = Shout(330, 330, .35f);
            var fr = ShoutFeatures.Extract(rising);
            Check(fr.Length == (rising.Length - ShoutFeatures.FrameLength) / ShoutFeatures.Hop + 1 && fr[0].Length == ShoutFeatures.Coefficients, "MFCC: one 13-vector per 10 ms frame");
            float same = ShoutMatcher.Distance(fr, ShoutFeatures.Extract(risingAgain)), other = ShoutMatcher.Distance(fr, ShoutFeatures.Extract(falling));
            Check(ShoutMatcher.Distance(fr, fr) < .001f, "DTW: identical sequences are at distance 0");
            Check(same < other, $"DTW: the same shout again (slower, quieter) is nearer than a different one ({same:F2} < {other:F2})");

            var spotter = new ShoutSpotter();
            spotter.BeginEnrollment();
            spotter.Hear(rising, 1); spotter.Hear(risingAgain, 2); spotter.Hear(risingShort, 3);
            Check(spotter.EnrolledCount == 3, "enrollment keeps each repetition");
            Check(spotter.ConfirmEnrollment("test") && spotter.Registered && spotter.Shout.Count == 3, "결정 turns the repetitions into templates");
            Check(spotter.Shout.threshold >= ShoutMatcher.MinimumThreshold && spotter.Shout.threshold <= ShoutMatcher.MaximumThreshold, $"threshold is self-calibrated within bounds ({spotter.Shout.threshold:F2})");
            int matches = 0; spotter.Heard += (score, matched) => { if (matched) matches++; };
            spotter.Hear(Shout(225, 445, .33f, .6f, 11), 4);
            Check(matches == 1, $"the registered shout is recognised (score {spotter.LastScore:F2} ≤ {spotter.Shout.threshold:F2})");
            spotter.Hear(falling, 5);
            Check(matches == 1, $"a falling shout is rejected (score {spotter.LastScore:F2})");
            spotter.Hear(flat, 6);
            Check(matches == 1, $"a flat tone is rejected (score {spotter.LastScore:F2})");
            spotter.Hear(Shout(220, 440, 1.2f), 7);
            Check(matches == 1, "a much longer sound is not compared (length rule)");

            // Round trip through JSON, as saved on the phone.
            var json = JsonUtility.ToJson(spotter.Shout); var loaded = JsonUtility.FromJson<ShoutTemplate>(json);
            var again = new ShoutSpotter(); again.Load(loaded); int loadedMatches = 0; again.Heard += (s, m) => { if (m) loadedMatches++; };
            again.Hear(Shout(225, 445, .33f, .6f, 11), 8);
            Check(loaded.Count == 3 && Mathf.Abs(loaded.threshold - spotter.Shout.threshold) < .0001f && loadedMatches == 1, "templates survive the JSON round trip");

            // End-pointing on a stream: two shouts with pauses, fed in microphone-sized chunks.
            var detector = new UtteranceDetector(); int utterances = 0; var lengths = new List<int>();
            detector.Utterance += u => { utterances++; lengths.Add(u.Length); };
            var stream = Concat(Silence(.6f), rising, Silence(.5f), falling, Silence(.6f));
            for (int at = 0; at < stream.Length; at += 800) { int n = Math.Min(800, stream.Length - at); var chunk = new float[n]; Array.Copy(stream, at, chunk, 0, n); detector.Feed(chunk, n); }
            Check(utterances == 2, $"two shouts separated by silence are two utterances ({utterances})");
            Check(lengths[0] >= rising.Length * .7f && lengths[0] <= rising.Length * 1.6f, $"an utterance covers the shout ({lengths[0] / 16} ms for a {rising.Length / 16} ms shout)");
            var quiet = new UtteranceDetector(); int none = 0; quiet.Utterance += _ => none++;
            var hiss = Silence(2, .004f); quiet.Feed(hiss, hiss.Length);
            Check(none == 0, "steady noise is not an utterance");
            var continuous = new UtteranceDetector(); int continuousCount = 0;
            continuous.Utterance += _ => continuousCount++;
            var tone = new float[5 * ShoutFeatures.SampleRate];
            for (int i = 0; i < tone.Length; i++) tone[i] = .1f * Mathf.Sin(2 * Mathf.PI * 200 * i / ShoutFeatures.SampleRate);
            continuous.Feed(tone, tone.Length);
            Check(continuousCount == 1, "One continuous five-second sound is not three enrollment samples");
            var pause = Silence(.3f); continuous.Feed(pause, pause.Length);
            continuous.Feed(tone, tone.Length);
            Check(continuousCount == 2, "A real pause rearms the detector after a capped utterance");
            var interrupted = new UtteranceDetector(); int interruptedCount = 0;
            interrupted.Utterance += _ => interruptedCount++;
            interrupted.Feed(rising, rising.Length); interrupted.Reset();
            interrupted.Feed(pause, pause.Length);
            Check(interruptedCount == 0, "Reset discards an unfinished utterance across recording sessions");
            Check(new ShoutSpotter().Registered == false && !new ShoutSpotter().ConfirmEnrollment(), "nothing to register without a sample");
            return new { passed = checks.Count, checks = checks.ToArray() };
        }

        public static object Live()
        {
            checks = new List<string>();
            var app = UnityEngine.Object.FindAnyObjectByType<PrototypeBootstrap>();
            if (!Application.isPlaying || !app) throw new Exception("Enter Play first");
            if (app.Opening) app.BeginScanning();
            var sensors = app.Sensors;
            sensors.StartSensors(); sensors.BeginEnrollment();
            Check(sensors.Enrolling && !sensors.VoiceReady, "enrollment waits for the player's shout before the hunt");
            sensors.SimulateShout(Shout(220, 440, .35f)); sensors.SimulateShout(Shout(230, 430, .4f, .35f, 7)); sensors.Poll();
            Check(sensors.Enrolling && sensors.Candidate == "외침 2/3" && sensors.Accepted == 0, "two shouts are collected, none is a scare");
            sensors.SimulateShout(Shout(220, 440, .28f, .7f, 9)); sensors.Poll();
            Check(!sensors.Enrolling && !sensors.VoiceReady, "the third shout completes the collection and waits for 결정");
            sensors.ConfirmCandidate();
            Check(sensors.VoiceReady && sensors.Candidate == "외침 3회 등록", "결정 registers the shout");
            app.Restart(); app.StartRound(); app.Round.Tick(app.settings.confirmationSeconds + .01f);
            sensors.FreezeGame = false;
            int before = app.Round.Stomps;
            sensors.SimulateShout(Shout(500, 200, .35f)); sensors.Poll(); app.Round.Tick(0);
            Check(app.Round.Stomps == before, "a different shout does not scare");
            sensors.SimulateShout(Shout(225, 445, .33f, .6f, 11)); sensors.Poll(); app.Round.Tick(0);
            Check(app.Round.Stomps == before + 1 && app.Round.LastInput.Source == PrototypeInputSource.Voice, "the registered shout during play reaches the round once");
            sensors.Poll(); app.Round.Tick(0);
            Check(app.Round.Stomps == before + 1, "a delivered shout is not replayed");
            app.Restart(); sensors.FreezeGame = true;
            return new { passed = checks.Count, checks = checks.ToArray() };
        }
    }
}
