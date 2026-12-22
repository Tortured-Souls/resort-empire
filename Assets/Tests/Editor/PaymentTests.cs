using System.Collections.Generic;
using NUnit.Framework;
using ResortEmpire.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace ResortEmpire.Tests
{
    /// <summary>Edit Mode tests for paying missing coins with gems (SCRUM-217).</summary>
    public class PaymentTests
    {
        private readonly List<GameObject> _created = new();
        private CoinWallet _coins;
        private GemWallet _gems;

        [SetUp]
        public void CreateWallets()
        {
            var go = new GameObject("Wallets");
            _created.Add(go);
            _coins = go.AddComponent<CoinWallet>();
            _gems = go.AddComponent<GemWallet>();
        }

        [TearDown]
        public void Clean()
        {
            foreach (var go in _created) Object.DestroyImmediate(go);
            _created.Clear();
        }

        [TestCase(800, 800, 0, PaymentKind.Coins, 800, 0, 0)]
        [TestCase(800, 900, 9, PaymentKind.Coins, 800, 0, 0)]
        [TestCase(800, 550, 3, PaymentKind.CoinsAndGems, 550, 3, 50)]
        [TestCase(800, 500, 3, PaymentKind.CoinsAndGems, 500, 3, 0)]
        [TestCase(800, 799, 1, PaymentKind.CoinsAndGems, 799, 1, 99)]
        [TestCase(800, 0, 8, PaymentKind.CoinsAndGems, 0, 8, 0)]
        [TestCase(800, 550, 2, PaymentKind.NotEnough, 0, 0, 0)]
        [TestCase(800, 799, 0, PaymentKind.NotEnough, 0, 0, 0)]
        public void Payment_TakesCoinsFirstThenWholeGems(int price, int coins, int gems, PaymentKind kind, int paidCoins, int paidGems, int change)
        {
            var payment = Payment.For(price, coins, gems);

            Assert.AreEqual(kind, payment.Kind);
            Assert.AreEqual(paidCoins, payment.Coins);
            Assert.AreEqual(paidGems, payment.Gems);
            Assert.AreEqual(change, payment.Change);
        }

        [Test]
        public void Paying_WithGems_ReturnsTheChangeAndCountsTheWholePrice()
        {
            _coins.SetBalance(550);
            _gems.SetBalance(5);
            var balances = new List<int>();
            int spent = 0;
            _coins.BalanceChanged += balances.Add;
            _coins.CoinsSpent += amount => spent += amount;

            Assert.IsTrue(Payment.For(800, _coins, _gems).TryPay(_coins, _gems));

            Assert.AreEqual(2, _gems.Balance);
            Assert.AreEqual(800, spent, "Resort Value grows by the whole price.");
            CollectionAssert.AreEqual(new[] { 50 }, balances, "The exchanged coins never show up as spendable.");
        }

        [Test]
        public void Paying_WithoutEnoughGems_TakesNothing()
        {
            _coins.SetBalance(550);
            _gems.SetBalance(2);

            Assert.IsFalse(Payment.For(800, _coins, _gems).TryPay(_coins, _gems));

            Assert.AreEqual(550, _coins.Balance);
            Assert.AreEqual(2, _gems.Balance);
        }

        [Test]
        public void Paying_AfterTheGemsAreGone_TakesNothing()
        {
            _coins.SetBalance(550);
            _gems.SetBalance(3);
            var payment = Payment.For(800, _coins, _gems);
            _gems.SetBalance(1);

            Assert.IsFalse(payment.TryPay(_coins, _gems));

            Assert.AreEqual(550, _coins.Balance);
            Assert.AreEqual(1, _gems.Balance);
        }

        [Test]
        public void Gems_AreUsedOnlyWhenThePlayerAgreed()
        {
            var payment = Payment.For(800, 550, 3);

            Assert.IsFalse(payment.IsPossible(useGems: false));
            Assert.IsTrue(payment.IsPossible(useGems: true));
        }

        [TestCase("Assets/Prefabs/UI/Button.prefab")]
        [TestCase("Assets/Prefabs/UI/ButtonSecondary.prefab")]
        public void Button_ShowsHowThePlayerCanPay(string path)
        {
            var button = Object.Instantiate(AssetDatabase.LoadAssetAtPath<UIButton>(path));
            _created.Add(button.gameObject);
            var face = button.GetComponent<Image>();
            var own = face.sprite;

            button.ShowPayment(PaymentKind.CoinsAndGems);
            Assert.AreEqual("ButtonPink", face.sprite.name);
            Assert.IsTrue(button.GetComponent<Button>().interactable);

            button.ShowPayment(PaymentKind.NotEnough);
            Assert.AreSame(own, face.sprite);
            Assert.IsFalse(button.GetComponent<Button>().interactable);

            button.ShowPayment(PaymentKind.Coins);
            Assert.AreSame(own, face.sprite);
            Assert.IsTrue(button.GetComponent<Button>().interactable);
        }

        [Test]
        public void ConfirmationWindow_HasAllItsParts()
        {
            var panel = Resources.Load<GemPaymentPanel>("GemPaymentPanel");
            Assert.IsNotNull(panel);

            var serialized = new SerializedObject(panel);
            foreach (string part in new[] { "panelPrefab", "headingPrefab", "textPrefab", "buttonPrefab", "secondaryButtonPrefab", "coinIcon", "gemIcon" })
                Assert.IsNotNull(serialized.FindProperty(part).objectReferenceValue, part);
        }

        [Test]
        public void EnoughCoins_BuyAtOnceWithoutGems()
        {
            bool? usedGems = null;
            bool bought = false;

            GemPaymentPanel.Buy(Payment.For(800, 800, 5), "Pool", useGems => { usedGems = useGems; return true; }, () => bought = true);

            Assert.AreEqual(false, usedGems);
            Assert.IsTrue(bought);
        }

        [Test]
        public void NotEnough_BuysNothing()
        {
            GemPaymentPanel.Buy(Payment.For(800, 0, 0), "Pool", _ => { Assert.Fail("Must not buy."); return true; });
            Assert.IsFalse(GemPaymentPanel.IsOpen);
        }

        [Test]
        public void ConfirmationWindow_Texts()
        {
            Assert.AreEqual("<b>1</b> gem", GemPaymentPanel.GemsText(1));
            Assert.AreEqual("<b>3</b> gems", GemPaymentPanel.GemsText(3));
            Assert.AreEqual("You get <b>50</b> coins back.", GemPaymentPanel.ChangeText(50));
            Assert.AreEqual(string.Empty, GemPaymentPanel.ChangeText(0));
        }
    }
}
