using System.Threading.Tasks;
using MoleHunt.Prototype;
using UnityEngine;
public static class ReviewOpening
{
    public static async Task<object> Run()
    {
        var app=Object.FindAnyObjectByType<PrototypeBootstrap>();
        app.ReturnToOpening(); app.hud.PhonePreview=true;
        UnityEditor.EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView")).Focus();
        await Task.Delay(300);
        ScreenCapture.CaptureScreenshot("Builds/Reviews/opening-instructions.png");
        await Task.Delay(300);
        return new {app.Opening};
    }
}
