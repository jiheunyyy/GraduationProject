using MoleHunt.Prototype.Editor;
using System.Threading.Tasks;
using MoleHunt.Prototype;
using UnityEngine;
public static class ReviewOpening
{
    public static async Task<object> Run()
    {
        using var scope = VerificationScope.Runtime(isolateRecords: false);
        var app=scope.App;
        app.ReturnToOpening(); app.hud.PhonePreview=true;
        await Task.Delay(300);
        await VerificationScope.Capture("Builds/Reviews/opening-instructions.png");
        return new {app.Opening};
    }
}
