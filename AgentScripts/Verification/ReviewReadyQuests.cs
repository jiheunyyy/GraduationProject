using System;
using System.Threading.Tasks;
using MoleHunt.Prototype;
using UnityEngine;
public static class ReviewReadyQuests
{
    public static async Task<object> Run()
    {
        var app=UnityEngine.Object.FindAnyObjectByType<PrototypeBootstrap>();
        app.BeginScanning(); app.Restart(); app.hud.PhonePreview=true;
        app.FlowHud.PreviewStep=2;
        UnityEditor.EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView")).Focus();
        if(app.Quests.Quests.Length!=3) throw new Exception("Expected three quests");
        var selected=app.Quests;
        await Task.Delay(300);
        ScreenCapture.CaptureScreenshot("Builds/Reviews/three-quests-ready.png");
        await Task.Delay(300);
        typeof(PrototypeHud).GetField("questsExpanded",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(app.hud,true);
        await Task.Delay(200);
        ScreenCapture.CaptureScreenshot("Builds/Reviews/three-quests-ready-expanded.png");
        await Task.Delay(200);
        app.FlowHud.PreviewStep=-1;
        if(!app.StartRound()) throw new Exception("Start failed");
        if(!ReferenceEquals(selected,app.Quests)) throw new Exception("Start changed previewed quests");
        app.Sensors.FreezeGame=true;
        await Task.Delay(300);
        ScreenCapture.CaptureScreenshot("Builds/Reviews/three-quests-countdown.png");
        await Task.Delay(300);
        app.Round.Tick(app.settings.confirmationSeconds + .01f);
        await Task.Delay(200);
        typeof(PrototypeHud).GetField("questsExpanded",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(app.hud,true);
        await Task.Delay(200);
        ScreenCapture.CaptureScreenshot("Builds/Reviews/three-quests-playing-expanded.png");
        await Task.Delay(200);
        return new { quests=selected.Quests.Length, preservedAtStart=true };
    }
}
