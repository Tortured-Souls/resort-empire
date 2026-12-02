using NUnit.Framework;
using ResortEmpire.World;
using UnityEngine;

namespace ResortEmpire.Tests
{
    public class WaveDebugTests
    {
        private WaveManager _waves;

        [SetUp]
        public void CreateWaveManager() => _waves = new GameObject("Waves").AddComponent<WaveManager>();

        [TearDown]
        public void DestroyWaveManager() => Object.DestroyImmediate(_waves.gameObject);

        [Test]
        public void GoToWave_ContinuesAsIfThePreviousWavesWereCompleted()
        {
            Assert.IsTrue(_waves.DebugGoToWave(5));
            Assert.AreEqual(4, _waves.Wave, "The next started wave is the 5th.");
            Assert.AreEqual(WaveState.AwaitingWave, _waves.State);

            Assert.IsTrue(_waves.DebugGoToWave(2), "Going back works too.");
            Assert.AreEqual(1, _waves.Wave);
        }

        [Test]
        public void GoToWave_RefusesWavesBeforeTheFirst()
        {
            Assert.IsFalse(_waves.DebugGoToWave(0));
            Assert.AreEqual(0, _waves.Wave);
        }

        [Test]
        public void WaveShortcuts_DoNothingBetweenWaves()
        {
            Assert.IsFalse(_waves.DebugSkipArrival());
            Assert.IsFalse(_waves.DebugCompleteWave());
            Assert.AreEqual(WaveState.AwaitingWave, _waves.State);
        }
    }
}
