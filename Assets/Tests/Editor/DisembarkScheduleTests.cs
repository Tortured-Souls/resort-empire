using System;
using NUnit.Framework;
using ResortEmpire.World;

namespace ResortEmpire.Tests
{
    /// <summary>Edit Mode tests for the grouped disembarking of guests (SCRUM-179).</summary>
    public class DisembarkScheduleTests
    {
        private const float ArrivalSeconds = 90f;
        private const int Guests = 12;
        private const int Seeds = 50;

        [Test]
        public void Create_GivesEveryGuestOneTimeWithinTheArrivalWindow()
        {
            for (int seed = 0; seed < Seeds; seed++)
            {
                var times = DisembarkSchedule.Create(Guests, ArrivalSeconds, new Random(seed));

                Assert.AreEqual(Guests, times.Count);
                Assert.AreEqual(0f, times[0]);
                foreach (float time in times)
                {
                    Assert.That(time, Is.InRange(0f, ArrivalSeconds - 0.001f));
                }
            }
        }

        [Test]
        public void Create_IsAscending()
        {
            for (int seed = 0; seed < Seeds; seed++)
            {
                var times = DisembarkSchedule.Create(Guests, ArrivalSeconds, new Random(seed));

                for (int i = 1; i < times.Count; i++)
                {
                    Assert.That(times[i], Is.GreaterThan(times[i - 1]));
                }
            }
        }

        [Test]
        public void Create_LetsGuestsOffInGroups()
        {
            for (int seed = 0; seed < Seeds; seed++)
            {
                var times = DisembarkSchedule.Create(Guests, ArrivalSeconds, new Random(seed));

                int groupSize = 1;
                for (int i = 1; i <= times.Count; i++)
                {
                    bool sameGroup = i < times.Count && times[i] - times[i - 1] <= DisembarkSchedule.GroupStepSeconds + 0.001f;
                    if (sameGroup)
                    {
                        groupSize++;
                        continue;
                    }

                    Assert.That(groupSize, Is.AtMost(DisembarkSchedule.MaxGroupSize));
                    if (i < times.Count) Assert.That(groupSize, Is.AtLeast(DisembarkSchedule.MinGroupSize));
                    groupSize = 1;
                }
            }
        }

        [Test]
        public void Create_WithoutGuests_IsEmpty()
        {
            Assert.IsEmpty(DisembarkSchedule.Create(0, ArrivalSeconds, new Random(0)));
        }

        [Test]
        public void Create_RejectsMissingRandom()
        {
            Assert.Throws<ArgumentNullException>(() => DisembarkSchedule.Create(Guests, ArrivalSeconds, null));
        }
    }
}
