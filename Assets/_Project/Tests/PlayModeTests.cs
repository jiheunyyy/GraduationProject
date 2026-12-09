using System;
using System.Collections;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ArHunt.Tests
{
    /// <summary>
    /// The checks that drive the running game, one test per verification entry (a failed check throws). They need
    /// the editor as well as Play mode (the verification scope, the asset database), so they are editor tests that
    /// enter Play mode themselves: a suite plays Signal Hunter's scene once, runs its entries in order in that one
    /// session (later entries check that earlier ones cleaned up), and stops Play when it ends.
    /// The tests return a Task, not an IEnumerator: the test runner stops Play after every IEnumerator test of an
    /// editor assembly, which would give each entry a session of its own.
    /// </summary>
    [Timeout(300000)]
    public abstract class PlayModeSuite
    {
        const double SettleSeconds = 5;

        [UnitySetUp]
        public IEnumerator EnterPlay()
        {
            // The entries test refusals too and those log errors: a logged error alone does not fail a test.
            LogAssert.ignoreFailingMessages = true;
            if (EditorApplication.isPlaying)
                yield break;
            GameScene.Open();
            yield return new EnterPlayMode();
            while (!Object.FindAnyObjectByType<HuntSession>())
                yield return null;
            double settled = EditorApplication.timeSinceStartup + SettleSeconds;
            while (EditorApplication.timeSinceStartup < settled)
                yield return null;
        }

        [UnityOneTimeTearDown]
        public IEnumerator ExitPlay()
        {
            if (EditorApplication.isPlaying)
                yield return new ExitPlayMode();
        }

        protected static async Task Entry(Func<Task<object>> entry) => await entry();

        protected static Task Entry(Func<object> entry)
        {
            entry();
            return Task.CompletedTask;
        }
    }

    /// <summary>The engine in a running game.</summary>
    [Category("PlayMode")]
    public sealed class RuntimeTests : PlayModeSuite
    {
        [Test, Order(1)]
        public Task HuntModel() => Entry(VerifyHuntModel.Runtime);

        [Test, Order(2)]
        public Task MonsterCombat() => Entry(VerifyMonsterCombat.Runtime);

        [Test, Order(3)]
        public Task SensorOutput() => Entry(VerifySensorOutput.Runtime);

        [Test, Order(4)]
        public Task BiomeDataConnections() => Entry(VerifyBiomeDataConnections.Run);

        [Test, Order(5)]
        public Task AppLifecycle() => Entry(VerifyAppLifecycle.Runtime);

        [Test, Order(6)]
        public Task FieldIsolation() => Entry(VerifyFieldIsolation.Runtime);

        [Test, Order(7)]
        public Task ObjectMotions() => Entry(VerifyObjectPresentationData.Motions);
    }

    /// <summary>Signal Hunter in a running game.</summary>
    [Category("PlayMode")]
    public sealed class SignalRuntimeTests : PlayModeSuite
    {
        [Test, Order(1)]
        public Task GameSeparation() => Entry(VerifyGameSeparation.Runtime);

        [Test, Order(2)]
        public Task Progress() => Entry(VerifySignalProgress.Runtime);

        [Test, Order(3)]
        public Task ProgressUi() => Entry(VerifySignalProgress.Ui);

        [Test, Order(4)]
        public Task Economy() => Entry(VerifySignalEconomy.Runtime);

        [Test, Order(5)]
        public Task Crafting() => Entry(VerifySignalCrafting.Runtime);

        [Test, Order(6)]
        public Task LootEquipment() => Entry(VerifySignalLootEquipment.Runtime);

        [Test, Order(7)]
        public Task Elements() => Entry(VerifySignalElements.Runtime);

        [Test, Order(8)]
        public Task Items() => Entry(VerifySignalItems.Runtime);

        [Test, Order(9)]
        public Task HandInput() => Entry(VerifySignalHandInput.Runtime);

        [Test, Order(10)]
        public Task BossParts() => Entry(VerifySignalBossParts.Runtime);
    }

    /// <summary>The flows that change the most state, in the order that shows what one leaves to the next.</summary>
    [Category("PlayMode")]
    public sealed class StateCleanupTests : PlayModeSuite
    {
        [Test, Order(1)]
        public Task InstallationPreview() => Entry(VerifyInstallationFlow.Preview);

        [Test, Order(2)]
        public Task InstallationFlow() => Entry(VerifyInstallationFlow.Run);

        [Test, Order(3)]
        public Task DeviceControls() => Entry(VerifyDeviceControls.Run);

        [Test, Order(4)]
        public Task BossBattle() => Entry(VerifyBossBattle.Runtime);

        [Test, Order(5)]
        public Task BossBattleMovingUi() => Entry(VerifyBossBattle.MovingUi);

        [Test, Order(6)]
        public Task BossBattleReview() => Entry(VerifyBossBattle.Review);

        [Test, Order(7)]
        public Task BiomeRetry() => Entry(VerifyBiomeRetry.Run);

        [Test, Order(8)]
        public Task GameplayData() => Entry(VerifyGameplayData.Runtime);

        [Test, Order(9)]
        public Task VoiceLifecycle() => Entry(VerifyVoiceLifecycle.Runtime);

        [Test, Order(10)]
        public Task AdaptiveLighting() => Entry(VerifyAdaptiveLighting.Live);

        [Test, Order(11)]
        public Task FieldMainLight() => Entry(VerifyFieldMainLight.Live);

        [Test, Order(12)]
        public Task EngineModels() => Entry(VerifyEngineModels.Live);

        [Test, Order(13)]
        public Task DesktopBugSweepPreview() => Entry(DesktopBugSweep.Preview);

        [Test, Order(14)]
        public Task DesktopBugSweepRun() => Entry(DesktopBugSweep.Run);

        [Test, Order(15)]
        public Task RuleConnections() => Entry(VerifyRuleConnections.Runtime);

        [Test, Order(16)]
        public Task ToolArchitecture() => Entry(VerifyToolArchitecture.Runtime);

        [Test, Order(17)]
        public Task SharedEncounters() => Entry(VerifySharedEncounters.Runtime);
    }

    /// <summary>The verification tools themselves: a scope restores what a failed entry changed.</summary>
    [Category("PlayMode")]
    public sealed class ToolingTests : PlayModeSuite
    {
        [Test, Order(1)]
        public Task VerificationTools() => Entry(VerifyVerificationTools.Runtime);
    }
}
