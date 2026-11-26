using System;
using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt.Editor
{
    /// <summary>Scare phrase: loose matching rules (Run) and spoken enrollment → 결정 → in-game scare (Live, Play mode).</summary>
    public static class VoiceVerification
    {
        static List<string> checks;

        static void Check(bool value, string name)
        {
            if (!value)
                throw new Exception("FAILED: " + name);
            checks.Add(name);
        }

        public static object Run()
        {
            checks = new List<string>();
            // Registered phrase in speech-recogniser text, compared loosely letter by letter (자모); one session = one id.
            var spotter = new KeywordSpotter();
            spotter.SetKeyword("워이");
            Check(
                spotter.Hear("워이", 1) == 1 && spotter.Hear("워이 | 와이", 1) == 0,
                "phrase fires once per recogniser session despite repeated partial/final text"
            );
            Check(
                spotter.Hear("워이 워이", 1) == 1 && spotter.Events == 2,
                "saying it again in the same session fires again"
            );
            Check(
                spotter.Hear("와이", 2) == 1 && spotter.Hear("어이!", 3) == 1 && spotter.Hear("워 이", 4) == 1,
                "similar sounding phrases are accepted (broad)"
            );
            Check(
                spotter.Hear("오늘 날씨 좋다", 5) == 0 && spotter.Hear("밥 먹자", 6) == 0,
                "unrelated speech is rejected"
            );
            var longer = new KeywordSpotter();
            longer.SetKeyword("거기 서");
            Check(
                longer.Hear("거기서", 1) == 1
                    && longer.Hear("거기 써", 2) == 1
                    && longer.Hear("저기 서", 3) == 1
                    && longer.Hear("고양이", 4) == 0,
                "longer phrase tolerates misheard letters"
            );
            var mole = new KeywordSpotter();
            mole.SetKeyword("두더지");
            Check(
                mole.Hear("두더쥐", 1) == 1 && mole.Hear("야 두더지 거기", 2) == 1 && mole.Hear("오늘 날씨", 3) == 0,
                "phrase inside a sentence counts"
            );
            var many = new KeywordSpotter();
            many.SetKeyword("잡았다, 멈춰");
            Check(many.Hear("멈춰", 1) == 1 && many.Hear("잡았다", 2) == 1, "recogniser alternatives are all kept");
            var shortWord = new KeywordSpotter();
            shortWord.SetKeyword("야");
            Check(
                shortWord.Hear("야", 1) == 1 && shortWord.Hear("아", 2) == 0,
                "one-syllable phrases need the same syllable"
            );
            var segments = new KeywordSpotter();
            segments.SetKeyword("야");
            Check(
                segments.Hear("야", 100) == 1 && segments.Hear("야 | 야!", 100) == 0,
                "partial and final within an audio segment trigger only once"
            );
            Check(
                segments.Hear("야", 101) == 1 && segments.Hear("야", 102) == 1,
                "repeated words in subsequent segments each trigger without restarting the recognizer"
            );
            var english = new KeywordSpotter();
            english.SetKeyword("Boo");
            Check(english.Hear("boo!", 1) == 1, "case-insensitive");
            var none = new KeywordSpotter();
            none.SetKeyword("  ,  ");
            Check(!none.HasKeyword && none.Hear("아무 말", 1) == 0, "empty phrase never fires");
            return new { passed = checks.Count, checks = checks.ToArray() };
        }

        public static object Live()
        {
            checks = new List<string>();
            var app = UnityEngine.Object.FindAnyObjectByType<HuntSession>();
            if (!Application.isPlaying || !app)
                throw new Exception("Enter Play first");
            if (app.Opening)
                app.BeginScanning();
            var sensors = app.Sensors;
            sensors.StartSensors();
            sensors.BeginEnrollment();
            Check(sensors.Enrolling && !sensors.VoiceReady, "enrollment waits for the player's phrase before the hunt");
            sensors.SimulateHeard("거기", false);
            Check(
                sensors.Enrolling && sensors.Candidate == "거기" && !sensors.VoiceReady,
                "First partial can be confirmed immediately and can still grow into a longer phrase"
            );
            sensors.SimulateHeard("거기 서 | 거기서");
            sensors.Poll();
            Check(
                !sensors.Enrolling
                    && !sensors.VoiceReady
                    && sensors.Candidate == "거기 서, 거기서"
                    && sensors.Accepted == 0,
                "spoken phrase (with alternatives) becomes the candidate, is not a scare, and waits for 결정"
            );
            sensors.ConfirmCandidate();
            Check(
                sensors.VoiceReady && sensors.Keyword.Keyword == "거기 서, 거기서",
                "결정 registers the candidate phrase"
            );
            sensors.BeginEnrollment();
            sensors.SimulateHeard("거기 서", false);
            sensors.ConfirmCandidate();
            Check(
                sensors.VoiceReady && sensors.Keyword.Keyword == "거기 서" && !sensors.Running && sensors.Accepted == 0,
                "Confirming a partial stops its listener and never sends it into the hunt"
            );
            int acceptedBefore = sensors.Accepted,
                deliveredBefore = sensors.Delivered,
                matchesBefore = sensors.Keyword.Events;
            sensors.BeginPractice();
            Check(sensors.Practicing && app.FlowHud.VoiceTesting, "practice opens microphone demand");
            sensors.SimulateHeard("오늘 날씨 좋다");
            Check(sensors.Practicing && !sensors.PracticeSucceeded, "unrelated speech leaves practice open");
            sensors.SimulateHeard("거기 서", false);
            sensors.Poll();
            Check(
                !sensors.Practicing && sensors.PracticeSucceeded && !sensors.Running,
                "practice match stops microphone and shows success"
            );
            Check(
                sensors.Accepted == acceptedBefore
                    && sensors.Delivered == deliveredBefore
                    && sensors.Keyword.Events == matchesBefore,
                "practice never touches gameplay counters or matcher"
            );
            sensors.BeginPractice();
            typeof(PhoneVoiceInput)
                .GetField(
                    "practiceUntil",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance
                )
                .SetValue(sensors, -1d);
            sensors.SendMessage("Update");
            Check(
                !sensors.Practicing && !sensors.PracticeSucceeded && !sensors.Running,
                "practice timeout stops microphone"
            );
            sensors.BeginPractice();
            app.FlowHud.OpenSettings();
            Check(!sensors.Practicing && sensors.PracticeMessage == null, "opening settings cancels practice");
            app.FlowHud.CloseSettings();
            sensors.BeginPractice();
            sensors.SendMessage("OnApplicationPause", true);
            sensors.SendMessage("OnApplicationPause", false);
            Check(!sensors.Practicing && !sensors.Running, "resume does not restart cancelled practice");
            sensors.StartSensors();
            app.Restart();
            app.StartRound();
            app.Round.Tick(app.settings.confirmationSeconds + .01f);
            sensors.FreezeGame = false;
            int before = app.Round.Stomps;
            sensors.SimulateHeard("오늘 날씨 좋다");
            sensors.Poll();
            app.Round.Tick(0);
            Check(app.Round.Stomps == before, "other speech does not scare");
            sensors.SimulateHeard("야 저기 서!");
            sensors.Poll();
            app.Round.Tick(0);
            Check(
                app.Round.Stomps == before + 1 && app.Round.LastInput.Source == HuntInputSource.Voice,
                "similar phrase during play reaches the round once"
            );
            sensors.Poll();
            app.Round.Tick(0);
            Check(app.Round.Stomps == before + 1, "delivered phrase is not replayed");
            app.Restart();
            sensors.FreezeGame = true;
            return new { passed = checks.Count, checks = checks.ToArray() };
        }
    }
}
