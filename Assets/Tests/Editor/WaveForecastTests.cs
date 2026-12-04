using System.Linq;
using NUnit.Framework;
using ResortEmpire.NPC;
using ResortEmpire.World;

namespace ResortEmpire.Tests
{
    public class WaveForecastTests
    {
        private const float Growth = 0.25f;

        private static readonly NeedType[] StartBuildings = { NeedType.Rooms, NeedType.Drinks, NeedType.Food };
        private static readonly NeedType[] AllBuildings =
            { NeedType.Rooms, NeedType.Drinks, NeedType.Food, NeedType.Relax, NeedType.OceanView };

        [Test]
        public void FirstWave_FollowsTheWaveTable()
        {
            var forecast = WaveForecast.For(1, StartBuildings, Growth);

            Assert.AreEqual(1, forecast.Wave);
            Assert.AreEqual(12, forecast.Guests);
            CollectionAssert.AreEqual(new[] { 8, 8, 6, 0, 0 }, forecast.Units.ToArray());
        }

        [Test]
        public void NeedWithoutItsBuilding_IsLeftOut()
        {
            Assert.AreEqual(0, WaveForecast.For(4, StartBuildings, Growth).UnitsOf(NeedType.Relax), "No Pool yet.");
            Assert.AreEqual(8, WaveForecast.For(4, AllBuildings, Growth).UnitsOf(NeedType.Relax), "Pool bought.");
        }

        [Test]
        public void NeedBeforeItsDebutWave_HasNoUnitsEvenWithItsBuilding()
        {
            Assert.AreEqual(0, WaveForecast.For(3, AllBuildings, Growth).UnitsOf(NeedType.Relax));
            Assert.AreEqual(0, WaveForecast.For(6, AllBuildings, Growth).UnitsOf(NeedType.OceanView));
            Assert.AreEqual(10, WaveForecast.For(7, AllBuildings, Growth).UnitsOf(NeedType.OceanView));
        }

        [Test]
        public void WavesAfterTheTable_GrowByDemandGrowth()
        {
            var lastRow = WaveForecast.For(8, AllBuildings, Growth);
            var next = WaveForecast.For(9, AllBuildings, Growth);

            Assert.AreEqual(52, lastRow.Guests);
            Assert.AreEqual(65, next.Guests, "52 × 1.25");
            Assert.AreEqual(39, next.UnitsOf(NeedType.Rooms), "31 × 1.25 rounded");
            Assert.AreEqual(81, WaveForecast.For(10, AllBuildings, Growth).Guests, "52 × 1.25²");
        }

        [Test]
        public void NeedUnits_NeverExceedTheGuests()
        {
            for (int wave = 1; wave <= 20; wave++)
            {
                var forecast = WaveForecast.For(wave, AllBuildings, Growth);
                Assert.IsTrue(forecast.Units.All(units => units <= forecast.Guests), $"wave {wave}");
            }
        }
    }
}
