using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt.Editor
{
    public static class UiRefinementVerification
    {
        static object result = "Not started";

        public static object Status() => result;

        public static string Begin()
        {
            Run();
            return "Scheduled";
        }

        static async void Run()
        {
            var checks = new List<string>();
            void Check(bool value, string message)
            {
                if (!value)
                    throw new Exception(message);
                checks.Add(message);
            }
            var app = UnityEngine.Object.FindAnyObjectByType<HuntSession>();
            if (!Application.isPlaying || !app)
            {
                result = "Enter Play mode";
                return;
            }
            var camera = app.desktopInput.playerCamera;
            var position = camera.transform.position;
            var rotation = camera.transform.rotation;
            result = "Running";
            try
            {
                app.BeginScanning();
                app.Restart();
                app.StartRound();
                app.Round.Tick(app.settings.confirmationSeconds + .01f);
                app.Sensors.FreezeGame = false;
                app.Depth.BeginPlacement();
                Check(
                    app.GameplayPaused && app.Depth.CanDeliver,
                    "Placement pauses play while keeping registration available"
                );
                float elapsed = app.Round.Elapsed,
                    breath = app.Simulation.Breath;
                var point = app.Simulation.Motion.Position;
                int stomps = app.Round.Stomps;
                app.Inputs.Submit(
                    new HuntInput(HuntInputKind.Stomp, HuntInputSource.Voice, point, app.Round.Player, 0)
                );
                await Task.Delay(350);
                Check(
                    app.Round.Elapsed == elapsed
                        && app.Simulation.Breath == breath
                        && app.Simulation.Motion.Position == point,
                    "Real update frames preserve timer, breath and position while placing"
                );
                Check(
                    app.Round.Stomps == stomps && app.Inputs.Count == 0,
                    "Paused gameplay drops sound events instead of replaying them"
                );
                app.Depth.CancelPlacement();
                await Task.Delay(200);
                Check(
                    !app.GameplayPaused && app.Round.Elapsed > elapsed,
                    "Cancel resumes the round on subsequent frames"
                );

                Vector2 target = default;
                bool found = false;
                for (int i = 0; i < app.Grid.Count; i++)
                    if (app.Grid[i].Observed && app.Simulation.ObstaclePlacementIssue(app.Grid.Centre(i)) == null)
                    {
                        target = app.Grid.Centre(i);
                        found = true;
                        break;
                    }
                Check(found, "Found an admissible registration point");
                camera.transform.SetPositionAndRotation(
                    app.Frame.ToWorld(target) + Vector3.up,
                    Quaternion.LookRotation(Vector3.down, Vector3.forward)
                );
                app.Depth.BeginPlacement();
                Check(app.Depth.CorrectAtCentre(), "Registration can be submitted while paused");
                await Task.Delay(250);
                Check(
                    app.Simulation.Navigation.Obstacles.Count == 1
                        && !app.Depth.RegistrationPending
                        && !app.Depth.CorrectionArmed,
                    "Normal update loop admits the object and closes registration"
                );
                Check(!app.GameplayPaused, "Successful registration resumes play");
                var line = app.boardView.transform.Find("Accepted obstacles").GetComponentInChildren<LineRenderer>();
                Check(line.startWidth <= .0061f, "Object outline is six millimetres wide");
                result = new { passed = checks.Count, checks = checks.ToArray() };
            }
            catch (Exception exception)
            {
                result = new { failed = exception.Message, passed = checks.Count };
            }
            finally
            {
                app.Depth.CorrectionArmed = false;
                app.Sensors.FreezeGame = true;
                camera.transform.SetPositionAndRotation(position, rotation);
            }
        }
    }
}
