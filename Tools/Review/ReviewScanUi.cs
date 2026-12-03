using System.Threading.Tasks;
using ArHunt;
using ArHunt.Editor;
using UnityEngine;

public static class ReviewScanUi
{
    public static async Task<object> Run()
    {
        using var scope = VerificationScope.Runtime(isolateRecords: false);
        var app = scope.App;
        app.BeginScanning();
        app.Restart();
        app.hud.PhonePreview = true;
        app.FlowHud.PreviewStep = 0;
        await Task.Delay(350);
        await VerificationScope.Capture(VerificationScope.ReviewDirectory + "/scan-reset-icon.png");
        return app.Text.scan.Hint(ArHunt.Core.ScanReadiness.HintFor(10, 1, 3, 4, true), 3, 4);
    }
}
