using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Core;
using ArHunt.Editor;
using UnityEngine;

public static class VerifyInstallationFlow
{
    public static Task<object> Preview() =>
        VerificationScope.RunAsync(async scope =>
        {
            checks.Clear();
            bool initialHudEnabled = scope.App.hud.enabled;
            scope.Defer(() => scope.App.hud.enabled = initialHudEnabled);
            var previousApp = app;
            scope.Defer(() => app = previousApp);
            app = UnityEngine.Object.FindAnyObjectByType<HuntSession>();
            app.BeginScanning();
            app.Restart();
            app.StartRound();
            app.Round.Tick(app.settings.confirmationSeconds + .01f);
            app.hud.PhonePreview = true;
            app.boardView.SetDebug(false);
            UnityEditor
                .EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView"))
                .Focus();
            await Task.Delay(200);
            Menu(true);
            await Paused("preview menu");
            await VerificationScope.Capture("Builds/Reviews/installation-menu-paused.png");
            app.hud.enabled = false;
            Check(
                app.Depth.ChoosingInstallation && app.GameplayPaused,
                "hiding HUD preserves tool-owned selection pause"
            );
            Menu(false);
            Check(!app.Depth.ChoosingInstallation && !app.GameplayPaused, "closing selection releases its own pause");
            return new { passed = checks.Count };
        });

    static HuntSession app;
    static readonly List<string> checks = new List<string>();

    static void Check(bool ok, string message)
    {
        if (!ok)
            throw new Exception(message);
        checks.Add(message);
    }

    static void Menu(bool open) =>
        typeof(HuntHud)
            .GetProperty("installationMenuOpen", BindingFlags.NonPublic | BindingFlags.Instance)
            .SetValue(app.hud, open);

    static void Aim(Vector2 point)
    {
        var position = new Vector3(point.x, 1.2f, point.y - .2f);
        var rotation = Quaternion.LookRotation(new Vector3(point.x, 0, point.y) - position);
        app.desktopInput.playerCamera.transform.SetPositionAndRotation(
            app.Frame.ToWorld(position),
            app.Frame.Rotation * rotation
        );
        foreach (var name in new[] { "pitch", "yaw" })
            typeof(DesktopInputAdapter)
                .GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(app.desktopInput, name == "pitch" ? rotation.eulerAngles.x : rotation.eulerAngles.y);
    }

    static async Task Paused(string stage)
    {
        float time = app.Simulation.Elapsed,
            breath = app.Simulation.Breath;
        var point = app.Simulation.Motion.Position;
        int detections = app.Round.Detection.Detections;
        await Task.Delay(200);
        Check(
            app.GameplayPaused
                && time == app.Simulation.Elapsed
                && breath == app.Simulation.Breath
                && point == app.Simulation.Motion.Position,
            stage + ": time, breath and movement paused"
        );
        Check(
            !app.audioOutput.Source.isPlaying && detections == app.Round.Detection.Detections,
            stage + ": movement audio silent, no phantom detection"
        );
    }

    static async Task Install(InstallationKind kind, Vector2 point)
    {
        Menu(true);
        await Paused("selection");
        Aim(point);
        app.BeginInstallation(kind);
        app.Depth.RefreshPlacement(true);
        Check(
            !app.Depth.ChoosingInstallation && app.Depth.CorrectionArmed && app.Depth.PlacementValid,
            kind + ": selection transfers to valid placement"
        );
        await Paused("positioning");
        Check(
            app.Depth.CorrectAtCentre() && !app.Depth.CorrectAtCentre(),
            kind + ": one pending request prevents duplicate registration"
        );
        await Task.Delay(250);
        Check(
            !app.Depth.RegistrationPending && !app.Depth.CorrectionArmed && !app.GameplayPaused,
            kind + ": accepted registration closes placement and resumes"
        );
    }

