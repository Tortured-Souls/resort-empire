using NUnit.Framework;
using ResortEmpire.UI;

namespace ResortEmpire.Tests
{
    /// <summary>Edit Mode tests for the rewards of a finished wave (SCRUM-164, build document §4.6, §4.8).</summary>
    public class WaveRewardTests
    {
        [TestCase(1, 64)]
        [TestCase(2, 96)]
        [TestCase(3, 128)]
        [TestCase(4, 160)]
        [TestCase(5, 192)]
        public void Coins_FollowTheRatingMultiplier(int stars, int expected)
        {
            Assert.AreEqual(expected, CoinWallet.RewardForWave(10, stars, perfect: false));
        }

        [Test]
        public void Perfect_PaysMoreThanFiveStars()
        {
            Assert.AreEqual(208, CoinWallet.RewardForWave(10, 5, perfect: true));
        }

        [Test]
        public void Coins_GrowWithTheUnitsOfTheWave()
        {
            Assert.AreEqual(12 * CoinWallet.CoinsPerUnit, CoinWallet.RewardForWave(12, 4, perfect: false));
        }

        [Test]
        public void Coins_AreRoundedToWholeCoins()
        {
            // 3 × 16 × 0.6 = 28.8
            Assert.AreEqual(29, CoinWallet.RewardForWave(3, 2, perfect: false));
        }

        [TestCase(0)]
        [TestCase(-5)]
        public void WaveWithoutUnits_PaysNothing(int units)
        {
            Assert.AreEqual(0, CoinWallet.RewardForWave(units, 5, perfect: true));
        }

        [TestCase(0, 64)]
        [TestCase(9, 192)]
        public void StarsOutOfRange_AreClamped(int stars, int expected)
        {
            Assert.AreEqual(expected, CoinWallet.RewardForWave(10, stars, perfect: false));
        }

        [TestCase(1, 0)]
        [TestCase(2, 1)]
        [TestCase(3, 2)]
        [TestCase(4, 3)]
        [TestCase(5, 5)]
        public void Energy_FollowsTheStars(int stars, int expected)
        {
            Assert.AreEqual(expected, EnergyWallet.RewardForStars(stars));
        }
    }
}
