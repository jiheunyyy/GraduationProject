using System.Threading.Tasks;
using ArHunt;
using ArHunt.Editor;
using UnityEngine;

public static class ReviewOpening
{
    public static async Task<object> Run()
    {
        using var scope = VerificationScope.Runtime(isolateRecords: false);
        var app = scope.App;
        app.ReturnToOpening();
        app.hud.PhonePreview = true;
        await Task.Delay(300);
        await VerificationScope.Capture(VerificationScope.ReviewDirectory + "/opening-instructions.png");
        return new { app.Opening };
    }
}
