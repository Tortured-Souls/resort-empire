using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using ResortEmpire.World;
using UnityEditor;
using UnityEngine;

namespace ResortEmpire.Tests
{
    public class WaveDebugTests
    {
        private WaveManager _waves;
        private BuildingSystem _buildings;
        private readonly List<Object> _created = new();

        [SetUp]
        public void CreateWaveManager()
        {
            var go = new GameObject("Waves");
            _buildings = go.AddComponent<BuildingSystem>();
            _waves = go.AddComponent<WaveManager>();

            var serialized = new SerializedObject(_waves);
            serialized.FindProperty("buildingSystem").objectReferenceValue = _buildings;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void DestroyWaveManager()
        {
            foreach (var created in _created)
            {
                if (created != null) Object.DestroyImmediate(created);
            }

            _created.Clear();
            Object.DestroyImmediate(_waves.gameObject);
        }

        [Test]
        public void GoToWave_ContinuesAsIfThePreviousWavesWereCompleted()
        {
            Assert.IsTrue(_waves.DebugGoToWave(5));
            Assert.AreEqual(4, _waves.Wave, "The next started wave is the 5th.");
            Assert.AreEqual(4, _buildings.CompletedWaves);
            Assert.AreEqual(WaveState.AwaitingWave, _waves.State);

            Assert.IsTrue(_waves.DebugGoToWave(2), "Going back works too.");
            Assert.AreEqual(1, _waves.Wave);
            Assert.AreEqual(1, _buildings.CompletedWaves, "The save must not keep the later waves.");
        }

        [Test]
        public void GoingBack_PullsDownBuildingsOfLaterPlots()
        {
            var pool = CreatePlot(unlockAfterWave: 3);
            var bungalows = CreatePlot(unlockAfterWave: 6);
            _buildings.Restore(6, new[] { 0, 1 });
            Assert.AreEqual(2, _buildings.Buildings.Count);

            Assert.IsTrue(_waves.DebugGoToWave(5), "Wave 5 follows the 4th: the pool may stand, the bungalows not yet.");
            Assert.AreEqual(PlotState.Unlocked, pool.State);
            Assert.AreNotEqual(PlotState.Unlocked, bungalows.State);
            Assert.IsFalse(bungalows.Spot.IsOccupied);
            Assert.AreEqual(1, _buildings.Buildings.Count);
            Assert.AreEqual(0, _buildings.Workers, "One worker fewer than buildings.");

            Assert.IsTrue(_waves.DebugGoToWave(2));
            Assert.AreEqual(PlotState.Locked, pool.State);
            Assert.AreEqual(0, _buildings.Buildings.Count);
        }

        [Test]
        public void ResetLevels_TakesTheRemainingBuildingsBackToLevelOne()
        {
            CreatePlot(unlockAfterWave: 1);
            _buildings.Restore(3, new[] { 0 });
            var building = _buildings.Buildings[0];
            building.TryUpgrade();

            Assert.IsTrue(_waves.DebugGoToWave(2));
            Assert.AreEqual(2, building.Level, "Levels stay unless asked.");

            Assert.IsTrue(_waves.DebugGoToWave(2, resetLevels: true));
            Assert.AreEqual(1, building.Level);
        }

        [Test]
        public void GoToWave_RefusesWavesBeforeTheFirst()
        {
            Assert.IsFalse(_waves.DebugGoToWave(0));
            Assert.AreEqual(0, _waves.Wave);
            Assert.AreEqual(0, _buildings.CompletedWaves);
        }

        [Test]
        public void WaveShortcuts_DoNothingBetweenWaves()
        {
            Assert.IsFalse(_waves.DebugSkipArrival());
            Assert.IsFalse(_waves.DebugCompleteWave());
            Assert.AreEqual(WaveState.AwaitingWave, _waves.State);
        }

        // A plot with its own spot and a bare building prefab, listed in the building system.
        private BuildingPlot CreatePlot(int unlockAfterWave)
        {
            var prefab = new GameObject("Building prefab").AddComponent<Building>();
            _created.Add(prefab.gameObject);

            var go = new GameObject("Plot");
            _created.Add(go);
            go.AddComponent<BoxCollider2D>();
            go.AddComponent<BuildingSpot>();
            var plot = go.AddComponent<BuildingPlot>();
            var serializedPlot = new SerializedObject(plot);
            serializedPlot.FindProperty("buildingPrefab").objectReferenceValue = prefab;
            serializedPlot.FindProperty("unlockAfterWave").intValue = unlockAfterWave;
            serializedPlot.ApplyModifiedPropertiesWithoutUndo();
            // Awake does not run in edit mode; the plot needs its collider from it.
            typeof(BuildingPlot).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(plot, null);

            var serializedSystem = new SerializedObject(_buildings);
            var plots = serializedSystem.FindProperty("plots");
            plots.arraySize++;
            plots.GetArrayElementAtIndex(plots.arraySize - 1).objectReferenceValue = plot;
            serializedSystem.ApplyModifiedPropertiesWithoutUndo();
            return plot;
        }
    }
}
