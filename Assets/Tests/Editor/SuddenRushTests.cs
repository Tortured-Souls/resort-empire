using System.Collections;
using System.Linq;
using NUnit.Framework;
using ResortEmpire.NPC;
using ResortEmpire.Save;
using ResortEmpire.UI;
using ResortEmpire.World;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ResortEmpire.Tests
{
    public class SuddenRushTests
    {
        [UnitySetUp]
        public IEnumerator EnterPlay()
        {
            yield return new EnterPlayMode();
        }

        [UnityTearDown]
        public IEnumerator ExitPlay()
        {
            SceneManager.sceneLoaded -= RemoveGameSaver;
            yield return new ExitPlayMode();
        }

        // GameSaver would read and write the player's real save. It goes before its Start, so the
        // test plays a fresh game and leaves the save file alone.
        private static void RemoveGameSaver(Scene scene, LoadSceneMode mode)
        {
            var saver = Object.FindAnyObjectByType<GameSaver>();
            if (saver != null) Object.DestroyImmediate(saver);
        }

        [UnityTest]
        public IEnumerator RushLargerThanTheWave_GivesEveryGuestTheNeedOnlyOnce()
        {
            SceneManager.sceneLoaded += RemoveGameSaver;
            SceneManager.LoadScene("GameWorld");
            yield return null;
            yield return null;
            var waves = Object.FindAnyObjectByType<WaveManager>();
            var boosts = Object.FindAnyObjectByType<BoostSystem>();
            var building = Object.FindAnyObjectByType<BuildingSystem>().Buildings.First(b => !b.HasWorker);
            var rush = new SerializedObject(Object.FindAnyObjectByType<SuddenRush>());
            rush.FindProperty("rushWave").intValue = waves.Wave + 1;
            rush.FindProperty("rushTime").floatValue = 0f;
            rush.FindProperty("rushUnits").intValue = 1000;
            rush.FindProperty("rushDuration").floatValue = 0f;
            rush.ApplyModifiedPropertiesWithoutUndo();

            Assert.IsTrue(waves.StartWave());
            Assert.IsTrue(waves.DebugSkipArrival(), "Every guest of the wave is on the island.");
            yield return null; // The rush starts and deals out its units.

            NeedType need = building.ServedNeed;
            Assert.That(waves.Guests, Is.Not.Empty);
            foreach (var guest in waves.Guests)
            {
                int pending = guest.Needs.Needs.Count(n => n.Type == need && !n.IsCompleted);
                Assert.AreEqual(1, pending, "A guest waits for the rushed service once, however many units the rush has.");
            }

            var toast = Object.FindAnyObjectByType<NotificationToast>();
            var labels = toast.GetComponentsInChildren<TMP_Text>().Select(label => label.text).ToList();
            Assert.Contains($"{waves.PlannedGuests} guests suddenly want to go there.", labels,
                "The rush is cut down to one unit per guest of the wave.");
            var boostButton = toast.GetComponentsInChildren<Button>().Single(button => button.name == "BoostButton");
            Assert.AreEqual($"Boost: {boosts.EnergyCost} Energy", boostButton.GetComponentInChildren<TMP_Text>().text);
        }
    }
}
