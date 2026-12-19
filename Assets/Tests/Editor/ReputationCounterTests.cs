using System.Reflection;
using NUnit.Framework;
using ResortEmpire.UI;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace ResortEmpire.Tests
{
    /// <summary>Reputation counter in the top left of the HUD (SCRUM-81).</summary>
    public class ReputationCounterTests
    {
        private GameObject _hudObject;
        private HudController _hud;

        [SetUp]
        public void SetUp()
        {
            _hudObject = new GameObject("Hud", typeof(RectTransform));
            var slot = new GameObject("ReputationSlot", typeof(RectTransform));
            slot.transform.SetParent(_hudObject.transform, false);

            _hud = _hudObject.AddComponent<HudController>();
            var serialized = new SerializedObject(_hud);
            serialized.FindProperty("reputationSlot").objectReferenceValue = slot.transform;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            // Edit mode does not call Awake, so the test calls it.
            typeof(HudController).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_hud, null);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_hudObject);

        private string Shown() =>
            _hud.ReputationSlot.Find("ReputationCounter/ReputationCount").GetComponent<TMP_Text>().text;

        [Test]
        public void NewResort_ShowsZero()
        {
            Assert.AreEqual("0", Shown());
        }

        [Test]
        public void Counter_FollowsTheReputation()
        {
            _hud.Reputation.Add(15);
            Assert.AreEqual("15", Shown());

            _hud.Reputation.SetValue(1500);
            Assert.AreEqual(1500.ToString("N0"), Shown());
        }

        [Test]
        public void Icon_IsASprite()
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/ReputationIcon.png"));
        }
    }
}
