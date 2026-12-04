using System.Collections.Generic;
using UnityEngine;

namespace ResortEmpire.World
{
    /// <summary>
    /// Entry point of the GameWorld scene: knows the cruise ship and the building spots so
    /// other systems (NPC spawning, building, saving) do not have to search the hierarchy.
    /// </summary>
    public sealed class GameWorldController : MonoBehaviour
    {
        [SerializeField] private CruiseShip cruiseShip;
        [SerializeField] private List<BuildingSpot> buildingSpots = new();

        /// <summary>The active controller of the loaded GameWorld scene.</summary>
        public static GameWorldController Instance { get; private set; }

        /// <summary>Ship the guests arrive on.</summary>
        public CruiseShip CruiseShip => cruiseShip;

        /// <summary>All building spots, ordered by <see cref="BuildingSpot.Index"/>.</summary>
        public IReadOnlyList<BuildingSpot> BuildingSpots => buildingSpots;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning($"Second {nameof(GameWorldController)} in the scene, disabling {name}.", this);
                enabled = false;
                return;
            }

            Instance = this;
            buildingSpots.RemoveAll(spot => spot == null);
            buildingSpots.Sort((a, b) => a.Index.CompareTo(b.Index));
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Building standing on the spot with <paramref name="spotIndex"/>.</summary>
        /// <param name="spotIndex">Index of the building spot.</param>
        /// <returns>The building, or null when the spot is empty or unknown.</returns>
        public Building FindBuilding(int spotIndex)
        {
            foreach (var spot in buildingSpots)
            {
                if (spot.Index == spotIndex && spot.IsOccupied && spot.Building.TryGetComponent(out Building building))
                    return building;
            }

            return null;
        }

        /// <summary>Index of the spot <paramref name="building"/> stands on.</summary>
        /// <param name="building">A building on the island.</param>
        /// <returns>The spot index, or <see cref="WaveSnapshot.NoSpot"/> when the building is not on a spot.</returns>
        public int SpotIndexOf(Building building)
        {
            if (building == null) return WaveSnapshot.NoSpot;

            foreach (var spot in buildingSpots)
            {
                if (spot.Building == building.gameObject) return spot.Index;
            }

            return WaveSnapshot.NoSpot;
        }

        /// <summary>First spot without a building, or null when the island is full.</summary>
        public BuildingSpot FindFreeSpot()
        {
            foreach (var spot in buildingSpots)
            {
                if (!spot.IsOccupied) return spot;
            }

            return null;
        }
    }
}
