using System;
using System.Collections.Generic;
using ResortEmpire.NPC;
using UnityEngine;

namespace ResortEmpire.World
{
    /// <summary>
    /// Runs the wave loop: in AWAITING_WAVE the player presses <c>Start Wave</c>, the cruise ship
    /// sails in (WAVE_INCOMING), its guests disembark and the wave runs until every guest is
    /// served (WAVE_ACTIVE), then the resort awaits the next wave. Reports AWAITING_WAVE and
    /// finished waves to the <see cref="BuildingSystem"/>.
    /// </summary>
    public sealed class WaveManager : MonoBehaviour
    {
        [SerializeField] private CasualTourist guestPrefab;
        [SerializeField] private Transform guestContainer;
        [SerializeField] private BuildingSystem buildingSystem;
        [Tooltip("demand_growth_per_wave: how much each wave after the last one of the wave table grows.")]
        [SerializeField, Range(0.1f, 0.5f)] private float demandGrowthPerWave = 0.25f;
        [Tooltip("wave_timer: how long guests keep arriving. It closes the arrival, never the wave (WR3).")]
        [SerializeField, Range(45f, 180f)] private float waveTimer = 90f;
        [Tooltip("Length of WAVE_INCOMING: the cruise ship's arrival animation.")]
        [SerializeField, Range(2f, 4f)] private float incomingSeconds = 3f;

        // Wave table of the build document (§4.8). Each row holds the guests on the ship, then the units
        // of each need in NeedType order (Rooms, Drinks, Food, Relax, Ocean View). A guest carries about two needs.
        private static readonly int[][] WaveTable =
        {
            new[] { 12, 8, 8, 6, 0, 0 },
            new[] { 18, 12, 16, 10, 0, 0 },
            new[] { 24, 16, 18, 14, 0, 0 },
            new[] { 26, 16, 18, 14, 8, 0 },
            new[] { 34, 20, 22, 18, 16, 0 },
            new[] { 40, 25, 28, 22, 20, 0 },
            new[] { 42, 25, 28, 22, 20, 10 },
            new[] { 52, 31, 35, 28, 25, 16 }
        };

        private readonly List<CasualTourist> _guests = new();
        private readonly List<Building> _buildings = new();
        private readonly HashSet<NeedType> _servedNeeds = new();
        private readonly List<NeedType> _guestNeeds = new();
        private readonly int[] _needUnits = new int[WaveTable[0].Length - 1];
        private WaveState _state = WaveState.AwaitingWave;
        private GameWorldController _world;
        private CruiseShip _ship;
        private int _wave;
        private int _waveGuests;
        private float _arrivalElapsed;
        private bool _arrivalOpen;

        /// <summary>Raised with the previous and the new state.</summary>
        public event Action<WaveState, WaveState> StateChanged;

        public WaveState State => _state;

        /// <summary>Number of the running or the last finished wave, 1-based; 0 before the first.</summary>
        public int Wave => _wave;

        /// <summary>True during the first phase of WAVE_ACTIVE, while guests still disembark.</summary>
        public bool IsArrivalOpen => _arrivalOpen;

        /// <summary>Guests of the current wave that have already disembarked.</summary>
        public IReadOnlyList<CasualTourist> Guests => _guests;

        private void Start()
        {
            _world = GameWorldController.Instance;
            _ship = _world != null ? _world.CruiseShip : null;
            if (_ship != null && guestPrefab != null && buildingSystem != null)
            {
                buildingSystem.SetAwaitingWave(_state == WaveState.AwaitingWave);
                return;
            }

            Debug.LogError($"{nameof(WaveManager)} needs a {nameof(GameWorldController)} with a cruise ship, a guest prefab and a {nameof(BuildingSystem)}.", this);
            enabled = false;
        }

        /// <summary>Continues a saved game: the next started wave follows <paramref name="completedWaves"/>.</summary>
        /// <param name="completedWaves">Number of the last completed wave.</param>
        public void ResumeFrom(int completedWaves)
        {
            if (_state == WaveState.WaveActive) return;
            _wave = Mathf.Max(0, completedWaves);
        }

