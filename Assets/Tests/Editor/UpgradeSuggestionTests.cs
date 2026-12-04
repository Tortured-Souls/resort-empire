using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using ResortEmpire.NPC;
using ResortEmpire.UI;
using ResortEmpire.World;
using UnityEngine;

namespace ResortEmpire.Tests
{
    public class UpgradeSuggestionTests
    {
        private readonly List<GameObject> _created = new();

        [TearDown]
        public void Clean()
        {
            foreach (var go in _created) Object.DestroyImmediate(go);
            _created.Clear();
        }

        private Building NewBuilding(NeedType need, int price)
        {
            var go = new GameObject(need.ToString());
            _created.Add(go);
            var building = go.AddComponent<Building>();
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            typeof(Building).GetField("servedNeed", flags).SetValue(building, need);
            typeof(Building).GetField("upgradePrices", flags).SetValue(building, new[] { price, price * 2 });
            return building;
        }

        private static WaveReport Report(params (NeedType need, float satisfaction)[] results)
        {
            var list = new List<NeedResult>();
            foreach (var (need, satisfaction) in results) list.Add(new NeedResult(Need.DisplayName(need), satisfaction));
            return new WaveReport { NeedResults = list };
        }

        [Test]
        public void Suggests_TheBuildingOfTheWorstNeed()
        {
            var bar = NewBuilding(NeedType.Drinks, 500);
            var restaurant = NewBuilding(NeedType.Food, 900);
            var report = Report((NeedType.Drinks, 0.8f), (NeedType.Food, 0.4f));

            Assert.AreSame(restaurant, UpgradeSuggestionPresenter.Pick(new[] { bar, restaurant }, report));
        }

        [Test]
        public void OnATie_SuggestsTheCheapestUpgrade()
        {
            var expensive = NewBuilding(NeedType.Rooms, 1200);
            var cheap = NewBuilding(NeedType.Drinks, 500);

            Assert.AreSame(cheap, UpgradeSuggestionPresenter.Pick(new[] { expensive, cheap }, null));
        }

        [Test]
        public void NeedMissingFromTheReport_CountsAsMet()
        {
            var pool = NewBuilding(NeedType.Relax, 500);
            var reception = NewBuilding(NeedType.Rooms, 500);
            var report = Report((NeedType.Rooms, 0.9f));

            Assert.AreSame(reception, UpgradeSuggestionPresenter.Pick(new[] { pool, reception }, report));
        }

        [Test]
        public void NothingAffordable_SuggestsNothing()
        {
            Assert.IsNull(UpgradeSuggestionPresenter.Pick(new Building[0], Report()));
        }

        [Test]
        public void Panel_ShowsWhatTheUpgradeBrings()
        {
            Assert.AreEqual("Food capacity: <b>4 → 6</b>", UpgradeSuggestionPanel.CapacityText(NeedType.Food, 4, 6));
            Assert.AreEqual("Ocean View capacity: <b>2 → 3</b>", UpgradeSuggestionPanel.CapacityText(NeedType.OceanView, 2, 3));
            Assert.AreEqual("Level <b>1 → 2</b>", UpgradeSuggestionPanel.LevelText(1));
            StringAssert.StartsWith("+", UpgradeSuggestionPanel.ResortValueText(500));
            StringAssert.EndsWith("Resort Value", UpgradeSuggestionPanel.ResortValueText(500));
        }
    }
}
