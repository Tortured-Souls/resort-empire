using System.Collections;
using System.Collections.Generic;
using ResortEmpire.NPC;
using ResortEmpire.World;
using UnityEngine;

namespace ResortEmpire.UI
{
    /// <summary>
    /// Answers the UPGRADE state of the wave (S5, SCRUM-154). It suggests one affordable upgrade:
    /// the building of the need that went worst in the wave report, the cheapest one on a tie. A
    /// building unlock window (S9) shown at the same time goes first. Without an affordable upgrade
    /// the state ends at once. Outside UPGRADE a newly affordable upgrade is still announced with a toast.
    /// </summary>
    public sealed class UpgradeSuggestionPresenter : MonoBehaviour
    {
        [SerializeField] private WaveManager waveManager;
        [SerializeField] private BuildingSystem buildingSystem;

        private Coroutine _offer;

        private void Awake()
        {
            if (waveManager != null && buildingSystem != null) return;

            Debug.LogError($"{nameof(UpgradeSuggestionPresenter)} needs a {nameof(WaveManager)} and a {nameof(BuildingSystem)}.", this);
            enabled = false;
        }

        private void OnEnable()
        {
            waveManager.UpgradeOffered += OnUpgradeOffered;
            buildingSystem.UpgradeAvailable += OnUpgradeAvailable;
        }

        private void OnDisable()
        {
            waveManager.UpgradeOffered -= OnUpgradeOffered;
            buildingSystem.UpgradeAvailable -= OnUpgradeAvailable;
        }

        private void OnUpgradeOffered()
        {
            if (_offer != null) StopCoroutine(_offer);
            _offer = StartCoroutine(Offer());
        }

        private IEnumerator Offer()
        {
            // The unlock window of a new building opens at the same moment; one window at a time.
            while (BuildingUnlockedPanel.IsOpen) yield return null;

            _offer = null;
            var building = Pick(Affordable(), waveManager.Report);
            if (building == null)
            {
                waveManager.FinishUpgrade();
                yield break;
            }

            UpgradeSuggestionPanel.Show(building, () => buildingSystem.TryUpgrade(building), () => waveManager.FinishUpgrade());
        }

        // The suggestion panel covers UPGRADE; at other times keep the toast the game had before.
        private void OnUpgradeAvailable(Building building)
        {
            if (waveManager.State == WaveState.Upgrade || building == null) return;
            Notifications.Show("Upgrade available!", $"{building.DisplayName}: level {building.Level + 1} for {building.UpgradePrice:N0} coins.");
        }

        private List<Building> Affordable()
        {
            var result = new List<Building>();
            foreach (var building in buildingSystem.Buildings)
            {
                if (buildingSystem.CanUpgrade(building)) result.Add(building);
            }

            return result;
        }

        /// <summary>
        /// The building to suggest among <paramref name="affordable"/>: the one whose need had the
        /// lowest satisfaction in <paramref name="report"/> (a need missing from the report counts as
        /// fully met), the cheapest upgrade on a tie. Null when nothing is affordable.
        /// </summary>
        public static Building Pick(IReadOnlyList<Building> affordable, WaveReport report)
        {
            Building best = null;
            float bestSatisfaction = float.MaxValue;
            foreach (var building in affordable)
            {
                if (building == null) continue;
                float satisfaction = SatisfactionOf(building.ServedNeed, report);
                bool better = satisfaction < bestSatisfaction
                    || (Mathf.Approximately(satisfaction, bestSatisfaction) && building.UpgradePrice < best.UpgradePrice);
                if (!better) continue;
                best = building;
                bestSatisfaction = satisfaction;
            }

            return best;
        }

        private static float SatisfactionOf(NeedType need, WaveReport report)
        {
            if (report == null) return 1f;
            string name = Need.DisplayName(need);
            foreach (var result in report.NeedResults)
            {
                if (result.NeedName == name) return result.Satisfaction;
            }

            return 1f;
        }
    }
}
