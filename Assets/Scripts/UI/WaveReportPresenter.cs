using ResortEmpire.World;
using UnityEngine;

namespace ResortEmpire.UI
{
    /// <summary>
    /// Opens the <see cref="WaveReportPanel"/> when a wave reaches WAVE_COMPLETE and claims the
    /// rewards when the player presses <c>Claim Rewards</c>.
    /// </summary>
    public sealed class WaveReportPresenter : MonoBehaviour
    {
        [SerializeField] private WaveManager waveManager;

        private void Awake()
        {
            if (waveManager != null) return;

            Debug.LogError($"{nameof(WaveReportPresenter)} has no {nameof(WaveManager)} assigned.", this);
            enabled = false;
        }

        private void OnEnable() => waveManager.WaveCompleted += ShowReport;

        private void OnDisable() => waveManager.WaveCompleted -= ShowReport;

        private void ShowReport() => WaveReportPanel.Show(waveManager.Report, ClaimRewards);

        private void ClaimRewards() => waveManager.ClaimRewards();
    }
}
