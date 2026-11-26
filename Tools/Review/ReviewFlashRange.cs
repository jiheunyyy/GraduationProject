using System;
using System.Reflection;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Editor;
using UnityEngine;

public static class ReviewFlashRange
{
    public static async Task<object> Run()
    {
        using var scope = VerificationScope.Runtime(isolateRecords: false);
        var app = scope.App;
        app.BeginScanning();
        ArHunt.Editor.RoundVerification.PreviewLightWindow();
        app.hud.PhonePreview = true;
        app.boardView.SetDebug(false);
        app.UpdateHudVisibility();
        var ground = app.Simulation.Navigation.Holes[app.Simulation.CurrentHole];
        var target = new Vector3(ground.x, 0, ground.y);
        try
        {
            foreach (bool near in new[] { false, true })
            {
                var position = target + new Vector3(0, 1.2f, near ? -.7f : -3f);
                var rotation = Quaternion.LookRotation(target - position);
                app.desktopInput.playerCamera.transform.SetPositionAndRotation(
                    app.Frame.ToWorld(position),
                    app.Frame.Rotation * rotation
                );
                typeof(DesktopInputAdapter)
                    .GetField("pitch", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(app.desktopInput, rotation.eulerAngles.x);
                typeof(DesktopInputAdapter)
                    .GetField("yaw", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(app.desktopInput, rotation.eulerAngles.y);
                await Task.Delay(300);
                if (app.Round.IsLightInRange(app.Round.Player) != near)
                    throw new Exception("Live range mismatch");
                await VerificationScope.Capture(VerificationScope.ReviewDirectory + "/flash-" + (near ? "near" : "far") + ".png");
            }
            return ArHunt.Editor.RoundVerification.VerifyLiveRescue();
        }
        finally
        {
            Time.timeScale = 1;
        }
    }
}
