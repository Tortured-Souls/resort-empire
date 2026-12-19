using System.Collections;
using System.Linq;
using NUnit.Framework;
using ResortEmpire.Save;
using ResortEmpire.World;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ResortEmpire.Tests
{
    /// <summary>Plays the first wave of the GameWorld scene and checks where its guests head.</summary>
    public class GuestSpreadTests
    {
        private const string GameWorldScene = "GameWorld";

        private bool _runInBackground;

        [UnitySetUp]
        public IEnumerator EnterPlay()
        {
            yield return new EnterPlayMode();
            _runInBackground = Application.runInBackground;
            Application.runInBackground = true;
            SceneManager.sceneLoaded += RemoveGameSaver;
        }

        [UnityTearDown]
        public IEnumerator ExitPlay()
        {
            SceneManager.sceneLoaded -= RemoveGameSaver;
            Application.runInBackground = _runInBackground;
            yield return new ExitPlayMode();
        }

        private static void RemoveGameSaver(Scene scene, LoadSceneMode mode)
        {
            var saver = Object.FindAnyObjectByType<GameSaver>();
            if (saver != null) Object.DestroyImmediate(saver);
        }

        private static IEnumerator Frames(int count)
        {
            int last = Time.frameCount + count;
            while (Time.frameCount <= last) yield return null;
        }

        [UnityTest]
        public IEnumerator GuestsOfTheFirstWave_HeadToEveryBuilding()
        {
            SceneManager.LoadScene(GameWorldScene);
            yield return Frames(2);
            var waves = Object.FindAnyObjectByType<WaveManager>();
            var buildings = Object.FindAnyObjectByType<BuildingSystem>().Buildings;

            Assert.IsTrue(waves.StartWave());
            Assert.IsTrue(waves.DebugSkipArrival());
            yield return Frames(2);

            var targets = waves.Guests.Select(guest => guest.Target).Distinct().ToList();
            CollectionAssert.AreEquivalent(buildings, targets);
        }
    }
}
