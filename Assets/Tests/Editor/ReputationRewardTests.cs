using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using ResortEmpire.Save;
using ResortEmpire.UI;
using ResortEmpire.World;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ResortEmpire.Tests
{
    /// <summary>Plays a wave of the GameWorld scene: its reputation is shown, paid out and saved (SCRUM-205).</summary>
    public class ReputationRewardTests
    {
        private const string GameWorldScene = "GameWorld";

        private bool _runInBackground;
        private string _savePath;

        [UnitySetUp]
        public IEnumerator EnterPlay()
        {
            yield return new EnterPlayMode();
            _runInBackground = Application.runInBackground;
            Application.runInBackground = true;
            _savePath = Path.Combine(Path.GetTempPath(), $"resort-empire-reputation-{System.Guid.NewGuid():N}.json");
            SaveStorage.PathOverride = _savePath;
        }

        [UnityTearDown]
        public IEnumerator ExitPlay()
        {
            Application.runInBackground = _runInBackground;
            string savePath = _savePath;
            yield return new ExitPlayMode();
            SaveStorage.Delete(savePath);
            SaveStorage.PathOverride = null;
        }

        private static IEnumerator Frames(int count)
        {
            int last = Time.frameCount + count;
            while (Time.frameCount <= last) yield return null;
        }

        [UnityTest]
        public IEnumerator FinishedWave_ShowsPaysOutAndSavesItsReputation()
        {
            SceneManager.LoadScene(GameWorldScene);
            yield return Frames(2);
            var waves = Object.FindAnyObjectByType<WaveManager>();
            var reputation = Object.FindAnyObjectByType<Reputation>();

            Assert.IsTrue(waves.StartWave());
            Assert.IsTrue(waves.DebugCompleteWave());
            yield return Frames(3);

            Assert.AreEqual(WaveState.WaveComplete, waves.State);
            int earned = Reputation.RewardForStars(waves.Report.Stars);
            Assert.AreEqual(earned, waves.Report.ReputationEarned);
            Assert.AreEqual(0, reputation.Value, "Reputation comes with the claimed rewards.");
            var labels = Object.FindAnyObjectByType<WaveReportPanel>().GetComponentsInChildren<TMP_Text>().Select(label => label.text).ToList();
            CollectionAssert.Contains(labels, WaveReportPanel.ReputationText(earned));

            Assert.IsTrue(waves.ClaimRewards());

            Assert.AreEqual(earned, reputation.Value);
            Assert.IsTrue(SaveStorage.TryRead(_savePath, out var saved));
            Assert.AreEqual(earned, saved.reputation);

            SceneManager.LoadScene(GameWorldScene);
            yield return Frames(2);
            Assert.AreEqual(earned, Object.FindAnyObjectByType<Reputation>().Value, "Loaded from the save.");
        }
    }
}
