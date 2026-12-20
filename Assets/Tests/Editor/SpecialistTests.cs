using NUnit.Framework;
using ResortEmpire.NPC;
using ResortEmpire.World;
using UnityEditor;
using UnityEngine;

namespace ResortEmpire.Tests
{
    /// <summary>Edit Mode tests for the specialists and their slot in a building (SCRUM-73, 102, 103).</summary>
    public class SpecialistTests
    {
        private const string PrefabFolder = "Assets/Prefabs/NPC/";

        private Building _building;
        private Specialist _specialist;

        [SetUp]
        public void CreateBuildingAndSpecialist()
        {
            _building = new GameObject("Building").AddComponent<Building>();
            _specialist = Object.Instantiate(Load("Butler"));
        }

        [TearDown]
        public void DestroyAll()
        {
            if (_specialist != null) Object.DestroyImmediate(_specialist.gameObject);
            Object.DestroyImmediate(_building.gameObject);
        }

        private static Specialist Load(string prefab) =>
            AssetDatabase.LoadAssetAtPath<Specialist>($"{PrefabFolder}{prefab}.prefab");

        [TestCase("Butler", SpecialistRole.Butler)]
        [TestCase("Captain", SpecialistRole.Captain)]
        public void Variant_HasItsOwnDataAndArt(string prefab, SpecialistRole role)
        {
            var specialist = Load(prefab);

            Assert.AreSame(Load("Specialist"), PrefabUtility.GetCorrespondingObjectFromSource(specialist));
            Assert.AreEqual(role, specialist.Role);
            Assert.AreEqual(prefab, specialist.DisplayName);
            Assert.Greater(specialist.HirePrice, 0);
            Assert.AreEqual($"Assets/Art/UI/{prefab}Avatar.png", AssetDatabase.GetAssetPath(specialist.Avatar));
            Assert.AreEqual($"Assets/Art/NPC/{prefab}/Standing.png",
                AssetDatabase.GetAssetPath(specialist.GetComponent<SpriteRenderer>().sprite));
        }

        [Test]
        public void AssignedSpecialist_DoesNotChangeTheService()
        {
            float before = _building.ServiceDuration;

            Assert.IsTrue(_building.TryAssignSpecialist(_specialist));

            Assert.AreSame(_specialist, _building.Specialist);
            Assert.AreEqual(_building.transform, _specialist.transform.parent);
            Assert.AreEqual(before, _building.ServiceDuration);
        }

        [Test]
        public void SecondSpecialist_IsRefused()
        {
            Assert.IsTrue(_building.TryAssignSpecialist(_specialist));
            var second = Object.Instantiate(Load("Captain"));

            Assert.IsFalse(_building.TryAssignSpecialist(second));

            Assert.AreSame(_specialist, _building.Specialist);
            Object.DestroyImmediate(second.gameObject);
        }

        [Test]
        public void SpecialistOfAnotherBuilding_IsRefused()
        {
            var other = new GameObject("Other").AddComponent<Building>();
            Assert.IsTrue(_building.TryAssignSpecialist(_specialist));

            Assert.IsFalse(other.TryAssignSpecialist(_specialist));

            Assert.IsNull(other.Specialist);
            Assert.AreSame(_building.transform, _specialist.transform.parent);
            Object.DestroyImmediate(other.gameObject);
        }

        [Test]
        public void NoSpecialist_IsRefused() => Assert.IsFalse(_building.TryAssignSpecialist(null));
    }
}
