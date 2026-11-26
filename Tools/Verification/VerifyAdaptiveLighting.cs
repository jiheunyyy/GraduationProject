using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Core;
using ArHunt.Editor;
using UnityEngine;

public static class VerifyAdaptiveLighting
{
    static readonly List<string> checks = new List<string>();

    static void Check(bool ok, string name)
    {
        if (!ok)
            throw new Exception(name);
        checks.Add(name);
    }

    static FieldLightingState Samples(float? brightness, Color? color)
    {
        var s = new FieldLightingState { Enabled = true };
        s.Begin();
        for (int i = 0; i < 20; i++)
            s.Observe(brightness, color, i, i * .21, true);
        return s;
    }

    public static object Rules()
    {
        checks.Clear();
        var empty = Samples(null, null);
        empty.Lock();
        Check(
            empty.BrightnessScale == 1 && empty.Tint == Color.white,
            "unsupported/missing channels use neutral fallback"
        );
        var shortScan = new FieldLightingState { Enabled = true };
        shortScan.Begin();
        for (int i = 0; i < 9; i++)
            shortScan.Observe(.8f, Color.white, i, i * .3, true);
        shortScan.Lock();
        Check(shortScan.BrightnessScale == 1, "insufficient samples stay at baseline");
        foreach (float brightness in new[] { .001f, .1f, .5f, .9f, 1f })
        {
            var s = Samples(brightness, new Color(1.2f, .8f, 1));
            Check(s.BrightnessScale == 1 && s.Tint == Color.white, "collection does not change lighting");
            s.Lock();
            Check(
                s.BrightnessScale >= .85f && s.BrightnessScale <= 1.15f,
                "dark/bright rooms stay inside readable intensity bounds"
            );
            Check(
                s.Tint.r <= 1 && s.Tint.g >= .92f && s.Tint.b >= .92f && s.Tint.g < 1,
                "color is mildly tinted and bounded"
            );
            float scale = s.BrightnessScale;
            Color tint = s.Tint;
            for (int i = 0; i < 50; i++)
                s.Observe(0, Color.red, 100 + i, 100 + i, true);
            s.Pause(true, 200);
            s.Pause(false, 500);
            s.Lock();
            Check(
                s.BrightnessScale == scale && s.Tint == tint,
                "locked values survive camera cover, app resume and repeated lock"
            );
            s.Begin();
            Check(s.BrightnessScale == 1 && s.Tint == Color.white && s.Count == 0, "new scan resets calibration");
        }
        var unstable = new FieldLightingState { Enabled = true };
        unstable.Begin();
        for (int i = 0; i < 20; i++)
            unstable.Observe(
                i % 2 == 0 ? .1f : .9f,
                i % 2 == 0 ? new Color(.76f, 1, 1) : new Color(1.24f, 1, 1),
                i,
                i * .21,
                true
            );
        unstable.Lock();
        Check(
            unstable.BrightnessScale == 1 && unstable.Tint == Color.white,
            "unstable brightness and color fall back independently"
        );
        var outlier = Samples(.5f, Color.white);
        outlier.Observe(1, new Color(10, .1f, 1), 99, 5, true);
        outlier.Lock();
        Check(
            Mathf.Abs(outlier.BrightnessScale - 1) < .0001f && outlier.Tint == Color.white,
            "isolated outlier cannot move the median"
        );
        var colorOnly = Samples(null, new Color(1.1f, 1, .9f));
        colorOnly.Lock();
        Check(colorOnly.BrightnessScale == 1 && colorOnly.Tint.b < 1, "color can calibrate without brightness support");
        var brightOnly = Samples(.9f, new Color(10, 1, 1));
        brightOnly.Lock();
        Check(
            brightOnly.BrightnessScale > 1 && brightOnly.Tint == Color.white,
            "extreme tint falls back without discarding valid brightness"
        );
        var invalid = Samples(float.NaN, new Color(float.PositiveInfinity, 1, 1));
        invalid.Lock();
        Check(
            invalid.Count == 0 && invalid.BrightnessScale == 1 && invalid.Tint == Color.white,
            "NaN and infinity never reach light output"
        );
        var tracking = Samples(.9f, Color.white);
        int count = tracking.Count;
        Check(
            !tracking.Observe(.1f, Color.red, 100, 10, false) && tracking.Count == count,
            "tracking loss cannot add bad samples"
        );
        tracking.Pause(true, 10);
        tracking.Pause(false, 50);
        tracking.Lock();
        Check(tracking.BrightnessScale == 1 && tracking.Count == 0, "long unlocked app pause discards the old room");
        return new { passed = checks.Count, checks = checks.ToArray() };
    }

    public static Task<object> Live() =>
        VerificationScope.RunAsync(async scope =>
        {
            var fieldLight = (Light)
                typeof(FieldLighting)
                    .GetField("fieldLight", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(scope.App.Lighting);
            int originalQuality =
                fieldLight.shadows == LightShadows.None ? 2
                : fieldLight.shadowCustomResolution == 512 ? 0
                : 1;
            bool lightingEnabled = scope.App.Lighting.enabled;
            scope.Defer(() =>
            {
                scope.App.Lighting.enabled = lightingEnabled;
                scope.App.Lighting.SetQuality(originalQuality);
            });
            checks.Clear();
            var app = UnityEngine.Object.FindAnyObjectByType<HuntSession>();
            app.BeginScanning();
            app.Lighting.BeginScanMeasurement();
            for (int i = 0; i < 20; i++)
                app.Lighting.State.Observe(.9f, new Color(1.1f, .95f, 1), i, i * .21, true);
            app.Lighting.LockMeasurement();
            float intensity = app.Lighting.AppliedIntensity;
            var color = app.Lighting.AppliedColor;
            Check(
                Mathf.Abs(intensity - app.settings.defaultLightIntensity * 1.12f) < .001f && color.g < 1,
                "live field applies scan calibration"
            );
            var sun = RenderSettings.sun;
            for (int round = 0; round < 12; round++)
            {
                app.Lighting.SetQuality(round % 3);
                app.Restart();
                await Task.Delay(60);
                Check(
                    RenderSettings.sun == sun && sun.name == "Field Light",
                    "restart/quality keeps field as main light"
                );
                Check(
                    Mathf.Abs(app.Lighting.AppliedIntensity - intensity) < .0001f && app.Lighting.AppliedColor == color,
                    "restart/quality preserves calibrated light"
                );
                var contacts = app.ObjectView.GetComponentsInChildren<ContactShadow>(true);
                Check(contacts.Length > 0, "objects retain contact shadows in every quality");
                foreach (var c in contacts)
                {
                    var shadow = (GameObject)
                        typeof(ContactShadow)
                            .GetField("shadow", BindingFlags.NonPublic | BindingFlags.Instance)
                            .GetValue(c);
                    Check(
                        shadow && shadow.activeInHierarchy == c.gameObject.activeInHierarchy,
                        "contact shadow visibility follows owner"
                    );
                }
            }
            app.Lighting.enabled = false;
            app.Lighting.enabled = true;
            await Task.Delay(80);
            Check(
                app.Lighting.AppliedIntensity == intensity && app.Lighting.AppliedColor == color,
                "disable/enable preserves calibration"
            );
            app.Lighting.BeginScanMeasurement();
            Check(
                app.Lighting.AppliedIntensity == app.settings.defaultLightIntensity
                    && app.Lighting.AppliedColor == Color.white,
                "new scan restores baseline immediately"
            );
            app.Lighting.SetQuality(0);
            return new { passed = checks.Count, checks = checks.ToArray() };
        });
}
