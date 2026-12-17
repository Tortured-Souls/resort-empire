using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ResortEmpire.NPC;
using ResortEmpire.World;

namespace ResortEmpire.Tests
{
    /// <summary>Edit Mode tests for dealing the needs of a wave out to its guests.</summary>
    public class GuestNeedPlanTests
    {
        private const float Growth = 0.25f;
        private const int Seeds = 50;
        private const int LastWave = 12;
        private const int FirstGroup = 4;

        private static readonly NeedType[] StartBuildings = { NeedType.Rooms, NeedType.Drinks, NeedType.Food };
        private static readonly NeedType[] AllBuildings =
            { NeedType.Rooms, NeedType.Drinks, NeedType.Food, NeedType.Relax, NeedType.OceanView };

        private static IEnumerable<(WaveForecast forecast, IReadOnlyList<NeedType[]> plan)> Plans()
        {
            foreach (var buildings in new[] { StartBuildings, AllBuildings })
            {
                for (int wave = 1; wave <= LastWave; wave++)
                {
                    var forecast = WaveForecast.For(wave, buildings, Growth);
                    for (int seed = 0; seed < Seeds; seed++)
                        yield return (forecast, GuestNeedPlan.Create(forecast.Guests, forecast.Units, seed));
                }
            }
        }

        [Test]
        public void Plan_KeepsTheGuestsAndUnitsOfTheForecast()
        {
            foreach (var (forecast, plan) in Plans())
            {
                Assert.AreEqual(forecast.Guests, plan.Count);
                foreach (var need in AllBuildings)
                    Assert.AreEqual(forecast.UnitsOf(need), plan.Sum(needs => needs.Count(n => n == need)), $"wave {forecast.Wave}, {need}");
            }
        }

        [Test]
        public void EveryGuest_HasANeedAndNoneTwice()
        {
            foreach (var (forecast, plan) in Plans())
            {
                foreach (var needs in plan)
                {
                    Assert.That(needs, Is.Not.Empty, $"wave {forecast.Wave}");
                    CollectionAssert.AllItemsAreUnique(needs, $"wave {forecast.Wave}");
                }
            }
        }

        [Test]
        public void FirstGroupOffTheShip_HeadsToDifferentBuildings()
        {
            foreach (var (forecast, plan) in Plans())
            {
                int buildings = plan.Take(FirstGroup).Select(needs => needs[0]).Distinct().Count();
                Assert.GreaterOrEqual(buildings, 2, $"wave {forecast.Wave}");
            }
        }

        [Test]
        public void EveryNeedOfTheStartBuildings_IsVisitedFirstBySomeone()
        {
            for (int seed = 0; seed < Seeds; seed++)
            {
                var forecast = WaveForecast.For(1, StartBuildings, Growth);
                var first = GuestNeedPlan.Create(forecast.Guests, forecast.Units, seed).Select(needs => needs[0]);
                CollectionAssert.AreEquivalent(StartBuildings, first.Distinct(), $"seed {seed}");
            }
        }

        [Test]
        public void SameSeed_GivesTheSamePlan()
        {
            var forecast = WaveForecast.For(3, StartBuildings, Growth);

            CollectionAssert.AreEqual(
                GuestNeedPlan.Create(forecast.Guests, forecast.Units, 7).SelectMany(needs => needs),
                GuestNeedPlan.Create(forecast.Guests, forecast.Units, 7).SelectMany(needs => needs));
        }

        [Test]
        public void DifferentSeeds_StartAtDifferentBuildings()
        {
            var forecast = WaveForecast.For(1, StartBuildings, Growth);
            var firstBuildings = Enumerable.Range(0, Seeds)
                .Select(seed => GuestNeedPlan.Create(forecast.Guests, forecast.Units, seed)[0][0])
                .Distinct();

            CollectionAssert.AreEquivalent(StartBuildings, firstBuildings);
        }

        [Test]
        public void WaveWithoutGuests_HasAnEmptyPlan()
        {
            Assert.That(GuestNeedPlan.Create(0, new[] { 0, 0, 0, 0, 0 }, 1), Is.Empty);
        }
    }
}
