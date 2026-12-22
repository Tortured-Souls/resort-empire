using ResortEmpire.World;
using UnityEngine;

namespace ResortEmpire.UI
{
    /// <summary>
    /// Opens the <see cref="BuildingUnlockedPanel"/> when a finished wave opens a plot for sale and
    /// buys the plot when the player presses <c>Unlock</c>.
    /// </summary>
    public sealed class BuildingUnlockPresenter : MonoBehaviour
    {
        [SerializeField] private BuildingSystem buildingSystem;

        private void Awake()
        {
            if (buildingSystem != null) return;

            Debug.LogError($"{nameof(BuildingUnlockPresenter)} has no {nameof(BuildingSystem)} assigned.", this);
            enabled = false;
        }

        private void OnEnable() => buildingSystem.PlotUnlocked += ShowUnlocked;

        private void OnDisable() => buildingSystem.PlotUnlocked -= ShowUnlocked;

        private void ShowUnlocked(BuildingPlot plot) =>
            BuildingUnlockedPanel.Show(plot, buildingSystem.PaymentFor(plot.Price).Kind, bought => buildingSystem.Purchase(plot, bought));
    }
}
