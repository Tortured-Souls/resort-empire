using System;
using System.Globalization;
using System.Linq;
using NUnit.Framework;
using ResortEmpire.NPC;
using ResortEmpire.World;
using UnityEngine;

namespace ResortEmpire.Tests
{
    /// <summary>Edit Mode tests for the end-of-wave evaluation (SCRUM-172).</summary>
    public class WaveReportBuilderTests
    {
        private const float Tolerance = 0.0001f;
        private const int Wave = 3;
        private static readonly SatisfactionSettings Settings = SatisfactionSettings.Default;

        [Test]
        public void Create_CopiesWaveAndGuestCounts()
        {
            var report = WaveReportBuilder.Create(Wave, 10, 12, new[] { new Need(NeedType.Rooms) }, Settings);

            Assert.AreEqual(Wave, report.Wave);
            Assert.AreEqual(10, report.GuestsServed);
            Assert.AreEqual(12, report.GuestsTotal);
        }

        [Test]
        public void Create_WithoutWaiting_IsPerfectFiveStars()
        {
            var needs = new[] { new Need(NeedType.Rooms), new Need(NeedType.Food) };

            var report = WaveReportBuilder.Create(Wave, 1, 1, needs, Settings);

            Assert.AreEqual(1f, report.Satisfaction, Tolerance);
            Assert.AreEqual(WaveRating.MaxStars, report.Stars);
            Assert.IsTrue(report.IsPerfect);
        }

        [Test]
        public void Create_GroupsNeedsPerTypeInEnumOrder()
        {
            var needs = new[]
            {
                new Need(NeedType.OceanView),
                new Need(NeedType.Food),
                new Need(NeedType.Rooms),
                new Need(NeedType.Food)
            };

            var report = WaveReportBuilder.Create(Wave, 2, 2, needs, Settings);

            CollectionAssert.AreEqual(
                new[] { "Rooms", "Food", "Ocean View" },
                report.NeedResults.Select(result => result.NeedName).ToArray());
            Assert.IsEmpty(report.NeedsImprovement);
        }

        [Test]
        public void Create_NeedThatWaitedLong_NeedsImprovement()
        {
            var needs = new[] { new Need(NeedType.Rooms), Waited(NeedType.Food, Settings.patienceFloorAfter) };

            var report = WaveReportBuilder.Create(Wave, 2, 2, needs, Settings);

            CollectionAssert.AreEqual(new[] { "Rooms" }, report.WentWell.Select(result => result.NeedName).ToArray());
            Assert.AreEqual(1, report.NeedsImprovement.Count);
            Assert.AreEqual("Food", report.NeedsImprovement[0].NeedName);
            Assert.AreEqual(Settings.unitFloor, report.NeedsImprovement[0].Satisfaction, Tolerance);
        }

        [Test]
        public void Create_AveragesTheWaitingTimePerNeed()
        {
            var needs = new[] { Waited(NeedType.Food, 10f), Waited(NeedType.Food, 30f), new Need(NeedType.Rooms) };

            var report = WaveReportBuilder.Create(Wave, 2, 2, needs, Settings);

            var food = report.NeedResults.Single(result => result.Need == NeedType.Food);
            var rooms = report.NeedResults.Single(result => result.Need == NeedType.Rooms);
            Assert.AreEqual(20f, food.AverageWaitSeconds, Tolerance);
            Assert.AreEqual(20, food.WaitSeconds);
            Assert.AreEqual(0, rooms.WaitSeconds);
        }

        [Test]
        public void Create_WithoutNeeds_HasNoBreakdown()
        {
            var report = WaveReportBuilder.Create(Wave, 0, 0, Array.Empty<Need>(), Settings);

            Assert.IsEmpty(report.NeedResults);
            Assert.AreEqual(1f, report.Satisfaction, Tolerance);
        }

        [Test]
        public void Create_RejectsMissingNeeds()
        {
            Assert.Throws<ArgumentNullException>(() => WaveReportBuilder.Create(Wave, 0, 0, null, Settings));
        }

        // The waiting time is only recorded by the guest, so the test sets it the way a save is loaded.
        private static Need Waited(NeedType type, float waitingSeconds)
        {
            var need = new Need(type);
            JsonUtility.FromJsonOverwrite($"{{\"waitingSeconds\": {waitingSeconds.ToString(CultureInfo.InvariantCulture)}}}", need);
            return need;
        }
    }
}
