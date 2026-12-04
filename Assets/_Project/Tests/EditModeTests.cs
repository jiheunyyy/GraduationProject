using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ArHunt.Tests
{
    /// <summary>
    /// The scene the checks look at. The test runner puts an empty scene in place of the open one while tests run,
    /// so a suite opens the game's scene itself; the runner brings the previous scenes back when the run ends.
    /// </summary>
    static class GameScene
    {
        public const string Path = "Assets/_Project/Games/SignalHunter/Scenes/SignalHunter_Main.unity";

        public static void Open()
        {
            if (SceneManager.sceneCount != 1 || SceneManager.GetActiveScene().path != Path)
                EditorSceneManager.OpenScene(Path);
        }
    }

    /// <summary>
    /// The checks that need no Play mode, one test per verification entry (a failed check throws). The entries test
    /// refusals too and those log errors, so a logged error alone does not fail a test.
    /// </summary>
    public abstract class EditModeSuite
    {
        [OneTimeSetUp]
        public void OpenScene() => GameScene.Open();

        [SetUp]
        public void AllowLoggedErrors() => LogAssert.ignoreFailingMessages = true;
    }

    /// <summary>The engine's rules and data.</summary>
    [Category("EditMode")]
    public sealed class CoreTests : EditModeSuite
    {
        [Test, Order(1)]
        public void CoreRegression() => VerifyCoreRegression.Run();

        [Test, Order(2)]
        public void HuntModel() => VerifyHuntModel.Core();

        [Test, Order(3)]
        public void MonsterCombat() => VerifyMonsterCombat.Core();

        [Test, Order(4)]
        public void Portrait() => VerifyPortrait.Run();

        [Test, Order(5)]
        public void BiomeDataConnections() => VerifyBiomeDataConnections.Regression();

        [Test, Order(6)]
        public void ToolArchitecture() => VerifyToolArchitecture.Core();

        [Test, Order(7)]
        public void CoreLayering() => VerifyCoreLayering.Core();
    }

    /// <summary>Signal Hunter's rules and data.</summary>
    [Category("EditMode")]
    public sealed class SignalCoreTests : EditModeSuite
    {
        [Test, Order(1)]
        public void GameSeparation() => VerifyGameSeparation.Core();

        [Test, Order(2)]
        public void Progress() => VerifySignalProgress.Core();

        [Test, Order(3)]
        public void ContentSchema() => VerifySignalContentSchema.Core();

        [Test, Order(4)]
        public void Economy() => VerifySignalEconomy.Core();

        [Test, Order(5)]
        public void Crafting() => VerifySignalCrafting.Core();

        [Test, Order(6)]
        public void LootEquipment() => VerifySignalLootEquipment.Core();

        [Test, Order(7)]
        public void Elements() => VerifySignalElements.Core();

        [Test, Order(8)]
        public void Items() => VerifySignalItems.Core();
    }
}