    public static Task<object> Run() =>
        VerificationScope.RunAsync(async scope =>
        {
            checks.Clear();
            bool initialHudEnabled = scope.App.hud.enabled;
            scope.Defer(() => scope.App.hud.enabled = initialHudEnabled);
            var previousApp = app;
            scope.Defer(() => app = previousApp);
            checks.Clear();
            app = UnityEngine.Object.FindAnyObjectByType<HuntSession>();
            app.BeginScanning();
            app.Restart();
            app.StartRound();
            app.Round.Tick(app.settings.confirmationSeconds + .01f);
            app.hud.PhonePreview = true;
            app.Sensors.FreezeGame = false;
            await Task.Delay(100);
            Menu(true);
            await Paused("initial menu");
            Menu(false);
            float before = app.Simulation.Elapsed;
            await Task.Delay(180);
            Check(app.Simulation.Elapsed > before && !app.GameplayPaused, "closing selection resumes play");
            Menu(true);
            app.BeginInstallation(InstallationKind.Sensor);
            app.Depth.CancelPlacement();
            Check(!app.GameplayPaused, "canceling positioning resumes play");
            var ahead =
                app.Simulation.Motion.Position
                + app.Simulation.Motion.Heading * (app.Round.Detection.Rules.EnterRadius + .35f);
            await Install(InstallationKind.Sensor, ahead);
            Check(
                app.Round.Detection.Count == 1
                    && app.SensorView.Count == 1
                    && app.Round.LastSensorResult.Contains("센서 1"),
                "first sensor registered, marker visible and numbered 1"
            );
            for (int i = 0; i < 100 && app.Round.Detection.Detections == 0; i++)
            {
                app.Round.Tick(.05f);
                await Task.Delay(10);
            }
            Check(
                app.Round.Detection.Detections > 0 && app.Round.Events.CountOf(RoundEventKind.SensorEntered) > 0,
                "moving mole triggers sensor event"
            );
            Menu(true);
            await Paused("sensor detection pause");
            Menu(false);
            int first = app.Round.Detection.Sensors[0].Id;
            Vector2 second = default;
            bool found = false;
            for (int i = 0; i < app.Grid.Count; i++)
                if (app.Round.SensorPlacementIssue(app.Grid.Centre(i)) == null)
                {
                    second = app.Grid.Centre(i);
                    found = true;
                    break;
                }
            Check(found, "second sensor location exists");
            await Install(InstallationKind.Sensor, second);
            Check(
                app.Round.Detection.Count == 2 && app.Round.LastSensorResult.Contains("센서 2"),
                "second sensor numbered 2"
            );
            Menu(true);
            Aim(ahead);
            app.BeginInstallation(InstallationKind.Sensor);
            app.Depth.RefreshPlacement(true);
            Check(!app.Depth.PlacementValid && !app.Depth.CorrectAtCentre(), "third sensor refused at limit");
            app.Depth.CancelPlacement();
            Check(app.ReleaseSensor(first), "sensor removal accepted");
            await Task.Delay(150);
            Check(
                app.Round.Detection.Count == 1 && app.SensorView.Count == 1,
                "sensor removal clears its marker and frees slot"
            );
            Vector2 obstacle = default;
            found = false;
            for (int i = 0; i < app.Grid.Count; i++)
                if (app.Grid[i].Observed && app.Simulation.ObstaclePlacementIssue(app.Grid.Centre(i)) == null)
                {
                    obstacle = app.Grid.Centre(i);
                    found = true;
                    break;
                }
            Check(found, "legal obstacle location exists");
            await Install(InstallationKind.Obstacle, obstacle);
            Check(
                app.Simulation.Navigation.Obstacles.Count == 1 && app.Round.Detection.Count == 1,
                "obstacle and sensor registrations remain independent"
            );
            Check(app.ReleaseObstacle(app.Simulation.Navigation.ObstacleIds[0]), "obstacle removal accepted");
            await Task.Delay(150);
            Check(app.Simulation.Navigation.Obstacles.Count == 0, "obstacle removal updates navigation");
            Menu(true);
            app.Restart();
            Check(
                !app.Depth.ChoosingInstallation && !app.GameplayPaused && app.SensorView.Count == 0,
                "restart clears menu pause and sensor markers"
            );
            return new { passed = checks.Count, checks };
        });
}
