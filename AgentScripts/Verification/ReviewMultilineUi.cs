using System;
using System.Reflection;
using System.Threading.Tasks;
using MoleHunt.Prototype;
using UnityEngine;
public static class ReviewMultilineUi
{
    public static async Task<object> Run()
    {
        var app=UnityEngine.Object.FindAnyObjectByType<PrototypeBootstrap>();
        UnityEditor.EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView")).Focus();
        app.hud.PhonePreview=true;
        app.FlowHud.PreviewStep=-1;
        typeof(PrototypeHud).GetField("questsExpanded",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(app.hud,false);
        app.Sensors.FreezeGame=false; app.Depth.SetInstallationMenu(true);
        await Task.Delay(300);
        ScreenCapture.CaptureScreenshot("Builds/Reviews/installation-multiline.png"); await Task.Delay(250);
        app.Depth.SetInstallationMenu(false);
        app.FlowHud.RecordsPanel.Show();
        await Task.Delay(250);
        ScreenCapture.CaptureScreenshot("Builds/Reviews/records-multiline.png"); await Task.Delay(250);
        int records=app.Records.Records.Count;
        if(records>0) {
            typeof(RecordsPanel).GetField("selected",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(app.FlowHud.RecordsPanel,app.Records.Records[0]);
            await Task.Delay(250);
            ScreenCapture.CaptureScreenshot("Builds/Reviews/record-detail-multiline.png"); await Task.Delay(250);
        }
        app.FlowHud.RecordsPanel.Close();
        return new {records};
    }
}
