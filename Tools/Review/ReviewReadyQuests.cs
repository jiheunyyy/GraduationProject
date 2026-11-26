using System;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Editor;
using UnityEngine;

public static class ReviewReadyQuests
{
    public static async Task<object> Run()
    {
        using var scope = VerificationScope.Runtime(isolateRecords: false);
        var app = scope.App;
        app.BeginScanning();
        app.Restart();
        app.hud.PhonePreview = true;
        app.FlowHud.PreviewStep = 2;
        if (app.Quests.Quests.Length != 3)
            throw new Exception("Expected three quests");
        var selected = app.Quests;
        await Task.Delay(300);
        await VerificationScope.Capture(VerificationScope.ReviewDirectory + "/three-quests-ready.png");
        typeof(HuntHud)
            .GetField(
                "questsExpanded",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
            )
            .SetValue(app.hud, true);
        await Task.Delay(200);
        await VerificationScope.Capture(VerificationScope.ReviewDirectory + "/three-quests-ready-expanded.png");
        app.FlowHud.PreviewStep = -1;
        if (!app.StartRound())
            throw new Exception("Start failed");
        if (!ReferenceEquals(selected, app.Quests))
            throw new Exception("Start changed previewed quests");
        app.Sensors.FreezeGame = true;
        await Task.Delay(300);
        await VerificationScope.Capture(VerificationScope.ReviewDirectory + "/three-quests-countdown.png");
        app.Round.Tick(app.settings.confirmationSeconds + .01f);
        await Task.Delay(200);
        typeof(HuntHud)
            .GetField(
                "questsExpanded",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
            )
            .SetValue(app.hud, true);
        await Task.Delay(200);
        await VerificationScope.Capture(VerificationScope.ReviewDirectory + "/three-quests-playing-expanded.png");
        return new { quests = selected.Quests.Length, preservedAtStart = true };
    }
}
