using MoleHunt.Prototype.Editor;
using System.Threading.Tasks;
using MoleHunt.Prototype;
using UnityEngine;
public static class ReviewScanUi
{
    public static async Task<object> Run()
    {
        using var scope = VerificationScope.Runtime(isolateRecords: false);
        var app=scope.App;
        app.BeginScanning(); app.Restart(); app.hud.PhonePreview=true; app.FlowHud.PreviewStep=0;
        await Task.Delay(350);
        await VerificationScope.Capture("Builds/Reviews/scan-reset-icon.png");
        return MoleHunt.Prototype.Core.ScanReadiness.Hint(10,1,3,4,true,null,null);
    }
}
