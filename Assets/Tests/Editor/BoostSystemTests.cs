using System.Collections;
using System.Reflection;
using NUnit.Framework;
using ResortEmpire.UI;
using ResortEmpire.World;
using UnityEngine;
using UnityEngine.TestTools;
using Offer = ResortEmpire.World.BoostSystem.Offer;

namespace ResortEmpire.Tests
{
    public class BoostSystemTests
    {
        private const int Cost = 3;
        private const float Duration = 1f;

        private GameObject _root;
        private WaveManager _waves;
        private EnergyWallet _energy;
        private BoostSystem _boosts;
        private Building _building;

        [UnitySetUp]
        public IEnumerator EnterPlay()
        {
            yield return new EnterPlayMode();

            _root = new GameObject("Boost test");
            // Inactive, so the wave manager does not look for the game world; only its state is used.
            var wavesObject = new GameObject("Waves");
            wavesObject.SetActive(false);
            wavesObject.transform.SetParent(_root.transform);
            _waves = wavesObject.AddComponent<WaveManager>();

            _energy = new GameObject("Energy").AddComponent<EnergyWallet>();
            _energy.transform.SetParent(_root.transform);
            _building = new GameObject("Bar").AddComponent<Building>();
            _building.transform.SetParent(_root.transform);

            var boostObject = new GameObject("Boosts");
            boostObject.SetActive(false);
            boostObject.transform.SetParent(_root.transform);
            _boosts = boostObject.AddComponent<BoostSystem>();
            SetField(_boosts, "energyWallet", _energy);
            SetField(_boosts, "waveManager", _waves);
            SetField(_boosts, "energyCost", Cost);
            SetField(_boosts, "duration", Duration);
            boostObject.SetActive(true);

            SetWave(WaveState.WaveActive);
        }

        [UnityTearDown]
        public IEnumerator ExitPlay()
        {
            Object.Destroy(_root);
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator SameBuilding_CannotBeBoostedTwiceInOneWave()
        {
            _energy.SetBalance(Cost * 2);
            Assert.IsTrue(_boosts.TryBoost(_building));

            yield return Wait(Duration + 0.2f);
            Assert.IsFalse(_building.IsBoosted, "the first boost ran out");

            Assert.IsFalse(_boosts.TryBoost(_building));
            Assert.AreEqual(Offer.Used, _boosts.OfferFor(_building));
            Assert.AreEqual(Cost, _energy.Balance, "only the first boost was paid");
        }

        [UnityTest]
        public IEnumerator NewWave_GivesTheBoostBack()
        {
            _energy.SetBalance(Cost * 2);
            Assert.IsTrue(_boosts.TryBoost(_building));
            yield return Wait(Duration + 0.2f);

            SetWave(WaveState.WaveIncoming);
            SetWave(WaveState.WaveActive);

            Assert.AreEqual(Offer.Ready, _boosts.OfferFor(_building));
            Assert.IsTrue(_boosts.TryBoost(_building));
            Assert.AreEqual(0, _energy.Balance);
        }

        [UnityTest]
        public IEnumerator WithoutEnoughEnergy_NothingIsBoostedOrPaid()
        {
            _energy.SetBalance(Cost - 1);
            yield return null;

            Assert.AreEqual(Offer.NeedEnergy, _boosts.OfferFor(_building));
            Assert.IsFalse(_boosts.TryBoost(_building));
            Assert.IsFalse(_building.IsBoosted);
            Assert.AreEqual(Cost - 1, _energy.Balance);
        }

        [UnityTest]
        public IEnumerator PausedWave_StopsTheBoostTimer()
        {
            _energy.SetBalance(Cost);
            Assert.IsTrue(_boosts.TryBoost(_building));

            SetWave(WaveState.WavePaused);
            float left = _building.BoostTimeLeft;
            yield return Wait(Duration + 0.2f);
            Assert.AreEqual(left, _building.BoostTimeLeft, "no time passes while paused");
            Assert.IsTrue(_building.IsBoosted);

            SetWave(WaveState.WaveActive);
            yield return Wait(Duration + 0.2f);
            Assert.IsFalse(_building.IsBoosted, "the timer runs again after the pause");
        }

        // WaitForSeconds only skips a frame in an EditMode test, so wait on real time instead.
        private static IEnumerator Wait(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        // Puts the wave manager into next and tells the boost system, as WaveManager.SetState does.
        private void SetWave(WaveState next)
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var field = typeof(WaveManager).GetField("_state", flags);
            var previous = (WaveState)field.GetValue(_waves);
            field.SetValue(_waves, next);
            typeof(BoostSystem).GetMethod("OnWaveStateChanged", flags).Invoke(_boosts, new object[] { previous, next });
        }
    }
}
