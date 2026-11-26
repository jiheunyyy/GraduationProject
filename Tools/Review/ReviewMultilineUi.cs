using System;
using System.Reflection;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Editor;
using UnityEngine;

public static class ReviewMultilineUi
{
    public static async Task<object> Run()
    {
        using var scope = VerificationScope.Runtime(isolateRecords: false);
        var app = scope.App;
        app.hud.PhonePreview = true;
        app.FlowHud.PreviewStep = -1;
        typeof(HuntHud)
            .GetField("questsExpanded", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(app.hud, false);
        app.Sensors.FreezeGame = false;
        app.Depth.SetInstallationMenu(true);
        await Task.Delay(300);
        await VerificationScope.Capture(VerificationScope.ReviewDirectory + "/installation-multiline.png");
        app.Depth.SetInstallationMenu(false);
        app.FlowHud.RecordsPanel.Show();
        await Task.Delay(250);
        await VerificationScope.Capture(VerificationScope.ReviewDirectory + "/records-multiline.png");
        int records = app.Records.Records.Count;
        if (records > 0)
        {
            typeof(RecordsPanel)
                .GetField("selected", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(app.FlowHud.RecordsPanel, app.Records.Records[0]);
            await Task.Delay(250);
            await VerificationScope.Capture(VerificationScope.ReviewDirectory + "/record-detail-multiline.png");
        }
        app.FlowHud.RecordsPanel.Close();
        return new { records };
    }
}
