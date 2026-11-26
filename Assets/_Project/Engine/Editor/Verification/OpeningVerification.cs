using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ArHunt.Core;
using UnityEditor;
using UnityEngine;

namespace ArHunt.Editor
{
    public static class OpeningVerification
    {
        public static string Status { get; private set; } = "idle";
        static readonly List<string> checks = new List<string>();

        static void Check(bool value, string name)
        {
            if (!value)
                throw new Exception(name);
            checks.Add(name);
        }

        public static string Begin()
        {
            Status = "running";
            _ = Run();
            return Status;
        }

        static async Task Run()
        {
            try
            {
                checks.Clear();
                var app = UnityEngine.Object.FindAnyObjectByType<HuntSession>();
                if (!Application.isPlaying || !app)
                    throw new Exception("Play first");
                int frame = Time.frameCount;
                Check(app.Opening && !app.hud.enabled, "opening exclusively visible on default launch");
                Check(!app.StartRound() && app.Simulation == null, "opening blocks game start");
                app.SetDiagnostics(true);
                Check(!app.DiagnosticsOpen, "opening blocks diagnostic bypass");
                Check(!app.Sensors.Running, "PC opening does not request microphone");
                app.BeginScanning();
                Check(!app.Opening && app.hud.enabled && !app.Sensors.FreezeGame, "dismiss opens ready screen");
                Check(app.StartRound() && app.Round.Phase == RoundPhase.Confirming, "ready starts shared countdown");
                app.SetDiagnostics(true);
                float remaining = app.Round.Remaining;
                app.SubmitButton(HuntInputKind.Stomp);
                await Task.Delay(350);
                Check(
                    app.Round.Remaining == remaining && app.Round.Stomps == 0 && app.Inputs.Count == 0,
                    "diagnostic pause freezes countdown and drops input"
                );
                Check(
                    !app.hud.enabled && app.GetComponent<PhoneTestHud>().enabled,
                    "diagnostic screen replaces game HUD"
                );
                app.SetDiagnostics(false);
                Check(
                    app.hud.enabled && !app.GetComponent<PhoneTestHud>().enabled && !app.Sensors.FreezeGame,
                    "return restores gameplay state and HUD"
                );
                await Task.Delay(350);
                Check(app.Round.Remaining < remaining, "countdown resumes after returning");
                app.Sensors.FreezeGame = true;
                app.SetDiagnostics(true);
                app.SetDiagnostics(false);
                Check(app.Sensors.FreezeGame, "previously paused game remains paused");
                app.Sensors.FreezeGame = false;
                // This test checks audio lifecycle, not flashlight admission (covered by RoundVerification).
                // The old four-second setup was still in the ten-second countdown and never consumed a light.
                typeof(HuntRound).GetProperty("LightsUsed").SetValue(app.Round, 1);
                app.audioOutput.PresentCues(app.Round, app.Frame);
                Check(app.audioOutput.FlashPulse > 0, "an existing flash event produces its initial cue");
                app.SetDiagnostics(true);
                app.SetDiagnostics(false);
                app.audioOutput.PresentCues(app.Round, app.Frame);
                Check(
                    app.Round.LightsUsed == 1 && app.audioOutput.FlashPulse == 0,
                    "return does not replay an already consumed flash cue"
                );
                app.Restart();
                Check(
                    !app.Opening && app.Round.Phase == RoundPhase.Ready && app.Simulation == null,
                    "replay returns to preparation without repeating opening"
                );
                Check(Time.frameCount > frame + 5, "actual frame loop progressed");
                Status = "passed=" + checks.Count + "; frames=" + (Time.frameCount - frame);
            }
            catch (Exception e)
            {
                Status = "FAILED: " + e;
                Debug.LogException(e);
            }
        }

        public static object CheckSkip()
        {
            var app = UnityEngine.Object.FindAnyObjectByType<HuntSession>();
            if (!Application.isPlaying || !app || app.Opening || !app.hud.enabled || app.Sensors.Running)
                throw new Exception("Skip-opening launch failed");
            return new { passed = 1, message = "skipOpening launches PC ready screen without microphone" };
        }
    }
}
