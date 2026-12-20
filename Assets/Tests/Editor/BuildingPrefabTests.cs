using NUnit.Framework;
using ResortEmpire.NPC;
using ResortEmpire.World;
using UnityEditor;
using UnityEngine;

namespace ResortEmpire.Tests
{
    /// <summary>The buildings differ only in the data of their prefabs; all of them use <see cref="Building"/> (SCRUM-167).</summary>
    public class BuildingPrefabTests
    {
        private const string Folder = "Assets/Prefabs/Buildings";

        [TestCase("Reception", "Reception", NeedType.Rooms)]
        [TestCase("BeachBar", "Beach Bar", NeedType.Drinks)]
        [TestCase("Restaurant", "Restaurant", NeedType.Food)]
        [TestCase("Pool", "Pool", NeedType.Relax)]
        [TestCase("Bungalows", "Bungalows", NeedType.OceanView)]
        public void Prefab_IsABuildingWithItsNeed(string prefabName, string displayName, NeedType servedNeed)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Folder}/{prefabName}.prefab");

            Assert.AreEqual(0, GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(prefab));
            Assert.IsTrue(prefab.TryGetComponent(out Building building));
            Assert.AreEqual(displayName, building.DisplayName);
            Assert.AreEqual(servedNeed, building.ServedNeed);
            Assert.Greater(building.CapacityAt(Building.MaxLevel), building.CapacityAt(1));
        }
    }
}
