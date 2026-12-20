using NUnit.Framework;
using ResortEmpire.NPC;
using ResortEmpire.World;
using UnityEditor;
using UnityEngine;

namespace ResortEmpire.Tests
{
    /// <summary>Edit Mode tests for the manager base class, its prefab and its effect on a building (SCRUM-72) and the named managers (SCRUM-97 to 101).</summary>
    public class ManagerTests
    {
        private const string PrefabPath = "Assets/Prefabs/NPC/Manager.prefab";
        private const float Tolerance = 0.001f;

        private Building _building;
        private Manager _manager;

        [SetUp]
        public void CreateBuildingAndManager()
        {
            _building = new GameObject("Building").AddComponent<Building>();
            _manager = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Manager>(PrefabPath));
            SetManagedNeed(_manager, _building.ServedNeed);
        }

        [TearDown]
        public void DestroyAll()
        {
            if (_manager != null) Object.DestroyImmediate(_manager.gameObject);
            Object.DestroyImmediate(_building.gameObject);
        }

        private static void SetManagedNeed(Manager manager, NeedType need)
        {
            var serialized = new SerializedObject(manager);
            serialized.FindProperty("managedNeed").intValue = (int)need;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        [Test]
        public void Prefab_HasTheDataOfTheStaffUi()
        {
            Assert.IsNotEmpty(_manager.DisplayName);
            Assert.IsNotNull(_manager.Avatar);
            Assert.IsNotNull(_manager.GetComponent<SpriteRenderer>().sprite);
            Assert.AreEqual(800, _manager.HirePrice);
            Assert.AreEqual(1.2f, _manager.ServiceMultiplier, Tolerance);
        }

        [Test]
        public void AssignedManager_SpeedsUpTheService()
        {
            float before = _building.ServiceDuration;

            Assert.IsTrue(_building.TryAssignManager(_manager));

            Assert.AreSame(_manager, _building.Manager);
            Assert.AreEqual(_building.transform, _manager.transform.parent);
            Assert.AreEqual(before / _manager.ServiceMultiplier, _building.ServiceDuration, Tolerance);
        }

        [Test]
        public void ManagerOfAnotherNeed_IsRefused()
        {
            SetManagedNeed(_manager, NeedType.OceanView);
            float before = _building.ServiceDuration;

            Assert.IsFalse(_building.TryAssignManager(_manager));

            Assert.IsNull(_building.Manager);
            Assert.AreEqual(before, _building.ServiceDuration, Tolerance);
        }

        [Test]
        public void SecondManager_IsRefused()
        {
            Assert.IsTrue(_building.TryAssignManager(_manager));
            var second = Object.Instantiate(_manager);

            Assert.IsFalse(_building.TryAssignManager(second));

            Assert.AreSame(_manager, _building.Manager);
            Object.DestroyImmediate(second.gameObject);
        }

        [Test]
        public void NoManager_IsRefused() => Assert.IsFalse(_building.TryAssignManager(null));

        [TestCase("Receptionist", NeedType.Rooms)]
        [TestCase("Bartender", NeedType.Drinks)]
        [TestCase("Chef", NeedType.Food)]
        [TestCase("Lifeguard", NeedType.Relax)]
        [TestCase("Bellhop", NeedType.OceanView)]
        public void Variant_HasItsOwnNameNeedAndArt(string prefab, NeedType need)
        {
            var manager = AssetDatabase.LoadAssetAtPath<Manager>($"Assets/Prefabs/NPC/{prefab}.prefab");

            Assert.AreSame(AssetDatabase.LoadAssetAtPath<Manager>(PrefabPath), PrefabUtility.GetCorrespondingObjectFromSource(manager));
            Assert.AreEqual(prefab, manager.DisplayName);
            Assert.AreEqual(need, manager.ManagedNeed);
            Assert.AreEqual($"Assets/Art/UI/{prefab}Avatar.png", AssetDatabase.GetAssetPath(manager.Avatar));
            Assert.AreEqual($"Assets/Art/NPC/{prefab}/Standing.png",
                AssetDatabase.GetAssetPath(manager.GetComponent<SpriteRenderer>().sprite));
        }
    }
}
