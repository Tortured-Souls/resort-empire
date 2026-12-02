using NUnit.Framework;
using ResortEmpire.World;

namespace ResortEmpire.Tests
{
    public class BuildingPlotSignTests
    {
        [Test]
        public void LockedPlot_OnlySaysAfterWhichWaveItOpens()
        {
            Assert.AreEqual("After wave 3", BuildingPlot.SignText(PlotState.Locked, "Pool", 3, 1200));
        }

        [TestCase(PlotState.Available)]
        [TestCase(PlotState.NotAffordable)]
        public void OpenPlot_ShowsTheNameAndThePriceInCoins(PlotState state)
        {
            string text = BuildingPlot.SignText(state, "Pool", 3, 1200);

            StringAssert.StartsWith("Pool\n", text);
            StringAssert.Contains($"{1200:N0} coins", text);
            StringAssert.DoesNotContain("wave", text);
        }

        [Test]
        public void BoughtPlot_ShowsOnlyTheName()
        {
            Assert.AreEqual("Pool", BuildingPlot.SignText(PlotState.Unlocked, "Pool", 3, 1200));
        }
    }
}
