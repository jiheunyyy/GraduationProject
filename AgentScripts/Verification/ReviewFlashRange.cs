using System;
using System.Reflection;
using System.Threading.Tasks;
using MoleHunt.Prototype;
using UnityEngine;

public static class ReviewFlashRange
{
    public static async Task<object> Run()
    {
        var app = UnityEngine.Object.FindAnyObjectByType<PrototypeBootstrap>();
        app.BeginScanning();
        MoleHunt.Prototype.Editor.RoundVerification.PreviewLightWindow();
        app.hud.PhonePreview = true; app.boardView.SetDebug(false); app.UpdateHudVisibility();
        UnityEditor.EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView")).Focus();
        var ground = app.Simulation.Navigation.Holes[app.Simulation.CurrentHole];
        var target = new Vector3(ground.x, 0, ground.y);
        try
        {
            foreach (bool near in new[] { false, true })
            {
                var position = target + new Vector3(0, 1.2f, near ? -.7f : -3f);
                var rotation = Quaternion.LookRotation(target - position);
                app.desktopInput.playerCamera.transform.SetPositionAndRotation(app.Frame.ToWorld(position), app.Frame.Rotation * rotation);
                typeof(DesktopInputAdapter).GetField("pitch", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(app.desktopInput, rotation.eulerAngles.x);
                typeof(DesktopInputAdapter).GetField("yaw", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(app.desktopInput, rotation.eulerAngles.y);
                await Task.Delay(300);
                if (app.Round.IsLightInRange(app.Round.Player) != near) throw new Exception("Live range mismatch");
                ScreenCapture.CaptureScreenshot("Builds/Reviews/flash-" + (near ? "near" : "far") + ".png");
                await Task.Delay(300);
            }
            return MoleHunt.Prototype.Editor.RoundVerification.VerifyLiveRescue();
        }
        finally { Time.timeScale = 1; }
    }
}
