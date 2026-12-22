using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using ResortEmpire.NPC;
using ResortEmpire.Save;
using ResortEmpire.UI;
using ResortEmpire.World;
using UnityEditor;
using UnityEngine;
using Offer = ResortEmpire.UI.WorkerAllocationPanel.ManagerOffer;

namespace ResortEmpire.Tests
{
    /// <summary>Edit Mode tests for hiring a manager for coins, between waves only (SCRUM-111).</summary>
    public class ManagerHiringTests
    {
        private const string ReceptionistPath = "Assets/Prefabs/NPC/Receptionist.prefab";
        private const float Tolerance = 0.001f;

        private BuildingSystem _system;
        private CoinWallet _wallet;
        private GemWallet _gems;
        private Manager _receptionist;
        private readonly List<Object> _created = new();

        [SetUp]
        public void CreateResort()
        {
            var go = new GameObject("Resort");
            _created.Add(go);
            _wallet = go.AddComponent<CoinWallet>();
            _gems = go.AddComponent<GemWallet>();
            _system = go.AddComponent<BuildingSystem>();
            _receptionist = AssetDatabase.LoadAssetAtPath<Manager>(ReceptionistPath);

            var serialized = new SerializedObject(_system);
            serialized.FindProperty("wallet").objectReferenceValue = _wallet;
            serialized.FindProperty("gemWallet").objectReferenceValue = _gems;
            var managers = serialized.FindProperty("managers");
            managers.arraySize = 1;
            managers.GetArrayElementAtIndex(0).objectReferenceValue = _receptionist;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            // With a listener the upgrade suggestion is no toast, which needs Play mode.
            _system.UpgradeAvailable += _ => { };
        }

        [TearDown]
        public void DestroyResort()
        {
            foreach (var created in _created)
            {
                if (created != null) Object.DestroyImmediate(created);
            }

            _created.Clear();
        }

        [Test]
        public void Hire_PaysOnceAndSpeedsUpTheBuilding()
        {
            var reception = CreateBuilding(NeedType.Rooms);
            _wallet.SetBalance(1000);
            float before = reception.ServiceDuration;

            Assert.IsTrue(_system.TryHireManager(reception));

            Assert.AreEqual(1000 - _receptionist.HirePrice, _wallet.Balance);
            Assert.IsNotNull(reception.Manager);
            Assert.AreEqual("Receptionist", reception.Manager.DisplayName);
            Assert.AreEqual(before / _receptionist.ServiceMultiplier, reception.ServiceDuration, Tolerance);
        }

        [Test]
        public void Hire_WithoutEnoughCoins_ChangesNothing()
        {
            var reception = CreateBuilding(NeedType.Rooms);
            _wallet.SetBalance(_receptionist.HirePrice - 1);

            Assert.IsFalse(_system.TryHireManager(reception));

            Assert.AreEqual(_receptionist.HirePrice - 1, _wallet.Balance);
            Assert.IsNull(reception.Manager);
        }

        [Test]
        public void Hire_WithGemsForTheMissingCoins_OnlyWhenAllowed()
        {
            var reception = CreateBuilding(NeedType.Rooms);
            _wallet.SetBalance(_receptionist.HirePrice - 250);
            _gems.SetBalance(4);

            Assert.IsFalse(_system.TryHireManager(reception), "Never without the player's consent.");
            Assert.AreEqual(4, _gems.Balance);

            Assert.IsTrue(_system.TryHireManager(reception, useGems: true));
            Assert.IsNotNull(reception.Manager);
            Assert.AreEqual(1, _gems.Balance);
            Assert.AreEqual(50, _wallet.Balance, "The rest of the third gem comes back.");
        }

        [Test]
        public void Hire_WithTooFewGems_ChangesNothing()
        {
            var reception = CreateBuilding(NeedType.Rooms);
            _wallet.SetBalance(_receptionist.HirePrice - 250);
            _gems.SetBalance(2);

            Assert.IsFalse(_system.TryHireManager(reception, useGems: true));

            Assert.IsNull(reception.Manager);
            Assert.AreEqual(2, _gems.Balance);
            Assert.AreEqual(_receptionist.HirePrice - 250, _wallet.Balance);
        }

        [TestCase(WaveState.WaveIncoming)]
        [TestCase(WaveState.WaveActive)]
        [TestCase(WaveState.WavePaused)]
        public void Hire_DuringAWave_IsRefused(WaveState state)
        {
            var reception = CreateBuilding(NeedType.Rooms);
            _wallet.SetBalance(5000);
            _system.SetWaveState(state);

            Assert.IsFalse(_system.TryHireManager(reception));
            Assert.AreEqual(5000, _wallet.Balance);
        }

        [Test]
        public void Hire_InTheUpgradeState_Works()
        {
            var reception = CreateBuilding(NeedType.Rooms);
            _wallet.SetBalance(5000);
            _system.SetWaveState(WaveState.Upgrade);

            Assert.IsTrue(_system.TryHireManager(reception));
        }

