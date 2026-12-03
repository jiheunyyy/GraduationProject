using System;
using ArHunt;
using ArHunt.Core;
using ArHunt.Editor;
using UnityEditor;
using UnityEngine;

public static class VerifyInventory
{
    static int checks;

    static void Check(bool pass, string label)
    {
        if (!pass)
            throw new Exception(label);
        checks++;
    }

    public static object Run()
    {
        checks = 0;
        var settings = VerificationScope.Settings;
        var holes = new[]
        {
            new Vector2(-1.5f, -1.5f),
            new Vector2(1.5f, -1.5f),
            new Vector2(1.5f, 1.5f),
            new Vector2(-1.5f, 1.5f),
        };
        var round = new HuntRound(
            DesktopFloorProvider.Create(settings),
            holes,
            settings.CreateHuntRules(4),
            settings.CreateRoundRules(),
            new HuntInputQueue(),
            1
        );
        Check(!round.TryUseItem("freeze") && round.Inventory.Count("freeze") == 1, "Before start does not consume");
        round.Start();
        round.Tick(settings.confirmationSeconds + .01f);
        Check(round.TryUseItem("freeze"), "Freeze accepted");
        Check(round.TryUseItem("reveal"), "Reveal accepted");
        var sim = round.Simulation;
        var position = sim.Motion.Position;
        float breath = sim.Breath;
        Check(sim.FreezeRemaining == 5 && sim.RevealRemaining == 10 && !sim.Moving, "Durations and movement flag");
        Check(round.Inventory.Count("freeze") == 0 && !round.TryUseItem("freeze"), "No double consumption");
        round.Inventory.Add("freeze", 1);
        Check(
            !round.TryUseItem("freeze") && round.Inventory.Count("freeze") == 1,
            "Active effect cannot consume another"
        );
        round.Tick(2, true);
        Check(sim.FreezeRemaining == 5 && sim.RevealRemaining == 10, "Modal pause preserves timers");
        round.Tick(4);
        Check(sim.Motion.Position == position && sim.Breath == breath, "Freeze stops motion and breath drain");
        Check(
            Mathf.Abs(sim.RevealRemaining - 6) < .001f && Mathf.Abs(sim.FreezeRemaining - 1) < .001f,
            "Timers advance during freeze"
        );
        round.Tick(1.25f);
        Check(
            sim.FreezeRemaining == 0 && sim.Motion.Position != position,
            "Long tick resumes movement after exact freeze boundary"
        );
        round.Tick(4.75f);
        Check(sim.RevealRemaining < .001f, "Reveal expires after ten seconds");
        Check(!round.TryUseItem("unknown"), "Unknown item rejected");
        Check(settings.itemLoadout.CreateInventory().Count("freeze") == 1, "New round supplies independent");
        Lure(settings, holes);
        return new { passed = checks };
    }

    // The lure item: the monster comes to where the player stood, stays, and goes on; it is no stimulus.
    static void Lure(GameSettings settings, Vector2[] holes)
    {
        const float reach = 3,
            stay = 4;
        var rules = settings.CreateRoundRules();
        rules.InventoryFactory = () =>
        {
            var supplies = new HuntInventory(
                new[] { new HuntItemDefinition("bell", "방울", "", HuntItemEffect.Lure, stay, reach) }
            );
            supplies.Add("bell", 4);
            return supplies;
        };
        var round = new HuntRound(
            DesktopFloorProvider.Create(settings),
            holes,
            settings.CreateHuntRules(4),
            rules,
            new HuntInputQueue(),
            1
        );
        round.Start();
        round.Tick(settings.confirmationSeconds + .01f);
        var sim = round.Simulation;
        var bag = round.Inventory;
        void Stand(Vector2 ground)
        {
            round.Player = new PlayerPose(new Vector3(ground.x, 1.4f, ground.y), Quaternion.identity, true);
            sim.Player = round.Player;
        }

        // Sounded where no monster is within reach: spent, said, and nothing comes.
        Stand(sim.Motion.Position + new Vector2(reach + 5, 0));
        Check(
            round.TryUseItem("bell")
                && bag.Count("bell") == 3
                && !sim.LureActive
                && bag.LastNote == ItemNote.LureUnheard,
            "A lure out of reach is spent and said"
        );
        Check(
            round.Events.CountOf(RoundEventKind.LureIgnored, RoundEventSource.Item) == 1,
            "The unheard lure is logged as the item's"
        );

        // Within reach: the monster sets out for the spot the player stood on.
        var towards = -sim.Motion.Position.normalized;
        var spot = sim.Motion.Position + towards * 1f;
        Stand(spot);
        Check(
            round.TryUseItem("bell") && bag.Count("bell") == 2 && sim.LureActive && bag.LastNote == ItemNote.None,
            "A lure within reach is accepted"
        );
        Check(
            round.Events.CountOf(RoundEventKind.LureAccepted, RoundEventSource.Item) == 1
                && round.Events.CountOf(RoundEventKind.LureAccepted, RoundEventSource.Object) == 0,
            "The lure is logged as the item's, not an object's"
        );
        Check(round.Events.StimulusCount() == 0, "An item's lure is no stimulus");
        Check(bag.Remaining(bag.Items[0], sim) > 0, "The lure counts as running");
        Check(
            !round.TryUseItem("bell") && bag.Count("bell") == 2 && bag.LastNote != ItemNote.None,
            "A second lure is kept while one runs"
        );

        // The player walks off; the monster still goes to where the item was used, and stays.
        Stand(spot + new Vector2(0, 2));
        float waited = 0;
        while (!sim.LureDwelling && sim.LureActive && waited < 30)
        {
            round.Tick(.1f);
            waited += .1f;
        }
        Check(
            sim.LureDwelling
                && Vector2.Distance(sim.Motion.Position, sim.LurePosition) < .01f
                && Vector2.Distance(sim.LurePosition, spot) < .5f,
            "The monster arrives where the item was used, not where the player went"
        );
        float left = bag.Remaining(bag.Items[0], sim);
        Check(left > stay - .2f && left <= stay, "The stay is the item's duration");
        round.Tick(stay * .5f);
        Check(sim.LureDwelling && !sim.Motion.Moving, "The monster stays for the duration");
        round.Tick(stay * .5f + .05f);
        Check(
            !sim.LureActive && bag.Remaining(bag.Items[0], sim) == 0,
            "After the stay the monster goes on and the item can be used again"
        );
        Check(
            round.Events.CountOf(RoundEventKind.LureExpired, RoundEventSource.Item) == 1,
            "The lure's end is logged as the item's"
        );

        // A HuntItemAsset of a lure needs a reach, and writes it into its text.
        var asset = ScriptableObject.CreateInstance<HuntItemAsset>();
        try
        {
            asset.id = "bell";
            asset.displayName = "방울";
            asset.effect = HuntItemEffect.Lure;
            asset.duration = stay;
            asset.description = "{range}m·{duration}초";
            bool refused = false;
            try
            {
                asset.Snapshot();
            }
            catch (InvalidOperationException)
            {
                refused = true;
            }
            asset.range = reach;
            var made = asset.Snapshot();
            Check(
                refused && made.Range == reach && made.Description == "3m·4초",
                "A lure asset needs its reach and writes it into the text"
            );
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(asset);
        }
    }
}
