using System;
using MoleHunt.Prototype;
using MoleHunt.Prototype.Core;
using MoleHunt.Prototype.Editor;
using UnityEditor;
using UnityEngine;

public static class VerifyInventory
{
    static int checks;
    static void Check(bool pass, string label) { if (!pass) throw new Exception(label); checks++; }
    public static object Run()
    {
        checks = 0;
        var settings = AssetDatabase.LoadAssetAtPath<PrototypeSettings>(PrototypeSceneSetup.SettingsPath);
        var holes = new[] { new Vector2(-1.5f,-1.5f), new Vector2(1.5f,-1.5f), new Vector2(1.5f,1.5f), new Vector2(-1.5f,1.5f) };
        var round = new HuntRound(DesktopFloorProvider.Create(settings), holes, settings.CreateHuntRules(4), settings.CreateRoundRules(), new PrototypeInputQueue(), 1);
        Check(!round.TryUseItem("freeze") && round.Inventory.Count("freeze") == 1, "Before start does not consume");
        round.Start(); round.Tick(settings.confirmationSeconds + .01f);
        Check(round.TryUseItem("freeze"), "Freeze accepted");
        Check(round.TryUseItem("reveal"), "Reveal accepted");
        var sim = round.Simulation; var position = sim.Motion.Position; float breath = sim.Breath;
        Check(sim.FreezeRemaining == 5 && sim.RevealRemaining == 10 && !sim.Moving, "Durations and movement flag");
        Check(round.Inventory.Count("freeze") == 0 && !round.TryUseItem("freeze"), "No double consumption");
        round.Inventory.Add("freeze", 1);
        Check(!round.TryUseItem("freeze") && round.Inventory.Count("freeze") == 1, "Active effect cannot consume another");
        round.Tick(2, true);
        Check(sim.FreezeRemaining == 5 && sim.RevealRemaining == 10, "Modal pause preserves timers");
        round.Tick(4);
        Check(sim.Motion.Position == position && sim.Breath == breath, "Freeze stops motion and breath drain");
        Check(Mathf.Abs(sim.RevealRemaining - 6) < .001f && Mathf.Abs(sim.FreezeRemaining - 1) < .001f, "Timers advance during freeze");
        round.Tick(1.25f);
        Check(sim.FreezeRemaining == 0 && sim.Motion.Position != position, "Long tick resumes movement after exact freeze boundary");
        round.Tick(4.75f);
        Check(sim.RevealRemaining < .001f, "Reveal expires after ten seconds");
        Check(!round.TryUseItem("unknown"), "Unknown item rejected");
        Check(settings.itemLoadout.CreateInventory().Count("freeze") == 1, "New round supplies independent");
        return new { passed = checks };
    }
}
