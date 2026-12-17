using NUnit.Framework;
using ResortEmpire.UI;
using ResortEmpire.World;
using UnityEngine;

namespace ResortEmpire.Tests
{
    /// <summary>Edit Mode tests for the reputation a finished wave adds (SCRUM-205).</summary>
    public class ReputationTests
    {
        private Reputation _reputation;

        [SetUp]
        public void CreateReputation() => _reputation = new GameObject(nameof(Reputation)).AddComponent<Reputation>();

        [TearDown]
        public void DestroyReputation() => Object.DestroyImmediate(_reputation.gameObject);

        [Test]
        public void MoreStars_GiveMoreReputation()
        {
            Assert.Greater(Reputation.RewardForStars(WaveRating.MinStars), 0);
            for (int stars = WaveRating.MinStars + 1; stars <= WaveRating.MaxStars; stars++)
                Assert.Greater(Reputation.RewardForStars(stars), Reputation.RewardForStars(stars - 1), $"{stars} stars");
        }

        [Test]
        public void StarsOutOfRange_AreClamped()
        {
            Assert.AreEqual(Reputation.RewardForStars(WaveRating.MinStars), Reputation.RewardForStars(0));
            Assert.AreEqual(Reputation.RewardForStars(WaveRating.MaxStars), Reputation.RewardForStars(9));
        }

        [Test]
        public void Add_RaisesTheValueAndNotifies()
        {
            int shown = 0;
            _reputation.ValueChanged += value => shown = value;

            _reputation.Add(10);
            _reputation.Add(5);
            _reputation.Add(-3);

            Assert.AreEqual(15, _reputation.Value);
            Assert.AreEqual(15, shown);
        }
    }
}
