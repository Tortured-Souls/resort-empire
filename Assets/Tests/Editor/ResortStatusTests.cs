using NUnit.Framework;
using ResortEmpire.UI;
using ResortEmpire.World;

namespace ResortEmpire.Tests
{
    /// <summary>Edit Mode tests for the resort status on the main screen (SCRUM-185).</summary>
    public class ResortStatusTests
    {
        [Test]
        public void AwaitingWave_IsReadyForGuests()
        {
            Assert.AreEqual(HudController.ReadyForGuests, HudController.StatusFor(WaveState.AwaitingWave));
        }

        [TestCase(WaveState.WaveIncoming)]
        [TestCase(WaveState.WaveActive)]
        [TestCase(WaveState.WaveResolving)]
        [TestCase(WaveState.WaveComplete)]
        [TestCase(WaveState.Upgrade)]
        [TestCase(WaveState.WavePaused)]
        public void EveryOtherState_IsWaveInProgress(WaveState state)
        {
            Assert.AreEqual(HudController.WaveInProgress, HudController.StatusFor(state));
        }
    }
}
