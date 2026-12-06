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
        public void GuestsAreArriving_UntilTheLastOneStepsOff()
        {
            Assert.IsTrue(WaveNeedsPanel.IsArriving(WaveState.WaveIncoming, arrivalOpen: false, arrived: 0, planned: 12), "Ship sailing in.");
            Assert.IsTrue(WaveNeedsPanel.IsArriving(WaveState.WaveActive, arrivalOpen: true, arrived: 11, planned: 12));
            Assert.IsFalse(WaveNeedsPanel.IsArriving(WaveState.WaveActive, arrivalOpen: true, arrived: 12, planned: 12),
                "Everyone is ashore, even though the arrival timer still runs (SCRUM-203).");
            Assert.IsFalse(WaveNeedsPanel.IsArriving(WaveState.WaveActive, arrivalOpen: false, arrived: 9, planned: 12), "Arrival closed.");
        }

        [Test]
        public void PanelThatFits_KeepsItsSizeAndStaysInTheMiddle()
        {
            Assert.AreEqual(1f, WaveNeedsPanel.FitScale(400f, 616f));
            Assert.AreEqual(0f, WaveNeedsPanel.CenterOffset(400f, 1f, 616f));
        }

        [Test]
        public void PanelTallerThanTheColumn_ShrinksToFitBelowTheCounters()
        {
            float scale = WaveNeedsPanel.FitScale(660f, 616f);
            Assert.That(scale, Is.LessThan(1f));
            Assert.That(660f * scale, Is.EqualTo(616f).Within(0.01f));
            Assert.AreEqual(0f, WaveNeedsPanel.CenterOffset(660f, scale, 616f));
        }

        [Test]
        public void PanelThatCannotFit_StopsShrinkingAndRunsOffTheBottomNotOverTheCounters()
        {
            float scale = WaveNeedsPanel.FitScale(1000f, 600f);
            Assert.AreEqual(WaveNeedsPanel.MinScale, scale);
            float offset = WaveNeedsPanel.CenterOffset(1000f, scale, 600f);
            Assert.That(offset, Is.LessThan(0f), "Moved down.");
            Assert.That(offset + 1000f * scale / 2f, Is.EqualTo(600f / 2f).Within(0.01f), "Top edge at the top of the column.");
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
