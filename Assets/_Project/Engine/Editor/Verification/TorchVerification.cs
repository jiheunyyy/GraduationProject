using System;
using System.Collections.Generic;
using ArHunt.Core;
using UnityEditor;
using UnityEngine;

namespace ArHunt.Editor
{
    public static class TorchVerification
    {
        sealed class Device : ITorchDevice
        {
            public bool available = true,
                supported = true,
                on,
                requested,
                fail;
            public int onRequests,
                offRequests;
            public bool Available => available;
            public bool Supported => supported;
            public bool IsOn => on;

            public void Request(bool value)
            {
                if (fail)
                    throw new Exception("injected");
                requested = value;
                if (value)
                    onRequests++;
                else
                    offRequests++;
            }
        }

        static List<string> checks;

        static void Check(bool value, string label)
        {
            if (!value)
                throw new Exception("FAILED: " + label);
            checks.Add(label);
        }

        public static object Run()
        {
            checks = new List<string>();
            var device = new Device();
            var p = new TorchPulse(device, 1);
            Check(p.Start(0, .25) && p.State == TorchState.AwaitingOn, "request is not an On confirmation");
            Check(
                !p.Start(.01, 2) && device.onRequests == 1,
                "repeated pulse does not extend or replace active request"
            );
            p.Tick(.1);
            Check(p.State == TorchState.AwaitingOn, "delayed On waits");
            device.on = true;
            p.Tick(.2);
            Check(p.State == TorchState.Holding && Math.Abs(p.OnLatency - .2) < .0001, "On latency measured");
            p.Tick(.44);
            Check(device.requested, "hold duration starts at confirmed On");
            p.Tick(.46);
            Check(!device.requested && p.State == TorchState.AwaitingOff, "absolute time triggers automatic Off");
            Check(!p.Start(.5, 1), "no new On before Off confirmed");
            device.on = false;
            p.Tick(.55);
            Check(p.State == TorchState.Idle, "Off confirmation returns Idle");
            device.supported = false;
            Check(!p.Start(1, 1), "unsupported camera cannot start");
            device.supported = true;
            p.Start(2, .25);
            p.Tick(3.01);
            Check(!device.requested && p.State == TorchState.AwaitingOff, "On timeout requests Off");
            p.Tick(3.02);
            Check(p.State == TorchState.Idle, "failed On recovers after confirmed Off");
            p.Start(4, .25);
            device.on = true;
            p.Tick(4.1);
            p.Stop(4.2, "pause");
            p.Tick(5.21);
            Check(p.State == TorchState.Blocked, "Off timeout blocks further On");
            Check(!p.Start(5.3, .25), "blocked state cannot relight");
            int offs = device.offRequests;
            p.Tick(5.35);
            Check(
                device.offRequests == offs + 1 && p.State == TorchState.Blocked,
                "blocked state re-sends Off instead of only reporting a retry"
            );
            p.Tick(5.36);
            Check(device.offRequests == offs + 1, "Off retry waits for the timeout instead of every frame");
            p.Stop(5.4, "retry");
            device.on = false;
            p.Tick(5.5);
            Check(p.State == TorchState.Idle, "explicit Off retry recovers");
            p.Start(6, 2);
            device.on = true;
            p.Tick(6.1);
            device.available = false;
            p.Tick(6.2);
            Check(p.State == TorchState.AwaitingOff, "device loss cancels pulse without claiming Off");
            int before = device.offRequests;
            device.available = true;
            p.Tick(9);
            Check(device.offRequests == before + 1 && !device.requested, "restored device receives Off before any On");
            device.on = false;
            p.Tick(9.1);
            Check(p.State == TorchState.Idle && device.onRequests == 4, "old On is never replayed on return");
            device.fail = true;
            p.Start(10, .25);
            Check(p.State == TorchState.Blocked, "request exceptions block unsafe relight");
            device.fail = false;
            p.Stop(11, "restart");
            p.Tick(11.1);
            Check(p.State == TorchState.Idle, "new round can clean up failed request");
            Lighting();
            return new { passed = checks.Count, checks = checks.ToArray() };
        }

        // Stage 1 field lighting: the three states, the stale-estimate fallback, and the two secrecy rules.
        static void Lighting()
        {
            var s = new FieldLightingState { Enabled = false };
            Check(s.Mode == FieldLightingMode.Off, "Lighting OFF is explicit");
            s.Enabled = true;
            Check(s.Mode == FieldLightingMode.Default, "Idle lighting is fixed");
            s.Begin();
            Check(s.Mode == FieldLightingMode.Collecting, "New scan collects measurements");
            s.Lock();
            Check(s.Mode == FieldLightingMode.DefaultLocked, "Uncalibrated measurements lock defaults");
            s.Unlock();
            Check(s.Mode == FieldLightingMode.Collecting, "Back resumes same scan");
            s.Clear();
            Check(s.Mode == FieldLightingMode.Default && s.Count == 0, "Opening clears measurements");
            int mask = FieldLightingState.CullingMask(MonsterPortrait.Layer);
            Check(
                (mask & (1 << MonsterPortrait.Layer)) == 0 && (mask & 1) != 0,
                "field light skips the UI portrait layer and lights the default layer"
            );
            Check(
                !FieldLightingState.CastsShadow(0)
                    && FieldLightingState.CastsShadow(.01f)
                    && FieldLightingState.CastsShadow(1),
                "the mole casts a shadow only while above ground"
            );
        }

        public static object Live()
        {
            checks = new List<string>();
            var app = UnityEngine.Object.FindAnyObjectByType<HuntSession>();
            if (!Application.isPlaying || !app)
                throw new Exception("Enter Play first");
            app.Restart();
            app.StartRound();
            app.Round.Tick(3.01f);
            // Light is usable only in the rescue window, so advance the no-input run until the mole waits at a hole.
            for (int i = 0; i < 4000 && app.Round.Phase != RoundPhase.AwaitingLight && !app.Round.Finished; i++)
                app.Round.Tick(.05f);
            Check(app.Round.Phase == RoundPhase.AwaitingLight, "no-input run reaches the light rescue window");
            var pose = app.desktopInput.Pose;
            app.Inputs.Submit(
                new HuntInput(HuntInputKind.FlashRequested, HuntInputSource.Desktop, pose.Ground, pose, 0)
            );
            app.Round.Tick(0);
            app.Torch.Present(app.Round, true);
            Check(
                app.Round.LightsUsed == 1 && app.Torch.ScreenAlpha > 0,
                "consumed game flash triggers screen feedback without hardware"
            );
            app.Torch.Present(app.Round, true);
            app.Restart();
            app.Torch.Present(app.Round, true);
            Check(
                app.Round.LightsUsed == 0 && app.Torch.ScreenAlpha == 0,
                "new round cancels old output without replay"
            );
            app.Torch.FlashScreen();
            Check(
                app.Torch.ScreenAlpha > 0 && app.Round.LightsUsed == 0,
                "diagnostic screen button does not consume game light"
            );
            app.hud.enabled = false;
            var ui = app.GetComponent<PhoneTestHud>();
            if (!ui)
                ui = app.gameObject.AddComponent<PhoneTestHud>();
            ui.app = app;
            ui.hapticTab = false;
            ui.torchTab = true;
            ui.depthTab = false;
            return new { passed = checks.Count, checks = checks.ToArray() };
        }
    }
}
