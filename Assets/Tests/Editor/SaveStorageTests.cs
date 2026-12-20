using System.IO;
using NUnit.Framework;
using ResortEmpire.NPC;
using ResortEmpire.Save;
using ResortEmpire.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace ResortEmpire.Tests
{
    /// <summary>Edit Mode tests for the local save file (SCRUM-87).</summary>
    public class SaveStorageTests
    {
        private string _path;

        [SetUp]
        public void SetUp()
        {
            _path = Path.Combine(Path.GetTempPath(), $"resort-empire-save-{System.Guid.NewGuid():N}.json");
        }

        [TearDown]
        public void TearDown()
        {
            SaveStorage.Delete(_path);
        }

        [Test]
        public void WrittenSave_IsReadBackUnchanged()
        {
            var saved = new SaveData { coins = 2500, gems = 7, energy = 3, completedWaves = 6, reputation = 45 };
            saved.boughtPlots.Add(1);
            saved.buildings.Add(new SavedBuilding(5, 2, true, 4.5f, 0.5f));

            SaveStorage.Write(saved, _path);

            Assert.IsTrue(SaveStorage.Exists(_path));
            Assert.IsTrue(SaveStorage.TryRead(_path, out var loaded));
            Assert.AreEqual(2500, loaded.coins);
            Assert.AreEqual(7, loaded.gems);
            Assert.AreEqual(3, loaded.energy);
            Assert.AreEqual(6, loaded.completedWaves);
            Assert.AreEqual(45, loaded.reputation);
            CollectionAssert.AreEqual(new[] { 1 }, loaded.boughtPlots);
            Assert.AreEqual(5, loaded.buildings[0].spotIndex);
            Assert.AreEqual(2, loaded.buildings[0].level);
            Assert.IsTrue(loaded.buildings[0].hasWorker);
            Assert.AreEqual(4.5f, loaded.buildings[0].boostSecondsLeft);
            Assert.AreEqual(0.5f, loaded.buildings[0].boostServiceMultiplier);
        }

        [Test]
        public void RunningWave_IsReadBackWithGuestsAndQueues()
        {
            var saved = new SaveData { version = SaveData.CurrentVersion };
            saved.wave = new WaveSnapshot { wave = 4, state = WaveState.WaveActive, arrivalElapsed = 37.5f, arrivalOpen = true, needSeed = 1234 };
            saved.wave.guests.Add(new GuestSnapshot
            {
                position = new Vector2(1.5f, -2f),
                state = NpcState.UsingBuilding,
                targetSpot = 2,
                serviceProgress = 0.25f,
                needs = { new Need(NeedType.Rooms), new Need(NeedType.Food) }
            });
            saved.wave.buildings.Add(new BuildingOccupancy { spotIndex = 2, queue = { 0 }, visitorSlots = { WaveSnapshot.NoSpot, 0 } });

            SaveStorage.Write(saved, _path);

            Assert.IsTrue(SaveStorage.TryRead(_path, out var loaded));
            Assert.IsTrue(loaded.HasWorkerLayout);
            Assert.IsTrue(loaded.wave.HasWave);
            Assert.AreEqual(4, loaded.wave.wave);
            Assert.AreEqual(WaveState.WaveActive, loaded.wave.state);
            Assert.AreEqual(37.5f, loaded.wave.arrivalElapsed);
            Assert.IsTrue(loaded.wave.arrivalOpen);
            Assert.AreEqual(1234, loaded.wave.needSeed);

            var guest = loaded.wave.guests[0];
            Assert.AreEqual(new Vector2(1.5f, -2f), guest.position);
            Assert.AreEqual(NpcState.UsingBuilding, guest.state);
            Assert.AreEqual(2, guest.targetSpot);
            Assert.AreEqual(0.25f, guest.serviceProgress);
            Assert.AreEqual(NeedType.Rooms, guest.needs[0].Type);
            Assert.AreEqual(NeedType.Food, guest.needs[1].Type);
            Assert.IsFalse(guest.needs[1].IsCompleted);

            CollectionAssert.AreEqual(new[] { 0 }, loaded.wave.buildings[0].queue);
            CollectionAssert.AreEqual(new[] { WaveSnapshot.NoSpot, 0 }, loaded.wave.buildings[0].visitorSlots);
        }

        [Test]
        public void SavedNeed_KeepsWaitingTimeAndCompletion()
        {
            File.WriteAllText(_path, "{\"wave\": {\"state\": 2, \"guests\": [{\"needs\": [{\"type\": 2, \"waitingSeconds\": 12.5, \"isCompleted\": true}]}]}}");

            Assert.IsTrue(SaveStorage.TryRead(_path, out var loaded));
            var need = loaded.wave.guests[0].needs[0];
            Assert.AreEqual(NeedType.Food, need.Type);
            Assert.AreEqual(12.5f, need.WaitingSeconds);
            Assert.IsTrue(need.IsCompleted);
        }

        [Test]
        public void SaveFromBeforeVersion2_HasNoWaveAndNoWorkerLayout()
        {
            File.WriteAllText(_path, "{\"coins\": 300, \"completedWaves\": 2, \"boughtPlots\": [0], \"buildings\": [{\"spotIndex\": 0, \"level\": 1}]}");

            Assert.IsTrue(SaveStorage.TryRead(_path, out var loaded));
            Assert.AreEqual(300, loaded.coins);
            Assert.AreEqual(0, loaded.reputation);
            Assert.IsFalse(loaded.HasWorkerLayout);
            Assert.IsFalse(loaded.wave.HasWave);
            Assert.IsFalse(loaded.buildings[0].hasWorker);
        }

        [Test]
        public void SecondWrite_ReplacesTheFirst()
        {
            SaveStorage.Write(new SaveData { coins = 100 }, _path);
            SaveStorage.Write(new SaveData { coins = 200 }, _path);

            Assert.IsTrue(SaveStorage.TryRead(_path, out var loaded));
            Assert.AreEqual(200, loaded.coins);
        }

        [Test]
        public void MissingSave_IsNotRead()
        {
            Assert.IsFalse(SaveStorage.Exists(_path));
            Assert.IsFalse(SaveStorage.TryRead(_path, out var loaded));
            Assert.IsNull(loaded);
        }

        [Test]
        public void CorruptSave_IsNotRead()
        {
            File.WriteAllText(_path, "{ not json");
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("could not be read"));

            Assert.IsFalse(SaveStorage.TryRead(_path, out _));
        }

        [Test]
        public void DeletedSave_IsGone()
        {
            SaveStorage.Write(new SaveData(), _path);

            SaveStorage.Delete(_path);

            Assert.IsFalse(SaveStorage.Exists(_path));
        }
    }
}