        [Test]
        public void SecondHire_OfTheSameBuilding_IsRefused()
        {
            var reception = CreateBuilding(NeedType.Rooms);
            _wallet.SetBalance(5000);
            Assert.IsTrue(_system.TryHireManager(reception));
            var first = reception.Manager;

            Assert.IsFalse(_system.TryHireManager(reception));

            Assert.AreSame(first, reception.Manager);
            Assert.AreEqual(5000 - _receptionist.HirePrice, _wallet.Balance, "Paid only once.");
        }

        [Test]
        public void BuildingWithoutAManagerForItsNeed_CannotHire()
        {
            var pool = CreateBuilding(NeedType.Relax);
            _wallet.SetBalance(5000);

            Assert.IsNull(_system.ManagerFor(NeedType.Relax));
            Assert.IsFalse(_system.TryHireManager(pool));
            Assert.AreEqual(5000, _wallet.Balance);
        }

        [Test]
        public void RestoredManager_IsPlacedWithoutPaying()
        {
            var reception = CreateBuilding(NeedType.Rooms);
            _wallet.SetBalance(100);

            _system.RestoreManagers(new[] { reception });

            Assert.IsNotNull(reception.Manager);
            Assert.AreEqual(100, _wallet.Balance);
        }

        [Test]
        public void DebugResetLevels_AlsoTakesTheManagerAway()
        {
            var reception = CreateBuilding(NeedType.Rooms);
            _wallet.SetBalance(5000);
            Assert.IsTrue(_system.TryHireManager(reception));

            _system.DebugSetCompletedWaves(1);
            Assert.IsNotNull(reception.Manager, "Without the reset the manager stays.");

            _system.DebugSetCompletedWaves(1, resetLevels: true);
            Assert.IsNull(reception.Manager);
            Assert.AreEqual(1f, reception.ManagerMultiplier);
            Assert.AreEqual(5000 - _receptionist.HirePrice, _wallet.Balance, "Coins stay, as for upgrades.");
            Assert.IsTrue(_system.CanHireManager(reception), "The manager can be hired again.");
        }

        [Test]
        public void SavedManager_IsReadBack()
        {
            var saved = new SaveData();
            saved.buildings.Add(new SavedBuilding(0, 1, true, 0f, 1f) { hasManager = true });
            var loaded = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(saved));

            Assert.IsTrue(loaded.buildings[0].hasManager);
            Assert.IsFalse(JsonUtility.FromJson<SavedBuilding>("{\"spotIndex\":0}").hasManager, "Older saves have no manager.");
        }

        [TestCase(Offer.Available, "Manager: 800 coins")]
        [TestCase(Offer.AvailableWithGems, "Manager: gems & coins")]
        [TestCase(Offer.NotAffordable, "Manager: 800 coins")]
        [TestCase(Offer.Hired, "Manager hired")]
        [TestCase(Offer.Hidden, "")]
        public void HireButton_Text(Offer offer, string expected)
        {
            Assert.AreEqual(expected.Replace("800", 800.ToString("N0")), WorkerAllocationPanel.HireText(offer, 800));
        }

        [TestCase(WaveState.AwaitingWave, true)]
        [TestCase(WaveState.Upgrade, true)]
        [TestCase(WaveState.WaveActive, false)]
        [TestCase(WaveState.WaveComplete, false)]
        public void WaveRules_AllowHiringBetweenWavesOnly(WaveState state, bool allowed)
        {
            Assert.AreEqual(allowed, WaveRules.Allows(state, WaveAction.HireManager));
        }

        // A building of the resort on its own plot, as if the player had bought it.
        private Building CreateBuilding(NeedType need)
        {
            var prefab = new GameObject($"{need} prefab").AddComponent<Building>();
            _created.Add(prefab.gameObject);
            var serializedPrefab = new SerializedObject(prefab);
            serializedPrefab.FindProperty("servedNeed").intValue = (int)need;
            serializedPrefab.ApplyModifiedPropertiesWithoutUndo();

            var go = new GameObject("Plot");
            _created.Add(go);
            go.AddComponent<BoxCollider2D>();
            go.AddComponent<BuildingSpot>();
            var plot = go.AddComponent<BuildingPlot>();
            var serializedPlot = new SerializedObject(plot);
            serializedPlot.FindProperty("buildingPrefab").objectReferenceValue = prefab;
            serializedPlot.FindProperty("unlockAfterWave").intValue = 0;
            serializedPlot.ApplyModifiedPropertiesWithoutUndo();
            // Awake does not run in edit mode; the plot needs its collider from it.
            typeof(BuildingPlot).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(plot, null);

            var serializedSystem = new SerializedObject(_system);
            var plots = serializedSystem.FindProperty("plots");
            int index = plots.arraySize;
            plots.arraySize++;
            plots.GetArrayElementAtIndex(index).objectReferenceValue = plot;
            serializedSystem.ApplyModifiedPropertiesWithoutUndo();

            _system.Restore(1, new[] { index });
            return plot.Spot.Building.GetComponent<Building>();
        }
    }
}
