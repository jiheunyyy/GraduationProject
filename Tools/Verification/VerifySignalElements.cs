using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Core;
using ArHunt.Editor;
using SignalHunter;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class VerifySignalElements
{
    const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    static readonly ElementMatchup[] Relations =
    {
        new ElementMatchup("fire", "ice", 1.5),
        new ElementMatchup("fire", "earth", .5),
        new ElementMatchup("ice", "fire", .5),
    };

    public static object Core() =>
        VerificationScope.Run(
            () => new VerificationScope(),
            scope =>
            {
                int checks = 0;
                void Check(bool ok, string label)
                {
                    if (!ok)
                        throw new Exception(label);
                    checks++;
                }
                void Close(double actual, double expected, string label) =>
                    Check(Math.Abs(actual - expected) < .000001, label);
                void Reject(Action action, string label)
                {
                    bool rejected = false;
                    try
                    {
                        action();
                    }
                    catch (ArgumentException)
                    {
                        rejected = true;
                    }
                    catch (InvalidOperationException)
                    {
                        rejected = true;
                    }
                    Check(rejected, label);
                }
                var slots = new[]
                {
                    new ArmorElementSlot("ice"),
                    new ArmorElementSlot("earth"),
                    new ArmorElementSlot(null),
                };
                var elements = new BattleElements("fire", Relations, slots);
                Close(elements.Incoming(), 1, "Three independent slots average 1.5, 0.5, 1");
                Close(elements.Outgoing("ice"), .5, "Attack to monster uses directional relation");
                Close(elements.Outgoing("earth"), 1, "Missing reverse relation is neutral");
                Close(elements.Outgoing(null), 1, "Neutral spell is neutral");
                Close(elements.Incoming("unknown"), 1, "Unknown attack is neutral");
                Close(
                    new BattleElements(
                        "fire",
                        Relations,
                        new[]
                        {
                            new ArmorElementSlot("ice"),
                            new ArmorElementSlot(null),
                            new ArmorElementSlot("unknown"),
                        }
                    ).Incoming(),
                    7d / 6,
                    "Empty and unknown slots stay in divisor"
                );
                var weighted = new[]
                {
                    new ArmorElementSlot("ice", 2),
                    new ArmorElementSlot("earth", 1),
                    new ArmorElementSlot(null, 1),
                };
                Close(
                    new BattleElements("fire", Relations, weighted, ArmorElementAggregation.WeightedAverage).Incoming(),
                    1.125,
                    "Configured weighted average"
                );
                Close(
                    new BattleElements("fire", Relations, weighted).Incoming(),
                    1,
                    "Average ignores authored weights"
                );
                Close(
                    new BattleElements(
                        "fire",
                        Relations,
                        new[] { new ArmorElementSlot("ice", 0) },
                        ArmorElementAggregation.WeightedAverage
                    ).Incoming(),
                    1,
                    "All zero weights neutral"
                );
                Close(
                    new BattleElements("fire", Relations, Array.Empty<ArmorElementSlot>()).Incoming(),
                    1,
                    "No registered slots neutral"
                );
                Close(
                    new BattleElements("fire", Array.Empty<ElementMatchup>(), slots).Incoming(),
                    1,
                    "Empty relation table neutral"
                );
                Close(new BattleElements(null, Relations, slots).Outgoing("fire"), 1, "Neutral monster defence");
                Close(
                    new BattleElements(null, Relations, slots).Incoming("fire"),
                    1,
                    "Explicit attack element works on neutral monster"
                );
                var mutable = (ElementMatchup[])Relations.Clone();
                var copy = new BattleElements("fire", mutable, slots);
                mutable[2] = new ElementMatchup("ice", "fire", 9);
                slots[0] = new ArmorElementSlot(null);
                Close(copy.Outgoing("ice"), .5, "Relation changes cannot alter snapshot");
                Close(copy.Incoming(), 1, "Slot changes cannot alter snapshot");
                Reject(
                    () => new BattleElements("fire", Relations, new[] { new ArmorElementSlot(null, -1) }),
                    "Negative weight rejected"
                );
                Reject(
                    () => new BattleElements("fire", Relations, new[] { new ArmorElementSlot(null, double.NaN) }),
                    "NaN weight rejected"
                );
                Reject(
                    () => new BattleElements("fire", Relations, slots, (ArmorElementAggregation)99),
                    "Unknown strategy rejected"
                );
                Reject(
                    () => new BattleElements("fire", new[] { new ElementMatchup("a", "b", 0) }, slots),
                    "Invalid multiplier rejected"
                );
                Reject(
                    () => new BattleElements("fire", Relations.Concat(Relations), slots),
                    "Duplicate relation rejected"
                );
                var outgoing = new BattleElements("ice", Relations, Array.Empty<ArmorElementSlot>());
                var battle = Battle(outgoing, "fire", 3, 1.5f, 50, 3);
                battle.Add(HandSign.Rock);
                Check(battle.PreviewDamage == 5, "Preview reflects outgoing element");
                battle.Attack(BossPart.Body);
                Check(
                    battle.LastDamage == 7 && battle.LastAttackElementMultiplier == 1.5,
                    "Part and element round only once"
                );
                var miss = Battle(outgoing, "fire", 3, 1.5f, 0, 40);
                miss.Add(HandSign.Rock);
                miss.Attack(BossPart.Miss);
                Check(miss.LastDamage == 0, "Miss stays zero with elemental advantage");
                var armour = new BattleElements("fire", Relations, new[] { new ArmorElementSlot("ice") });
                var hit = Battle(armour, null, 1, 1, 50, 3);
                Receive(hit, true);
                Check(
                    hit.LastReceivedDamage == 2 && hit.PlayerHealth == 198,
                    "Defence and incoming element round once"
                );
                var dodged = Battle(armour, null, 1, 1, 0, 40);
                Receive(dodged, false);
                Check(dodged.LastReceivedDamage == 0 && dodged.PlayerHealth == 200, "Dodge stays zero");
                var immune = Battle(armour, null, 1, 1, 100, 40);
                Receive(immune, true);
                Check(immune.LastReceivedDamage == 0, "Full damage reduction remains zero");
                var pattern = Battle(armour, null, 1, 1, 0, 40, "ice");
                Receive(pattern, true);
                Check(pattern.LastReceivedDamage == 40, "Pattern element overrides monster element");
                Check(
                    BattleElements.Damage(int.MaxValue, double.MaxValue) == int.MaxValue,
                    "Extreme damage safely saturates"
                );
                var settings = scope.Own(
                    Object.Instantiate(
                        AssetDatabase.LoadAssetAtPath<GameSettings>(SignalHunter.Editor.SignalHunterSetup.SettingsPath)
                    )
                );
                var catalog = scope.Own(
                    Object.Instantiate(
                        AssetDatabase.LoadAssetAtPath<SignalHunterCatalog>(
                            SignalHunter.Editor.SignalHunterContentSetup.Path + "/Catalog.asset"
                        )
                    )
                );
                var slot = scope.Own(ScriptableObject.CreateInstance<EquipmentSlotDefinition>());
                slot.id = "test_slot";
                slot.displayName = "test";
                slot.elementWeight = -1;
                catalog.equipmentSlots = new[] { slot };
                Reject(() => catalog.Validate(settings), "Catalog rejects invalid weight");
                slot.elementWeight = 1;
                catalog.armorElementAggregation = (ArmorElementAggregation)99;
                Reject(() => catalog.Validate(settings), "Catalog rejects invalid strategy");
                catalog.armorElementAggregation = ArmorElementAggregation.Average;
                var boss = scope.CopyMonster(catalog.bosses[0].boss);
                catalog.bosses[0].boss = boss;
                boss.combatProfile.attacks[0].elementId = "missing_element";
                Reject(() => catalog.Validate(settings), "Catalog rejects unregistered pattern element");
                return new { passed = checks };
            }
        );

    static BossBattle Battle(
        BattleElements elements,
        string spellElement,
        int damage,
        float part,
        float reduction,
        int incoming,
        string attackElement = null
    )
    {
        var rules = new BossBattleRules
        {
            elements = elements,
            counterattacks = true,
            bossHealth = 1000,
            playerHealth = 200,
            damageReductionPercent = reduction,
            maximumCombo = 5,
            attackSeconds = .1f,
            resultSeconds = .1f,
            parts = new[]
            {
                new MonsterPartRule { part = BossPart.Body, multiplier = part },
            },
            attacks = new[]
            {
                new MonsterAttackRule { damage = incoming, elementId = attackElement },
            },
        };
        var spell = new AttackSpell(
            "test",
            "test",
            damage,
            new SpellPresentation(),
            SpellAcquisition.Level,
            1,
            spellElement,
            HandSign.Rock
        );
        return new BossBattle(rules, 1, new AttackSpellCatalog(new[] { spell }));
    }

    static void Receive(BossBattle battle, bool hit)
    {
        battle.Add(HandSign.Rock);
        battle.Attack(BossPart.Body);
        battle.Tick(10, DodgeDirection.Left);
        battle.Tick(
            10,
            hit ? battle.BossDirection
                : battle.BossDirection == DodgeDirection.Left ? DodgeDirection.Right
                : DodgeDirection.Left
        );
    }

    public static Task<object> Runtime() =>
        VerificationScope.RunAsync(async scope =>
        {
            int checks = 0;
            void Check(bool ok, string label)
            {
                if (!ok)
                    throw new Exception(label);
                checks++;
            }
            void Close(double actual, double expected, string label) =>
                Check(Math.Abs(actual - expected) < .000001, label);
            var app = scope.App;
            var front = app.GetComponent<SignalHunterApp>();
            if (!front)
                throw new Exception("Signal Hunter required");
            var previous = front.Progress;
            var oldCatalog = front.catalog;
            var oldSelect = app.SelectMonster;
            var oldSpells = app.settings.attackSpells;
            var property = typeof(SignalHunterApp).GetProperty("Progress");
            string dir = Path.GetFullPath(Path.Combine("Temp", "ElementRuntime", Guid.NewGuid().ToString("N")));
            Directory.CreateDirectory(dir);
            scope.Defer(() =>
            {
                if (Directory.Exists(dir))
                    Directory.Delete(dir, true);
            });
            var catalog = scope.Own(Object.Instantiate(oldCatalog));
            ElementDefinition Element(string id)
            {
                var e = scope.Own(ScriptableObject.CreateInstance<ElementDefinition>());
                e.id = id;
                e.displayName = id;
                return e;
            }
            var fire = Element("test_fire");
            var ice = Element("test_ice");
            var earth = Element("test_earth");
            catalog.elements = catalog.elements.Concat(new[] { fire, ice, earth }).ToArray();
            catalog.relations = new[]
            {
                new ElementRelation
                {
                    attacker = fire,
                    defender = ice,
                    strong = true,
                },
                new ElementRelation
                {
                    attacker = fire,
                    defender = earth,
                    strong = false,
                },
                new ElementRelation
                {
                    attacker = ice,
                    defender = fire,
                    strong = false,
                },
                new ElementRelation
                {
                    attacker = earth,
                    defender = ice,
                    strong = true,
                },
            };
            catalog.strongMultiplier = 1.5f;
            catalog.weakMultiplier = .5f;
            catalog.armorElementAggregation = ArmorElementAggregation.Average;
            EquipmentSlotDefinition Slot(string id)
            {
                var s = scope.Own(ScriptableObject.CreateInstance<EquipmentSlotDefinition>());
                s.id = id;
                s.displayName = id;
                return s;
            }
            // The shipped equipment references the real body slot asset; reuse it (read-only here) so that item stays registered.
            var head = Slot("head");
            var body = catalog.equipmentSlots.FirstOrDefault(s => s && s.id == "body") ?? Slot("body");
            var feet = Slot("feet");
            // The shipped weapon slot stays registered (its weight is 0, so it takes no part in the armour element).
            catalog.equipmentSlots = new[] { head, body, feet }
                .Concat(catalog.equipmentSlots.Where(s => s && s.id != "body"))
                .ToArray();
            var template = catalog.items.First(i => i.kind == ItemKind.Equipment);
            var hat = scope.Own(Object.Instantiate(template));
            hat.id = "test_hat";
            hat.equipmentSlot = head;
            hat.element = ice;
            hat.bonusHealth = 0;
            hat.damageReductionPercent = 25;
            var vest = scope.Own(Object.Instantiate(template));
            vest.id = "test_vest";
            vest.equipmentSlot = body;
            vest.element = earth;
            vest.bonusHealth = 0;
            vest.damageReductionPercent = 0;
            catalog.items = catalog.items.Concat(new[] { hat, vest }).ToArray();
            var boss = scope.CopyMonster(catalog.bosses[0].boss);
            catalog.bosses[0].boss = boss;
            catalog.bosses[0].element = fire;
            boss.combatProfile.attacks = new[] { new MonsterAttackRule { damage = 40 } };
            boss.combatProfile.parts.First(p => p.part == BossPart.Body).multiplier = 1;
            var target = scope.CopyMonster(catalog.monsters[0].monster);
            catalog.monsters[0].monster = target;
            catalog.monsters[0].element = fire;
            target.combatProfile.parts.First(p => p.part == BossPart.Body).multiplier = 1;
            var spell = scope.Own(
                Object.Instantiate(
                    oldSpells.spells.First(s => s.sequence.Length == 1 && s.sequence[0] == HandSign.Rock)
                )
            );
            spell.damage = 18;
            spell.elementId = ice.id;
            var spells = scope.Own(Object.Instantiate(oldSpells));
            spells.spells = spells.spells.Select(s => s.id == spell.id ? spell : s).ToArray();
            scope.Defer(() =>
            {
                front.VerificationMode = true;
                if (app.Boss.Active)
                    app.Boss.Exit();
                front.catalog = oldCatalog;
                property.SetValue(front, previous);
                app.SelectMonster = oldSelect;
                app.settings.attackSpells = oldSpells;
            });
            var seed = new PlayerProgressData();
            seed.inventory.items.Add(new OwnedQuantity { id = hat.id, quantity = 1 });
            seed.inventory.items.Add(new OwnedQuantity { id = vest.id, quantity = 1 });
            File.WriteAllText(Path.Combine(dir, "progress.json"), JsonUtility.ToJson(seed));
            var store = new ProgressStore(dir, catalog.levelThresholds, catalog.baseHealth, catalog.healthPerLevel);
            front.catalog = catalog;
            property.SetValue(front, store);
            front.VerificationMode = false;
            app.settings.attackSpells = spells;
            app.SelectMonster = (grid, rng) => target;
            var validation = scope.Own(Object.Instantiate(app.settings));
            validation.huntTarget = target;
            catalog.Validate(validation);
            app.Boss.SendMessage("OnApplicationFocus", true);
            app.Boss.SendMessage("OnApplicationPause", false);
            await Task.Delay(100);
            front.Navigate(SignalHunterApp.Page.Inventory);
            Check(
                front.Equip(head.id, hat.id) == EquipStatus.Completed
                    && front.Equip(body.id, vest.id) == EquipStatus.Completed,
                "Equip three-slot test loadout with empty feet"
            );
            Check(front.BeginStage(1), "Boss entry with element rules");
            var battle = app.Boss.Battle;
            battle.Add(HandSign.Rock);
            Check(battle.PreviewDamage == 9, "Real spell preview uses element against boss");
            battle.Attack(BossPart.Body);
            Check(
                battle.LastDamage == 9 && battle.LastAttackElementMultiplier == .5,
                "Real outgoing damage uses catalog"
            );
            battle.Tick(10, DodgeDirection.Left);
            Close(battle.IncomingElementMultiplier, 1, "Three-slot average including empty slot");
            battle.Tick(10, battle.BossDirection);
            Check(battle.LastReceivedDamage == 30, "Actual boss attack combines element and defence");
            catalog.strongMultiplier = 2;
            catalog.weakMultiplier = .25f;
            hat.element = null;
            catalog.bosses[0].element = ice;
            head.elementWeight = 10;
            Close(battle.IncomingElementMultiplier, 1, "Active loadout and table snapshot stays fixed");
            battle.Tick(10, DodgeDirection.Left);
            battle.Add(HandSign.Rock);
            Close(battle.SpellElementMultiplier, .5, "Active monster and spell snapshot stays fixed");
            catalog.strongMultiplier = 1.5f;
            catalog.weakMultiplier = .5f;
            hat.element = ice;
            catalog.bosses[0].element = fire;
            head.elementWeight = 1;
            app.Boss.Exit();
            front.Navigate(SignalHunterApp.Page.Inventory);
            // No explicit retry here: a normal entry/exit must not leave a failed write hidden by the fixture.
            Check(!front.Progress.HasUnsaved, "Entry/exit saved before loadout edit: " + front.Progress.LastError);
            var unequip = front.Equip(body.id, null);
            Check(
                unequip == EquipStatus.Completed,
                "Body unequipped between battles: " + unequip + " / " + front.Progress.LastError
            );
            Check(front.BeginStage(1), "Second entry after unequip");
            battle = app.Boss.Battle;
            Receive(battle, true);
            Close(battle.IncomingElementMultiplier, 7d / 6, "Empty body remains neutral in divisor");
            Check(battle.LastReceivedDamage == 35, "Unequip affects next encounter only");
            app.Boss.Exit();
            front.Navigate(SignalHunterApp.Page.Inventory);
            front.Equip(body.id, vest.id);
            boss.combatProfile.attacks[0].elementId = earth.id;
            Check(front.BeginStage(1), "Pattern override entry");
            battle = app.Boss.Battle;
            Receive(battle, true);
            Close(battle.IncomingElementMultiplier, 7d / 6, "Pattern uses its own attack element");
            Check(battle.LastReceivedDamage == 35, "Pattern override used by actual hit");
            app.Boss.Exit();
            boss.combatProfile.attacks[0].elementId = null;
            catalog.armorElementAggregation = ArmorElementAggregation.WeightedAverage;
            head.elementWeight = 2;
            Check(front.BeginStage(1), "Weighted mode entry");
            battle = app.Boss.Battle;
            Receive(battle, true);
            Close(battle.IncomingElementMultiplier, 1.125, "Catalog strategy and slot weights connected");
            Check(battle.LastReceivedDamage == 34, "Weighted hit rounds once");
            app.Boss.Exit();
            app.BeginScanning();
            app.Restart();
            Check(app.StartRound(), "Normal hunt begins");
            typeof(HuntRound).GetMethod("Finish", Private).Invoke(app.Round, new object[] { true });
            var timer = System.Diagnostics.Stopwatch.StartNew();
            while (!app.Boss.Active || !app.Boss.Captured)
            {
                if (timer.ElapsedMilliseconds > 5000)
                    throw new Exception("Capture timeout");
                await Task.Delay(20);
            }
            battle = app.Boss.Battle;
            battle.Add(HandSign.Rock);
            battle.Attack(BossPart.Body);
            Check(
                battle.LastDamage == 9 && !battle.Counterattacks,
                "Captured monster shares outgoing element system without counterattack"
            );
            front.VerificationMode = true;
            app.Boss.Exit();
            return new { passed = checks };
        });
}
