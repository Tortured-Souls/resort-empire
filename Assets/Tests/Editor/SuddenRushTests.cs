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
        private bool _runInBackground;

        // The project pauses the game while the window is in the background, which would freeze
        // the test whenever the editor is not focused.
        [UnitySetUp]
        public IEnumerator EnterPlay()
        {
            yield return new EnterPlayMode();
            _runInBackground = Application.runInBackground;
            Application.runInBackground = true;
        }

        [UnityTearDown]
        public IEnumerator ExitPlay()
        {
            SceneManager.sceneLoaded -= RemoveGameSaver;
            Application.runInBackground = _runInBackground;
            yield return new ExitPlayMode();
        }

        // GameSaver would read and write the player's real save. It goes before its Start, so the
        // test plays a fresh game and leaves the save file alone.
        private static void RemoveGameSaver(Scene scene, LoadSceneMode mode)
        {
            var saver = Object.FindAnyObjectByType<GameSaver>();
            if (saver != null) Object.DestroyImmediate(saver);
        }

        // A background editor can tick the test without a player frame, so a bare `yield return null`
        // does not guarantee one Update. This waits for count whole frames.
        private static IEnumerator Frames(int count)
        {
            int last = Time.frameCount + count;
            while (Time.frameCount <= last) yield return null;
        }

        [UnityTest]
        public IEnumerator RushLargerThanTheWave_GivesEveryGuestTheNeedOnlyOnce()
        {
            SceneManager.sceneLoaded += RemoveGameSaver;
            SceneManager.LoadScene("GameWorld");
            yield return Frames(2); // Loads the scene and runs every Start.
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
            yield return Frames(1); // The rush starts and deals out its units.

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
            var buttons = toast.GetComponentsInChildren<Button>().ToDictionary(button => button.name);
            Assert.AreEqual("Move Worker here", buttons["MoveWorkerButton"].GetComponentInChildren<TMP_Text>().text);
            Assert.AreEqual($"Use {boosts.EnergyCost} Energy to serve faster", buttons["BoostButton"].GetComponentInChildren<TMP_Text>().text);
            Assert.AreEqual("Ignore", buttons["IgnoreButton"].GetComponentInChildren<TMP_Text>().text,
                "The prompt offers the three choices of the build document.");
        }

        [UnityTest]
        public IEnumerator RushUnits_CountAsGuestsAndCoinsInTheReport()
        {
            SceneManager.sceneLoaded += RemoveGameSaver;
            SceneManager.LoadScene("GameWorld");
            yield return Frames(2);
            var waves = Object.FindAnyObjectByType<WaveManager>();
            var rush = new SerializedObject(Object.FindAnyObjectByType<SuddenRush>());
            rush.FindProperty("rushWave").intValue = waves.Wave + 1;
            rush.FindProperty("rushTime").floatValue = 0f;
            rush.FindProperty("rushDuration").floatValue = 0f;
            rush.ApplyModifiedPropertiesWithoutUndo();

            Assert.IsTrue(waves.StartWave());
            Assert.IsTrue(waves.DebugSkipArrival());
            yield return Frames(1);
            int units = waves.Guests.Sum(guest => guest.Needs.Needs.Count);
            // A guest still waiting for the rushed need does not take a unit, so fewer than rush_units may be dealt out.
            int rushUnits = waves.Guests.Sum(guest => guest.Needs.Needs.Count(need => need.IsFromRush));
            Assert.Greater(rushUnits, 0);

            Assert.IsTrue(waves.DebugCompleteWave());
            yield return Frames(3);

            Assert.AreEqual(WaveState.WaveComplete, waves.State);
            WaveReport report = waves.Report;
            Assert.AreEqual(waves.PlannedGuests + rushUnits, report.GuestsTotal);
            Assert.AreEqual(report.GuestsTotal, report.GuestsServed);
            Assert.AreEqual(CoinWallet.RewardForWave(units, report.Stars, report.IsPerfect), report.CoinsEarned);
        }

        [Test]
        public void RushNeed_StaysMarkedInTheSave()
        {
            var loaded = JsonUtility.FromJson<Need>(JsonUtility.ToJson(new Need(NeedType.Food, isFromRush: true)));

            Assert.IsTrue(loaded.IsFromRush);
        }
    }
}
