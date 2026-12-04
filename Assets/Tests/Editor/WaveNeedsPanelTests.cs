using NUnit.Framework;
using ResortEmpire.NPC;
using ResortEmpire.UI;
using ResortEmpire.World;

namespace ResortEmpire.Tests
{
    public class WaveNeedsPanelTests
    {
        [Test]
        public void BuildingWithoutWorker_SaysSoBeforeTheQueueState()
        {
            Assert.AreEqual("No staff · slow service", WaveNeedsPanel.StatusText(QueueState.Bottleneck, staffed: false, served: 2, total: 8));
            Assert.AreEqual("No staff · slow service", WaveNeedsPanel.StatusText(QueueState.Ok, staffed: false, served: 2, total: 8));
        }

        [Test]
        public void MissingWorker_IsNotMentionedOnceThereIsNothingLeftToFix()
        {
            Assert.IsNull(WaveNeedsPanel.StatusText(QueueState.Satisfied, staffed: false, served: 6, total: 8), "Queue cleared.");
            Assert.IsNull(WaveNeedsPanel.StatusText(QueueState.Ok, staffed: false, served: 8, total: 8), "All units served.");
        }

        [Test]
        public void StaffedBuilding_ShowsItsQueueState()
        {
            Assert.IsNull(WaveNeedsPanel.StatusText(QueueState.Ok, staffed: true, served: 2, total: 8), "A calm row has no second line.");
            Assert.AreEqual("Queue growing", WaveNeedsPanel.StatusText(QueueState.Bottleneck, staffed: true, served: 2, total: 8));
            Assert.AreEqual("Catching up", WaveNeedsPanel.StatusText(QueueState.Recovering, staffed: true, served: 2, total: 8));
            Assert.IsNull(WaveNeedsPanel.StatusText(QueueState.Satisfied, staffed: true, served: 2, total: 8), "Green is enough.");
        }

        [Test]
        public void RecoveringLooksDifferentFromBottleneckAndFromCleared()
        {
            Assert.AreNotEqual(WaveNeedsPanel.ColorOf(QueueState.Bottleneck), WaveNeedsPanel.ColorOf(QueueState.Recovering));
            Assert.AreNotEqual(WaveNeedsPanel.ColorOf(QueueState.Satisfied), WaveNeedsPanel.ColorOf(QueueState.Recovering));
        }

        [Test]
        public void ForecastBoard_ShowsOnlyWhileAWaveCanStart_AndHandsOverToTheNeedsPanel()
        {
            foreach (WaveState state in System.Enum.GetValues(typeof(WaveState)))
            {
                Assert.AreEqual(WaveRules.Allows(state, WaveAction.StartWave), WaveForecastPanel.IsShownIn(state), state.ToString());
                Assert.IsFalse(WaveForecastPanel.IsShownIn(state) && WaveNeedsPanel.IsShownIn(state), $"{state}: both boards at once");
            }

            Assert.IsTrue(WaveForecastPanel.IsShownIn(WaveState.AwaitingWave));
        }

        [Test]
        public void Panel_LivesFromTheShipSailingInUntilTheReport()
        {
            Assert.IsFalse(WaveNeedsPanel.IsShownIn(WaveState.AwaitingWave));
            Assert.IsTrue(WaveNeedsPanel.IsShownIn(WaveState.WaveIncoming));
            Assert.IsTrue(WaveNeedsPanel.IsShownIn(WaveState.WaveActive));
            Assert.IsTrue(WaveNeedsPanel.IsShownIn(WaveState.WavePaused));
            Assert.IsTrue(WaveNeedsPanel.IsShownIn(WaveState.WaveResolving));
            Assert.IsFalse(WaveNeedsPanel.IsShownIn(WaveState.WaveComplete));
            Assert.IsFalse(WaveNeedsPanel.IsShownIn(WaveState.Upgrade));
        }

        [Test]
        public void OnlyOceanView_StandsOutAsPremium()
        {
            Assert.IsTrue(WaveNeedsPanel.IsPremium(NeedType.OceanView));
            Assert.IsFalse(WaveNeedsPanel.IsPremium(NeedType.Rooms));
            Assert.IsFalse(WaveNeedsPanel.IsPremium(NeedType.Relax));
        }
    }
}
