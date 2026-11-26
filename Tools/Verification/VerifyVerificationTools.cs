using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Core;
using ArHunt.Editor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class VerifyVerificationTools
{
    public static object Runtime()
    {
        var app = Object.FindAnyObjectByType<HuntSession>();
        if (!Application.isPlaying || !app)
            throw new InvalidOperationException("Play required");
        using var originalState = new VerificationScope();
        var preview = app.hud.PhonePreview;
        var frozen = app.Sensors.FreezeGame;
        var boss = app.settings.testBoss;
        var records = app.Records;
        var camera = app.desktopInput.playerCamera.transform;
        var position = camera.position;
        var rotation = camera.rotation;
        bool manual = app.Pauses.Contains(PauseReason.Manual);
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var pausedField = typeof(BossBattleController).GetField("paused", flags);
        var focusedField = typeof(BossBattleController).GetField("focused", flags);
        bool paused = (bool)pausedField.GetValue(app.Boss),
            focused = (bool)focusedField.GetValue(app.Boss);
        originalState.Defer(() =>
        {
            app.hud.PhonePreview = preview;
            app.Sensors.FreezeGame = frozen;
            app.Pauses.Set(PauseReason.Manual, manual);
        });
        var checks = new List<string>();
        void Check(bool ok, string message)
        {
            if (!ok)
                throw new Exception(message);
            checks.Add(message);
        }
        foreach (bool preexisting in new[] { false, true })
        foreach (bool beginBattle in new[] { false, true })
        {
            app.hud.PhonePreview = preexisting;
            app.Sensors.FreezeGame = preexisting;
            app.Pauses.Set(PauseReason.Manual, preexisting);
            GameObject temporary = null;
            MonsterDefinition copy = null;
            bool caught = false;
            try
            {
                using var scope = VerificationScope.Runtime();
                temporary = scope.Own(new GameObject("Intentional failure fixture"));
                copy = scope.CopyMonster(boss);
                app.settings.testBoss = copy;
                app.hud.PhonePreview = false;
                camera.position += Vector3.right * 3;
                Check(
                    !app.Sensors.FreezeGame && !app.Pauses.Contains(PauseReason.Manual),
                    "Fixture resets test inputs: " + beginBattle
                );
                if (beginBattle)
                    app.Boss.Begin();
                app.Boss.SendMessage("OnApplicationPause", !paused);
                app.Boss.SendMessage("OnApplicationFocus", !focused);
                throw new InvalidOperationException("Intentional failure");
            }
            catch (InvalidOperationException e) when (e.Message == "Intentional failure")
            {
                caught = true;
            }
            Check(caught, "Test failure propagated: " + beginBattle);
            Check(!temporary && !copy, "Temporary objects and snapshot released: " + beginBattle);
            Check(
                app.settings.testBoss == boss && ReferenceEquals(app.Records, records),
                "Selected data and records restored: " + beginBattle
            );
            Check(
                app.hud.PhonePreview == preexisting
                    && app.Sensors.FreezeGame == preexisting
                    && app.Pauses.Contains(PauseReason.Manual) == preexisting,
                "Original flags restored: " + preexisting + " / " + beginBattle
            );
            Check(
                Vector3.Distance(camera.position, position) < .0001f
                    && Quaternion.Angle(camera.rotation, rotation) < .01f,
                "Camera restored: " + beginBattle
            );
            Check(app.Opening && !app.BossActive, "Failure leaves app at Opening: " + beginBattle);
            Check(
                (bool)pausedField.GetValue(app.Boss) == paused && (bool)focusedField.GetValue(app.Boss) == focused,
                "Battle pause/focus restored after failure: " + beginBattle
            );
        }
        bool continued = false,
            reported = false;
        try
        {
            using var scope = new VerificationScope();
            scope.Defer(() => continued = true);
            scope.Defer(() => throw new InvalidOperationException("Cleanup probe"));
        }
        catch (AggregateException)
        {
            reported = true;
        }
        Check(continued && reported, "One failing cleanup cannot skip remaining restoration");
        AggregateException combined = null;
        try
        {
            VerificationScope.Run(
                () =>
                {
                    var probe = new VerificationScope();
                    probe.Defer(() => throw new InvalidOperationException("Cleanup probe"));
                    return probe;
                },
                probe => throw new InvalidOperationException("Body probe")
            );
        }
        catch (AggregateException e)
        {
            combined = e;
        }
        Check(
            combined != null
                && combined.InnerExceptions.Count == 2
                && combined.InnerExceptions[0].Message == "Body probe"
                && combined.InnerExceptions[1] is AggregateException,
            "Runner keeps the verification failure when cleanup also fails"
        );
        object passthrough = null;
        try
        {
            VerificationScope.Run(
                () => new VerificationScope(),
                probe => throw new InvalidOperationException("Body only")
            );
        }
        catch (InvalidOperationException e) when (e.Message == "Body only")
        {
            passthrough = e;
        }
        Check(passthrough != null, "Runner rethrows a lone verification failure unchanged");
        // Real setup path: the probe fails inside Runtime() after registering a failing cleanup. Both must be reported.
        AggregateException setupCombined = null;
        VerificationScope.SetupProbe = probe =>
        {
            probe.Defer(() => throw new InvalidOperationException("Setup cleanup probe"));
            throw new InvalidOperationException("Setup probe");
        };
        try
        {
            VerificationScope.Runtime();
        }
        catch (AggregateException e)
        {
            setupCombined = e;
        }
        finally
        {
            VerificationScope.SetupProbe = null;
        }
        Check(
            setupCombined != null
                && setupCombined.InnerExceptions.Count == 2
                && setupCombined.InnerExceptions[0].Message == "Setup probe"
                && setupCombined.InnerExceptions[1] is AggregateException cleanupProbe
                && cleanupProbe.InnerExceptions.Any(x => x.Message == "Setup cleanup probe"),
            "Setup failure and cleanup failure are reported together through the real setup path"
        );
        Check(
            app.Opening && !app.BossActive && app.settings.testBoss == boss && ReferenceEquals(app.Records, records),
            "Failed setup still restores selected data and records"
        );
        return new { passed = checks.Count, checks };
    }

    // Deliberately fails through the actual run_script protocol; never included in a passing suite.
    public static object FailAfterSetup()
    {
        using var scope = VerificationScope.Runtime();
        scope.Own(new GameObject("Intentional CLI failure fixture"));
        scope.App.hud.PhonePreview = !scope.App.hud.PhonePreview;
        throw new InvalidOperationException("Intentional CLI failure for runner verification");
    }
}