        /// <summary>
        /// Player action from AWAITING_WAVE: the cruise ship sails in with the next wave of guests.
        /// Returns false in any other state.
        /// </summary>
        public bool StartWave()
        {
            if (_state != WaveState.AwaitingWave) return false;

            CollectServices();
            _wave++;
            PlanWave();
            _arrivalElapsed = 0f;
            SetState(WaveState.WaveIncoming);
            return true;
        }

        private void Update()
        {
            switch (_state)
            {
                case WaveState.WaveIncoming:
                    // A ship still leaving after the last wave has to be gone before it sails in again.
                    if (_ship.CurrentPhase == CruiseShip.Phase.Away) _ship.SailIn(incomingSeconds);
                    if (!_ship.IsDocked) break;
                    _arrivalOpen = true;
                    SetState(WaveState.WaveActive);
                    // The first guest steps off as soon as the ship docks.
                    TickArrival(0f);
                    break;

                case WaveState.WaveActive:
                    if (_arrivalOpen) TickArrival(Time.deltaTime);
                    else if (AllGuestsServed()) FinishWave();
                    break;
            }
        }

        private void TickArrival(float deltaTime)
        {
            _arrivalElapsed = Mathf.Min(_arrivalElapsed + deltaTime, waveTimer);

            // Guest k disembarks at k * waveTimer / _waveGuests, so the last one is off the
            // ship before the timer runs out.
            while (_guests.Count < _waveGuests && _guests.Count * waveTimer <= _arrivalElapsed * _waveGuests)
            {
                SpawnGuest();
            }

            if (_arrivalElapsed < waveTimer) return;
            _arrivalOpen = false;
            _ship.SailAway();
        }

        private void SpawnGuest()
        {
            var guest = Instantiate(guestPrefab, _ship.SpawnPoint.position, Quaternion.identity, guestContainer);
            guest.Needs.SetNeeds(NeedsOfGuest(_guests.Count));
            guest.BeginVisit(_ship, _buildings);
            _guests.Add(guest);
        }

        private void CollectServices()
        {
            _buildings.Clear();
            _servedNeeds.Clear();
            foreach (var spot in _world.BuildingSpots)
            {
                if (!spot.IsOccupied || !spot.Building.TryGetComponent(out Building building)) continue;
                _buildings.Add(building);
                _servedNeeds.Add(building.ServedNeed);
            }
        }

        // Reads the guests and need units of the wave from the wave table. Waves after its last row grow
        // by demand_growth_per_wave. WR9: a need whose building is not on the island is never spawned.
        // The guest would wait for that service forever and the wave could never end.
        private void PlanWave()
        {
            int row = Mathf.Min(_wave, WaveTable.Length) - 1;
            float growth = Mathf.Pow(1f + demandGrowthPerWave, _wave - 1 - row);
            _waveGuests = Mathf.RoundToInt(WaveTable[row][0] * growth);
            for (int need = 0; need < _needUnits.Length; need++)
            {
                int units = Mathf.RoundToInt(WaveTable[row][need + 1] * growth);
                _needUnits[need] = _servedNeeds.Contains((NeedType)need) ? Mathf.Min(units, _waveGuests) : 0;
            }
        }

        // Deals the need units out to the guests in turn. Unit u goes to guest u % _waveGuests, so no
        // guest gets the same need twice.
        private NeedType[] NeedsOfGuest(int guest)
        {
            _guestNeeds.Clear();
            int firstUnit = 0;
            for (int need = 0; need < _needUnits.Length; need++)
            {
                if ((guest - firstUnit % _waveGuests + _waveGuests) % _waveGuests < _needUnits[need]) _guestNeeds.Add((NeedType)need);
                firstUnit += _needUnits[need];
            }

            return _guestNeeds.ToArray();
        }

        private bool AllGuestsServed()
        {
            foreach (var guest in _guests)
            {
                if (guest != null && !guest.StateMachine.Is(NpcState.Completed)) return false;
            }

            return true;
        }

        private void FinishWave()
        {
            // Guests leave only once the wave is over.
            foreach (var guest in _guests)
            {
                if (guest != null) Destroy(guest.gameObject);
            }

            _guests.Clear();
            buildingSystem.CompleteWave(_wave);
            SetState(WaveState.AwaitingWave);
        }

        private void SetState(WaveState next)
        {
            var previous = _state;
            _state = next;
            buildingSystem.SetAwaitingWave(next == WaveState.AwaitingWave);
            StateChanged?.Invoke(previous, next);
        }
    }
}
