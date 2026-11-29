using ResortEmpire.UI;
using UnityEngine;

namespace ResortEmpire.World
{
    /// <summary>
    /// Mini-event <c>Sudden rush</c> (build document §4.6). Once, in <c>rush_wave</c>, guests on
    /// the island suddenly want the service of the building without a worker, so moving a worker there
    /// always solves it (AC8). The prompt offers to move a worker, to boost the building with Energy or
    /// to ignore the rush. The wave goes on meanwhile.
    /// </summary>
    public sealed class SuddenRush : MonoBehaviour
    {
        [SerializeField] private WaveManager waveManager;
        [SerializeField] private BuildingSystem buildingSystem;
        [SerializeField] private BoostSystem boostSystem;
        [Tooltip("rush_wave: the wave with the rush.")]
        [SerializeField, Min(1)] private int rushWave = 2;
        [Tooltip("rush_time_s: seconds after the ship docks when the rush starts.")]
        [SerializeField, Min(0f)] private float rushTime = 45f;
        [Tooltip("rush_units: extra units of the need of the building without a worker.")]
        [SerializeField, Min(1)] private int rushUnits = 6;
        [Tooltip("rush_duration_s: seconds over which the extra units arrive.")]
        [SerializeField, Min(0f)] private float rushDuration = 10f;

        private Building _building;
        private float _elapsed;
        private int _unitsLeft;

        private void OnEnable()
        {
            if (waveManager != null) waveManager.StateChanged += OnWaveStateChanged;
        }

        private void OnDisable()
        {
            if (waveManager != null) waveManager.StateChanged -= OnWaveStateChanged;
        }

        private void OnWaveStateChanged(WaveState previous, WaveState next)
        {
            if (next != WaveState.WaveIncoming) return;

            _building = null;
            _elapsed = 0f;
            _unitsLeft = waveManager.Wave == rushWave ? rushUnits : 0;
        }

        private void Update()
        {
            if (_unitsLeft == 0 || waveManager.State != WaveState.WaveActive) return;

            _elapsed += Time.deltaTime;
            if (_elapsed < rushTime || (_building == null && !Begin())) return;

            // Unit k arrives at rushTime + k * rushDuration / rushUnits. The guests who came first are
            // the likeliest to be done already, so they head to the building right away.
            var guests = waveManager.Guests;
            while (_unitsLeft > 0 && guests.Count > 0 && (rushUnits - _unitsLeft) * rushDuration <= (_elapsed - rushTime) * rushUnits)
            {
                guests[(rushUnits - _unitsLeft) % guests.Count].Needs.AddNeed(_building.ServedNeed);
                _unitsLeft--;
            }
        }

        private bool Begin()
        {
            foreach (var candidate in buildingSystem.Buildings)
            {
                if (candidate != null && !candidate.HasWorker)
                {
                    _building = candidate;
                    break;
                }
            }

            if (_building == null)
            {
                _unitsLeft = 0;
                return false;
            }

            var building = _building;
            Notifications.ShowQueueWarning($"Sudden rush at {building.DisplayName}!", $"{rushUnits} more guests are on their way.",
                () => this != null && waveManager.State == WaveState.WaveActive && building != null && !building.HasWorker,
                buildingSystem.HasWorkerToMove,
                () => buildingSystem.MoveRandomWorkerTo(building),
                () => boostSystem != null && boostSystem.CanBoost(building),
                () => boostSystem.TryBoost(building));
            return true;
        }
    }
}
