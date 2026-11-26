using ArHunt.Editor;
using UnityEditor;

namespace MoleHunt.Editor
{
    public static class MoleHuntSceneSetup
    {
        public const string Root = "Assets/_Project/Games/MoleHunt";
        public const string ScenePath = Root + "/Scenes/MoleHunt_Main.unity";
        public const string SettingsPath = Root + "/Settings/GameSettings.asset";

        [MenuItem("Mole Hunt/Create Scene")]
        public static void CreateFromMenu() => Create();

        public static object Create() => HuntSceneSetup.Create(Root, ScenePath, SettingsPath, "Mole Hunt");
    }
}
