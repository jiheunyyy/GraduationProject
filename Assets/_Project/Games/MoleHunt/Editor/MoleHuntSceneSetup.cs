using System;
using ArHunt;
using ArHunt.Editor;
using UnityEditor;

namespace MoleHunt.Editor
{
    public static class MoleHuntSceneSetup
    {
        public const string Root = "Assets/_Project/Games/MoleHunt";
        public const string ScenePath = Root + "/Scenes/MoleHunt_Main.unity";
        public const string SettingsPath = Root + "/Settings/GameSettings.asset";
        public const string IdentityPath = Root + "/Settings/MoleHuntIdentity.asset";

        [MenuItem("Mole Hunt/Create Scene")]
        public static void CreateFromMenu() => Create();

        public static object Create()
        {
            var identity = AssetDatabase.LoadAssetAtPath<GameIdentity>(IdentityPath);
            if (!identity)
                throw new InvalidOperationException("The mole game's identity asset is required.");
            return HuntSceneSetup.Create(
                Root,
                ScenePath,
                SettingsPath,
                "Mole Hunt",
                session => session.gameIdentity = identity
            );
        }
    }
}
