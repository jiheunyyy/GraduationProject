using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Core;
using ArHunt.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class VerifyGameplayData
{
    public static object Core()
    {
        var checks = new List<string>();
        var objects = new List<Object>();
        void Check(bool ok, string name)
        {
            if (!ok)
                throw new Exception(name);
            checks.Add(name);
        }
        T Clone<T>(T source)
            where T : Object
        {
            var clone = Object.Instantiate(source);
            objects.Add(clone);
            return clone;
        }
        var settings = VerificationScope.Settings;
        try
        {
            var item = Clone(settings.itemLoadout.supplies[0].item);
            item.duration = 7;
            item.id = "new-freeze";
            var loadout = Clone(settings.itemLoadout);
            loadout.supplies = new[]
            {
                new ItemSupply { item = item, count = 4 },
            };
            var inventory = loadout.CreateInventory();
            Check(
                inventory.Count(item.id) == 4
                    && inventory.Items[0].Duration == 7
                    && inventory.Items[0].Description.Contains("7"),
                "Item quantity, duration and description come from assets"
            );
            item.duration = 9;
            loadout.supplies[0].count = 2;
            Check(
                inventory.Count(item.id) == 4
                    && inventory.Items[0].Duration == 7
                    && loadout.CreateInventory().Items[0].Duration == 9,
                "Existing inventory retains its snapshot"
            );
            var q = Clone(settings.questDatabase.quests.First(x => x.condition == QuestKind.TrustedMyGut));
            q.id = "test-sensor";
            q.points = 0;
            q.experience = 42;
            q.requiredCount = 2;
            q.description = "센서 {count}회";
            var db = Clone(settings.questDatabase);
            db.quests = new[] { q };
            db.questsPerRound = 1;
            db.capturePoints = 12;
            db.captureExperience = 8;
            var set = QuestSet.Select(new QuestCapabilities { SensorsAllowed = true }, 3, database: db);
            Check(
                set.Quests.Length == 1 && set.Quests[0].Description == "센서 2회",
                "Quest selection and target text use data"
            );
            var events = new RoundEventLog("test");
            events.Record(1, RoundEventKind.SensorEntered, RoundEventSource.System);
            Check(!QuestJudge.Evaluate(set, events, false)[0].Achieved, "Target count is not hardcoded to one");
            events.Record(2, RoundEventKind.SensorEntered, RoundEventSource.System);
            var score = RoundScore.Compute(set, events, false, database: db);
            Check(
                score.Total == 0 && score.Experience == 42,
                "XP-only quest awards independently of points and capture"
            );
            var won = RoundScore.Compute(set, events, true, database: db);
            Check(won.Total == 12 && won.Experience == 50, "Capture rewards and quest XP sum separately");
            var record = RoundRecord.From("test", events, won, 1, 3, "touch", 1, DateTimeOffset.Now);
            var restored = JsonUtility.FromJson<RoundRecord>(JsonUtility.ToJson(record));
            Check(
                restored.experience == 50 && restored.quests[0].experience == 42 && restored.quests[0].id == q.id,
                "XP and quest identity survive save serialization"
            );
            var legacy = JsonUtility.FromJson<RoundRecord>("{\"roundId\":\"old\",\"total\":100}");
            Check(legacy.experience == 0 && legacy.total == 100, "Old records retain points without inventing XP");
            q.requiresCapture = true;
            q.experience = 99;
            Check(
                RoundScore.Compute(set, events, false, database: db).Experience == 42,
                "Selected quests retain reward and condition snapshot"
            );
            var next = QuestSet.Select(new QuestCapabilities { SensorsAllowed = true }, 3, database: db);
            Check(
                RoundScore.Compute(next, events, false, database: db).Experience == 0,
                "Capture requirement is data-driven"
            );
            q.enabledForSelection = false;
            Check(
                QuestSet.Select(new QuestCapabilities { SensorsAllowed = true }, 3, database: db).Quests.Length == 0,
                "Quest can be disabled in data"
            );
            var hand = Clone(settings.handRecognition);
            hand.minimumConfidence = .95f;
            hand.holdSeconds = .1f;
            var input = hand.CreateInput();
            Check(
                input.Observe("Closed_Fist", .9f, 0) == HandSign.None
                    && input.Observe("Closed_Fist", .9f, .2) == HandSign.None,
                "Configured confidence rejects low samples"
            );
            input.Observe("Closed_Fist", 1, .3);
            Check(input.Observe("Closed_Fist", 1, .41) == HandSign.Rock, "Configured hold time controls recognition");
            var spell = Clone(settings.attackSpells.spells[0]);
            spell.presentation.color = Color.magenta;
            spell.presentation.seconds = 2;
            var snapshot = spell.CreateSnapshot();
            spell.presentation.color = Color.green;
            Check(
                snapshot.Presentation.color == Color.magenta && snapshot.Presentation.seconds == 2,
                "Spell presentation is copied with battle data"
            );
            return new { passed = checks.Count, checks };
        }
        finally
        {
            foreach (var o in objects)
                Object.DestroyImmediate(o);
        }
    }

    public static Task<object> Runtime() =>
        VerificationScope.RunAsync(async scope =>
        {
            var app = Object.FindAnyObjectByType<HuntSession>();
            app.ReturnToOpening();
            await Task.Delay(100);
            var original = app.settings.attackSpells;
            var db = scope.Own(Object.Instantiate(original));
            var spell = scope.Own(Object.Instantiate(original.spells.First(s => s.sequence.Length == 1)));
            db.spells = new[] { spell };
            // A spell with a flipbook sheet plays it over the target (every Signal Hunter spell); one without draws
            // the plain ray. Either way it is the spell's own data that decides what is shown and for how long.
            bool flipbook = spell.presentation.HasEffect;
            spell.presentation.color = Color.magenta;
            spell.presentation.startWidth = .08f;
            spell.presentation.endWidth = .12f;
            spell.presentation.seconds = 1;
            // Longer than the 0.8 s a sheet plays by default.
            spell.presentation.effectSeconds = 1.4f;
            try
            {
                app.settings.attackSpells = db;
                app.Boss.SendMessage("OnApplicationFocus", true);
                app.Boss.Begin();
                await Task.Delay(100);
                app.Boss.Recognize(spell.sequence[0]);
                if (!app.Boss.Attack())
                    throw new Exception("Attack not available");
                if (flipbook)
                {
                    var effect = Object
                        .FindObjectsByType<MeshRenderer>()
                        .FirstOrDefault(r => r.name == "Spell flipbook" && r.gameObject.activeInHierarchy);
                    if (!effect)
                        throw new Exception("A spell with a sheet shows no flipbook");
                    if (Object.FindObjectsByType<LineRenderer>().Any(r => r.name == "Test spell ray" && r.enabled))
                        throw new Exception("A spell with a sheet also draws the ray");
                    if (effect.sharedMaterial.mainTexture != spell.presentation.effectSheet)
                        throw new Exception("Spell renderer ignores the sheet");
                    var cell = effect.sharedMaterial.mainTextureScale;
                    if (
                        Mathf.Abs(cell.x - 1f / spell.presentation.effectColumns) > .001f
                        || Mathf.Abs(cell.y - 1f / spell.presentation.effectRows) > .001f
                    )
                        throw new Exception("Spell renderer ignores the sheet's columns and rows");
                    await Task.Delay(1000);
                    if (!effect.gameObject.activeInHierarchy)
                        throw new Exception("Spell lifetime stayed at the default");
                    await Task.Delay(900);
                    if (effect.gameObject.activeInHierarchy)
                        throw new Exception("Spell did not expire");
                    var shown = new[]
                    {
                        "Spell sheet, columns and rows drive the flipbook; no ray is drawn",
                        "Custom lifetime exceeds the default",
                        "Custom lifetime expires",
                    };
                    return new { passed = shown.Length, checks = shown };
                }
                var beam = Object.FindObjectsByType<LineRenderer>().First(r => r.name == "Test spell ray");
                if (
                    beam.sharedMaterial.GetColor("_BaseColor") != Color.magenta
                    || Mathf.Abs(beam.startWidth - .08f) > .001f
                    || Mathf.Abs(beam.endWidth - .12f) > .001f
                )
                    throw new Exception("Spell renderer ignores data");
                await Task.Delay(350);
                if (!beam.enabled)
                    throw new Exception("Spell lifetime stayed hardcoded");
                await Task.Delay(800);
                if (beam.enabled)
                    throw new Exception("Spell did not expire");
                var checks = new[]
                {
                    "Spell color and widths drive renderer",
                    "Custom lifetime exceeds old default",
                    "Custom lifetime expires",
                };
                return new { passed = checks.Length, checks };
            }
            finally
            {
                app.Boss.Exit();
                app.settings.attackSpells = original;
            }
        });
}
