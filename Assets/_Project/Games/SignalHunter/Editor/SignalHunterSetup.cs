using System;
using ArHunt;
using ArHunt.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace SignalHunter.Editor
{
    public static class SignalHunterSetup
    {
        public const string Root = "Assets/_Project/Games/SignalHunter";
        public const string ScenePath = Root + "/Scenes/SignalHunter_Main.unity";
        public const string SettingsPath = Root + "/Settings/GameSettings.asset";
        public const string IdentityPath = Root + "/Settings/SignalHunterIdentity.asset";

        public const string CatalogPath = Root + "/Settings/Catalog.asset";

        [MenuItem("Signal Hunter/Create Scene")]
        public static void Create()
        {
            var identity = AssetDatabase.LoadAssetAtPath<GameIdentity>(IdentityPath);
            var catalog = AssetDatabase.LoadAssetAtPath<SignalHunterCatalog>(CatalogPath);
            if (!identity || !catalog || !AssetDatabase.LoadAssetAtPath<GameSettings>(SettingsPath))
                throw new InvalidOperationException("Signal Hunter settings, identity and catalog are required.");
            HuntSceneSetup.Create(Root, ScenePath, SettingsPath, "Signal Hunter", session =>
            {
                session.gameIdentity = identity;
                var front = session.gameObject.AddComponent<SignalHunterApp>();
                front.session = session;
                front.identity = identity;
                front.catalog = catalog;
            });
        }

        [MenuItem("Signal Hunter/Open Game")]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play first.");
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }
    }
}
