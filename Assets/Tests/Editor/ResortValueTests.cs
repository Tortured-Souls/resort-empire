using System.Globalization;
using NUnit.Framework;
using ResortEmpire.UI;
using UnityEngine;

namespace ResortEmpire.Tests
{
    /// <summary>Edit Mode tests for Resort Value (SCRUM-64, build document §5.5).</summary>
    public class ResortValueTests
    {
        private GameObject _owner;
        private CoinWallet _wallet;
        private ResortValue _resortValue;

        [SetUp]
        public void SetUp()
        {
            _owner = new GameObject("CoinWallet");
            _wallet = _owner.AddComponent<CoinWallet>();
            _wallet.SetBalance(5000);
            _resortValue = ResortValue.Of(_wallet);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_owner);

        [Test]
        public void NewResort_StartsAtStartValue()
        {
            Assert.AreEqual(ResortValue.StartValue, _resortValue.Value);
        }

        [Test]
        public void Of_ReturnsTheSameComponent()
        {
            Assert.AreSame(_resortValue, ResortValue.Of(_wallet));
        }

        [Test]
        public void SpentCoins_RaiseTheValueByTheSameAmount()
        {
            _wallet.TrySpendCoins(1200);
            _wallet.TrySpendCoins(500);

            Assert.AreEqual(ResortValue.StartValue + 1700, _resortValue.Value);
        }

        [Test]
        public void FailedPurchase_ChangesNothing()
        {
            Assert.IsFalse(_wallet.TrySpendCoins(9999));
            Assert.AreEqual(ResortValue.StartValue, _resortValue.Value);
        }

        [Test]
        public void EarnedCoins_ChangeNothing()
        {
            _wallet.AddCoins(800);
            Assert.AreEqual(ResortValue.StartValue, _resortValue.Value);
        }

        [TestCase(0)]
        [TestCase(-50)]
        public void AddingNothingOrLess_ChangesNothing(int amount)
        {
            _resortValue.Add(amount);
            Assert.AreEqual(ResortValue.StartValue, _resortValue.Value);
        }

        [Test]
        public void ValueChanged_ReportsTheNewValue()
        {
            int reported = -1;
            _resortValue.ValueChanged += value => reported = value;

            _resortValue.Add(200);

            Assert.AreEqual(ResortValue.StartValue + 200, reported);
        }

        [Test]
        public void HugeValues_StopAtIntMax()
        {
            _resortValue.SetValue(int.MaxValue - 10);
            _resortValue.Add(500);

            Assert.AreEqual(int.MaxValue, _resortValue.Value);
        }

        [TestCase(true, ResortValue.PerfectWaveBonus)]
        [TestCase(false, 0)]
        public void OnlyPerfectWave_AddsTheBonus(bool perfect, int expected)
        {
            Assert.AreEqual(expected, ResortValue.BonusForWave(perfect));
        }

        [Test]
        public void OldSave_IsRebuiltFromSpentCoins()
        {
            Assert.AreEqual(ResortValue.StartValue + 1200 + 2500 + 500, ResortValue.FromSpentCoins(new[] { 1200, 2500, 0, 500 }));
        }

        [TestCase(0, "0")]
        [TestCase(3000, "3,000")]
        [TestCase(9999, "9,999")]
        [TestCase(10000, "10K")]
        [TestCase(12345, "12.3K")]
        [TestCase(99999, "99.9K")]
        [TestCase(100000, "100K")]
        [TestCase(999999, "999K")]
        [TestCase(1000000, "1M")]
        [TestCase(1250000, "1.2M")]
        [TestCase(123456789, "123M")]
        [TestCase(-5, "0")]
        public void Format_ShortensLargeAmounts(int amount, string expected)
        {
            Assert.AreEqual(expected, ResortValue.Format(amount, CultureInfo.InvariantCulture));
        }
    }
}
