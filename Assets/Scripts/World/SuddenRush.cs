using System.Collections.Generic;
using ResortEmpire.NPC;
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
        [Tooltip("rush_units: extra units of the need of the building without a worker. Each guest of the wave takes one at most.")]
        [SerializeField, Min(1)] private int rushUnits = 6;
        [Tooltip("rush_duration_s: seconds over which the extra units arrive.")]
        [SerializeField, Min(0f)] private float rushDuration = 10f;

        private readonly HashSet<CasualTourist> _rushed = new();
        private Building _building;
        private float _elapsed;
        private int _units;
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
            _rushed.Clear();
            _unitsLeft = waveManager.Wave == rushWave ? rushUnits : 0;
        }

        private void Update()
        {
            if (_unitsLeft == 0 || waveManager.State != WaveState.WaveActive) return;

            _elapsed += Time.deltaTime;
            if (_elapsed < rushTime || (_building == null && !Begin())) return;

            // Unit k is due at rushTime + k * rushDuration / _units and goes to the first guest who
            // can take it. The guests who came first are the likeliest to be done already, so they
            // head to the building right away.
            NeedType need = _building.ServedNeed;
            while (_unitsLeft > 0 && (_units - _unitsLeft) * rushDuration <= (_elapsed - rushTime) * _units)
            {
                CasualTourist guest = NextGuest(need);
                // Nobody can take it now. It waits for a guest to step off the ship or to be served.
                if (guest == null) break;

                guest.Needs.AddRushNeed(need);
                _rushed.Add(guest);
                _unitsLeft--;
            }
        }

        // A guest gets the rush once, and not while the same need of the wave is still pending.
        private CasualTourist NextGuest(NeedType need)
        {
            foreach (var guest in waveManager.Guests)
            {
                if (guest != null && !_rushed.Contains(guest) && !IsWaitingFor(guest.Needs, need)) return guest;
            }

            return null;
        }

        private static bool IsWaitingFor(NpcNeeds needs, NeedType type)
        {
            foreach (var need in needs.Needs)
            {
                if (need.Type == type && !need.IsCompleted) return true;
            }

            return false;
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

            // One unit per guest at most, so a wave with fewer guests gets a smaller rush.
            _units = Mathf.Min(rushUnits, waveManager.PlannedGuests);
            if (_building == null || _units == 0)
            {
                _unitsLeft = 0;
                return false;
            }

            _unitsLeft = _units;
            var building = _building;
            // The three choices of the build document (§4.6). The boost names its price before the
            // player taps it.
            Notifications.ShowQueueWarning($"Sudden rush at {building.DisplayName}!", $"{_units} guests suddenly want to go there.",
                () => this != null && waveManager.State == WaveState.WaveActive && building != null && !building.HasWorker,
                buildingSystem.HasWorkerToMove,
                () => buildingSystem.MoveRandomWorkerTo(building),
                moveLabel: "Move Worker here",
                canBoost: () => boostSystem != null && boostSystem.CanBoost(building),
                boost: () => boostSystem.TryBoost(building),
                boostLabel: $"Use {boostSystem.EnergyCost} Energy to serve faster",
                ignorable: true);
            return true;
        }
    }
}
