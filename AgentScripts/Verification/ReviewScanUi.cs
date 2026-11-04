using System.Threading.Tasks;
using MoleHunt.Prototype;
using UnityEngine;
public static class ReviewScanUi
{
    public static async Task<object> Run()
    {
        var app=Object.FindAnyObjectByType<PrototypeBootstrap>();
        app.BeginScanning(); app.Restart(); app.hud.PhonePreview=true; app.FlowHud.PreviewStep=0;
        UnityEditor.EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView")).Focus();
        await Task.Delay(350);
        ScreenCapture.CaptureScreenshot("Builds/Reviews/scan-reset-icon.png"); await Task.Delay(250);
        return MoleHunt.Prototype.Core.ScanReadiness.Hint(10,1,3,4,true,null,null);
    }
}
