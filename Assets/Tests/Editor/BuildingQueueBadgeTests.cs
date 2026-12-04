using System;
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
using Object = UnityEngine.Object;

namespace ResortEmpire.Tests
{
    public class BuildingQueueBadgeTests
    {
        private string _savePath;

        // The game runs with an empty save of its own, so the result does not depend on what the
        // developer has saved and their save.json stays untouched (SCRUM-196).
        [UnitySetUp]
        public IEnumerator EnterPlay()
        {
            _savePath = Path.Combine(Path.GetTempPath(), $"resort-empire-test-{Guid.NewGuid():N}.json");
            SaveStorage.PathOverride = _savePath;
            yield return new EnterPlayMode();
        }

        [UnityTearDown]
        public IEnumerator ExitPlay()
        {
            yield return new ExitPlayMode();
            SaveStorage.PathOverride = null;
            SaveStorage.Delete(_savePath);
            SaveStorage.Delete(_savePath + ".tmp");
        }

        [UnityTest]
        public IEnumerator UnstaffedBuilding_ShowsBadgeOnlyWhileThreeOrMoreGuestsWait()
        {
            var building = new GameObject("Unstaffed building").AddComponent<Building>();
            try
            {
                yield return null; // Let the building start with no guests and no worker.
                Assert.IsFalse(BadgeVisible(building));

                var guests = new GameObject[3];
                for (int i = 0; i < guests.Length; i++)
                {
                    guests[i] = JoinQueue(building);
                    Assert.AreEqual(i == 2, BadgeVisible(building), $"{i + 1} guests waiting");
                }

                Assert.IsTrue(building.TryEnter(guests[0]));
                Assert.IsFalse(BadgeVisible(building), "A guest being served does not count as waiting.");
                building.Leave(guests[0]);
                building.JoinQueue(guests[0]);
                Assert.IsTrue(BadgeVisible(building));
                building.Leave(guests[0]);
                Assert.IsFalse(BadgeVisible(building), "A guest who leaves the queue does not count either.");
            }
            finally
            {
                Object.Destroy(building.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator MovingWorker_TransfersWarningBetweenBuildingsWithWaitingGuests()
        {
            SceneManager.LoadScene("GameWorld");
            BuildingSystem system = null;
            for (int frame = 0; frame < 300 && (system == null || system.Buildings.Count == 0); frame++)
            {
                yield return null; // Until the scene has loaded and placed its starting buildings.
                system = Object.FindAnyObjectByType<BuildingSystem>();
            }

            Assert.IsNotNull(system, "GameWorld has no BuildingSystem.");
            var donor = system.Buildings.First(b => b.HasWorker);
            var recipient = system.Buildings.Single(b => !b.HasWorker);

            for (int i = 0; i < 4; i++) JoinQueue(donor);
            Assert.IsFalse(BadgeVisible(donor));
            Assert.IsFalse(WarningShownFor(donor));

            JoinQueue(recipient);
            JoinQueue(recipient);
            Assert.IsFalse(WarningShownFor(recipient));
            JoinQueue(recipient);
            Assert.IsTrue(WarningShownFor(recipient));

            Assert.IsTrue(system.TryMoveWorker(donor, recipient));
            Assert.IsFalse(BadgeVisible(recipient));
            Assert.IsTrue(BadgeVisible(donor));
            yield return null; // The toast discards the old warning and shows the next eligible one.
            yield return null;
            Assert.IsFalse(WarningShownFor(recipient));
            Assert.IsTrue(WarningShownFor(donor));
        }

        private static GameObject JoinQueue(Building building)
        {
            var guest = new GameObject("Guest");
            guest.transform.SetParent(building.transform, false);
            guest.transform.position = building.EntrancePosition;
            building.JoinQueue(guest);
            return guest;
        }

        private static bool WarningShownFor(Building building)
        {
            var toast = Object.FindAnyObjectByType<NotificationToast>();
            return toast != null && toast.GetComponentsInChildren<TMP_Text>()
                .Any(label => label.text.Contains(building.DisplayName) && label.text.Contains("slow service"));
        }

        private static bool BadgeVisible(Building building) =>
            building.GetComponentInChildren<SlowServiceIndicator>() != null;
    }
}
