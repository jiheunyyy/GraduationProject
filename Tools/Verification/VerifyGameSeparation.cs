using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Editor;
using MoleHunt.Editor;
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
        var source = AssetDatabase.LoadAssetAtPath<GameSettings>(MoleHuntSceneSetup.SettingsPath);
        var target = AssetDatabase.LoadAssetAtPath<GameSettings>(SignalHunterSetup.SettingsPath);
        Check(source && target && source != target, "Separate settings assets");
        target.ValidateFoundation();
        target.ValidateDataAssets();
        checks++;
        foreach (var path in AssetDatabase.GetDependencies(SignalHunterSetup.SettingsPath, true))
        {
            var asset = AssetDatabase.LoadMainAssetAtPath(path);
            if (
                asset is ScriptableObject
                && (path.StartsWith("Assets/_Project/Engine/") || path.StartsWith("Assets/_Project/Games/MoleHunt/"))
            )
                throw new Exception("Shared mutable balance asset: " + path);
        }
        checks++;
        Check(
            source.huntTarget != target.huntTarget && source.testBoss != target.testBoss,
            "Separate monster definitions"
        );
        Check(
            source.huntTarget.huntProfile != target.huntTarget.huntProfile
                && source.testBoss.combatProfile != target.testBoss.combatProfile,
            "Separate profiles"
        );
        Check(
            source.attackSpells != target.attackSpells
                && source.attackSpells.spells.Zip(target.attackSpells.spells, (a, b) => a != b).All(x => x),
            "Separate spell balance"
        );
        var identity = AssetDatabase.LoadAssetAtPath<ArHunt.GameIdentity>(SignalHunterSetup.IdentityPath);
        identity.Validate();
        Check(identity.StorageDirectory != RecordStore.DefaultDirectory, "Separate storage");
        Check(
            identity.androidIdentifier
                != PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android),
            "Separate Android package"
        );
        Check(
            File.Exists(SignalHunterSetup.ScenePath) && File.Exists(MoleHuntSceneSetup.ScenePath),
            "Both scenes present"
        );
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
                Check(app.gameIdentity == front.identity, "Product identity bound before session initialization");
                Check(app.PreferenceKey("ScarePhrase") == "SignalHunter.ScarePhrase", "Voice preferences separated");
                Check(app.StorageDirectory.EndsWith("SignalHunter"), "Product storage separated");
                foreach (SignalHunterApp.Page page in Enum.GetValues(typeof(SignalHunterApp.Page)))
                {
                    front.Navigate(page);
                    Check(front.CurrentPage == page, "Navigation " + page);
                }
                front.Navigate(SignalHunterApp.Page.Home);
                front.OpenHuntMenu();
                Check(front.HuntMenuOpen, "Hunt choice opens on home");
                front.BeginExploration();
            }
            else
            {
                Check(app.FrontEnd == null && !app.gameIdentity, "Legacy front end unchanged");
                Check(app.PreferenceKey("ScarePhrase") == "MoleHunt.ScarePhrase", "Legacy preference key unchanged");
                Check(app.StorageDirectory == RecordStore.DefaultDirectory, "Legacy storage unchanged");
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
