using System;
using System.Linq;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Editor;
using SignalHunter;
using SignalHunter.Editor;
using UnityEditor;
using UnityEngine;

public static class VerifyGameSeparation
{
    public static object Core()
    {
        int checks = 0;
        void Check(bool value, string message)
        {
            if (!value)
                throw new Exception(message);
            checks++;
        }
        var target = AssetDatabase.LoadAssetAtPath<GameSettings>(SignalHunterSetup.SettingsPath);
        target.ValidateFoundation();
        target.ValidateDataAssets();
        const string legacy = "Assets/_Project/Games/MoleHunt";
        var dependencies = AssetDatabase.GetDependencies(SignalHunterSetup.ScenePath, true);
        Check(!dependencies.Any(path => path.StartsWith(legacy + "/")), "Primary scene is independent of the legacy game");
        var presentation = AssetDatabase.LoadAssetAtPath<SignalHunterCatalog>(SignalHunterSetup.CatalogPath).presentation;
        Check(presentation.typeface && presentation.Clip("music_menu") && presentation.Icon("gold") && presentation.Panel("backdrop"),
            "Menu audio, typeface, icon and backdrop resolve from the primary catalog");
        var identity = AssetDatabase.LoadAssetAtPath<GameIdentity>(SignalHunterSetup.IdentityPath);
        identity.Validate();
        Check(identity.StorageDirectory != RecordStore.DefaultDirectory, "Separate storage");
        Check(identity.androidIdentifier == PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android),
            "Project defaults to the primary Android package");

        if (AssetDatabase.IsValidFolder(legacy))
        {
            var source = AssetDatabase.LoadAssetAtPath<GameSettings>(legacy + "/Settings/GameSettings.asset");
            Check(source && source != target && source.huntTarget != target.huntTarget, "Legacy hunt tuning is independent");
            Check(source.biomeDefinitions.SequenceEqual(target.biomeDefinitions), "Legacy biomes reuse primary definitions");
            Check(source.huntTarget.huntProfile == target.huntTarget.huntProfile && source.testBoss == target.testBoss,
                "Legacy fallback monster data uses the primary definitions");
            Check(source.attackSpells != target.attackSpells && source.attackSpells.spells.Zip(target.attackSpells.spells, (a, b) => a != b).All(x => x),
                "Each game keeps its own spell tuning");
            var legacyDependencies = AssetDatabase.GetDependencies(legacy + "/Scenes/MoleHunt_Main.unity", true);
            Check(!legacyDependencies.Any(path => path.StartsWith(SignalHunterSetup.Root + "/Presentation/")),
                "Legacy scene excludes primary menu presentation");
        }
        return new { passed = checks };
    }

    public static Task<object> Runtime() =>
        VerificationScope.RunAsync(async scope =>
        {
            int checks = 0;
            void Check(bool value, string message)
            {
                if (!value)
                    throw new Exception(message);
                checks++;
            }
            var app = scope.App;
            var front = app.GetComponent<SignalHunterApp>();
            int frame = Time.frameCount;
            await Task.Delay(150);
            Check(Time.frameCount > frame, "Player loop advances");
            if (front)
            {
                Check(ReferenceEquals(app.FrontEnd, front), "Separate front end registered");
                var identity = AssetDatabase.LoadAssetAtPath<GameIdentity>(SignalHunterSetup.IdentityPath);
                Check(identity && app.gameIdentity == identity, "Session uses the Signal Hunter identity asset");
                Check(GameIdentity.KeyOf(app.gameIdentity, "ScarePhrase") == "SignalHunter.ScarePhrase", "Voice preferences separated");
                Check(GameIdentity.StorageOf(app.gameIdentity).EndsWith("SignalHunter"), "Product storage separated");
                foreach (SignalHunterApp.Page page in Enum.GetValues(typeof(SignalHunterApp.Page)))
                {
                    front.Navigate(page);
                    Check(front.CurrentPage == page, "Navigation " + page);
                }
                front.Navigate(SignalHunterApp.Page.Home);
                front.OpenHuntMenu();
                Check(front.HuntMenuOpen, "Hunt choice opens on home");
                app.FlowHud.OpenSettings();
                app.FlowHud.OpenRecords();
                Check(front.TopMenuLayer == SignalHunterApp.MenuLayer.Records, "Records cover settings");
                front.OnBackKey();
                Check(front.TopMenuLayer == SignalHunterApp.MenuLayer.Settings && front.HuntMenuOpen,
                    "Back closes only records");
                front.OnBackKey();
                Check(front.TopMenuLayer == SignalHunterApp.MenuLayer.HuntChoice, "Back reveals the hunt choice");
                front.OnBackKey();
                front.OnBackKey();
                Check(front.TopMenuLayer == SignalHunterApp.MenuLayer.Quit && !front.MenuClear,
                    "Home back opens the quit prompt and blocks the page");
                front.OnBackKey();
                Check(front.MenuClear && front.CurrentPage == SignalHunterApp.Page.Home, "Back dismisses quit");
                front.OpenHuntMenu();
                front.BeginExploration();
            }
            else
            {
                Check(app.FrontEnd == null && app.gameIdentity, "Legacy game has no front end and its own identity");
                Check(GameIdentity.KeyOf(app.gameIdentity, "ScarePhrase") == "MoleHunt.ScarePhrase", "Legacy preference key unchanged");
                Check(GameIdentity.StorageOf(app.gameIdentity).EndsWith("MoleHunt"), "Legacy storage unchanged");
                app.FlowHud.StartGame();
            }
            Check(!app.Opening, "Exploration entry");
            app.ReturnToOpening();
            Check(app.Opening, "Exploration return");
            if (front)
                front.BeginBoss();
            else
                app.Boss.Begin();
            Check(app.Boss.Active && app.Boss.Battle != null, "Shared boss entry");
            app.Boss.Exit();
            Check(app.Opening && !app.Boss.Active, "Boss return");
            return new { game = front ? "SignalHunter" : "MoleHunt", passed = checks };
        });
}
