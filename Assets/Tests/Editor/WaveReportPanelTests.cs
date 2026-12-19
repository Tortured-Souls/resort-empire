using NUnit.Framework;
using ResortEmpire.NPC;
using ResortEmpire.UI;
using ResortEmpire.World;

namespace ResortEmpire.Tests
{
    public class WaveReportPanelTests
    {
        [Test]
        public void Title_SaysTheWaveIsComplete()
        {
            Assert.AreEqual("WAVE 5 COMPLETE", WaveReportPanel.TitleText(5));
        }

        [Test]
        public void NeedServedAtOnce_HadNoQueue()
        {
            Assert.AreEqual("Rooms: no queue", WaveReportPanel.ReasonText(new NeedResult(NeedType.Rooms, 1f, 0.4f)));
        }

        [Test]
        public void NeedThatWaited_ShowsHowLong()
        {
            Assert.AreEqual("Food: waited 40 s", WaveReportPanel.ReasonText(new NeedResult(NeedType.Food, 0.25f, 39.6f)));
        }

        [Test]
        public void Reputation_IsNamedAmongTheRewards()
        {
            Assert.AreEqual("+15 Reputation", WaveReportPanel.ReputationText(15));
        }

        [Test]
        public void OceanView_KeepsItsDisplayName()
        {
            Assert.AreEqual("Ocean View: waited 12 s", WaveReportPanel.ReasonText(new NeedResult(NeedType.OceanView, 0.9f, 12f)));
        }
    }
}
